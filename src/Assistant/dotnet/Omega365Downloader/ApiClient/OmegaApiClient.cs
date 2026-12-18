using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Omega365Downloader.ApiClient
{
    public class AuthHandler : DelegatingHandler
    {
        private readonly string _apiKey;

        public AuthHandler(string apiKey) : base(new HttpClientHandler())
        {
            _apiKey = apiKey;
        }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            request.Headers.Add("ApiKey", _apiKey);
            return base.SendAsync(request, cancellationToken);
        }
    }

    public class OmegaApiClient : IDisposable
    {
        private readonly HttpClient _httpClient;
        private readonly string _baseUrl;
        private bool _disposed;

        public OmegaFileService Files { get; }
        public OmegaSearchService Search { get; }

        public OmegaApiClient(string companyName, string apiKey)
        {
            _baseUrl = $"https://{companyName}.omega365.com/nt";
            _httpClient = new HttpClient(new AuthHandler(apiKey));

            Files = new OmegaFileService(this);
            Search = new OmegaSearchService(this);
        }

        internal async Task<T?> ExecuteDataRequestAsync<T>(object payload, CancellationToken cancellationToken = default)
        {
            var url = $"{_baseUrl}/api/data";
            var response = await _httpClient.PostAsJsonAsync(url, payload, cancellationToken);
            response.EnsureSuccessStatusCode();

            return await response.Content.ReadFromJsonAsync<T>(cancellationToken: cancellationToken);
        }

        internal async Task<HttpResponseMessage> SendRequestAsync(HttpRequestMessage request, CancellationToken cancellationToken = default)
        {
            return await _httpClient.SendAsync(request, cancellationToken);
        }

        internal string GetBaseUrl() => _baseUrl;

        public void Dispose()
        {
            if (!_disposed)
            {
                _httpClient.Dispose();
                _disposed = true;
            }
        }
    }
}