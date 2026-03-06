using System.Net.Http;

namespace BybitAnalytics.Infrastructure.Http;

public interface ISymbolHttpClientFactory
{
    HttpClient CreateClient();
}

