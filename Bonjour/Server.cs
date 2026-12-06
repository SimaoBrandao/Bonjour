using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

namespace Bonjour
{
    public class Server
    {
        private Config _config;
        private readonly ScannerService _scanners;
        private HttpListener _listener;
        private bool _running;
        private readonly object _scanLock = new object();

        public Server(Config config, ScannerService scanners)
        {
            if (config == null)
            {
                throw new ArgumentNullException("config");
            }

            if (scanners == null)
            {
                throw new ArgumentNullException("scanners");
            }

            _config = config;
            _scanners = scanners;
        }

        public void Start()
        {
            if (_running)
                return;

            string porta = _config.Port.ToString();
            string[][] grupos = new string[][]
            {
                new[]
                {
                    "http://localhost:" + porta + "/",
                    "http://127.0.0.1:" + porta + "/"
                },
                new[]
                {
                    "http://localhost:" + porta + "/"
                }
            };

            Exception ultimo = null;

            for (int i = 0; i < grupos.Length; i++)
            {
                HttpListener listener = new HttpListener();

                try
                {
                    for (int p = 0; p < grupos[i].Length; p++)
                    {
                        listener.Prefixes.Add(grupos[i][p]);
                    }

                    listener.Start();
                    _listener = listener;
                    _running = true;
                    _listener.BeginGetContext(RequestReceived, null);
                    return;
                }
                catch (Exception ex)
                {
                    ultimo = ex;

                    try
                    {
                        listener.Close();
                    }
                    catch
                    {
                    }
                }
            }

            throw ultimo ?? new InvalidOperationException("Não foi possível iniciar o servidor.");
        }

        public void Apply(Config config)
        {
            if (config == null)
            {
                throw new ArgumentNullException("config");
            }

            lock (_scanLock)
            {
                int portaAnterior = _config.Port;
                bool estavaAtivo = _running;

                _config.CopyFrom(config);

                if (estavaAtivo && portaAnterior == _config.Port)
                {
                    return;
                }

                Stop();

                try
                {
                    Start();
                }
                catch (Exception ex)
                {
                    _config.Port = portaAnterior;

                    try
                    {
                        Stop();

                        if (estavaAtivo)
                        {
                            Start();
                        }
                    }
                    catch
                    {
                    }

                    throw new Exception(
                        "Não foi possível usar a porta " + config.Port + ". " + ex.Message,
                        ex);
                }
            }
        }

        public void Stop()
        {
            _running = false;

            try
            {
                if (_listener != null)
                {
                    _listener.Stop();
                    _listener.Close();
                    _listener = null;
                }
            }
            catch
            {
            }
        }

        private void RequestReceived(IAsyncResult result)
        {
            if (!_running)
                return;

            try
            {
                HttpListenerContext context = _listener.EndGetContext(result);

                if (_running)
                {
                    _listener.BeginGetContext(RequestReceived, null);
                }

                ThreadPool.QueueUserWorkItem(
                    delegate
                    {
                        ProcessRequest(context);
                    });
            }
            catch
            {
            }
        }

        private void ProcessRequest(HttpListenerContext context)
        {
            try
            {
                AddCors(context);

                if (context.Request.HttpMethod == "OPTIONS")
                {
                    context.Response.StatusCode = 204;
                    context.Response.Close();

                    return;
                }

                if (!PedidoAutorizado(context))
                {
                    return;
                }

                string path = context.Request.Url.AbsolutePath.TrimEnd('/').ToLowerInvariant();

                if (path == "/status" && context.Request.HttpMethod == "GET")
                {
                    Status(context);
                    return;
                }

                if (path == "/scanners" && context.Request.HttpMethod == "GET")
                {
                    Scanners(context);
                    return;
                }

                if (path == "/config" && context.Request.HttpMethod == "GET")
                {
                    Configuration(context);
                    return;
                }

                if (path == "/scan" && context.Request.HttpMethod == "POST")
                {
                    Scan(context);
                    return;
                }

                if (path == "/qr" && context.Request.HttpMethod == "POST")
                {
                    Qr(context);
                    return;
                }

                if (path == "/cancel" && context.Request.HttpMethod == "POST")
                {
                    Cancel(context);
                    return;
                }

                WriteJson(context, 404,
                    new
                    {
                        success = false,
                        error = "Endpoint não encontrado."
                    });
            }
            catch (Exception ex)
            {
                try
                {
                    WriteJson(context, 500,
                        new
                        {
                            success = false,
                            error = ex.Message
                        });
                }
                catch
                {
                }
            }
        }

        private bool PedidoAutorizado(HttpListenerContext context)
        {
            if (!string.IsNullOrWhiteSpace(_config.Site))
            {
                if (Config.MesmoSite(_config.Site, context.Request.Headers["Origin"]))
                {
                    return true;
                }

                Registo.Escrever("Site recusado: " + (context.Request.Headers["Origin"] ?? ""));

                WriteJson(context, 403,
                    new
                    {
                        success = false,
                        error = "Site não autorizado."
                    });

                return false;
            }

            if (TokenValido(context))
            {
                return true;
            }

            WriteJson(context, 401,
                new
                {
                    success = false,
                    error = "Token inválido."
                });

            return false;
        }

        private bool TokenValido(HttpListenerContext context)
        {
            string token = context.Request.Headers["Authorization"];

            if (!string.IsNullOrWhiteSpace(token) && token.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
            {
                token = token.Substring(7).Trim();
            }

            return !string.IsNullOrWhiteSpace(token) && token == _config.Token;
        }

        private void Status(HttpListenerContext context)
        {
            WriteJson(context, 200,
                new
                {
                    success = true,
                    application = "Bonjour",
                    version = "1.1.0",
                    running = _running,
                    port = _config.Port,
                    scanner = _config.NomeVisivel(),
                    scannerId = _config.Scanner,
                    driver = string.IsNullOrWhiteSpace(_config.Driver) ? "auto" : _config.Driver
                });
        }

        private void Scanners(HttpListenerContext context)
        {
            List<ScannerInfo> lista = _scanners.GetScanners();
            List<object> scanners = new List<object>();

            for (int i = 0; i < lista.Count; i++)
            {
                ScannerInfo item = lista[i];
                scanners.Add(new
                {
                    id = item.Id,
                    name = item.Name,
                    driver = item.HasTwain ? "twain" : "wia",
                    hasTwain = item.HasTwain,
                    hasWia = item.HasWia,
                    feeder = item.Feeder,
                    flatbed = item.Flatbed,
                    duplex = item.Duplex
                });
            }

            WriteJson(context, 200,
                new
                {
                    success = true,
                    scanner = _config.NomeVisivel(),
                    scannerId = _config.Scanner,
                    driver = string.IsNullOrWhiteSpace(_config.Driver) ? "auto" : _config.Driver,
                    scanners = scanners
                });
        }

        private void Configuration(HttpListenerContext context)
        {
            WriteJson(context, 200,
                new
                {
                    success = true,
                    scanner = _config.NomeVisivel(),
                    scannerId = _config.Scanner,
                    driver = string.IsNullOrWhiteSpace(_config.Driver) ? "auto" : _config.Driver,
                    format = _config.Format,
                    dpi = _config.Dpi,
                    color = _config.Color,
                    duplex = _config.Duplex,
                    source = _config.Source
                });
        }

        private void Scan(HttpListenerContext context)
        {
            ScanRequest pedido;

            if (!LerPedido(context, out pedido))
            {
                return;
            }

            ScanResult resultado;

            lock (_scanLock)
            {
                resultado = _scanners.Scan(_config, pedido);
            }

            if (resultado == null || !resultado.Success)
            {
                Registo.Escrever("Digitalização recusada: " + (resultado == null ? "sem resultado" : resultado.Error));

                WriteJson(context, 500,
                    new
                    {
                        success = false,
                        error = resultado == null ? "Falha na digitalização." : resultado.Error
                    });

                return;
            }

            context.Response.StatusCode = 200;
            context.Response.ContentType = resultado.MimeType;
            context.Response.ContentLength64 = resultado.Data.Length;
            context.Response.AddHeader("Cache-Control", "no-store");
            context.Response.AddHeader(
                "Content-Disposition",
                "attachment; filename=\"" + resultado.FileName + "\"");
            context.Response.AddHeader("X-Bonjour-Driver", HeaderSeguro(resultado.Driver));
            context.Response.AddHeader("X-Bonjour-Scanner", HeaderSeguro(resultado.Scanner));
            context.Response.AddHeader("X-Bonjour-Source", HeaderSeguro(resultado.Source));
            context.Response.AddHeader("X-Bonjour-Format", HeaderSeguro(resultado.Format));

            using (Stream stream = context.Response.OutputStream)
            {
                stream.Write(resultado.Data, 0, resultado.Data.Length);
            }
        }

        private void Cancel(HttpListenerContext context)
        {
            _scanners.Cancel();

            WriteJson(context, 200,
                new
                {
                    success = true
                });
        }

        private T ReadJson<T>(HttpListenerContext context)
        {
            using (StreamReader reader = new StreamReader(context.Request.InputStream, Encoding.UTF8))
            {
                string json = reader.ReadToEnd();

                if (string.IsNullOrWhiteSpace(json))
                {
                    return default(T);
                }

                JavaScriptSerializer serializer = new JavaScriptSerializer();
                return serializer.Deserialize<T>(json);
            }
        }

        private void WriteJson(HttpListenerContext context, int status, object data)
        {
            JavaScriptSerializer serializer = new JavaScriptSerializer();

            string json = serializer.Serialize(data);
            byte[] bytes = Encoding.UTF8.GetBytes(json);
            context.Response.StatusCode = status;
            context.Response.ContentType = "application/json; charset=utf-8";
            context.Response.ContentEncoding = Encoding.UTF8;
            context.Response.ContentLength64 = bytes.Length;
            context.Response.Headers["Cache-Control"] = "no-store";

            using (Stream stream = context.Response.OutputStream)
            {
                stream.Write(bytes, 0, bytes.Length);
            }
        }

        private void AddCors(HttpListenerContext context)
        {
            context.Response.Headers["Access-Control-Allow-Origin"] = "*";
            context.Response.Headers["Access-Control-Allow-Methods"] = "GET, POST, OPTIONS";
            context.Response.Headers["Access-Control-Allow-Private-Network"] = "true";
            context.Response.Headers["Access-Control-Expose-Headers"] =
                "Content-Disposition, X-Bonjour-Driver, X-Bonjour-Scanner, X-Bonjour-Source, X-Bonjour-Format";

            string pedidos = context.Request.Headers["Access-Control-Request-Headers"];

            if (string.IsNullOrWhiteSpace(pedidos))
            {
                context.Response.Headers["Access-Control-Allow-Headers"] = "Content-Type, Authorization";
            }
            else
            {
                context.Response.Headers["Access-Control-Allow-Headers"] = pedidos;
            }
        }

        private void Qr(HttpListenerContext context)
        {
            ScanRequest pedido;

            if (!LerPedido(context, out pedido))
            {
                return;
            }

            ScanResult resultado;

            lock (_scanLock)
            {
                resultado = _scanners.ReadQr(_config, pedido);
            }

            if (resultado == null || !resultado.Success)
            {
                Registo.Escrever("Leitura de QR recusada: " + (resultado == null ? "sem resultado" : resultado.Error));

                WriteJson(context, 500,
                    new
                    {
                        success = false,
                        error = resultado == null ? "Falha na leitura do código QR." : resultado.Error
                    });

                return;
            }

            WriteJson(context, 200,
                new
                {
                    success = true,
                    qr = resultado.QrCodes ?? new List<string>()
                });
        }

        private bool LerPedido(HttpListenerContext context, out ScanRequest pedido)
        {
            pedido = null;

            if (!context.Request.HasEntityBody || context.Request.ContentLength64 == 0)
            {
                return true;
            }

            try
            {
                pedido = ReadJson<ScanRequest>(context);
                return true;
            }
            catch (Exception ex)
            {
                WriteJson(context, 400,
                    new
                    {
                        success = false,
                        error = "Pedido inválido: " + ex.Message
                    });

                return false;
            }
        }

        private static string HeaderSeguro(string valor)
        {
            if (string.IsNullOrEmpty(valor))
            {
                return "";
            }

            StringBuilder texto = new StringBuilder();

            for (int i = 0; i < valor.Length; i++)
            {
                char caractere = valor[i];

                if (caractere >= 32 && caractere < 127 && caractere != '"' && caractere != '\\')
                {
                    texto.Append(caractere);
                }
            }

            return texto.ToString();
        }
    }
}
