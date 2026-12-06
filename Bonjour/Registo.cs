using System;
using System.IO;

namespace Bonjour
{
    public static class Registo
    {
        private static readonly object Cadeado = new object();

        public static void Escrever(string mensagem)
        {
            try
            {
                string linha = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " " + mensagem + Environment.NewLine;
                string caminho = Path.Combine(Config.Folder, "bonjour.log");

                lock (Cadeado)
                {
                    File.AppendAllText(caminho, linha);
                }
            }
            catch
            {
            }
        }
    }
}
