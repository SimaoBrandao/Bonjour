using PdfSharp;
using PdfSharp.Drawing;
using PdfSharp.Pdf;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;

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

                AjustarFolhas(paginas);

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
                    dados = CriarPdf(paginas, config);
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

        private static byte[] CriarPdf(List<Bitmap> paginas, Config config)
        {
            using (PdfDocument documento = new PdfDocument())
            {
                for (int i = 0; i < paginas.Count; i++)
                {
                    Bitmap imagem = paginas[i];
                    PdfPage pagina = documento.AddPage();
                    double largura;
                    double altura;
                    TamanhoReal(imagem, config, out largura, out altura);
                    pagina.Width = XUnit.FromPoint(largura);
                    pagina.Height = XUnit.FromPoint(altura);

                    using (XGraphics graphics = XGraphics.FromPdfPage(pagina))
                    using (MemoryStream stream = new MemoryStream())
                    {
                        byte[] jpeg = Codificar(imagem, ImageFormat.Jpeg, 85L);
                        stream.Write(jpeg, 0, jpeg.Length);
                        stream.Position = 0;

                        using (XImage ximage = XImage.FromStream(stream))
                        {
                            graphics.DrawImage(ximage, 0, 0, largura, altura);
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

        private static void TamanhoReal(Bitmap imagem, Config config, out double largura, out double altura)
        {
            float dpiX = imagem == null ? 0 : imagem.HorizontalResolution;
            float dpiY = imagem == null ? 0 : imagem.VerticalResolution;
            int dpiPedido = config == null || config.Dpi <= 0 ? 300 : config.Dpi;

            if (dpiX < 72)
            {
                dpiX = dpiPedido;
            }

            if (dpiY < 72)
            {
                dpiY = dpiX;
            }

            int pixeisX = imagem == null ? 0 : imagem.Width;
            int pixeisY = imagem == null ? 0 : imagem.Height;
            largura = pixeisX / dpiX * 72.0;
            altura = pixeisY / dpiY * 72.0;

            if (largura < 36)
            {
                largura = 595;
            }

            if (altura < 36)
            {
                altura = 842;
            }

            Registo.Escrever(
                "Página " + pixeisX + "x" + pixeisY +
                " a " + Math.Round(dpiX) + " dpi.");
        }

        private static void AjustarFolhas(List<Bitmap> paginas)
        {
            for (int i = 0; i < paginas.Count; i++)
            {
                Bitmap atual = paginas[i];
                Bitmap ajustada = RecortarVidro(atual);
                Bitmap limpa = LimparCanto(ajustada ?? atual);

                if (limpa != null && !object.ReferenceEquals(limpa, atual))
                {
                    paginas[i] = limpa;
                }
            }
        }

        private static Bitmap RecortarVidro(Bitmap imagem)
        {
            if (imagem == null || imagem.Width < 20 || imagem.Height < 20)
            {
                return imagem;
            }

            float dpi = imagem.HorizontalResolution;

            if (dpi < 72)
            {
                dpi = imagem.VerticalResolution >= 72 ? imagem.VerticalResolution : 300;
            }

            int esquerda;
            int topo;
            int largura;
            int altura;

            if (!LimitesDoDocumento(imagem, dpi, out esquerda, out topo, out largura, out altura))
            {
                return imagem;
            }

            if (largura >= imagem.Width - 8 && altura >= imagem.Height - 8)
            {
                return imagem;
            }

            Bitmap recorte = new Bitmap(largura, altura, PixelFormat.Format24bppRgb);
            recorte.SetResolution(dpi, dpi);

            using (Graphics grafico = Graphics.FromImage(recorte))
            {
                grafico.DrawImage(
                    imagem,
                    new Rectangle(0, 0, largura, altura),
                    new Rectangle(esquerda, topo, largura, altura),
                    GraphicsUnit.Pixel);
            }

            imagem.Dispose();
            Registo.Escrever(
                "Vidro retirado. Folha " + largura + "x" + altura +
                " a " + Math.Round(dpi) + " dpi.");
            return recorte;
        }

        private static bool LimitesDoDocumento(
            Bitmap imagem,
            float dpi,
            out int esquerda,
            out int topo,
            out int largura,
            out int altura)
        {
            esquerda = 0;
            topo = 0;
            largura = imagem.Width;
            altura = imagem.Height;

            int passo = 4;
            int[] colunas = new int[imagem.Width];
            int[] linhas = new int[imagem.Height];
            int bytesPorPixel = BytesPorPixel(imagem.PixelFormat);

            if (bytesPorPixel == 0)
            {
                return false;
            }

            BitmapData dados = imagem.LockBits(
                new Rectangle(0, 0, imagem.Width, imagem.Height),
                ImageLockMode.ReadOnly,
                imagem.PixelFormat);

            try
            {
                int stride = dados.Stride;
                byte[] linha = new byte[Math.Abs(stride)];

                for (int y = 0; y < imagem.Height; y += passo)
                {
                    Marshal.Copy(new IntPtr(dados.Scan0.ToInt64() + (y * (long)stride)), linha, 0, linha.Length);

                    for (int x = 0; x < imagem.Width; x += passo)
                    {
                        int origem = x * bytesPorPixel;

                        if (origem + 2 >= linha.Length)
                        {
                            break;
                        }

                        if (linha[origem + 2] < 242 || linha[origem + 1] < 242 || linha[origem] < 242)
                        {
                            colunas[x]++;
                            linhas[y]++;
                        }
                    }
                }
            }
            finally
            {
                imagem.UnlockBits(dados);
            }

            int amostrasAltura = Math.Max(1, imagem.Height / passo);
            int amostrasLargura = Math.Max(1, imagem.Width / passo);
            int minimoColuna = Math.Max(2, (int)Math.Ceiling(amostrasAltura * 0.012));
            int minimoLinha = Math.Max(2, (int)Math.Ceiling(amostrasLargura * 0.012));
            int tintaEsquerda = -1;
            int tintaDireita = -1;
            int tintaTopo = -1;
            int tintaFundo = -1;

            for (int x = 0; x < imagem.Width; x += passo)
            {
                if (colunas[x] > minimoColuna)
                {
                    if (tintaEsquerda < 0)
                    {
                        tintaEsquerda = x;
                    }

                    tintaDireita = x;
                }
            }

            for (int y = 0; y < imagem.Height; y += passo)
            {
                if (linhas[y] > minimoLinha)
                {
                    if (tintaTopo < 0)
                    {
                        tintaTopo = y;
                    }

                    tintaFundo = y;
                }
            }

            if (tintaEsquerda < 0 || tintaTopo < 0)
            {
                return false;
            }

            int margem = (int)Math.Round(0.12 * dpi);
            tintaEsquerda = Math.Max(0, tintaEsquerda - margem);
            tintaTopo = Math.Max(0, tintaTopo - margem);
            tintaDireita = Math.Min(imagem.Width - 1, tintaDireita + margem);
            tintaFundo = Math.Min(imagem.Height - 1, tintaFundo + margem);

            int tintaLargura = tintaDireita - tintaEsquerda + 1;
            int tintaAltura = tintaFundo - tintaTopo + 1;

            if (tintaLargura < dpi * 2 || tintaAltura < dpi * 2)
            {
                return false;
            }

            if (tintaLargura > imagem.Width * 0.92 && tintaAltura > imagem.Height * 0.92)
            {
                return false;
            }

            int curta = (int)Math.Round(8.27 * dpi);
            int longa = (int)Math.Round(11.69 * dpi);
            int alvoLargura = tintaLargura >= tintaAltura ? longa : curta;
            int alvoAltura = tintaLargura >= tintaAltura ? curta : longa;

            if (tintaLargura > alvoLargura)
            {
                alvoLargura = tintaLargura;
            }

            if (tintaAltura > alvoAltura)
            {
                alvoAltura = tintaAltura;
            }

            Expandir(ref tintaEsquerda, ref tintaLargura, alvoLargura, imagem.Width);
            Expandir(ref tintaTopo, ref tintaAltura, alvoAltura, imagem.Height);

            esquerda = tintaEsquerda;
            topo = tintaTopo;
            largura = tintaLargura;
            altura = tintaAltura;
            return true;
        }

        private static void Expandir(ref int inicio, ref int tamanho, int alvo, int limite)
        {
            if (tamanho >= alvo)
            {
                return;
            }

            int falta = alvo - tamanho;
            int antes = inicio;
            int depois = limite - (inicio + tamanho);
            int paraAntes = Math.Min(antes, falta / 2);
            int paraDepois = Math.Min(depois, falta - paraAntes);
            paraAntes = Math.Min(antes, falta - paraDepois);
            inicio -= paraAntes;
            tamanho += paraAntes + paraDepois;
        }

        private static Bitmap LimparCanto(Bitmap imagem)
        {
            if (imagem == null || imagem.Width < 30 || imagem.Height < 30)
            {
                return imagem;
            }

            float dpi = imagem.HorizontalResolution;

            if (dpi < 72)
            {
                dpi = imagem.VerticalResolution >= 72 ? imagem.VerticalResolution : 300;
            }

            Bitmap semBorda = CortarBordaEscura(imagem, dpi);
            RepararDobras(semBorda, dpi);
            return semBorda;
        }

        private static Bitmap CortarBordaEscura(Bitmap imagem, float dpi)
        {
            int bytes = BytesPorPixel(imagem.PixelFormat);

            if (bytes == 0)
            {
                return imagem;
            }

            int limite = Math.Max(6, (int)Math.Round(0.12 * dpi));
            limite = Math.Min(limite, Math.Min(imagem.Width, imagem.Height) / 5);
            int passo = 4;
            int amostrasColuna = 0;
            int[] escuroEsquerda = new int[limite];
            int[] escuroDireita = new int[limite];
            int[] escuroTopo = new int[limite];
            int[] escuroFundo = new int[limite];
            BitmapData dados = imagem.LockBits(
                new Rectangle(0, 0, imagem.Width, imagem.Height),
                ImageLockMode.ReadOnly,
                imagem.PixelFormat);

            try
            {
                int stride = dados.Stride;
                byte[] linha = new byte[Math.Abs(stride)];

                for (int y = 0; y < imagem.Height; y += passo)
                {
                    Marshal.Copy(new IntPtr(dados.Scan0.ToInt64() + (y * (long)stride)), linha, 0, linha.Length);
                    amostrasColuna++;

                    for (int i = 0; i < limite; i++)
                    {
                        if (PixelEscuro(linha, i, bytes))
                        {
                            escuroEsquerda[i]++;
                        }

                        if (PixelEscuro(linha, imagem.Width - 1 - i, bytes))
                        {
                            escuroDireita[i]++;
                        }
                    }
                }

                for (int i = 0; i < limite; i++)
                {
                    ContarLinhaEscura(dados, linha, i, bytes, passo, escuroTopo, i);
                    ContarLinhaEscura(dados, linha, imagem.Height - 1 - i, bytes, passo, escuroFundo, i);
                }
            }
            finally
            {
                imagem.UnlockBits(dados);
            }

            int esquerda = Corte(escuroEsquerda, amostrasColuna, true);
            int direita = imagem.Width - Corte(escuroDireita, amostrasColuna, true);
            int topo = Corte(escuroTopo, Math.Max(1, imagem.Width / passo), false);
            int fundo = imagem.Height - Corte(escuroFundo, Math.Max(1, imagem.Width / passo), false);

            if (direita - esquerda < imagem.Width / 2 || fundo - topo < imagem.Height / 2)
            {
                return imagem;
            }

            if (esquerda == 0 && topo == 0 && direita == imagem.Width && fundo == imagem.Height)
            {
                return imagem;
            }

            int largura = direita - esquerda;
            int altura = fundo - topo;
            Bitmap recorte = new Bitmap(largura, altura, PixelFormat.Format24bppRgb);
            recorte.SetResolution(dpi, dpi);

            using (Graphics grafico = Graphics.FromImage(recorte))
            {
                grafico.DrawImage(
                    imagem,
                    new Rectangle(0, 0, largura, altura),
                    new Rectangle(esquerda, topo, largura, altura),
                    GraphicsUnit.Pixel);
            }

            imagem.Dispose();
            return recorte;
        }

        private static void ContarLinhaEscura(
            BitmapData dados,
            byte[] linha,
            int y,
            int bytes,
            int passo,
            int[] destino,
            int indice)
        {
            if (y < 0 || y >= dados.Height || indice < 0 || indice >= destino.Length)
            {
                return;
            }

            Marshal.Copy(new IntPtr(dados.Scan0.ToInt64() + (y * (long)dados.Stride)), linha, 0, linha.Length);
            int escuros = 0;

            for (int x = 0; x < dados.Width; x += passo)
            {
                if (PixelEscuro(linha, x, bytes))
                {
                    escuros++;
                }
            }

            destino[indice] = escuros;
        }

        private static int Corte(int[] escuros, int amostras, bool coluna)
        {
            if (amostras < 1)
            {
                return 0;
            }

            int corte = 0;
            bool achou = false;

            for (int i = 0; i < escuros.Length; i++)
            {
                double fracao = escuros[i] / (double)amostras;

                if (fracao > 0.10)
                {
                    corte = i + 1;
                    achou = true;
                }
                else if (achou)
                {
                    break;
                }
            }

            return coluna ? corte : corte;
        }

        private static void RepararDobras(Bitmap imagem, float dpi)
        {
            int bytes = BytesPorPixel(imagem.PixelFormat);

            if (bytes == 0)
            {
                return;
            }

            int alcance = Math.Max(12, (int)Math.Round(0.28 * dpi));
            alcance = Math.Min(alcance, Math.Min(imagem.Width, imagem.Height) / 5);
            bool limpou = false;
            limpou |= RepararDobra(imagem, imagem.Width - alcance, 0, alcance, alcance, true, false, bytes);
            limpou |= RepararDobra(imagem, 0, 0, alcance, alcance, false, false, bytes);
            limpou |= RepararDobra(imagem, imagem.Width - alcance, imagem.Height - alcance, alcance, alcance, true, true, bytes);
            limpou |= RepararDobra(imagem, 0, imagem.Height - alcance, alcance, alcance, false, true, bytes);

            if (limpou)
            {
                Registo.Escrever("Canto da folha reparado.");
            }
        }

        private static bool RepararDobra(
            Bitmap imagem,
            int x0,
            int y0,
            int largura,
            int altura,
            bool cantoDireito,
            bool cantoInferior,
            int bytes)
        {
            Rectangle zona = new Rectangle(x0, y0, largura, altura);
            BitmapData dados = imagem.LockBits(zona, ImageLockMode.ReadWrite, imagem.PixelFormat);

            try
            {
                int stride = dados.Stride;
                int amostras = 0;
                int escuros = 0;
                int textoInterior = 0;
                int amostrasInterior = 0;
                bool vinco = false;
                byte[] linha = new byte[Math.Abs(stride)];

                for (int y = 0; y < altura; y += 2)
                {
                    Marshal.Copy(new IntPtr(dados.Scan0.ToInt64() + (y * (long)stride)), linha, 0, linha.Length);

                    for (int x = 0; x < largura; x += 2)
                    {
                        int luma = Luma(linha, x, bytes);
                        bool exteriorX = cantoDireito ? x > largura * 0.45 : x < largura * 0.55;
                        bool exteriorY = cantoInferior ? y > altura * 0.45 : y < altura * 0.55;
                        bool interior = !exteriorX && !exteriorY;
                        amostras++;

                        if (luma < 50)
                        {
                            escuros++;
                        }

                        if (exteriorX && exteriorY && luma < 40)
                        {
                            vinco = true;
                        }

                        if (interior)
                        {
                            amostrasInterior++;

                            if (luma < 180)
                            {
                                textoInterior++;
                            }
                        }
                    }
                }

                if (!vinco || escuros > amostras * 0.08)
                {
                    return false;
                }

                if (amostrasInterior > 0 && textoInterior > amostrasInterior * 0.02)
                {
                    return false;
                }

                for (int y = 0; y < altura; y++)
                {
                    IntPtr endereco = new IntPtr(dados.Scan0.ToInt64() + (y * (long)stride));
                    Marshal.Copy(endereco, linha, 0, linha.Length);

                    for (int x = 0; x < largura; x++)
                    {
                        if (Luma(linha, x, bytes) < 250)
                        {
                            PintarBranco(linha, x, bytes);
                        }
                    }

                    Marshal.Copy(linha, 0, endereco, linha.Length);
                }

                return true;
            }
            finally
            {
                imagem.UnlockBits(dados);
            }
        }

        private static bool PixelEscuro(byte[] linha, int x, int bytes)
        {
            return Luma(linha, x, bytes) < 60;
        }

        private static int Luma(byte[] linha, int x, int bytes)
        {
            int origem = x * bytes;

            if (origem + 2 >= linha.Length)
            {
                return 255;
            }

            return (linha[origem] + linha[origem + 1] + linha[origem + 2]) / 3;
        }

        private static void PintarBranco(byte[] linha, int x, int bytes)
        {
            int origem = x * bytes;

            if (origem + 2 >= linha.Length)
            {
                return;
            }

            linha[origem] = 255;
            linha[origem + 1] = 255;
            linha[origem + 2] = 255;

            if (bytes == 4 && origem + 3 < linha.Length)
            {
                linha[origem + 3] = 255;
            }
        }

        private static int BytesPorPixel(PixelFormat formato)
        {
            if (formato == PixelFormat.Format24bppRgb)
            {
                return 3;
            }

            if (formato == PixelFormat.Format32bppArgb
                || formato == PixelFormat.Format32bppRgb
                || formato == PixelFormat.Format32bppPArgb)
            {
                return 4;
            }

            return 0;
        }
    }
}
