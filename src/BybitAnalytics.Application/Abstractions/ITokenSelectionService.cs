namespace BybitAnalytics.Application.Abstractions;

public interface ITokenSelectionService
{
    Task<IReadOnlyList<string>> GetTopSymbolsAsync(CancellationToken cancellationToken);
}

