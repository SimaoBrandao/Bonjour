using Microsoft.Win32;
using System;
using System.IO;
using System.Windows.Forms;

namespace Bonjour
{
    public partial class Form1 : Form
    {
        private static Server _server;
        private static ScannerService _scanners;
        private static Config _config;
        private ToolStripMenuItem menuIniciarComWindows;
        public Form1()
        {
            InitializeComponent();
        }
        private void Form1_Load(object sender, EventArgs e)
        {
            this.Hide();

            ApagarPdfs();

            try
            {
                _config = Config.Load();
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    "Não foi possível carregar a configuração " +
                    "do Bonjour.\r\n\r\n" +
                    ex.Message,
                    "Bonjour",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);

                return;
            }

            try
            {
                ConfigurarInicializacao(_config.StartWithWindows);
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    "Não foi possível atualizar a inicialização com o Windows.\r\n\r\n" +
                    ex.Message,
                    "Bonjour",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
            }

            menuIniciarComWindows = new ToolStripMenuItem("Iniciar com o Windows");
            menuIniciarComWindows.CheckOnClick = true;
            menuIniciarComWindows.Checked = _config.StartWithWindows;
            menuIniciarComWindows.Click += menuIniciarComWindows_Click;
            contextMenuStrip1.Items.Insert(contextMenuStrip1.Items.IndexOf(menuSair), menuIniciarComWindows);

            try
            {
                _scanners = new ScannerService();
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    "Não foi possível preparar os scanners.\r\n\r\n" +
                    ex.Message,
                    "Bonjour",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);

                return;
            }

            _server = new Server(_config, _scanners);

            try
            {
                _server.Start();
                Registo.Escrever("Bonjour em execução na porta " + _config.Port + ".");
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    "Não foi possível iniciar o Bonjour.\r\n\r\n" +
                    ex.Message,
                    "Bonjour",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);

                return;
            }
        }

        private void MostrarEstado()
        {
            MessageBox.Show("Bonjour está em execução.\r\n\r\n" +

                "API:\r\n" +
                "http://localhost:" +
                _config.Port +

                "\r\n\r\n" +

                "Scanner:\r\n" +
                (string.IsNullOrWhiteSpace(_config.NomeVisivel()) ? "Automático" : _config.NomeVisivel()) +
                "\r\n" +
                "Tipo: " + DescreverDriver(_config.Driver) +

                "\r\n\r\n" +

                "Site:\r\n" +
                (string.IsNullOrWhiteSpace(_config.Site) ? "Não definido" : _config.Site) +

                "\r\n\r\n" +

                "Iniciar com o Windows: " +
                (_config.StartWithWindows ? "sim" : "não") +

                "\r\n\r\n" +

                "Programa:\r\n" +
                Application.ExecutablePath +

                "\r\n\r\n" +

                "Configuração:\r\n" +
                Config.FilePath,

                "Bonjour",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);
        }
        private static string DescreverDriver(string driver)
        {
            if (string.Equals(driver, "twain", StringComparison.OrdinalIgnoreCase))
            {
                return "TWAIN";
            }

            if (string.Equals(driver, "wia", StringComparison.OrdinalIgnoreCase))
            {
                return "Windows";
            }

            return "Automático (TWAIN se existir, senão Windows)";
        }

        //private void AbrirConfiguracao()
        //{
        //    try
        //    {
        //        System.Diagnostics.Process.Start(
        //            "explorer.exe",
        //            "/select,\"" +
        //            Config.FilePath +
        //            "\"");
        //    }
        //    catch (Exception ex)
        //    {
        //        MessageBox.Show("Não foi possível abrir a configuração.\r\n\r\n" + ex.Message, "Bonjour", MessageBoxButtons.OK, MessageBoxIcon.Error);
        //    }
        //}       


        // =========================================================
        // ENCERRAR
        // =========================================================

        private void Encerrar()
        {
            try
            {
                if (_server != null)
                {
                    _server.Stop();
                }
            }
            catch
            {
            }

            try
            {
                if (_scanners != null)
                {
                    _scanners.Dispose();
                    _scanners = null;
                }
            }
            catch
            {
            }


            try
            {
                if (notifyIcon1 != null)
                {
                    notifyIcon1.Visible = false;
                    notifyIcon1.Dispose();
                    notifyIcon1 = null;
                }
            }
            catch
            {
            }
        }
        private static void ApagarPdfs()
        {
            try
            {
                string pasta = Path.Combine(Config.Folder, "Scans");

                if (!Directory.Exists(pasta))
                {
                    return;
                }

                foreach (string ficheiro in Directory.GetFiles(pasta, "*.pdf"))
                {
                    try
                    {
                        File.Delete(ficheiro);
                    }
                    catch
                    {
                    }
                }
            }
            catch
            {
            }
        }

        public static void ConfigurarInicializacao(bool ativar)
        {
            const string nome = "Bonjour";
            const string caminho = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run";

            using (RegistryKey key = Registry.CurrentUser.OpenSubKey(caminho, true))
            {
                if (key == null)
                {
                    throw new InvalidOperationException("Não foi possível abrir a configuração de arranque do Windows.");
                }

                if (ativar)
                {
                    key.SetValue(nome, "\"" + Application.ExecutablePath + "\"");
                }
                else
                {
                    key.DeleteValue(nome, false);
                }
            }
        }

        private void menuIniciarComWindows_Click(object sender, EventArgs e)
        {
            if (_config == null || menuIniciarComWindows == null)
            {
                return;
            }

            bool ativar = menuIniciarComWindows.Checked;

            try
            {
                ConfigurarInicializacao(ativar);
                _config.StartWithWindows = ativar;
                _config.Save();
            }
            catch (Exception ex)
            {
                menuIniciarComWindows.Checked = !ativar;

                MessageBox.Show(
                    "Não foi possível alterar a inicialização com o Windows.\r\n\r\n" +
                    ex.Message,
                    "Bonjour",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
            }
        }

        internal void AvisarJaEmExecucao()
        {
            if (notifyIcon1 == null)
            {
                return;
            }

            notifyIcon1.BalloonTipTitle = "Bonjour";
            notifyIcon1.BalloonTipText = "O Bonjour já está em execução.";
            notifyIcon1.BalloonTipIcon = ToolTipIcon.Info;
            notifyIcon1.ShowBalloonTip(4000);
        }

        private void menuEstado_Click(object sender, EventArgs e)
        {
            MostrarEstado();
        }

        private void menuAbrirConfiguracao_Click(object sender, EventArgs e)
        {

            FormConfiguracao form = new FormConfiguracao(_scanners);

            if (form.ShowDialog() != DialogResult.OK)
            {
                return;
            }

            try
            {
                if (_server == null)
                {
                    throw new Exception("O Bonjour não está em execução.");
                }

                _server.Apply(Config.Load());

                MessageBox.Show(
                    "Configuração guardada e aplicada.",
                    "Bonjour",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    "A configuração foi guardada, mas não foi possível aplicá-la.\r\n\r\n" +
                    ex.Message,
                    "Bonjour",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
            }
        }

        private void Form1_Resize(object sender, EventArgs e)
        {
            if (this.WindowState == FormWindowState.Minimized)
            {
                this.Hide();
            }
        }

        private void menuSair_Click(object sender, EventArgs e)
        {
            DialogResult result = MessageBox.Show("Deseja realmente fechar o Bonjour?", "Bonjour", MessageBoxButtons.YesNo, MessageBoxIcon.Question);

            if (result != DialogResult.Yes)
                return;

            Encerrar();
            Application.Exit();
        }
    }
}
