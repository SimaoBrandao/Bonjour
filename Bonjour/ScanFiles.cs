using PdfSharp;
using PdfSharp.Drawing;
using PdfSharp.Pdf;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;

namespace Bonjour
{
    public static class ScanFiles
    {
        public static bool Alimentador(Config config)
        {
            string origem = config == null || config.Source == null
                ? ""
                : config.Source.Trim();

            if (origem.Length == 0)
            {
                return false;
            }

            if (origem.Equals("Flatbed", StringComparison.OrdinalIgnoreCase)
                || origem.Equals("Vidro", StringComparison.OrdinalIgnoreCase)
                || origem.Equals("Glass", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            return origem.Equals("Feeder", StringComparison.OrdinalIgnoreCase)
                || origem.Equals("ADF", StringComparison.OrdinalIgnoreCase)
                || origem.Equals("Alimentador", StringComparison.OrdinalIgnoreCase)
                || origem.IndexOf("alimentador", StringComparison.OrdinalIgnoreCase) >= 0
                || origem.IndexOf("feeder", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        public static string Formato(Config config)
        {
            string formato = config == null || config.Format == null
                ? ""
                : config.Format.Trim().ToLowerInvariant();

            if (formato == "jpg" || formato == "jpeg")
            {
                return "jpeg";
            }

            if (formato == "png")
            {
                return "png";
            }

            return "pdf";
        }

        public static ScanResult FromPages(List<Bitmap> paginas, Config config)
        {
            try
            {
                if (paginas == null || paginas.Count == 0)
                {
                    return new ScanResult
                    {
                        Success = false,
                        Error = "Nenhuma página foi digitalizada."
                    };
                }

                if (config != null && config.LerQr)
                {
                    return new ScanResult
                    {
                        Success = true,
                        QrCodes = QrCodes.Ler(paginas)
                    };
                }

                string formato = Formato(config);

                if (paginas.Count > 1)
                {
                    formato = "pdf";
                }

                byte[] dados;
                string extensao;
                string mime;

                if (formato == "jpeg")
                {
                    dados = Codificar(paginas[0], ImageFormat.Jpeg, 90L);
                    extensao = "jpg";
                    mime = "image/jpeg";
                }
                else if (formato == "png")
                {
                    dados = Codificar(paginas[0], ImageFormat.Png, 0L);
                    extensao = "png";
                    mime = "image/png";
                }
                else
                {
                    dados = CriarPdf(paginas);
                    extensao = "pdf";
                    mime = "application/pdf";
                    formato = "pdf";
                }

                string nome = "Documento_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + "." + extensao;
                GuardarCopia(nome, dados);

                return new ScanResult
                {
                    Success = true,
                    FileName = nome,
                    MimeType = mime,
                    Format = formato,
                    Data = dados
                };
            }
            catch (Exception ex)
            {
                return new ScanResult
                {
                    Success = false,
                    Error = "Não foi possível criar o ficheiro: " + ex.Message
                };
            }
            finally
            {
                if (paginas != null)
                {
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

        private static void GuardarCopia(string nome, byte[] dados)
        {
            try
            {
                string pasta = Path.Combine(Config.Folder, "Scans");
                Directory.CreateDirectory(pasta);
                File.WriteAllBytes(Path.Combine(pasta, nome), dados);
            }
            catch
            {
            }
        }

        private static byte[] Codificar(Bitmap imagem, ImageFormat formato, long qualidade)
        {
            using (MemoryStream stream = new MemoryStream())
            {
                if (formato.Guid == ImageFormat.Jpeg.Guid)
                {
                    ImageCodecInfo codec = null;
                    ImageCodecInfo[] codecs = ImageCodecInfo.GetImageEncoders();

                    for (int i = 0; i < codecs.Length; i++)
                    {
                        if (codecs[i].FormatID == ImageFormat.Jpeg.Guid)
                        {
                            codec = codecs[i];
                            break;
                        }
                    }

                    if (codec != null)
                    {
                        using (EncoderParameters parametros = new EncoderParameters(1))
                        {
                            parametros.Param[0] = new EncoderParameter(Encoder.Quality, qualidade);
                            imagem.Save(stream, codec, parametros);
                        }
                    }
                    else
                    {
                        imagem.Save(stream, ImageFormat.Jpeg);
                    }
                }
                else
                {
                    imagem.Save(stream, formato);
                }

                return stream.ToArray();
            }
        }

        private static byte[] CriarPdf(List<Bitmap> paginas)
        {
            using (PdfDocument documento = new PdfDocument())
            {
                for (int i = 0; i < paginas.Count; i++)
                {
                    Bitmap imagem = paginas[i];
                    PdfPage pagina = documento.AddPage();
                    pagina.Size = PageSize.A4;

                    using (XGraphics graphics = XGraphics.FromPdfPage(pagina))
                    using (MemoryStream stream = new MemoryStream())
                    {
                        byte[] jpeg = Codificar(imagem, ImageFormat.Jpeg, 85L);
                        stream.Write(jpeg, 0, jpeg.Length);
                        stream.Position = 0;

                        using (XImage ximage = XImage.FromStream(stream))
                        {
                            double escala = Math.Min(
                                pagina.Width.Point / ximage.PixelWidth,
                                pagina.Height.Point / ximage.PixelHeight);

                            double largura = ximage.PixelWidth * escala;
                            double altura = ximage.PixelHeight * escala;
                            double x = (pagina.Width.Point - largura) / 2;
                            double y = (pagina.Height.Point - altura) / 2;

                            graphics.DrawImage(ximage, x, y, largura, altura);
                        }
                    }
                }

                using (MemoryStream destino = new MemoryStream())
                {
                    documento.Save(destino, false);
                    return destino.ToArray();
                }
            }
        }
    }
}
