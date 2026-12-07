using System;
using System.Collections.Generic;
using System.Windows.Forms;

namespace Bonjour
{
    public partial class FormConfiguracao : Form
    {
        private readonly ScannerService _servico;
        private Config _config;

        public FormConfiguracao(ScannerService servico)
        {
            InitializeComponent();
            _servico = servico;

            CarregarOrigens();
            CarregarConfiguracao();
            CarregarScanners();
            AplicarCapacidades();

            cbScanner.SelectedIndexChanged += cbScanner_SelectedIndexChanged;
            cbSource.SelectedIndexChanged += cbSource_SelectedIndexChanged;
            chkDuplex.CheckedChanged += chkDuplex_CheckedChanged;
        }

        private void FormConfiguracao_Load(object sender, EventArgs e)
        {
        }

        private void CarregarOrigens()
        {
            cbSource.Items.Clear();
            cbSource.Items.Add("Vidro (Flatbed)");
            cbSource.Items.Add("Alimentador automático (ADF)");
        }

        private void CarregarConfiguracao()
        {
            _config = Config.Load();

            chkColor.Checked = _config.Color;
            chkDuplex.Checked = _config.Duplex;
            SelecionarTexto(cbFormat, _config.Format);

            if (cbDpi.Items.Count > 0)
            {
                int indexDpi = cbDpi.Items.IndexOf(_config.Dpi.ToString());

                if (indexDpi >= 0)
                {
                    cbDpi.SelectedIndex = indexDpi;
                }
                else
                {
                    cbDpi.SelectedIndex = 0;
                }
            }

            SelecionarOrigem(_config.Source);
            txtSite.Text = _config.Site ?? "";
        }

        private void CarregarScanners()
        {
            try
            {
                if (_servico == null)
                {
                    throw new InvalidOperationException("O Bonjour não está pronto.");
                }

                List<ScannerInfo> scanners = _servico.GetScanners();

                cbScanner.Items.Clear();

                for (int i = 0; i < scanners.Count; i++)
                {
                    cbScanner.Items.Add(scanners[i]);
                }

                if (cbScanner.Items.Count == 0)
                {
                    MessageBox.Show(
                        "Nenhum scanner foi encontrado.\n\nLigue a impressora e confirme se o driver TWAIN ou do Windows está instalado.",
                        "Bonjour",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Warning);

                    return;
                }

                int selecionado = 0;

                for (int i = 0; i < cbScanner.Items.Count; i++)
                {
                    if (Corresponde((ScannerInfo)cbScanner.Items[i], _config))
                    {
                        selecionado = i;
                        break;
                    }
                }

                cbScanner.SelectedIndex = selecionado;
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    "Não foi possível obter os scanners.\n\n" + ex.Message,
                    "Bonjour",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
            }
        }

        private void AplicarCapacidades()
        {
            ScannerInfo info = cbScanner.SelectedItem as ScannerInfo;

            cbSource.Enabled = true;

            if (info != null && info.CapabilitiesKnown)
            {
                if (info.Feeder && !info.Flatbed)
                {
                    cbSource.SelectedIndex = 1;
                    cbSource.Enabled = false;
                }
                else if (info.Flatbed && !info.Feeder)
                {
                    cbSource.SelectedIndex = 0;
                    cbSource.Enabled = false;
                }
            }

            bool podeAlimentador = info == null || !info.CapabilitiesKnown || info.Feeder;
            bool podeDuplex = podeAlimentador && (info == null || !info.CapabilitiesKnown || info.Duplex);

            chkDuplex.Enabled = podeDuplex;

            if (!podeDuplex || cbSource.SelectedIndex != 1)
            {
                chkDuplex.Checked = false;
            }
        }

        private void chkDuplex_CheckedChanged(object sender, EventArgs e)
        {
            if (!chkDuplex.Checked || cbSource.SelectedIndex == 1 || !cbSource.Enabled)
            {
                return;
            }

            if (cbSource.Items.Count > 1)
            {
                cbSource.SelectedIndex = 1;
            }
        }

        private void cbScanner_SelectedIndexChanged(object sender, EventArgs e)
        {
            AplicarCapacidades();
        }

        private void cbSource_SelectedIndexChanged(object sender, EventArgs e)
        {
            AplicarCapacidades();
        }

        private void SelecionarOrigem(string source)
        {
            if (string.Equals(source, "Feeder", StringComparison.OrdinalIgnoreCase))
            {
                cbSource.SelectedIndex = 1;
            }
            else
            {
                cbSource.SelectedIndex = 0;
            }
        }

        private static void SelecionarTexto(ComboBox lista, string valor)
        {
            if (lista.Items.Count == 0)
            {
                return;
            }

            for (int i = 0; i < lista.Items.Count; i++)
            {
                if (string.Equals(Convert.ToString(lista.Items[i]), valor, StringComparison.OrdinalIgnoreCase))
                {
                    lista.SelectedIndex = i;
                    return;
                }
            }

            lista.SelectedIndex = 0;
        }

        private string ObterOrigem()
        {
            if (cbSource.SelectedIndex == 1)
            {
                return "Feeder";
            }

            return "Flatbed";
        }

        private static bool Corresponde(ScannerInfo info, Config config)
        {
            if (info == null || config == null)
            {
                return false;
            }

            return Igual(info.Id, config.Scanner)
                || Igual(info.TwainName, config.Scanner)
                || Igual(info.WiaId, config.Scanner)
                || Igual(info.Name, config.Scanner)
                || Igual(info.Name, config.ScannerName)
                || Igual(info.TwainName, config.ScannerName);
        }

        private static bool Igual(string a, string b)
        {
            return !string.IsNullOrWhiteSpace(a)
                && !string.IsNullOrWhiteSpace(b)
                && string.Equals(a.Trim(), b.Trim(), StringComparison.OrdinalIgnoreCase);
        }

        private void bntGravar_Click(object sender, EventArgs e)
        {
            ScannerInfo info = cbScanner.SelectedItem as ScannerInfo;

            if (info == null)
            {
                MessageBox.Show(
                    "Selecione um scanner.",
                    "Bonjour",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);

                return;
            }

            if (cbSource.SelectedIndex == -1)
            {
                MessageBox.Show(
                    "Selecione a origem da digitalização.",
                    "Bonjour",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);

                return;
            }

            int dpi;

            if (!int.TryParse(cbDpi.Text.Trim(), out dpi) || dpi <= 0)
            {
                MessageBox.Show(
                    "Informe um valor de DPI válido.",
                    "Bonjour",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);

                cbDpi.Focus();
                return;
            }

            _config.Scanner = info.Id;
            _config.ScannerName = info.Name;
            _config.Driver = info.HasTwain ? "twain" : "wia";
            _config.Source = ObterOrigem();

            if (cbFormat.SelectedItem != null)
            {
                _config.Format = cbFormat.SelectedItem.ToString();
            }

            string site = Config.NormalizarSite(txtSite.Text);

            if (site == null)
            {
                MessageBox.Show(
                    "Indique o endereço do site, por exemplo https://empresa.com.",
                    "Bonjour",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);

                txtSite.Focus();
                return;
            }

            _config.Site = site;
            txtSite.Text = site;
            _config.Dpi = dpi;
            _config.Color = chkColor.Checked;
            _config.Duplex = chkDuplex.Checked;
            _config.Save();

            DialogResult = DialogResult.OK;
            Close();
        }

        private void bntCancelar_Click(object sender, EventArgs e)
        {
            Close();
        }
    }
}
