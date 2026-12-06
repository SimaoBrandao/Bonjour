using System;
using System.Collections.Generic;
using System.Drawing;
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
                    Adicionar(codigos, leitor.DecodeMultiple(pagina));
                }
                catch (Exception ex)
                {
                    Registo.Escrever("Leitura de QR falhou na página " + (i + 1) + ": " + ex.Message);
                }
            }

            return codigos;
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

                if (encontrado != null && !string.IsNullOrEmpty(encontrado.Text))
                {
                    codigos.Add(encontrado.Text);
                }
            }
        }
    }
}
