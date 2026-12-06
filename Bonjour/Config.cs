using System;
using System.IO;
using System.Web.Script.Serialization;

namespace Bonjour
{
    public class Config
    {
        public int Port { get; set; }
        public string Token { get; set; }
        public string Format { get; set; }
        public int Dpi { get; set; }
        public bool Color { get; set; }
        public bool Duplex { get; set; }
        public string Source { get; set; }
        public string Scanner { get; set; }
        public string ScannerName { get; set; }

        /// <summary>auto, twain ou wia. auto usa TWAIN quando o equipamento tem esse driver.</summary>
        public string Driver { get; set; }
        public bool StartWithWindows { get; set; }
        public string Site { get; set; }

        [ScriptIgnore]
        public bool LerQr { get; set; }

        private const string TokenAplicacao = "aRwsSXpzsclFPstfqkqJsOH47ixTNcNb";

        public Config()
        {
            Port = 1975;
            Token = TokenAplicacao;
            Format = "pdf";
            Dpi = 300;
            Color = true;
            Duplex = false;
            Source = "Flatbed";
            Scanner = "";
            ScannerName = "";
            Driver = "auto";
            StartWithWindows = true;
            Site = "";
        }
        public static string Folder
        {
            get
            {
                string folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),"Bonjour");
                if (!Directory.Exists(folder))
                    Directory.CreateDirectory(folder);

                return folder;
            }
        }

        public static string FilePath
        {
            get
            {
                return Path.Combine(Folder, "config.json");
            }
        }
        public void GarantirToken()
        {
            if (!string.IsNullOrWhiteSpace(Token))
            {
                return;
            }

            Token = TokenAplicacao;
            Save();
        }

        public static Config Load()
        {
            Config config;

            if (!File.Exists(FilePath))
            {
                config = new Config();
                config.GarantirToken();
                return config;
            }

            try
            {
                string json = File.ReadAllText(FilePath);
                JavaScriptSerializer serializer = new JavaScriptSerializer();
                config = serializer.Deserialize<Config>(json);
                bool inicioDefinido = json.IndexOf("\"StartWithWindows\"", StringComparison.OrdinalIgnoreCase) >= 0;

                if (config == null)
                {
                    config = new Config();
                    config.GarantirToken();
                    return config;
                }

                if (config.Port <= 0)
                    config.Port = 1975;

                if (config.Dpi <= 0)
                    config.Dpi = 300;

                if (string.IsNullOrWhiteSpace(config.Format))
                    config.Format = "pdf";

                if (string.IsNullOrWhiteSpace(config.Source))
                    config.Source = "Flatbed";

                if (string.IsNullOrWhiteSpace(config.Driver))
                    config.Driver = "auto";

                if (!inicioDefinido)
                    config.StartWithWindows = true;

                config.Site = NormalizarSite(config.Site) ?? "";
                config.GarantirToken();
                return config;
            }
            catch
            {
                config = new Config();
                config.GarantirToken();
                return config;
            }
        }
        public void Save()
        {
            JavaScriptSerializer serializer = new JavaScriptSerializer();
            string json = serializer.Serialize(this);
            File.WriteAllText(FilePath, json);
        }

        public string NomeVisivel()
        {
            string nome = string.IsNullOrWhiteSpace(ScannerName) ? Scanner : ScannerName;

            if (string.IsNullOrWhiteSpace(nome))
            {
                return "";
            }

            if (nome.StartsWith("twain:", StringComparison.OrdinalIgnoreCase))
            {
                return nome.Substring(6);
            }

            return nome;
        }

        public void CopyFrom(Config config)
        {
            Port = config.Port;
            Token = config.Token;
            Format = config.Format;
            Dpi = config.Dpi;
            Color = config.Color;
            Duplex = config.Duplex;
            Source = config.Source;
            Scanner = config.Scanner;
            ScannerName = config.ScannerName;
            Driver = config.Driver;
            StartWithWindows = config.StartWithWindows;
            Site = config.Site;
        }

        public static string NormalizarSite(string endereco)
        {
            if (string.IsNullOrWhiteSpace(endereco))
            {
                return "";
            }

            string texto = endereco.Trim();

            if (texto.IndexOf("://", StringComparison.Ordinal) < 0)
            {
                texto = "https://" + texto;
            }

            Uri uri;

            if (!Uri.TryCreate(texto, UriKind.Absolute, out uri))
            {
                return null;
            }

            if (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps)
            {
                return null;
            }

            string porta = uri.IsDefaultPort ? "" : ":" + uri.Port.ToString();
            return uri.Scheme.ToLowerInvariant() + "://" + uri.DnsSafeHost.ToLowerInvariant() + porta;
        }

        public static bool MesmoSite(string configurado, string origem)
        {
            string esperado = NormalizarSite(configurado);
            string recebido = NormalizarSite(origem);

            return esperado.Length > 0
                && recebido != null
                && string.Equals(esperado, recebido, StringComparison.OrdinalIgnoreCase);
        }

    }
}
