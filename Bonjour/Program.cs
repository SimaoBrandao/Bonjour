using System;
using System.Threading;
using System.Windows.Forms;

namespace Bonjour
{
    internal static class Program
    {
        private const string MutexNome = @"Local\Bonjour.SingleInstance";
        private const string EventoNome = @"Local\Bonjour.AlreadyRunning";

        private static Mutex _mutex;
        private static EventWaitHandle _evento;
        private static Form1 _form;

        /// <summary>
        /// Ponto de entrada principal para o aplicativo.
        /// </summary>
        [STAThread]
        static void Main()
        {
            if (!PrimeiraInstancia())
            {
                AvisarInstanciaExistente();
                return;
            }

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
            Application.ThreadException += Aplicacao_ThreadException;
            AppDomain.CurrentDomain.UnhandledException += Dominio_UnhandledException;

            _form = new Form1();
            EscutarNovasAberturas();
            Application.Run(_form);

            try
            {
                if (_evento != null)
                {
                    _evento.Dispose();
                }
            }
            catch
            {
            }

            try
            {
                if (_mutex != null)
                {
                    _mutex.Dispose();
                }
            }
            catch
            {
            }
        }

        private static void Aplicacao_ThreadException(object sender, ThreadExceptionEventArgs e)
        {
            Registo.Escrever("Erro na interface: " + (e.Exception == null ? "desconhecido" : e.Exception.ToString()));

            string mensagem = e.Exception == null ? "Erro desconhecido." : e.Exception.Message;
            MessageBox.Show(
                "Ocorreu um erro no Bonjour.\r\n\r\n" + mensagem,
                "Bonjour",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
        }

        private static void Dominio_UnhandledException(object sender, UnhandledExceptionEventArgs e)
        {
            Exception excecao = e.ExceptionObject as Exception;
            Registo.Escrever("Erro fatal: " + (excecao == null ? "desconhecido" : excecao.ToString()));
        }

        private static bool PrimeiraInstancia()
        {
            bool criada = false;

            try
            {
                _mutex = new Mutex(false, MutexNome, out criada);
            }
            catch (AbandonedMutexException)
            {
                criada = true;
            }

            if (_mutex == null)
            {
                try
                {
                    _mutex = Mutex.OpenExisting(MutexNome);
                }
                catch
                {
                }
            }

            return criada;
        }

        private static void AvisarInstanciaExistente()
        {
            try
            {
                using (EventWaitHandle evento = EventWaitHandle.OpenExisting(EventoNome))
                {
                    evento.Set();
                }
            }
            catch
            {
            }
        }

        private static void EscutarNovasAberturas()
        {
            try
            {
                _evento = new EventWaitHandle(false, EventResetMode.AutoReset, EventoNome);
            }
            catch
            {
                return;
            }

            Thread thread = new Thread(EsperarAviso);
            thread.IsBackground = true;
            thread.Name = "Bonjour.SingleInstance";
            thread.Start();
        }

        private static void EsperarAviso()
        {
            while (_evento != null)
            {
                try
                {
                    if (!_evento.WaitOne())
                    {
                        return;
                    }
                }
                catch
                {
                    return;
                }

                Form1 form = _form;

                if (form == null || form.IsDisposed || !form.IsHandleCreated)
                {
                    continue;
                }

                try
                {
                    form.BeginInvoke((Action)delegate
                    {
                        form.AvisarJaEmExecucao();
                    });
                }
                catch
                {
                }
            }
        }
    }
}
