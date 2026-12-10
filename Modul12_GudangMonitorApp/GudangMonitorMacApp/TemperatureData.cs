using Microsoft.ML.Data;

namespace GudangMonitorMacApp;

public class TemperatureData
{
    [LoadColumn(0)]
    public float Temperature { get; set; }

    [LoadColumn(1)]
    public string Label { get; set; } = string.Empty;
}

public class TemperaturePrediction
{
    [ColumnName("PredictedLabel")]
    public string Prediction { get; set; } = string.Empty;
}
