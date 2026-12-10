using System.Globalization;
using System.IO.Ports;
using System.Text;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Threading;
using Microsoft.ML;

namespace GudangMonitorMacApp;

public partial class MainWindow : Window
{
    private readonly SerialPort _serial = new();
    private CancellationTokenSource? _readCts;
    private PredictionEngine<TemperatureData, TemperaturePrediction>? _predictionEngine;
    private bool _isLogging;
    private const string LogFilePath = "data_suhu.csv";
    private bool? _lastPredictedDanger;
    private string? _lastAutomaticCommand;
    private int _lastManualPwm = -1;

    public MainWindow()
    {
        InitializeComponent();
        Opened += MainWindow_Opened;
        Closing += MainWindow_Closing;
    }

    private void MainWindow_Opened(object? sender, EventArgs e)
    {
        cmbMode.SelectionChanged += CmbMode_SelectionChanged;
        sldPwm.ValueChanged += SldPwm_ValueChanged;
        UpdateManualControls();
        LoadPredictionModel();
        LoadAvailablePorts();
    }

    private void LoadPredictionModel()
    {
        string datasetPath = Path.Combine(AppContext.BaseDirectory, "temperature_data.csv");
        string modelPath = Path.Combine(AppContext.BaseDirectory, "TemperatureModel.zip");

        try
        {
            _predictionEngine = TemperatureModelService.LoadOrTrain(datasetPath, modelPath);
            AppendLog($"Model ML.NET siap: {modelPath}");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException
                                   or InvalidOperationException or ArgumentException)
        {
            lblStatus.Text = "Status: Gagal memuat model ML";
            lblStatus.Foreground = Brushes.Red;
            AppendLog($"[Error] Model ML.NET gagal dimuat/dilatih: {ex.Message}");
        }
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

            _lastAutomaticCommand = null;
            btnConnect.Content = "Disconnect";
            cmbPort.IsEnabled = false;
            btnRefresh.IsEnabled = false;
            lblStatus.Text = $"Status: Terhubung ({portName})";
            lblStatus.Foreground = Brushes.Green;
            AppendLog($"Terhubung ke {portName} (115200 bps) - menunggu data dari ESP32...");
            UpdateManualControls();
            SendAutomaticCommand();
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
            _lastAutomaticCommand = null;
            btnConnect.Content = "Connect";
            cmbPort.IsEnabled = true;
            btnRefresh.IsEnabled = true;
            lblStatus.Text = "Status: Terputus";
            lblStatus.Foreground = Brushes.Gray;
            UpdateManualControls();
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

            if (_predictionEngine is null)
            {
                lblStatus.Text = "Status: Model ML tidak tersedia";
                lblStatus.Foreground = Brushes.Red;
                AppendLog($"[Error] Prediksi dilewati karena model ML tidak tersedia: {data}");
                return;
            }

            TemperaturePrediction prediction = _predictionEngine.Predict(
                new TemperatureData { Temperature = (float)suhu });
            bool? isDanger =
                string.Equals(prediction.Prediction, "Danger", StringComparison.OrdinalIgnoreCase)
                || string.Equals(prediction.Prediction, "Bahaya", StringComparison.OrdinalIgnoreCase)
                    ? true
                    : string.Equals(prediction.Prediction, "Normal", StringComparison.OrdinalIgnoreCase)
                        ? false
                        : null;

            if (isDanger is null)
            {
                lblStatus.Text = $"Status: Label model tidak dikenal ({prediction.Prediction})";
                lblStatus.Foreground = Brushes.DarkOrange;
                AppendLog($"[Error] Label hasil prediksi tidak dikenal: {prediction.Prediction}");
                return;
            }

            _lastPredictedDanger = isDanger;
            string klasifikasi = isDanger.Value ? "Bahaya" : "Normal";

            lblStatus.Text = $"Status: {klasifikasi} ({data})";
            lblStatus.Foreground = klasifikasi == "Bahaya" ? Brushes.Red : Brushes.Green;

            AppendLog($"{data} [{klasifikasi}]");
            SendAutomaticCommand();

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
                       && double.IsFinite(suhu);
            }
        }

        // 2. Format Modul 12: "Suhu: 36.5" atau angka langsung "36.5"
        string numericPart = data.Replace("Suhu:", "", StringComparison.OrdinalIgnoreCase)
                                 .Replace("°C", "", StringComparison.OrdinalIgnoreCase)
                                 .Trim();

        return double.TryParse(numericPart, NumberStyles.Float, CultureInfo.InvariantCulture, out suhu)
               && double.IsFinite(suhu);
    }

    private void CmbMode_SelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        _lastAutomaticCommand = null;
        _lastManualPwm = -1;
        UpdateManualControls();
        SendAutomaticCommand();
    }

    private void UpdateManualControls()
    {
        bool manualEnabled = _serial.IsOpen && cmbMode.SelectedIndex == 1;
        btnFanOn.IsEnabled = manualEnabled;
        btnFanOff.IsEnabled = manualEnabled;
        sldPwm.IsEnabled = manualEnabled;
    }

    private void BtnFanOn_Click(object? sender, RoutedEventArgs e)
    {
        SendSerialCommand("FAN_ON");
    }

    private void BtnFanOff_Click(object? sender, RoutedEventArgs e)
    {
        SendSerialCommand("FAN_OFF");
    }

    private void SldPwm_ValueChanged(object? sender, Avalonia.Controls.Primitives.RangeBaseValueChangedEventArgs e)
    {
        int pwm = (int)Math.Round(e.NewValue);
        lblPwm.Text = pwm.ToString(CultureInfo.InvariantCulture);

        if (_serial.IsOpen && cmbMode.SelectedIndex == 1 && pwm != _lastManualPwm)
        {
            if (SendSerialCommand($"PWM:{pwm}"))
            {
                _lastManualPwm = pwm;
            }
        }
    }

    private void SendAutomaticCommand()
    {
        if (cmbMode.SelectedIndex != 0 || _lastPredictedDanger is null || !_serial.IsOpen)
        {
            return;
        }

        string command = _lastPredictedDanger.Value ? "ALARM" : "FAN_OFF";
        if (command != _lastAutomaticCommand && SendSerialCommand(command))
        {
            _lastAutomaticCommand = command;
        }
    }

    private bool SendSerialCommand(string command)
    {
        if (!_serial.IsOpen)
        {
            AppendLog($"[Peringatan] Perintah {command} tidak dikirim karena serial terputus.");
            return false;
        }

        try
        {
            _serial.WriteLine(command);
            AppendLog($"[TX] {command}");
            return true;
        }
        catch (Exception ex) when (ex is IOException or InvalidOperationException
                                   or UnauthorizedAccessException or TimeoutException)
        {
            AppendLog($"[Error] Gagal mengirim {command}: {ex.Message}");
            lblStatus.Text = "Status: Gagal mengirim perintah serial";
            lblStatus.Foreground = Brushes.Red;
            return false;
        }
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
