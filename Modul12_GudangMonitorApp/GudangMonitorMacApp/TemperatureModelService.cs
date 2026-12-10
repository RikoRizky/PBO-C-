using Microsoft.ML;

namespace GudangMonitorMacApp;

internal static class TemperatureModelService
{
    public static PredictionEngine<TemperatureData, TemperaturePrediction> LoadOrTrain(
        string datasetPath,
        string modelPath)
    {
        var mlContext = new MLContext(seed: 1);
        ITransformer model;

        if (File.Exists(modelPath))
        {
            model = mlContext.Model.Load(modelPath, out _);
        }
        else
        {
            if (!File.Exists(datasetPath))
            {
                throw new FileNotFoundException("Dataset suhu tidak ditemukan.", datasetPath);
            }

            var trainingData = mlContext.Data.LoadFromTextFile<TemperatureData>(
                path: datasetPath,
                hasHeader: true,
                separatorChar: ',');

            var pipeline = mlContext.Transforms.Conversion.MapValueToKey("Label")
                .Append(mlContext.Transforms.Concatenate("Features", "Temperature"))
                .Append(mlContext.MulticlassClassification.Trainers.SdcaMaximumEntropy())
                .Append(mlContext.Transforms.Conversion.MapKeyToValue("PredictedLabel"));

            model = pipeline.Fit(trainingData);
            mlContext.Model.Save(model, trainingData.Schema, modelPath);
        }

        return mlContext.Model.CreatePredictionEngine<TemperatureData, TemperaturePrediction>(model);
    }
}
