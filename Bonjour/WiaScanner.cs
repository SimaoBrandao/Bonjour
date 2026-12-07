using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;

namespace Bonjour
{
    /// <summary>
    /// Scanner "normal" do Windows: impressoras e multifunções que expõem
    /// digitalização por WIA e não por TWAIN.
    /// Tem de ser usado no thread STA.
    /// </summary>
    public class WiaScanner
    {
        private const int TipoScanner = 1;
        private const int NomeDispositivo = 7;
        private const int CapacidadesDocumento = 3086;
        private const int EstadoDocumento = 3087;
        private const int SelecaoDocumento = 3088;
        private const int Paginas = 3096;
        private const int Pagina = 3097;
        private const int PaginaA4 = 0;
        private const int Intencao = 6146;
        private const int ResolucaoX = 6147;
        private const int ResolucaoY = 6148;
        private const int PosicaoX = 6149;
        private const int PosicaoY = 6150;
        private const int ExtensaoX = 6151;
        private const int ExtensaoY = 6152;

        private const int Alimentador = 0x001;
        private const int Vidro = 0x002;
        private const int FrenteVerso = 0x004;
        private const int SoFrente = 0x020;
        private const int PapelPronto = 0x001;

        private const uint PapelVazio = 0x80210003;
        private const uint PapelEncravado = 0x80210002;
        private const uint ProblemaPapel = 0x80210004;
        private const uint Desligado = 0x80210005;
        private const uint Ocupado = 0x80210006;

        private const string FormatoBmp = "{B96B3CAB-0728-11D3-9D7B-0000F81EF32E}";

        private volatile bool _cancelar;

        public void Cancel()
        {
            _cancelar = true;
        }

        public bool Disponivel()
        {
            return Type.GetTypeFromProgID("WIA.DeviceManager") != null;
        }

        public List<ScannerInfo> GetScanners()
        {
            List<ScannerInfo> lista = new List<ScannerInfo>();
            dynamic gestor = CriarGestor();

            if (gestor == null)
            {
                return lista;
            }

            int quantidade;

            try
            {
                quantidade = Convert.ToInt32(gestor.DeviceInfos.Count);
            }
            catch
            {
                return lista;
            }

            for (int i = 1; i <= quantidade; i++)
            {
                try
                {
                    dynamic info = gestor.DeviceInfos[i];

                    if (Convert.ToInt32(info.Type) != TipoScanner)
                    {
                        continue;
                    }

                    string id = Convert.ToString(info.DeviceID);
                    string nome = LerTexto(info.Properties, NomeDispositivo);

                    if (string.IsNullOrWhiteSpace(nome))
                    {
                        nome = id;
                    }

                    // Não liga ao equipamento aqui. Connect() num scanner
                    // desligado pode bloquear a lista durante muito tempo.
                    // As capacidades são lidas na própria digitalização.
                    lista.Add(new ScannerInfo
                    {
                        Id = "wia:" + id,
                        Name = nome,
                        Driver = "wia",
                        HasWia = true,
                        WiaId = id,
                        Flatbed = true,
                        Feeder = true
                    });
                }
                catch
                {
                }
            }

            return lista;
        }

        public ScanResult Scan(Config config, ScannerInfo dispositivo)
        {
            _cancelar = false;
            List<Bitmap> paginas = new List<Bitmap>();

            try
            {
                if (dispositivo == null || string.IsNullOrWhiteSpace(dispositivo.WiaId))
                {
                    return Falha("Scanner do Windows não encontrado.", true);
                }

                dynamic info = Encontrar(dispositivo.WiaId);

                if (info == null)
                {
                    return Falha("Scanner do Windows não encontrado: " + dispositivo.Name, true);
                }

                dynamic equipamento;

                try
                {
                    equipamento = info.Connect();
                }
                catch (Exception ex)
                {
                    if (EhCodigo(ex, Desligado))
                    {
                        return Falha("O scanner está desligado ou desconectado.", false);
                    }

                    if (EhCodigo(ex, Ocupado))
                    {
                        return Falha("O scanner está ocupado.", false);
                    }

                    return Falha("Não foi possível abrir o scanner do Windows: " + ex.Message, true);
                }

                int capacidades = LerInteiro(equipamento.Properties, CapacidadesDocumento);
                bool alimentador = ScanFiles.Alimentador(config);

                if (capacidades != 0)
                {
                    bool temAlimentador = (capacidades & Alimentador) != 0;
                    bool temVidro = (capacidades & Vidro) != 0;
                    bool temDuplex = (capacidades & FrenteVerso) != 0;

                    if (alimentador && !temAlimentador)
                    {
                        return Falha("Este scanner não tem alimentador automático. Use o vidro.", false);
                    }

                    if (!alimentador && !temVidro && temAlimentador)
                    {
                        alimentador = true;
                    }

                    if (config.Duplex && alimentador && !temDuplex)
                    {
                        return Falha("Este scanner não suporta frente e verso.", false);
                    }
                }

                int selecao = alimentador ? Alimentador : Vidro;

                if (alimentador && config.Duplex)
                {
                    selecao |= FrenteVerso;
                }
                else if (alimentador)
                {
                    selecao |= SoFrente;
                }

                Definir(equipamento.Properties, SelecaoDocumento, selecao);
                Definir(equipamento.Properties, Paginas, alimentador ? 0 : 1);
                Definir(equipamento.Properties, ResolucaoX, config.Dpi);
                Definir(equipamento.Properties, ResolucaoY, config.Dpi);

                string origem = alimentador ? "Feeder" : "Flatbed";
                const int limite = 100;

                while (paginas.Count < limite && !_cancelar)
                {
                    dynamic item = PrimeiroItem(equipamento);

                    if (item == null)
                    {
                        if (paginas.Count == 0)
                        {
                            return Falha("O scanner não disponibilizou a digitalização.", false);
                        }

                        break;
                    }

                    int intencao = config.Color ? 1 : 2;
                    Definir(item.Properties, Intencao, intencao);
                    Definir(item.Properties, Pagina, PaginaA4);
                    Definir(item.Properties, ResolucaoX, config.Dpi);
                    Definir(item.Properties, ResolucaoY, config.Dpi);
                    DefinirArea(item.Properties, config.Dpi);
                    Definir(item.Properties, ResolucaoX, config.Dpi);
                    Definir(item.Properties, ResolucaoY, config.Dpi);
                    Definir(item.Properties, SelecaoDocumento, selecao);

                    dynamic imagem;

                    try
                    {
                        imagem = item.Transfer(FormatoBmp);
                    }
                    catch (Exception ex)
                    {
                        if (EhCodigo(ex, PapelVazio))
                        {
                            if (paginas.Count == 0)
                            {
                                return Falha(
                                    alimentador
                                        ? "O alimentador está vazio."
                                        : "Nenhuma página foi digitalizada.",
                                    false);
                            }

                            break;
                        }

                        if (EhCodigo(ex, Desligado))
                        {
                            return Falha("O scanner está desligado ou desconectado.", false);
                        }

                        if (EhCodigo(ex, Ocupado))
                        {
                            return Falha("O scanner está ocupado.", false);
                        }

                        if (EhCodigo(ex, PapelEncravado) || EhCodigo(ex, ProblemaPapel))
                        {
                            if (paginas.Count == 0)
                            {
                                return Falha("Problema no papel do scanner.", false);
                            }

                            break;
                        }

                        throw;
                    }

                    Bitmap pagina = CopiarImagem(imagem);

                    if (pagina != null)
                    {
                        paginas.Add(pagina);
                    }

                    if (!alimentador)
                    {
                        break;
                    }

                    int estado = LerInteiro(equipamento.Properties, EstadoDocumento);

                    if (estado != 0 && (estado & PapelPronto) == 0)
                    {
                        break;
                    }
                }

                if (_cancelar && paginas.Count == 0)
                {
                    return Falha("Digitalização cancelada.", false);
                }

                if (paginas.Count == 0)
                {
                    return Falha("Nenhuma página foi digitalizada.", false);
                }

                ScanResult resultado = ScanFiles.FromPages(paginas, config);
                paginas = null;
                resultado.Source = origem;
                resultado.Driver = "wia";
                return resultado;
            }
            catch (Exception ex)
            {
                return Falha(Mensagem(ex), false);
            }
            finally
            {
                Dispor(paginas);
            }
        }

        private dynamic Encontrar(string wiaId)
        {
            dynamic gestor = CriarGestor();

            if (gestor == null)
            {
                return null;
            }

            int quantidade = Convert.ToInt32(gestor.DeviceInfos.Count);

            for (int i = 1; i <= quantidade; i++)
            {
                dynamic info = gestor.DeviceInfos[i];

                if (Convert.ToInt32(info.Type) != TipoScanner)
                {
                    continue;
                }

                string id = Convert.ToString(info.DeviceID);

                if (string.Equals(id, wiaId, StringComparison.OrdinalIgnoreCase))
                {
                    return info;
                }
            }

            return null;
        }

        private static dynamic PrimeiroItem(dynamic dispositivo)
        {
            int quantidade = Convert.ToInt32(dispositivo.Items.Count);

            if (quantidade < 1)
            {
                return null;
            }

            return dispositivo.Items[1];
        }

        private static dynamic CriarGestor()
        {
            Type tipo = Type.GetTypeFromProgID("WIA.DeviceManager");

            if (tipo == null)
            {
                return null;
            }

            return Activator.CreateInstance(tipo);
        }

        private static Bitmap CopiarImagem(dynamic imagem)
        {
            string temporario = Path.Combine(
                Path.GetTempPath(),
                "bonjour-" + Guid.NewGuid().ToString("N") + ".bmp");

            try
            {
                imagem.SaveFile(temporario);

                using (Bitmap original = new Bitmap(temporario))
                {
                    Bitmap copia = new Bitmap(original.Width, original.Height, PixelFormat.Format24bppRgb);

                    using (Graphics grafico = Graphics.FromImage(copia))
                    {
                        grafico.DrawImage(original, 0, 0, original.Width, original.Height);
                    }

                    try
                    {
                        float dpiX = original.HorizontalResolution;
                        float dpiY = original.VerticalResolution;

                        if (dpiX < 72)
                        {
                            dpiX = 300;
                        }

                        if (dpiY < 72)
                        {
                            dpiY = dpiX;
                        }

                        copia.SetResolution(dpiX, dpiY);
                    }
                    catch
                    {
                    }

                    return copia;
                }
            }
            finally
            {
                try
                {
                    if (File.Exists(temporario))
                    {
                        File.Delete(temporario);
                    }
                }
                catch
                {
                }
            }
        }

        private static string LerTexto(dynamic propriedades, int id)
        {
            try
            {
                foreach (dynamic propriedade in Itens(propriedades))
                {
                    if (Convert.ToInt32(propriedade.PropertyID) == id)
                    {
                        return Convert.ToString(propriedade.Value);
                    }
                }
            }
            catch
            {
            }

            return "";
        }

        private static int LerInteiro(dynamic propriedades, int id)
        {
            try
            {
                foreach (dynamic propriedade in Itens(propriedades))
                {
                    if (Convert.ToInt32(propriedade.PropertyID) == id)
                    {
                        return Convert.ToInt32(propriedade.Value);
                    }
                }
            }
            catch
            {
            }

            return 0;
        }

        private static void DefinirArea(dynamic propriedades, int dpi)
        {
            if (dpi <= 0)
            {
                dpi = 300;
            }

            Definir(propriedades, PosicaoX, 0);
            Definir(propriedades, PosicaoY, 0);

            int maxX = Limite(propriedades, ExtensaoX);
            int maxY = Limite(propriedades, ExtensaoY);
            int passoX = Passo(propriedades, ExtensaoX);
            int passoY = Passo(propriedades, ExtensaoY);
            int curta = (int)Math.Round(8.27 * dpi);
            int longa = (int)Math.Round(11.69 * dpi);
            int largura = curta;
            int altura = longa;

            if (maxY > maxX && maxX > 0)
            {
                largura = longa;
                altura = curta;
            }

            largura = Ajustar(largura, passoX, maxX);
            altura = Ajustar(altura, passoY, maxY);

            if (largura > 0)
            {
                Definir(propriedades, ExtensaoX, largura);
            }

            if (altura > 0)
            {
                Definir(propriedades, ExtensaoY, altura);
            }
        }

        private static int Limite(dynamic propriedades, int id)
        {
            try
            {
                foreach (dynamic propriedade in Itens(propriedades))
                {
                    if (Convert.ToInt32(propriedade.PropertyID) != id)
                    {
                        continue;
                    }

                    try
                    {
                        return Convert.ToInt32(propriedade.SubTypeMax);
                    }
                    catch
                    {
                        return Convert.ToInt32(propriedade.Value);
                    }
                }
            }
            catch
            {
            }

            return 0;
        }

        private static int Passo(dynamic propriedades, int id)
        {
            try
            {
                foreach (dynamic propriedade in Itens(propriedades))
                {
                    if (Convert.ToInt32(propriedade.PropertyID) != id)
                    {
                        continue;
                    }

                    int passo = Convert.ToInt32(propriedade.SubTypeStep);
                    return passo > 0 ? passo : 1;
                }
            }
            catch
            {
            }

            return 1;
        }

        private static int Ajustar(int valor, int passo, int maximo)
        {
            if (passo < 1)
            {
                passo = 1;
            }

            if (maximo > 0 && valor > maximo)
            {
                valor = maximo;
            }

            if (passo > 1)
            {
                valor = (valor / passo) * passo;
            }

            return valor > 0 ? valor : 0;
        }

        private static void Definir(dynamic propriedades, int id, object valor)
        {
            try
            {
                foreach (dynamic propriedade in Itens(propriedades))
                {
                    if (Convert.ToInt32(propriedade.PropertyID) == id)
                    {
                        propriedade.Value = valor;
                        return;
                    }
                }
            }
            catch
            {
            }
        }

        private static List<dynamic> Itens(dynamic colecao)
        {
            List<dynamic> lista = new List<dynamic>();
            int quantidade;

            try
            {
                quantidade = Convert.ToInt32(colecao.Count);
            }
            catch
            {
                return lista;
            }

            if (quantidade <= 0)
            {
                return lista;
            }

            int inicio = 1;
            int fim = quantidade;

            try
            {
                object teste = colecao[1];

                if (teste == null)
                {
                    inicio = 0;
                    fim = quantidade - 1;
                }
            }
            catch
            {
                inicio = 0;
                fim = quantidade - 1;
            }

            for (int i = inicio; i <= fim; i++)
            {
                try
                {
                    dynamic item = colecao[i];

                    if (item != null)
                    {
                        lista.Add(item);
                    }
                }
                catch
                {
                }
            }

            return lista;
        }

        private static bool EhCodigo(Exception ex, uint codigo)
        {
            string marca = codigo.ToString("X");

            while (ex != null)
            {
                COMException com = ex as COMException;

                if (com != null && unchecked((uint)com.ErrorCode) == codigo)
                {
                    return true;
                }

                if (unchecked((uint)ex.HResult) == codigo)
                {
                    return true;
                }

                if (!string.IsNullOrEmpty(ex.Message)
                    && ex.Message.IndexOf(marca, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return true;
                }

                ex = ex.InnerException;
            }

            return false;
        }

        private static string Mensagem(Exception ex)
        {
            if (ex == null)
            {
                return "Falha na digitalização.";
            }

            if (EhCodigo(ex, Desligado))
            {
                return "O scanner está desligado ou desconectado.";
            }

            if (EhCodigo(ex, Ocupado))
            {
                return "O scanner está ocupado.";
            }

            if (EhCodigo(ex, PapelVazio))
            {
                return "O alimentador está vazio.";
            }

            Exception atual = ex;

            while (atual.InnerException != null)
            {
                atual = atual.InnerException;
            }

            return atual.Message;
        }

        private static ScanResult Falha(string mensagem, bool podeTrocar)
        {
            return new ScanResult
            {
                Success = false,
                Error = mensagem,
                CanFallback = podeTrocar,
                Driver = "wia"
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
    }
}
