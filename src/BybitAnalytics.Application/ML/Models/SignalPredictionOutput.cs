using Microsoft.ML.Data;

namespace BybitAnalytics.Application.ML.Models;

/// <summary>
/// Выходные данные ML модели - предсказание успешности сигнала.
/// </summary>
public class SignalPredictionOutput
{
    [ColumnName("PredictedLabel")]
    public bool IsSuccessful { get; set; }

    [ColumnName("Probability")]
    public float Probability { get; set; }

    [ColumnName("Score")]
    public float Score { get; set; }
}

