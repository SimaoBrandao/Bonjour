using System;
using System.Collections.Generic;

namespace Bonjour
{
    /// <summary>
    /// Escolhe o caminho de digitalização: TWAIN quando o equipamento tem
    /// esse driver, e o scanner do Windows (WIA) quando a impressora é normal.
    /// </summary>
    public sealed class ScannerService : IDisposable
    {
        private readonly StaThread _sta;
        private readonly TwainScanner _twain;
        private readonly WiaScanner _wia;
        private readonly object _gate = new object();

        public ScannerService()
        {
            _sta = new StaThread();
            _twain = new TwainScanner(_sta);
            _wia = new WiaScanner();
        }

        public List<ScannerInfo> GetScanners()
        {
            lock (_gate)
            {
                return Listar();
            }
        }

        public void Cancel()
        {
            _twain.Cancel();
            _wia.Cancel();
        }

        public ScanResult Scan(Config config, ScanRequest pedido)
        {
            return Digitalizar(config, pedido, false);
        }

        public ScanResult ReadQr(Config config, ScanRequest pedido)
        {
            return Digitalizar(config, pedido, true);
        }

        private ScanResult Digitalizar(Config config, ScanRequest pedido, bool lerQr)
        {
            lock (_gate)
            {
                Config efetivo = Efetiva(config, pedido);
                efetivo.LerQr = lerQr;
                List<ScannerInfo> scanners = Listar();
                ScannerInfo dispositivo = Resolver(scanners, efetivo);

                if (dispositivo == null)
                {
                    if (scanners.Count == 0)
                    {
                        return new ScanResult
                        {
                            Success = false,
                            Error = "Nenhum scanner foi encontrado. Verifique se a impressora está ligada e se o driver TWAIN ou do Windows está instalado."
                        };
                    }

                    bool indicado = !string.IsNullOrWhiteSpace(efetivo.Scanner)
                        || !string.IsNullOrWhiteSpace(efetivo.ScannerName);

                    return new ScanResult
                    {
                        Success = false,
                        Error = indicado
                            ? "Scanner não encontrado. Abra a configuração do Bonjour e escolha o equipamento outra vez."
                            : "Há vários scanners. Escolha um na configuração do Bonjour (ícone junto ao relógio)."
                    };
                }

                string recusa = RecusarSeIncompativel(efetivo, dispositivo);

                if (recusa != null)
                {
                    return new ScanResult
                    {
                        Success = false,
                        Error = recusa
                    };
                }

                AjustarOrigem(efetivo, dispositivo);

                bool preferirTwain = PreferirTwain(efetivo, dispositivo);
                ScanResult resultado = null;

                if (preferirTwain)
                {
                    resultado = _twain.Scan(efetivo, dispositivo);
                    resultado.Scanner = dispositivo.Name;
                    resultado.Driver = "twain";

                    if (resultado.Success || !resultado.CanFallback || !dispositivo.HasWia)
                    {
                        return resultado;
                    }

                    _twain.Liberar();
                }

                if (!dispositivo.HasWia)
                {
                    if (resultado != null)
                    {
                        return resultado;
                    }

                    return new ScanResult
                    {
                        Success = false,
                        Error = "Este equipamento não permite digitalizar."
                    };
                }

                string erroTwain = resultado == null ? null : resultado.Error;
                ScanResult wia = _sta.Send(() => _wia.Scan(efetivo, dispositivo));
                wia.Scanner = dispositivo.Name;
                wia.Driver = "wia";

                if (!wia.Success && !string.IsNullOrWhiteSpace(erroTwain))
                {
                    wia.Error = "TWAIN: " + erroTwain + " Windows: " + wia.Error;
                }

                return wia;
            }
        }

        public void Dispose()
        {
            try
            {
                _twain.Dispose();
            }
            catch
            {
            }

            try
            {
                _sta.Dispose();
            }
            catch
            {
            }
        }

        private List<ScannerInfo> Listar()
        {
            List<ScannerInfo> twain = _twain.GetScanners();
            List<ScannerInfo> wia;

            try
            {
                wia = _sta.Send(() => _wia.GetScanners());
            }
            catch
            {
                wia = new List<ScannerInfo>();
            }

            return Juntar(twain, wia);
        }

        private static List<ScannerInfo> Juntar(List<ScannerInfo> twain, List<ScannerInfo> wia)
        {
            List<ScannerInfo> lista = new List<ScannerInfo>();
            HashSet<int> usados = new HashSet<int>();

            if (twain != null)
            {
                for (int t = 0; t < twain.Count; t++)
                {
                    ScannerInfo origem = twain[t];

                    // O Windows também publica o scanner WIA como fonte TWAIN
                    // com o prefixo "WIA-". Se o equipamento já apareceu pelo
                    // WIA, essa ponte é o mesmo scanner e não entra outra vez.
                    if (PonteWia(origem.TwainName) && TemEquivalente(origem, wia))
                    {
                        continue;
                    }

                    ScannerInfo equivalente = null;

                    if (wia != null)
                    {
                        for (int w = 0; w < wia.Count; w++)
                        {
                            if (usados.Contains(w))
                            {
                                continue;
                            }

                            if (MesmoEquipamento(origem.Name, wia[w].Name))
                            {
                                equivalente = wia[w];
                                usados.Add(w);
                                break;
                            }
                        }
                    }

                    ScannerInfo item = new ScannerInfo
                    {
                        Id = "twain:" + origem.TwainName,
                        Name = LimparNome(origem.Name),
                        Driver = "twain",
                        HasTwain = true,
                        HasWia = equivalente != null,
                        TwainName = origem.TwainName,
                        WiaId = equivalente == null ? null : equivalente.WiaId,
                        Flatbed = true,
                        Feeder = true
                    };

                    if (equivalente != null && equivalente.CapabilitiesKnown)
                    {
                        item.CapabilitiesKnown = true;
                        item.Flatbed = equivalente.Flatbed;
                        item.Feeder = equivalente.Feeder;
                        item.Duplex = equivalente.Duplex;
                    }

                    lista.Add(item);
                }
            }

            if (wia != null)
            {
                for (int w = 0; w < wia.Count; w++)
                {
                    if (usados.Contains(w))
                    {
                        continue;
                    }

                    ScannerInfo origem = wia[w];
                    lista.Add(new ScannerInfo
                    {
                        Id = origem.Id,
                        Name = LimparNome(origem.Name),
                        Driver = "wia",
                        HasTwain = false,
                        HasWia = true,
                        WiaId = origem.WiaId,
                        CapabilitiesKnown = origem.CapabilitiesKnown,
                        Flatbed = origem.Flatbed,
                        Feeder = origem.Feeder,
                        Duplex = origem.Duplex
                    });
                }
            }

            lista.Sort(delegate (ScannerInfo a, ScannerInfo b)
            {
                return string.Compare(a.Name, b.Name, StringComparison.CurrentCultureIgnoreCase);
            });

            return lista;
        }

        private static ScannerInfo Resolver(List<ScannerInfo> lista, Config config)
        {
            if (lista == null || lista.Count == 0)
            {
                return null;
            }

            string chave = config == null ? "" : config.Scanner;
            string nome = config == null ? "" : config.ScannerName;

            if (string.IsNullOrWhiteSpace(chave) && string.IsNullOrWhiteSpace(nome))
            {
                return lista.Count == 1 ? lista[0] : null;
            }

            for (int i = 0; i < lista.Count; i++)
            {
                ScannerInfo item = lista[i];

                if (Igual(item.Id, chave)
                    || Igual(item.TwainName, chave)
                    || Igual(item.WiaId, chave)
                    || Igual(item.Name, chave)
                    || Igual(item.Name, nome)
                    || Igual(item.TwainName, nome))
                {
                    return item;
                }
            }

            for (int i = 0; i < lista.Count; i++)
            {
                ScannerInfo item = lista[i];

                if (MesmoEquipamento(item.Name, chave)
                    || MesmoEquipamento(item.Name, nome)
                    || MesmoEquipamento(item.TwainName, chave))
                {
                    return item;
                }
            }

            return null;
        }

        private static bool PreferirTwain(Config config, ScannerInfo dispositivo)
        {
            string driver = config == null || string.IsNullOrWhiteSpace(config.Driver)
                ? "auto"
                : config.Driver.Trim();

            if (driver.Equals("wia", StringComparison.OrdinalIgnoreCase)
                || driver.Equals("windows", StringComparison.OrdinalIgnoreCase))
            {
                return !dispositivo.HasWia && dispositivo.HasTwain;
            }

            return dispositivo.HasTwain;
        }

        private static string RecusarSeIncompativel(Config config, ScannerInfo dispositivo)
        {
            if (!dispositivo.CapabilitiesKnown)
            {
                return null;
            }

            bool alimentador = ScanFiles.Alimentador(config);

            if (alimentador && !dispositivo.Feeder)
            {
                return "Este scanner não tem alimentador automático. Use o vidro.";
            }

            if (config.Duplex && !dispositivo.Duplex)
            {
                return "Este scanner não suporta frente e verso.";
            }

            return null;
        }

        private static void AjustarOrigem(Config config, ScannerInfo dispositivo)
        {
            if (!dispositivo.CapabilitiesKnown)
            {
                return;
            }

            if (!ScanFiles.Alimentador(config) && !dispositivo.Flatbed && dispositivo.Feeder)
            {
                config.Source = "Feeder";
            }
        }

        private static Config Efetiva(Config config, ScanRequest pedido)
        {
            Config efetivo = new Config();

            if (config != null)
            {
                efetivo.CopyFrom(config);
            }

            if (pedido != null)
            {
                if (!string.IsNullOrWhiteSpace(pedido.Scanner))
                {
                    efetivo.Scanner = pedido.Scanner.Trim();
                }

                if (!string.IsNullOrWhiteSpace(pedido.ScannerName))
                {
                    efetivo.ScannerName = pedido.ScannerName.Trim();
                }

                if (!string.IsNullOrWhiteSpace(pedido.Driver))
                {
                    efetivo.Driver = pedido.Driver.Trim();
                }

                if (!string.IsNullOrWhiteSpace(pedido.Source))
                {
                    efetivo.Source = pedido.Source.Trim();
                }

                if (pedido.Dpi > 0)
                {
                    efetivo.Dpi = pedido.Dpi;
                }

                if (pedido.Color.HasValue)
                {
                    efetivo.Color = pedido.Color.Value;
                }

                if (pedido.Duplex.HasValue)
                {
                    efetivo.Duplex = pedido.Duplex.Value;
                }

                if (!string.IsNullOrWhiteSpace(pedido.Format))
                {
                    efetivo.Format = pedido.Format.Trim();
                }
            }

            if (efetivo.Dpi <= 0)
            {
                efetivo.Dpi = 300;
            }

            if (efetivo.Dpi > 1200)
            {
                efetivo.Dpi = 1200;
            }

            if (string.IsNullOrWhiteSpace(efetivo.Source))
            {
                efetivo.Source = "Flatbed";
            }

            if (string.IsNullOrWhiteSpace(efetivo.Format))
            {
                efetivo.Format = "pdf";
            }

            if (string.IsNullOrWhiteSpace(efetivo.Driver))
            {
                efetivo.Driver = "auto";
            }

            return efetivo;
        }

        private static bool Igual(string a, string b)
        {
            return !string.IsNullOrWhiteSpace(a)
                && !string.IsNullOrWhiteSpace(b)
                && string.Equals(a.Trim(), b.Trim(), StringComparison.OrdinalIgnoreCase);
        }

        private static bool PonteWia(string nome)
        {
            if (string.IsNullOrWhiteSpace(nome))
            {
                return false;
            }

            string texto = nome.Trim();
            return texto.StartsWith("WIA-", StringComparison.OrdinalIgnoreCase)
                || texto.StartsWith("WIA ", StringComparison.OrdinalIgnoreCase);
        }

        private static bool TemEquivalente(ScannerInfo origem, List<ScannerInfo> wia)
        {
            if (origem == null || wia == null)
            {
                return false;
            }

            for (int i = 0; i < wia.Count; i++)
            {
                if (MesmoEquipamento(origem.Name, wia[i].Name))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool MesmoEquipamento(string a, string b)
        {
            string esquerda = Normalizar(a);
            string direita = Normalizar(b);

            return esquerda.Length > 0 && esquerda == direita;
        }

        private static string Normalizar(string nome)
        {
            if (string.IsNullOrWhiteSpace(nome))
            {
                return "";
            }

            string texto = nome.ToLowerInvariant();
            string[] ruido = { "twain", "wia", "driver", "drivers", "(", ")", "[", "]", "-", "_", ",", "." };

            for (int i = 0; i < ruido.Length; i++)
            {
                texto = texto.Replace(ruido[i], " ");
            }

            string[] partes = texto.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            return string.Join(" ", partes);
        }

        private static string LimparNome(string nome)
        {
            if (string.IsNullOrWhiteSpace(nome))
            {
                return "Scanner";
            }

            string texto = nome.Trim();
            string[] sufixos = { " TWAIN", " WIA" };

            for (int i = 0; i < sufixos.Length; i++)
            {
                if (texto.EndsWith(sufixos[i], StringComparison.OrdinalIgnoreCase))
                {
                    texto = texto.Substring(0, texto.Length - sufixos[i].Length).Trim();
                }
            }

            return texto.Length == 0 ? nome.Trim() : texto;
        }
    }
}
