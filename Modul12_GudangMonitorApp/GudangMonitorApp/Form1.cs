using System.Globalization;
using System.IO.Ports;

namespace GudangMonitorApp
{
    public partial class Form1 : Form
    {
        private readonly SerialPort serial = new SerialPort();
        private bool isLogging = false;
        private const string LogFilePath = "data_suhu.csv";
        private const double BatasSuhuBahaya = 35.0; // >= 35.0°C diklasifikasikan Bahaya

        public Form1()
        {
            InitializeComponent();
        }

        private void Form1_Load(object? sender, EventArgs e)
        {
            LoadAvailablePorts();
        }

        private void LoadAvailablePorts()
        {
            cmbPort.Items.Clear();
            string[] ports = SerialPort.GetPortNames();
            cmbPort.Items.AddRange(ports);

            if (ports.Length > 0)
            {
                cmbPort.SelectedIndex = 0;
            }
            else
            {
                MessageBox.Show(
                    "Tidak ada COM port terdeteksi.\nPastikan ESP32 atau perangkat lain sudah terhubung.",
                    "Peringatan",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
            }
        }

        private void btnRefresh_Click(object? sender, EventArgs e)
        {
            LoadAvailablePorts();
        }

        private void btnConnect_Click(object? sender, EventArgs e)
        {
            if (serial.IsOpen)
            {
                DisconnectSerial();
                return;
            }

            if (cmbPort.SelectedItem == null)
            {
                MessageBox.Show("Pilih COM port terlebih dahulu.", "Info", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            try
            {
                serial.PortName = cmbPort.SelectedItem.ToString()!;
                serial.BaudRate = 115200;
                serial.NewLine = "\n";
                serial.ReadTimeout = 2000;
                serial.DataReceived -= Serial_DataReceived;
                serial.DataReceived += Serial_DataReceived;
                serial.Open();

                btnConnect.Text = "Disconnect";
                cmbPort.Enabled = false;
                btnRefresh.Enabled = false;
                lblStatus.Text = $"Status: Terhubung ({serial.PortName})";
                lblStatus.ForeColor = Color.Green;
                txtLog.AppendText($"[{DateTime.Now:HH:mm:ss}] Terhubung ke {serial.PortName} (115200 bps)\r\n");
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Gagal membuka port serial:\n{ex.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void DisconnectSerial()
        {
            try
            {
                serial.DataReceived -= Serial_DataReceived;
                if (serial.IsOpen)
                {
                    serial.Close();
                }
            }
            catch
            {
                // Abaikan error saat menutup port yang sudah terputus
            }
            finally
            {
                btnConnect.Text = "Connect";
                cmbPort.Enabled = true;
                btnRefresh.Enabled = true;
                lblStatus.Text = "Status: Terputus";
                lblStatus.ForeColor = Color.Gray;
                txtLog.AppendText($"[{DateTime.Now:HH:mm:ss}] Koneksi serial ditutup.\r\n");
            }
        }

        private void Serial_DataReceived(object sender, SerialDataReceivedEventArgs e)
        {
            try
            {
                if (!serial.IsOpen) return;

                string data = serial.ReadLine().Trim();
                if (string.IsNullOrWhiteSpace(data)) return;

                if (!IsDisposed && IsHandleCreated)
                {
                    BeginInvoke(new MethodInvoker(() => ProcessIncomingData(data)));
                }
            }
            catch (TimeoutException)
            {
                // Timeout pembacaan normal jika baris belum lengkap
            }
            catch (Exception ex) when (ex is IOException || ex is InvalidOperationException)
            {
                if (!IsDisposed && IsHandleCreated)
                {
                    BeginInvoke(new MethodInvoker(() =>
                    {
                        txtLog.AppendText($"[{DateTime.Now:HH:mm:ss}] Koneksi terputus: {ex.Message}\r\n");
                        DisconnectSerial();
                    }));
                }
            }
        }

        private void ProcessIncomingData(string data)
        {
            if (TryParseSuhu(data, out double suhu))
            {
                lblSuhu.Text = $"Suhu: {suhu:F1} °C";
                string klasifikasi = suhu >= BatasSuhuBahaya ? "Bahaya" : "Normal";

                lblStatus.Text = $"Status: {klasifikasi}";
                lblStatus.ForeColor = klasifikasi == "Bahaya" ? Color.Red : Color.Green;

                txtLog.AppendText($"{DateTime.Now:yyyy-MM-dd HH:mm:ss}: {data} [{klasifikasi}]\r\n");

                if (isLogging)
                {
                    EnsureCsvHeader();
                    File.AppendAllText(LogFilePath, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss},{suhu.ToString("F2", CultureInfo.InvariantCulture)},{klasifikasi}\n");
                }
            }
            else
            {
                txtLog.AppendText($"{DateTime.Now:yyyy-MM-dd HH:mm:ss}: [Info] {data}\r\n");
            }
        }

        private static bool TryParseSuhu(string data, out double suhu)
        {
            suhu = 0;

            // 1. Format multi-sensor: "T:29.10,H:79.00,L:3250,V:2.62"
            foreach (string part in data.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
            {
                if (part.StartsWith("T:", StringComparison.OrdinalIgnoreCase))
                {
                    string tVal = part[2..].Trim();
                    return double.TryParse(tVal, NumberStyles.Float, CultureInfo.InvariantCulture, out suhu)
                           && !double.IsNaN(suhu);
                }
            }

            // 2. Format Modul 12: "Suhu: 36.5" atau angka langsung "36.5"
            string numericPart = data.Replace("Suhu:", "", StringComparison.OrdinalIgnoreCase)
                                     .Replace("°C", "", StringComparison.OrdinalIgnoreCase)
                                     .Trim();

            return double.TryParse(numericPart, NumberStyles.Float, CultureInfo.InvariantCulture, out suhu)
                   && !double.IsNaN(suhu);
        }

        private void EnsureCsvHeader()
        {
            if (!File.Exists(LogFilePath))
            {
                File.WriteAllText(LogFilePath, "Timestamp,Data,Klasifikasi\n");
            }
        }

        private void btnStartLogging_Click(object? sender, EventArgs e)
        {
            isLogging = !isLogging;
            if (isLogging)
            {
                EnsureCsvHeader();
                btnStartLogging.Text = "Stop Logging";
                txtLog.AppendText($"[{DateTime.Now:HH:mm:ss}] Logging ke {LogFilePath} dimulai.\r\n");
            }
            else
            {
                btnStartLogging.Text = "Start Logging";
                txtLog.AppendText($"[{DateTime.Now:HH:mm:ss}] Logging dihentikan.\r\n");
            }
        }

        private void Form1_FormClosing(object? sender, FormClosingEventArgs e)
        {
            if (serial.IsOpen)
            {
                serial.DataReceived -= Serial_DataReceived;
                serial.Close();
            }
        }
    }
}
