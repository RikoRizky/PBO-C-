using Microsoft.ML.Data;

namespace MonitorLatih;

public class TemperaturePrediction
{
    [ColumnName("PredictedLabel")]
    public string Prediction { get; set; } = string.Empty;
}
