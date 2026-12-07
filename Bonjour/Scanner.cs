using NTwain;
using NTwain.Data;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Threading;

namespace Bonjour
{
    /// <summary>
    /// Digitalização por TWAIN. O DSM é opcional: se o PC não tiver driver
    /// TWAIN, a lista fica vazia e o serviço usa o scanner do Windows.
    /// </summary>
    public class TwainScanner : IDisposable
    {
        private readonly StaThread _sta;
        private TwainSession _twain;
        private DataSource _fonte;
        private List<Bitmap> _paginas = new List<Bitmap>();
        private ManualResetEvent _fim;
        private volatile bool _aceitarPaginas;
        private volatile bool _cancelar;
        private bool _aberto;
        private string _erro;
        private string _origem;
        private float _dpi = 300;

        public TwainScanner(StaThread sta)
        {
            if (sta == null)
            {
                throw new ArgumentNullException("sta");
            }

            _sta = sta;
        }

        public void Cancel()
        {
            _cancelar = true;

            try
            {
                _sta.Send(delegate
                {
                    try
                    {
                        if (_twain != null)
                        {
                            _twain.ForceStepDown(4);
                        }
                    }
                    catch
                    {
                    }
                });
            }
            catch
            {
            }
        }

        public void Liberar()
        {
            try
            {
                _sta.Send(delegate
                {
                    FecharFonte();

                    if (_twain != null)
                    {
                        try
                        {
                            _twain.Close();
                        }
                        catch
                        {
                        }

                        _twain = null;
                        _aberto = false;
                    }
                });
            }
            catch
            {
            }
        }

        public List<ScannerInfo> GetScanners()
        {
            try
            {
                return _sta.Send(Listar);
            }
            catch
            {
                return new List<ScannerInfo>();
            }
        }

        public ScanResult Scan(Config config, ScannerInfo dispositivo)
        {
            _cancelar = false;
            Inicio inicio = null;

            try
            {
                inicio = _sta.Send(() => Preparar(config, dispositivo));

                if (!inicio.Ok)
                {
                    return inicio.Erro;
                }

                bool terminou = inicio.Fim.WaitOne(TimeSpan.FromMinutes(5));

                if (!terminou)
                {
                    try
                    {
                        _sta.Send(delegate
                        {
                            try
                            {
                                if (_twain != null)
                                {
                                    _twain.ForceStepDown(4);
                                }
                            }
                            catch
                            {
                            }
                        });
                    }
                    catch
                    {
                    }

                    inicio.Fim.WaitOne(TimeSpan.FromSeconds(10));
                }

                return _sta.Send(() => Finalizar(config, terminou));
            }
            catch (Exception ex)
            {
                try
                {
                    _sta.Send(delegate
                    {
                        _aceitarPaginas = false;
                        FecharFonte();
                    });
                }
                catch
                {
                }

                return Resultado(ex.Message, true);
            }
        }

        public void Dispose()
        {
            Liberar();
        }

        private List<ScannerInfo> Listar()
        {
            List<ScannerInfo> lista = new List<ScannerInfo>();

            if (!Garantir())
            {
                return lista;
            }

            foreach (DataSource scanner in _twain)
            {
                if (scanner == null || string.IsNullOrWhiteSpace(scanner.Name))
                {
                    continue;
                }

                lista.Add(new ScannerInfo
                {
                    Id = "twain:" + scanner.Name,
                    Name = scanner.Name,
                    Driver = "twain",
                    HasTwain = true,
                    TwainName = scanner.Name
                });
            }

            return lista;
        }

        private bool Garantir()
        {
            if (_twain != null && _aberto)
            {
                return true;
            }

            try
            {
                if (_twain != null)
                {
                    try
                    {
                        _twain.Close();
                    }
                    catch
                    {
                    }

                    _twain = null;
                }

                Assembly assembly = Assembly.GetExecutingAssembly();
                TWIdentity identity = TWIdentity.CreateFromAssembly(DataGroups.Image, assembly);
                _twain = new TwainSession(identity);

                if (SynchronizationContext.Current == null)
                {
                    SynchronizationContext.SetSynchronizationContext(new System.Windows.Forms.WindowsFormsSynchronizationContext());
                }

                _twain.SynchronizationContext = SynchronizationContext.Current;
                _twain.StopOnTransferError = true;
                _twain.DataTransferred += Twain_DataTransferred;
                _twain.SourceDisabled += Twain_SourceDisabled;
                _twain.TransferError += Twain_TransferError;

                ReturnCode resultado = _twain.Open();
                _aberto = resultado == ReturnCode.Success;

                if (!_aberto)
                {
                    _twain = null;
                }

                return _aberto;
            }
            catch
            {
                _aberto = false;
                _twain = null;
                return false;
            }
        }

        private Inicio Preparar(Config config, ScannerInfo dispositivo)
        {
            _erro = null;
            _aceitarPaginas = false;
            _paginas = new List<Bitmap>();
            FecharFonte();

            if (_fim != null)
            {
                try
                {
                    _fim.Dispose();
                }
                catch
                {
                }

                _fim = null;
            }

            if (_cancelar)
            {
                return Inicio.Falha("Digitalização cancelada.", false);
            }

            if (!Garantir())
            {
                return Inicio.Falha("Não foi possível inicializar o TWAIN neste computador.", true);
            }

            string nome = dispositivo == null ? "" : dispositivo.TwainName;

            if (string.IsNullOrWhiteSpace(nome) && dispositivo != null)
            {
                nome = dispositivo.Name;
            }

            _fonte = Encontrar(nome);

            if (_fonte == null)
            {
                return Inicio.Falha("Scanner TWAIN não encontrado: " + nome, true);
            }

            ReturnCode resultado = _fonte.Open();

            if (resultado != ReturnCode.Success)
            {
                _fonte = null;
                return Inicio.Falha("Não foi possível abrir o scanner TWAIN: " + resultado, true);
            }

            try
            {
                Configurar(config);
            }
            catch (Exception ex)
            {
                FecharFonte();
                return Inicio.Falha(ex.Message, false);
            }

            _fim = new ManualResetEvent(false);
            _aceitarPaginas = true;
            resultado = _fonte.Enable(SourceEnableMode.NoUI, false, _sta.Handle);

            if (resultado != ReturnCode.Success)
            {
                _aceitarPaginas = false;
                FecharFonte();
                return Inicio.Falha("Não foi possível iniciar a digitalização TWAIN: " + resultado, true);
            }

            return new Inicio
            {
                Ok = true,
                Fim = _fim
            };
        }

        private ScanResult Finalizar(Config config, bool terminou)
        {
            _aceitarPaginas = false;
            FecharFonte();

            List<Bitmap> paginas = _paginas;
            _paginas = new List<Bitmap>();

            if (_fim != null)
            {
                try
                {
                    _fim.Dispose();
                }
                catch
                {
                }

                _fim = null;
            }

            if (_cancelar && (paginas == null || paginas.Count == 0))
            {
                Dispor(paginas);
                return Resultado("Digitalização cancelada.", false);
            }

            if (!terminou && (paginas == null || paginas.Count == 0))
            {
                Dispor(paginas);
                return Resultado("A digitalização excedeu o tempo limite.", false);
            }

            if (paginas == null || paginas.Count == 0)
            {
                Dispor(paginas);
                string mensagem = string.IsNullOrWhiteSpace(_erro)
                    ? "Nenhuma página foi digitalizada."
                    : _erro;
                return Resultado(mensagem, false);
            }

            ScanResult ficheiro = ScanFiles.FromPages(paginas, config);
            ficheiro.Driver = "twain";
            ficheiro.Source = _origem;
            return ficheiro;
        }

        private void Configurar(Config config)
        {
            bool alimentador = ScanFiles.Alimentador(config);
            ICapabilities caps = _fonte.Capabilities;

            if (caps.CapFeederEnabled.IsSupported)
            {
                BoolType valor = alimentador ? BoolType.True : BoolType.False;
                ReturnCode resultado = caps.CapFeederEnabled.SetValue(valor);

                if (alimentador && resultado != ReturnCode.Success)
                {
                    throw new InvalidOperationException(
                        "Não foi possível ativar o alimentador automático (ADF): " + resultado);
                }
            }
            else if (alimentador)
            {
                throw new InvalidOperationException(
                    "O scanner não suporta alimentador automático (ADF).");
            }

            if (caps.ICapUnits.IsSupported)
            {
                caps.ICapUnits.SetValue(Unit.Inches);
            }

            if (caps.ICapPixelType.IsSupported)
            {
                PixelType tipo = config.Color ? PixelType.RGB : PixelType.Gray;
                ReturnCode cor = caps.ICapPixelType.SetValue(tipo);

                if (cor != ReturnCode.Success && !config.Color)
                {
                    caps.ICapPixelType.SetValue(PixelType.BlackWhite);
                }
            }

            if (caps.CapDuplexEnabled.IsSupported)
            {
                bool duplex = alimentador && config.Duplex;
                ReturnCode resultado = caps.CapDuplexEnabled.SetValue(duplex ? BoolType.True : BoolType.False);

                if (duplex && resultado != ReturnCode.Success)
                {
                    throw new InvalidOperationException(
                        "Não foi possível ativar frente e verso: " + resultado);
                }
            }
            else if (alimentador && config.Duplex)
            {
                throw new InvalidOperationException("O scanner não suporta frente e verso.");
            }

            if (caps.CapXferCount.IsSupported)
            {
                caps.CapXferCount.SetValue(alimentador ? -1 : 1);
            }

            if (caps.ICapXferMech.IsSupported)
            {
                caps.ICapXferMech.SetValue(XferMech.Native);
            }

            float dpi = DefinirResolucao(caps.ICapXResolution, config.Dpi);
            DefinirResolucao(caps.ICapYResolution, dpi);
            _dpi = dpi;

            if (caps.ICapUndefinedImageSize.IsSupported)
            {
                caps.ICapUndefinedImageSize.SetValue(BoolType.False);
            }

            DefinirTamanhoPapel(caps);
            DefinirAreaFolha(caps);

            _origem = alimentador ? "Feeder" : "Flatbed";
        }

        private static void DefinirTamanhoPapel(ICapabilities caps)
        {
            if (!caps.ICapSupportedSizes.IsSupported || !caps.ICapSupportedSizes.CanSet)
            {
                return;
            }

            try
            {
                foreach (SupportedSize tamanho in caps.ICapSupportedSizes.GetValues())
                {
                    if (tamanho == SupportedSize.A4)
                    {
                        caps.ICapSupportedSizes.SetValue(SupportedSize.A4);
                        return;
                    }
                }
            }
            catch
            {
            }
        }

        private static float DefinirResolucao(ICapWrapper<TWFix32> capacidade, float dpi)
        {
            if (capacidade == null || !capacidade.IsSupported)
            {
                return dpi;
            }

            float escolhida = dpi;

            try
            {
                float melhorDistancia = float.MaxValue;

                foreach (TWFix32 valor in capacidade.GetValues())
                {
                    float resolucao = valor;
                    float distancia = Math.Abs(resolucao - dpi);

                    if (distancia < melhorDistancia)
                    {
                        melhorDistancia = distancia;
                        escolhida = resolucao;
                    }
                }
            }
            catch
            {
                escolhida = dpi;
            }

            ReturnCode resultado = capacidade.SetValue(escolhida);
            float confirmada = escolhida;

            try
            {
                confirmada = capacidade.GetCurrent();
            }
            catch
            {
            }

            Registo.Escrever(
                "Resolução pedida " + dpi +
                ", aceite " + confirmada +
                " (" + resultado + ").");

            return confirmada > 0 ? confirmada : escolhida;
        }

        private void DefinirAreaFolha(ICapabilities caps)
        {
            const float a4Curta = 8.27f;
            const float a4Longa = 11.69f;
            float largura = a4Curta;
            float altura = a4Longa;

            try
            {
                float fisicaLargura = caps.ICapPhysicalWidth.GetCurrent();
                float fisicaAltura = caps.ICapPhysicalHeight.GetCurrent();

                if (fisicaAltura > fisicaLargura && fisicaLargura > 0)
                {
                    largura = Math.Min(fisicaLargura, a4Longa);
                    altura = Math.Min(fisicaAltura, a4Curta);
                }
                else
                {
                    if (fisicaLargura > 0)
                    {
                        largura = Math.Min(fisicaLargura, a4Curta);
                    }

                    if (fisicaAltura > 0)
                    {
                        altura = Math.Min(fisicaAltura, a4Longa);
                    }
                }
            }
            catch
            {
            }

            try
            {
                TWImageLayout layout;
                _fonte.DGImage.ImageLayout.Get(out layout);
                layout.Frame = new TWFrame
                {
                    Left = 0,
                    Top = 0,
                    Right = largura,
                    Bottom = altura
                };

                ReturnCode resultado = _fonte.DGImage.ImageLayout.Set(layout);
                Registo.Escrever(
                    "Área pedida " + largura.ToString("0.00") +
                    " x " + altura.ToString("0.00") +
                    " pol. (" + resultado + ").");
            }
            catch (Exception ex)
            {
                Registo.Escrever("Área da folha não aceite: " + ex.Message);
            }
        }

        private DataSource Encontrar(string nome)
        {
            if (_twain == null || string.IsNullOrWhiteSpace(nome))
            {
                return null;
            }

            foreach (DataSource scanner in _twain)
            {
                if (scanner != null && string.Equals(scanner.Name, nome, StringComparison.OrdinalIgnoreCase))
                {
                    return scanner;
                }
            }

            return null;
        }

        private void Twain_DataTransferred(object sender, DataTransferredEventArgs e)
        {
            if (!_aceitarPaginas || _cancelar || e == null)
            {
                return;
            }

            try
            {
                Bitmap imagem = null;

                if (e.NativeData != IntPtr.Zero)
                {
                    using (Stream stream = e.GetNativeImageStream())
                    {
                        if (stream != null)
                        {
                            using (Image temporaria = Image.FromStream(stream))
                            {
                                imagem = new Bitmap(temporaria);
                            }
                        }
                    }
                }
                else if (!string.IsNullOrEmpty(e.FileDataPath) && File.Exists(e.FileDataPath))
                {
                    using (Image temporaria = Image.FromFile(e.FileDataPath))
                    {
                        imagem = new Bitmap(temporaria);
                    }
                }

                if (imagem != null)
                {
                    try
                    {
                        imagem.SetResolution(_dpi, _dpi);
                    }
                    catch
                    {
                    }

                    _paginas.Add(imagem);
                }
            }
            catch (Exception ex)
            {
                _erro = ex.Message;
            }
        }

        private void Twain_SourceDisabled(object sender, EventArgs e)
        {
            ManualResetEvent fim = _fim;

            if (fim != null)
            {
                try
                {
                    fim.Set();
                }
                catch
                {
                }
            }
        }

        private void Twain_TransferError(object sender, TransferErrorEventArgs e)
        {
            if (e == null)
            {
                return;
            }

            if (e.Exception != null && !string.IsNullOrWhiteSpace(e.Exception.Message))
            {
                _erro = e.Exception.Message;
            }
            else if (e.ReturnCode != ReturnCode.Success)
            {
                _erro = "Falha na transferência da imagem (" + e.ReturnCode + ").";
            }
        }

        private void FecharFonte()
        {
            if (_fonte == null)
            {
                return;
            }

            try
            {
                _fonte.Close();
            }
            catch
            {
            }

            _fonte = null;
        }

        private static ScanResult Resultado(string mensagem, bool podeTrocar)
        {
            return new ScanResult
            {
                Success = false,
                Error = mensagem,
                CanFallback = podeTrocar,
                Driver = "twain"
            };
        }

        private static void Dispor(List<Bitmap> paginas)
        {
            if (paginas == null)
            {
                return;
            }

            for (int i = 0; i < paginas.Count; i++)
            {
                try
                {
                    if (paginas[i] != null)
                    {
                        paginas[i].Dispose();
                    }
                }
                catch
                {
                }
            }
        }

        private class Inicio
        {
            public bool Ok;
            public ScanResult Erro;
            public ManualResetEvent Fim;

            public static Inicio Falha(string mensagem, bool podeTrocar)
            {
                return new Inicio
                {
                    Ok = false,
                    Erro = Resultado(mensagem, podeTrocar)
                };
            }
        }
    }
}
