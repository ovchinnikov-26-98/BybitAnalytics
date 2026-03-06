using System.Net.Http;
using BybitAnalytics.Application.Configuration;
using Microsoft.Extensions.Options;

namespace BybitAnalytics.Infrastructure.Http;

public sealed class SymbolHttpClientFactory : ISymbolHttpClientFactory
{
    private readonly IHttpClientFactory _httpClientFactory;

    public SymbolHttpClientFactory(IHttpClientFactory httpClientFactory, IOptions<TokenSelectionOptions> options)
    {
        _httpClientFactory = httpClientFactory;
    }

    public HttpClient CreateClient()
    {
        var client = _httpClientFactory.CreateClient("BybitSymbols");
        return client;
    }
}

