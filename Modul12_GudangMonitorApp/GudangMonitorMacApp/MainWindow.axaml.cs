using System.Globalization;
using System.IO.Ports;
using System.Text;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Threading;

namespace GudangMonitorMacApp;

public partial class MainWindow : Window
{
    private readonly SerialPort _serial = new();
    private CancellationTokenSource? _readCts;
    private bool _isLogging;
    private const string LogFilePath = "data_suhu.csv";
    private const double BatasSuhuBahaya = 35.0; // >= 35.0°C diklasifikasikan Bahaya

    public MainWindow()
    {
        InitializeComponent();
        Opened += MainWindow_Opened;
        Closing += MainWindow_Closing;
    }

    private void MainWindow_Opened(object? sender, EventArgs e)
    {
        LoadAvailablePorts();
    }

    private void LoadAvailablePorts()
    {
        string[] allPorts = SerialPort.GetPortNames();

        // Di macOS, prioritaskan /dev/cu.* dan abaikan port sistem (Bluetooth / debug-console)
        string[] preferredPorts = OperatingSystem.IsMacOS()
            ? allPorts.Where(p => p.StartsWith("/dev/cu.", StringComparison.Ordinal)
                                  && !p.Contains("Bluetooth", StringComparison.OrdinalIgnoreCase)
                                  && !p.Contains("debug-console", StringComparison.OrdinalIgnoreCase))
                      .OrderBy(p => p)
                      .ToArray()
            : allPorts.OrderBy(p => p).ToArray();

        if (preferredPorts.Length == 0)
        {
            preferredPorts = allPorts;
        }

        cmbPort.ItemsSource = preferredPorts;

        if (preferredPorts.Length > 0)
        {
            cmbPort.SelectedIndex = 0;
            AppendLog($"Port terdeteksi: {string.Join(", ", preferredPorts)}");
        }
        else
        {
            lblStatus.Text = "Status: Tidak ada port serial terdeteksi (colokkan ESP32 lalu klik Refresh)";
            lblStatus.Foreground = Brushes.DarkOrange;
            AppendLog("Tidak ada port serial terdeteksi. Pastikan kabel data & driver ESP32 terpasang.");
        }
    }

    private void BtnRefresh_Click(object? sender, RoutedEventArgs e)
    {
        LoadAvailablePorts();
    }

    private void BtnConnect_Click(object? sender, RoutedEventArgs e)
    {
        if (_serial.IsOpen)
        {
            DisconnectSerial();
            return;
        }

        if (cmbPort.SelectedItem is not string portName || string.IsNullOrWhiteSpace(portName))
        {
            lblStatus.Text = "Status: Pilih port serial terlebih dahulu";
            lblStatus.Foreground = Brushes.DarkOrange;
            return;
        }

        try
        {
            _serial.PortName = portName;
            _serial.BaudRate = 115200;
            _serial.NewLine = "\n";
            _serial.ReadTimeout = 500;
            _serial.DtrEnable = false;
            _serial.RtsEnable = false;
            _serial.Open();

            _readCts = new CancellationTokenSource();
            _ = Task.Run(() => ReadSerialLoopAsync(_readCts.Token));

            btnConnect.Content = "Disconnect";
            cmbPort.IsEnabled = false;
            btnRefresh.IsEnabled = false;
            lblStatus.Text = $"Status: Terhubung ({portName})";
            lblStatus.Foreground = Brushes.Green;
            AppendLog($"Terhubung ke {portName} (115200 bps) - menunggu data dari ESP32...");
        }
        catch (Exception ex)
        {
            lblStatus.Text = $"Status: Gagal terhubung ({ex.Message})";
            lblStatus.Foreground = Brushes.Red;
            AppendLog($"Error membuka port {portName}: {ex.Message}");
        }
    }

    private void DisconnectSerial()
    {
        try
        {
            _readCts?.Cancel();
            _readCts?.Dispose();
            _readCts = null;

            if (_serial.IsOpen)
            {
                _serial.Close();
            }
        }
        catch
        {
            // Abaikan error jika port sudah terputus secara fisik
        }
        finally
        {
            btnConnect.Content = "Connect";
            cmbPort.IsEnabled = true;
            btnRefresh.IsEnabled = true;
            lblStatus.Text = "Status: Terputus";
            lblStatus.Foreground = Brushes.Gray;
            AppendLog("Koneksi serial ditutup.");
        }
    }

    private async Task ReadSerialLoopAsync(CancellationToken ct)
    {
        var buffer = new StringBuilder();

        try
        {
            while (!ct.IsCancellationRequested && _serial.IsOpen)
            {
                int available = _serial.BytesToRead;
                if (available > 0)
                {
                    string chunk = _serial.ReadExisting();
                    buffer.Append(chunk);

                    string current = buffer.ToString();
                    int newlineIdx;
                    while ((newlineIdx = current.IndexOf('\n')) >= 0)
                    {
                        string line = current[..newlineIdx].Trim('\r', ' ', '\t');
                        current = current[(newlineIdx + 1)..];

                        if (!string.IsNullOrWhiteSpace(line))
                        {
                            Dispatcher.UIThread.Post(() => ProcessIncomingData(line));
                        }
                    }

                    buffer.Clear();
                    buffer.Append(current);
                }

                await Task.Delay(50, ct);
            }
        }
        catch (OperationCanceledException)
        {
            // Normal saat Disconnect
        }
        catch (Exception ex) when (ex is IOException || ex is InvalidOperationException || ex is UnauthorizedAccessException)
        {
            Dispatcher.UIThread.Post(() =>
            {
                AppendLog($"Koneksi terputus: {ex.Message}");
                DisconnectSerial();
            });
        }
    }

    private void ProcessIncomingData(string data)
    {
        if (TryParseSuhu(data, out double suhu))
        {
            lblSuhu.Text = $"Suhu: {suhu:F1} °C";
            string klasifikasi = suhu >= BatasSuhuBahaya ? "Bahaya" : "Normal";

            lblStatus.Text = $"Status: {klasifikasi} ({data})";
            lblStatus.Foreground = klasifikasi == "Bahaya" ? Brushes.Red : Brushes.Green;

            AppendLog($"{data} [{klasifikasi}]");

            if (_isLogging)
            {
                EnsureCsvHeader();
                File.AppendAllText(LogFilePath, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss},{suhu.ToString("F2", CultureInfo.InvariantCulture)},{klasifikasi}\n");
            }
        }
        else
        {
            // Baris boot/info ESP32 atau sensor belum siap (mis. T:nan) tidak menimpa lblSuhu & tidak masuk CSV
            AppendLog($"[Info] {data}");
        }
    }

    private static bool TryParseSuhu(string data, out double suhu)
    {
        suhu = 0;

        // 1. Format ESP32 multi-sensor: "T:29.10,H:79.00,L:3250,V:2.62"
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

    private void BtnStartLogging_Click(object? sender, RoutedEventArgs e)
    {
        _isLogging = !_isLogging;
        if (_isLogging)
        {
            EnsureCsvHeader();
            btnStartLogging.Content = "Stop Logging";
            AppendLog($"Logging ke {Path.GetFullPath(LogFilePath)} dimulai.");
        }
        else
        {
            btnStartLogging.Content = "Start Logging";
            AppendLog("Logging dihentikan.");
        }
    }

    private void AppendLog(string message)
    {
        txtLog.Text += $"[{DateTime.Now:HH:mm:ss}] {message}{Environment.NewLine}";
        txtLog.CaretIndex = txtLog.Text?.Length ?? 0;
    }

    private void MainWindow_Closing(object? sender, WindowClosingEventArgs e)
    {
        _readCts?.Cancel();
        if (_serial.IsOpen)
        {
            _serial.Close();
        }
    }
}
