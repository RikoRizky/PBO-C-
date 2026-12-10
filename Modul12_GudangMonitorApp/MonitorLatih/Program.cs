using Microsoft.ML;
using MonitorLatih;

var context = new MLContext(seed: 1);

string datasetPath = Path.Combine(AppContext.BaseDirectory, "temperature_data.csv");
if (!File.Exists(datasetPath))
{
    datasetPath = "temperature_data.csv";
}

Console.WriteLine($"Memuat dataset: {datasetPath}");
var data = context.Data.LoadFromTextFile<TemperatureData>(
    path: datasetPath,
    hasHeader: true,
    separatorChar: ',');

// Pipeline training sesuai Modul Bab 13
var pipeline = context.Transforms.Conversion.MapValueToKey("Label")
    .Append(context.Transforms.Concatenate("Features", "Temperature"))
    .Append(context.MulticlassClassification.Trainers.SdcaMaximumEntropy())
    .Append(context.Transforms.Conversion.MapKeyToValue("PredictedLabel"));

Console.WriteLine("Melatih model ML.NET (SdcaMaximumEntropy)...");
var model = pipeline.Fit(data);

string modelPath = Path.Combine(AppContext.BaseDirectory, "TemperatureModel.zip");
context.Model.Save(model, data.Schema, modelPath);
Console.WriteLine($"Model berhasil disimpan ke: {modelPath}");

// Uji prediksi cepat
var predEngine = context.Model.CreatePredictionEngine<TemperatureData, TemperaturePrediction>(model);
foreach (float testTemp in new[] { 25.0f, 30.6f, 36.5f, 50.0f })
{
    var result = predEngine.Predict(new TemperatureData { Temperature = testTemp });
    Console.WriteLine($"Uji suhu {testTemp:F1}°C -> Prediksi: {result.Prediction}");
}
