namespace GudangMonitorApp
{
    partial class Form1
    {
        /// <summary>
        ///  Required designer variable.
        /// </summary>
        private System.ComponentModel.IContainer? components = null;

        /// <summary>
        ///  Clean up any resources being used.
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
        ///  Required method for Designer support - do not modify
        ///  the contents of this method with the code editor.
        /// </summary>
        private void InitializeComponent()
        {
            lblTitle = new Label();
            lblSuhu = new Label();
            lblStatus = new Label();
            lblPort = new Label();
            cmbPort = new ComboBox();
            btnRefresh = new Button();
            btnConnect = new Button();
            btnStartLogging = new Button();
            txtLog = new TextBox();
            SuspendLayout();

            // lblTitle
            lblTitle.AutoSize = true;
            lblTitle.Font = new Font("Segoe UI", 12F, FontStyle.Bold);
            lblTitle.Location = new Point(20, 15);
            lblTitle.Name = "lblTitle";
            lblTitle.Size = new Size(260, 21);
            lblTitle.TabIndex = 0;
            lblTitle.Text = "Monitoring Suhu Gudang (ESP32)";

            // lblSuhu
            lblSuhu.AutoSize = true;
            lblSuhu.Font = new Font("Segoe UI", 18F, FontStyle.Bold);
            lblSuhu.Location = new Point(20, 50);
            lblSuhu.Name = "lblSuhu";
            lblSuhu.Size = new Size(150, 32);
            lblSuhu.TabIndex = 1;
            lblSuhu.Text = "Suhu: -- °C";

            // lblStatus
            lblStatus.AutoSize = true;
            lblStatus.Font = new Font("Segoe UI", 10F, FontStyle.Bold);
            lblStatus.ForeColor = Color.Gray;
            lblStatus.Location = new Point(20, 88);
            lblStatus.Name = "lblStatus";
            lblStatus.Size = new Size(150, 19);
            lblStatus.TabIndex = 2;
            lblStatus.Text = "Status: Menunggu koneksi";

            // lblPort
            lblPort.AutoSize = true;
            lblPort.Location = new Point(310, 22);
            lblPort.Name = "lblPort";
            lblPort.Size = new Size(58, 15);
            lblPort.TabIndex = 3;
            lblPort.Text = "COM Port:";

            // cmbPort
            cmbPort.DropDownStyle = ComboBoxStyle.DropDownList;
            cmbPort.FormattingEnabled = true;
            cmbPort.Location = new Point(310, 42);
            cmbPort.Name = "cmbPort";
            cmbPort.Size = new Size(150, 23);
            cmbPort.TabIndex = 4;

            // btnRefresh
            btnRefresh.Location = new Point(466, 41);
            btnRefresh.Name = "btnRefresh";
            btnRefresh.Size = new Size(70, 25);
            btnRefresh.TabIndex = 5;
            btnRefresh.Text = "Refresh";
            btnRefresh.UseVisualStyleBackColor = true;
            btnRefresh.Click += btnRefresh_Click;

            // btnConnect
            btnConnect.Location = new Point(310, 76);
            btnConnect.Name = "btnConnect";
            btnConnect.Size = new Size(226, 30);
            btnConnect.TabIndex = 6;
            btnConnect.Text = "Connect";
            btnConnect.UseVisualStyleBackColor = true;
            btnConnect.Click += btnConnect_Click;

            // txtLog
            txtLog.Location = new Point(20, 125);
            txtLog.Multiline = true;
            txtLog.Name = "txtLog";
            txtLog.ReadOnly = true;
            txtLog.ScrollBars = ScrollBars.Vertical;
            txtLog.Size = new Size(516, 200);
            txtLog.TabIndex = 7;

            // btnStartLogging
            btnStartLogging.Location = new Point(20, 338);
            btnStartLogging.Name = "btnStartLogging";
            btnStartLogging.Size = new Size(150, 32);
            btnStartLogging.TabIndex = 8;
            btnStartLogging.Text = "Start Logging";
            btnStartLogging.UseVisualStyleBackColor = true;
            btnStartLogging.Click += btnStartLogging_Click;

            // Form1
            AutoScaleDimensions = new SizeF(7F, 15F);
            AutoScaleMode = AutoScaleMode.Font;
            ClientSize = new Size(556, 386);
            Controls.Add(btnStartLogging);
            Controls.Add(txtLog);
            Controls.Add(btnConnect);
            Controls.Add(btnRefresh);
            Controls.Add(cmbPort);
            Controls.Add(lblPort);
            Controls.Add(lblStatus);
            Controls.Add(lblSuhu);
            Controls.Add(lblTitle);
            Name = "Form1";
            Text = "GudangMonitorApp - ESP32 Serial Monitor";
            Load += Form1_Load;
            FormClosing += Form1_FormClosing;
            ResumeLayout(false);
            PerformLayout();
        }

        #endregion

        private Label lblTitle;
        private Label lblSuhu;
        private Label lblStatus;
        private Label lblPort;
        private ComboBox cmbPort;
        private Button btnRefresh;
        private Button btnConnect;
        private Button btnStartLogging;
        private TextBox txtLog;
    }
}
