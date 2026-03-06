namespace BybitAnalytics.Application.Contracts;

public sealed record RawCandleSlice(
    DateTimeOffset OpenTime,
    DateTimeOffset CloseTime,
    decimal Open,
    decimal High,
    decimal Low,
    decimal Close,
    decimal Volume,
    decimal Turnover);

