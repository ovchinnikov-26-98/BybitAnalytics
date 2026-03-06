namespace BybitAnalytics.Application.Analysis;

public sealed record DashboardRequest(
    string Symbol,
    string Interval,
    DateTimeOffset? StartTime,
    DateTimeOffset? EndTime);

