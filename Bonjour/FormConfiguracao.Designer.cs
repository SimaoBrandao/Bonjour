namespace Bonjour
{
    partial class FormConfiguracao
    {
        /// <summary>
        /// Required designer variable.
        /// </summary>
        private System.ComponentModel.IContainer components = null;

        /// <summary>
        /// Clean up any resources being used.
        /// </summary>
        /// <param name="disposing">true if managed resources should be disposed; otherwise, false.</param>
        protected override void Dispose(bool disposing)
        {
            if (disposing && (components != null))
            {
                components.Dispose();
            }
            base.Dispose(disposing);
        }

        #region Windows Form Designer generated code

        /// <summary>
        /// Required method for Designer support - do not modify
        /// the contents of this method with the code editor.
        /// </summary>
        private void InitializeComponent()
        {
            System.ComponentModel.ComponentResourceManager resources = new System.ComponentModel.ComponentResourceManager(typeof(FormConfiguracao));
            this.label3 = new System.Windows.Forms.Label();
            this.cbScanner = new System.Windows.Forms.ComboBox();
            this.label4 = new System.Windows.Forms.Label();
            this.label5 = new System.Windows.Forms.Label();
            this.cbSource = new System.Windows.Forms.ComboBox();
            this.label6 = new System.Windows.Forms.Label();
            this.chkColor = new System.Windows.Forms.CheckBox();
            this.chkDuplex = new System.Windows.Forms.CheckBox();
            this.bntGravar = new System.Windows.Forms.Button();
            this.bntCancelar = new System.Windows.Forms.Button();
            this.lblSite = new System.Windows.Forms.Label();
            this.txtSite = new System.Windows.Forms.TextBox();
            this.cbFormat = new System.Windows.Forms.ComboBox();
            this.cbDpi = new System.Windows.Forms.ComboBox();
            this.SuspendLayout();
            // 
            // label3
            // 
            this.label3.AutoSize = true;
            this.label3.Location = new System.Drawing.Point(12, 22);
            this.label3.Name = "label3";
            this.label3.Size = new System.Drawing.Size(51, 13);
            this.label3.TabIndex = 2;
            this.label3.Text = "Scanner:";
            // 
            // cbScanner
            // 
            this.cbScanner.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
            this.cbScanner.FormattingEnabled = true;
            this.cbScanner.Location = new System.Drawing.Point(133, 14);
            this.cbScanner.Name = "cbScanner";
            this.cbScanner.Size = new System.Drawing.Size(417, 21);
            this.cbScanner.TabIndex = 3;
            // 
            // label4
            // 
            this.label4.AutoSize = true;
            this.label4.Location = new System.Drawing.Point(12, 49);
            this.label4.Name = "label4";
            this.label4.Size = new System.Drawing.Size(48, 13);
            this.label4.TabIndex = 6;
            this.label4.Text = "Origem:";
            // 
            // label5
            // 
            this.label5.AutoSize = true;
            this.label5.Location = new System.Drawing.Point(12, 75);
            this.label5.Name = "label5";
            this.label5.Size = new System.Drawing.Size(53, 13);
            this.label5.TabIndex = 9;
            this.label5.Text = "Formato:";
            // 
            // cbSource
            // 
            this.cbSource.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
            this.cbSource.FormattingEnabled = true;
            this.cbSource.Items.AddRange(new object[] {
            "Vidro",
            "Alimentador automático (ADF)"});
            this.cbSource.Location = new System.Drawing.Point(133, 41);
            this.cbSource.Name = "cbSource";
            this.cbSource.Size = new System.Drawing.Size(249, 21);
            this.cbSource.TabIndex = 4;
            // 
            // label6
            // 
            this.label6.AutoSize = true;
            this.label6.Location = new System.Drawing.Point(12, 101);
            this.label6.Name = "label6";
            this.label6.Size = new System.Drawing.Size(27, 13);
            this.label6.TabIndex = 11;
            this.label6.Text = "DPI:";
            // 
            // chkColor
            // 
            this.chkColor.AutoSize = true;
            this.chkColor.Location = new System.Drawing.Point(15, 176);
            this.chkColor.Name = "chkColor";
            this.chkColor.Size = new System.Drawing.Size(71, 17);
            this.chkColor.TabIndex = 7;
            this.chkColor.Text = "Colorido";
            this.chkColor.UseVisualStyleBackColor = true;
            // 
            // chkDuplex
            // 
            this.chkDuplex.AutoSize = true;
            this.chkDuplex.Location = new System.Drawing.Point(15, 199);
            this.chkDuplex.Name = "chkDuplex";
            this.chkDuplex.Size = new System.Drawing.Size(98, 17);
            this.chkDuplex.TabIndex = 8;
            this.chkDuplex.Text = "Frente e verso";
            this.chkDuplex.UseVisualStyleBackColor = true;
            // 
            // bntGravar
            // 
            this.bntGravar.Location = new System.Drawing.Point(394, 199);
            this.bntGravar.Name = "bntGravar";
            this.bntGravar.Size = new System.Drawing.Size(75, 23);
            this.bntGravar.TabIndex = 9;
            this.bntGravar.Text = "Gravar";
            this.bntGravar.UseVisualStyleBackColor = true;
            this.bntGravar.Click += new System.EventHandler(this.bntGravar_Click);
            // 
            // bntCancelar
            // 
            this.bntCancelar.DialogResult = System.Windows.Forms.DialogResult.Cancel;
            this.bntCancelar.Location = new System.Drawing.Point(475, 199);
            this.bntCancelar.Name = "bntCancelar";
            this.bntCancelar.Size = new System.Drawing.Size(75, 23);
            this.bntCancelar.TabIndex = 10;
            this.bntCancelar.Text = "Cancelar";
            this.bntCancelar.UseVisualStyleBackColor = true;
            this.bntCancelar.Click += new System.EventHandler(this.bntCancelar_Click);
            // 
            // cbFormat
            // 
            this.cbFormat.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
            this.cbFormat.FormattingEnabled = true;
            this.cbFormat.Items.AddRange(new object[] {
            "PDF",
            "JPEG",
            "PNG"});
            this.cbFormat.Location = new System.Drawing.Point(133, 67);
            this.cbFormat.Name = "cbFormat";
            this.cbFormat.Size = new System.Drawing.Size(100, 21);
            this.cbFormat.TabIndex = 5;
            // 
            // cbDpi
            // 
            this.cbDpi.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
            this.cbDpi.FormattingEnabled = true;
            this.cbDpi.Items.AddRange(new object[] {
            "100",
            "150",
            "200",
            "300",
            "400",
            "600"});
            this.cbDpi.Location = new System.Drawing.Point(133, 93);
            this.cbDpi.Name = "cbDpi";
            this.cbDpi.Size = new System.Drawing.Size(100, 21);
            this.cbDpi.TabIndex = 6;
            // 
            // lblSite
            // 
            this.lblSite.AutoSize = true;
            this.lblSite.Location = new System.Drawing.Point(12, 128);
            this.lblSite.Name = "lblSite";
            this.lblSite.Size = new System.Drawing.Size(30, 13);
            this.lblSite.TabIndex = 12;
            this.lblSite.Text = "Site:";
            // 
            // txtSite
            // 
            this.txtSite.Location = new System.Drawing.Point(133, 124);
            this.txtSite.Name = "txtSite";
            this.txtSite.Size = new System.Drawing.Size(417, 22);
            this.txtSite.TabIndex = 7;
            // 
            // FormConfiguracao
            // 
            this.AcceptButton = this.bntGravar;
            this.AutoScaleDimensions = new System.Drawing.SizeF(96F, 96F);
            this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Dpi;
            this.CancelButton = this.bntCancelar;
            this.ClientSize = new System.Drawing.Size(562, 240);
            this.Controls.Add(this.txtSite);
            this.Controls.Add(this.lblSite);
            this.Controls.Add(this.cbDpi);
            this.Controls.Add(this.cbFormat);
            this.Controls.Add(this.bntCancelar);
            this.Controls.Add(this.bntGravar);
            this.Controls.Add(this.chkDuplex);
            this.Controls.Add(this.chkColor);
            this.Controls.Add(this.label6);
            this.Controls.Add(this.cbSource);
            this.Controls.Add(this.label5);
            this.Controls.Add(this.label4);
            this.Controls.Add(this.cbScanner);
            this.Controls.Add(this.label3);
            this.Font = new System.Drawing.Font("Segoe UI", 8.25F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point, ((byte)(0)));
            this.HelpButton = true;
            this.Icon = ((System.Drawing.Icon)(resources.GetObject("$this.Icon")));
            this.MaximizeBox = false;
            this.MinimizeBox = false;
            this.Name = "FormConfiguracao";
            this.StartPosition = System.Windows.Forms.FormStartPosition.CenterScreen;
            this.Text = "Configuração";
            this.Load += new System.EventHandler(this.FormConfiguracao_Load);
            this.ResumeLayout(false);
            this.PerformLayout();

        }

        #endregion
        private System.Windows.Forms.Label label3;
        private System.Windows.Forms.ComboBox cbScanner;
        private System.Windows.Forms.Label label4;
        private System.Windows.Forms.Label label5;
        private System.Windows.Forms.ComboBox cbSource;
        private System.Windows.Forms.Label label6;
        private System.Windows.Forms.CheckBox chkColor;
        private System.Windows.Forms.CheckBox chkDuplex;
        private System.Windows.Forms.Button bntGravar;
        private System.Windows.Forms.Button bntCancelar;
        private System.Windows.Forms.ComboBox cbFormat;
        private System.Windows.Forms.ComboBox cbDpi;
        private System.Windows.Forms.Label lblSite;
        private System.Windows.Forms.TextBox txtSite;
    }
}