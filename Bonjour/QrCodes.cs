using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using ZXing;
using ZXing.Common;

namespace Bonjour
{
    public static class QrCodes
    {
        public static List<string> Ler(IList<Bitmap> paginas)
        {
            List<string> codigos = new List<string>();

            if (paginas == null || paginas.Count == 0)
            {
                return codigos;
            }

            BarcodeReader leitor = new BarcodeReader();
            leitor.AutoRotate = true;
            leitor.Options = new DecodingOptions();
            leitor.Options.TryHarder = true;
            leitor.Options.TryInverted = true;
            leitor.Options.PossibleFormats = new List<BarcodeFormat> { BarcodeFormat.QR_CODE };

            for (int i = 0; i < paginas.Count; i++)
            {
                Bitmap pagina = paginas[i];

                if (pagina == null)
                {
                    continue;
                }

                try
                {
                    Procurar(pagina, leitor, codigos);
                }
                catch (Exception ex)
                {
                    Registo.Escrever("Leitura de QR falhou na página " + (i + 1) + ": " + ex.Message);
                }
            }

            Registo.Escrever("QR encontrados: " + codigos.Count + ".");
            return codigos;
        }

        private static void Procurar(Bitmap pagina, BarcodeReader leitor, List<string> codigos)
        {
            using (Bitmap cor = EmCor(pagina))
            {
                if (cor.Width <= 2200 && cor.Height <= 2200)
                {
                    LerImagem(cor, leitor, codigos);
                    return;
                }

                using (Bitmap reduzida = Reduzir(cor, 2200))
                {
                    LerImagem(reduzida, leitor, codigos);
                }

                if (codigos.Count == 0)
                {
                    LerBlocos(cor, leitor, codigos);
                }
            }
        }

        private static void LerBlocos(Bitmap imagem, BarcodeReader leitor, List<string> codigos)
        {
            const int bloco = 1400;
            const int passo = 900;

            for (int y = 0; y < imagem.Height && codigos.Count == 0; y += passo)
            {
                int altura = Math.Min(bloco, imagem.Height - y);

                for (int x = 0; x < imagem.Width && codigos.Count == 0; x += passo)
                {
                    int largura = Math.Min(bloco, imagem.Width - x);

                    if (largura < 80 || altura < 80)
                    {
                        continue;
                    }

                    using (Bitmap parte = new Bitmap(largura, altura, PixelFormat.Format24bppRgb))
                    {
                        using (Graphics grafico = Graphics.FromImage(parte))
                        {
                            grafico.DrawImage(
                                imagem,
                                new Rectangle(0, 0, largura, altura),
                                new Rectangle(x, y, largura, altura),
                                GraphicsUnit.Pixel);
                        }

                        LerImagem(parte, leitor, codigos);
                    }
                }
            }
        }

        private static void LerImagem(Bitmap imagem, BarcodeReader leitor, List<string> codigos)
        {
            Adicionar(codigos, leitor.DecodeMultiple(imagem));

            if (codigos.Count == 0)
            {
                Result unico = leitor.Decode(imagem);

                if (unico != null && !string.IsNullOrEmpty(unico.Text))
                {
                    codigos.Add(unico.Text);
                }
            }
        }

        private static Bitmap EmCor(Bitmap origem)
        {
            if (origem.PixelFormat == PixelFormat.Format24bppRgb)
            {
                return (Bitmap)origem.Clone();
            }

            Bitmap copia = new Bitmap(origem.Width, origem.Height, PixelFormat.Format24bppRgb);

            using (Graphics grafico = Graphics.FromImage(copia))
            {
                grafico.DrawImage(origem, 0, 0, origem.Width, origem.Height);
            }

            return copia;
        }

        private static Bitmap Reduzir(Bitmap origem, int maximo)
        {
            double escala = Math.Min(maximo / (double)origem.Width, maximo / (double)origem.Height);

            if (escala > 1)
            {
                escala = 1;
            }

            int largura = Math.Max(1, (int)Math.Round(origem.Width * escala));
            int altura = Math.Max(1, (int)Math.Round(origem.Height * escala));
            Bitmap destino = new Bitmap(largura, altura, PixelFormat.Format24bppRgb);

            using (Graphics grafico = Graphics.FromImage(destino))
            {
                grafico.InterpolationMode = InterpolationMode.HighQualityBicubic;
                grafico.DrawImage(origem, 0, 0, largura, altura);
            }

            return destino;
        }

        private static void Adicionar(List<string> codigos, Result[] encontrados)
        {
            if (encontrados == null)
            {
                return;
            }

            for (int i = 0; i < encontrados.Length; i++)
            {
                Result encontrado = encontrados[i];

                if (encontrado != null && !string.IsNullOrEmpty(encontrado.Text) && !codigos.Contains(encontrado.Text))
                {
                    codigos.Add(encontrado.Text);
                }
            }
        }
    }
}
