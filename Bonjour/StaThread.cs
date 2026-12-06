using System;
using System.Threading;
using System.Windows.Forms;

namespace Bonjour
{
    /// <summary>
    /// TWAIN e WIA precisam de um thread STA com ciclo de mensagens.
    /// O pedido HTTP chega num thread MTA, por isso o trabalho do scanner
    /// é encaminhado para aqui.
    /// </summary>
    public sealed class StaThread : IDisposable
    {
        private readonly Thread _thread;
        private readonly ManualResetEvent _pronto = new ManualResetEvent(false);
        private Form _form;

        public StaThread()
        {
            _thread = new Thread(Executar);
            _thread.Name = "Bonjour.Scanner";
            _thread.IsBackground = true;
            _thread.SetApartmentState(ApartmentState.STA);
            _thread.Start();

            if (!_pronto.WaitOne(TimeSpan.FromSeconds(5)) || _form == null)
            {
                throw new InvalidOperationException("Não foi possível preparar a digitalização.");
            }
        }

        public IntPtr Handle
        {
            get { return _form.Handle; }
        }

        public void Send(Action acao)
        {
            if (acao == null)
            {
                throw new ArgumentNullException("acao");
            }

            if (_form == null || _form.IsDisposed)
            {
                throw new ObjectDisposedException("StaThread");
            }

            if (!_form.InvokeRequired)
            {
                acao();
                return;
            }

            Exception erro = null;

            _form.Invoke((Action)delegate
            {
                try
                {
                    acao();
                }
                catch (Exception ex)
                {
                    erro = ex;
                }
            });

            if (erro != null)
            {
                throw erro;
            }
        }

        public T Send<T>(Func<T> acao)
        {
            T resultado = default(T);

            Send(delegate
            {
                resultado = acao();
            });

            return resultado;
        }

        public void Dispose()
        {
            try
            {
                if (_form != null && _form.IsHandleCreated && !_form.IsDisposed)
                {
                    _form.BeginInvoke((Action)delegate
                    {
                        Application.ExitThread();
                    });
                }
            }
            catch
            {
            }

            if (_thread != null && _thread.IsAlive)
            {
                _thread.Join(TimeSpan.FromSeconds(2));
            }

            try
            {
                _pronto.Dispose();
            }
            catch
            {
            }
        }

        private void Executar()
        {
            try
            {
                _form = new Form();
                _form.ShowInTaskbar = false;
                _form.FormBorderStyle = FormBorderStyle.None;
                _form.StartPosition = FormStartPosition.Manual;
                _form.Location = new System.Drawing.Point(-20000, -20000);
                _form.Size = new System.Drawing.Size(1, 1);
                _form.Opacity = 0;

                // Cria o handle e instala o contexto de sincronização deste thread
                // sem mostrar uma janela.
                IntPtr handle = _form.Handle;

                if (handle == IntPtr.Zero)
                {
                    _form = null;
                }
                else
                {
                    SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext());
                }
            }
            catch
            {
                _form = null;
            }
            finally
            {
                _pronto.Set();
            }

            if (_form == null)
            {
                return;
            }

            Application.Run();

            try
            {
                if (!_form.IsDisposed)
                {
                    _form.Dispose();
                }
            }
            catch
            {
            }
        }
    }
}
