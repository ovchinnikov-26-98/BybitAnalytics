using Microsoft.ML.Data;

namespace BybitAnalytics.Application.ML.Models;

/// <summary>
/// Входные данные для ML модели предсказания успешности сигнала.
/// </summary>
public class SignalPredictionInput
{
    [LoadColumn(0)]
    public float TrendSlope { get; set; }

    [LoadColumn(1)]
    public float TrendRSquared { get; set; }

    [LoadColumn(2)]
    public float TrendAngleDegrees { get; set; }

    [LoadColumn(3)]
    public float TrendStrength { get; set; } // 0-4 (VeryWeak-VeryStrong)

    [LoadColumn(4)]
    public float TrendDirection { get; set; } // -2 to 2

    [LoadColumn(5)]
    public float ShortTermTrend { get; set; }

    [LoadColumn(6)]
    public float MediumTermTrend { get; set; }

    [LoadColumn(7)]
    public float LongTermTrend { get; set; }

    [LoadColumn(8)]
    public float Confidence { get; set; }

    [LoadColumn(9)]
    public float SignalLevel { get; set; } // 0-2 (Observation-Warning-Entry)

    [LoadColumn(10)]
    public float PriceChangePercent { get; set; }

    [LoadColumn(11)]
    public float VolumeChangePercent { get; set; }

    [LoadColumn(12)]
    public float AverageVolume { get; set; }

    [LoadColumn(13)]
    public float VolumeVolatility { get; set; }

    [LoadColumn(14)]
    public float PriceVolatility { get; set; }

    [LoadColumn(15)]
    public float VelocityBuy { get; set; }

    [LoadColumn(16)]
    public float VelocitySell { get; set; }

    [LoadColumn(17)]
    public float VelocityNet { get; set; }

    [LoadColumn(18)]
    public float LiquidityDrainCount { get; set; }

    [LoadColumn(19)]
    public float VolumeAnomalyCount { get; set; }

    [LoadColumn(20)]
    public float SMA20 { get; set; }

    [LoadColumn(21)]
    public float SMA50 { get; set; }

    [LoadColumn(22)]
    public float RSI { get; set; }

    [LoadColumn(23)]
    public float PricePosition { get; set; } // Position in 20-period range (0-1)

    [LoadColumn(24)]
    public float Label { get; set; } // 0 = неуспешный, 1 = успешный
}

