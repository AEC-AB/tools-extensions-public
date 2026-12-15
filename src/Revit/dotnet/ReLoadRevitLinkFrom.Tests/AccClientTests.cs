using System.Net;
using System.Net.Http;
using System.Text;
using CW.Assistant.Extensions;
using ReLoadRevitLinkFrom.ACC;
using Xunit;

using Headers = System.Collections.Generic.IEnumerable<System.Collections.Generic.KeyValuePair<string, System.Collections.Generic.IEnumerable<string>>>;

namespace ReLoadRevitLinkFrom.Tests;

public class AccClientTests
{
    private const string FirstUrl = "data/v1/projects/b.p/folders/urn%3Af/contents";
    private const string Base = "https://developer.api.autodesk.com/data/v1/projects/b.p/folders/urn%3Af/contents";

    private static string Page(string? next, params (string Type, string Id, string Name, Guid? ModelGuid)[] items)
    {
        var data = string.Join(",", items.Select(x =>
            $$$"""{"type":"{{{x.Type}}}","id":"{{{x.Id}}}","attributes":{"name":"{{{x.Name}}}","displayName":"{{{x.Name}}}"}}"""));
        var included = string.Join(",", items.Where(x => x.ModelGuid is not null).Select(x =>
            "{\"type\":\"versions\",\"id\":\"" + x.Id + "?v=1\",\"attributes\":{\"name\":\"" + x.Name + "\",\"displayName\":\"" + x.Name + "\",\"extension\":{\"type\":\"versions:autodesk.bim360:C4RModel\",\"version\":\"1.0\",\"data\":{\"modelGuid\":\"" + x.ModelGuid + "\"}}}}"));
        var nextLink = next is null ? "" : $$""","next":{"href":"{{next}}"}""";
        return $$"""{"jsonapi":{"version":"1.0"},"links":{"self":{"href":"x"}{{nextLink}}},"data":[{{data}}],"included":[{{included}}]}""";
    }

    [Fact]
    public void GetFolderContents_follows_next_links_and_merges_all_pages()
    {
        var guid1 = Guid.NewGuid();
        var guid2 = Guid.NewGuid();
        var http = new FakeHttpClient(request => request.RequestUri!.OriginalString switch
        {
            FirstUrl => Ok(Page($"{Base}?page%5Bnumber%5D=1", ("items", "i1", "A.rvt", guid1))),
            $"{Base}?page%5Bnumber%5D=1" => Ok(Page($"{Base}?page%5Bnumber%5D=2", ("folders", "f2", "Sub", null))),
            $"{Base}?page%5Bnumber%5D=2" => Ok(Page(null, ("items", "i2", "B.rvt", guid2))),
            var url => throw new InvalidOperationException($"Unexpected request {url}"),
        });

        var result = new AccClient(http).GetFolderContents("b.p", "urn:f");

        Assert.Equal(3, http.Requests.Count);
        Assert.Equal(["A.rvt", "Sub", "B.rvt"], result.Data.Select(x => x.Attributes.Name));
        Assert.Equal([guid1, guid2], result.Included!.Select(x => x.Attributes.Extension.Data.ModelGuid!.Value));
    }

    [Fact]
    public void GetFolderContents_reads_one_page_when_there_is_no_next_link()
    {
        var http = new FakeHttpClient(_ => Ok(Page(null, ("items", "i1", "A.rvt", Guid.NewGuid()))));

        var result = new AccClient(http).GetFolderContents("b.p", "urn:f");

        Assert.Equal([FirstUrl], http.Requests);
        Assert.Single(result.Data);
    }

    [Fact]
    public void GetFolderContents_stops_when_a_next_link_repeats()
    {
        var http = new FakeHttpClient(_ => Ok(Page($"{Base}?page%5Bnumber%5D=1")));

        var e = Assert.Throws<AccRequestException>(() => new AccClient(http).GetFolderContents("b.p", "urn:f"));

        Assert.Contains("kept returning more pages", e.Message);
        Assert.Equal(2, http.Requests.Count);
    }

    [Fact]
    public void GetFolderContents_fails_when_a_later_page_fails()
    {
        var calls = 0;
        var http = new FakeHttpClient(_ => calls++ == 0
            ? Ok(Page($"{Base}?page%5Bnumber%5D=1"))
            : new HttpResponseMessage(HttpStatusCode.Forbidden));

        var e = Assert.Throws<AccRequestException>(() => new AccClient(http).GetFolderContents("b.p", "urn:f"));

        Assert.Contains("HTTP 403", e.Message);
    }

    [Theory]
    [InlineData("http://developer.api.autodesk.com/data/v1/x")]
    [InlineData("https://example.com/data/v1/x")]
    [InlineData("https://autodesk.com.example.com/data/v1/x")]
    public void GetFolderContents_does_not_follow_next_links_outside_autodesk(string next)
    {
        var http = new FakeHttpClient(_ => Ok(Page(next)));

        var e = Assert.Throws<AccRequestException>(() => new AccClient(http).GetFolderContents("b.p", "urn:f"));

        Assert.Contains("unexpected format", e.Message);
        Assert.Single(http.Requests);
    }

    [Fact]
    public void GetFolderContents_stops_paging_when_cancelled()
    {
        using var cts = new CancellationTokenSource();
        var http = new FakeHttpClient(_ =>
        {
            cts.Cancel();
            return Ok(Page($"{Base}?page%5Bnumber%5D=1"));
        });

        Assert.Throws<OperationCanceledException>(() => new AccClient(http).GetFolderContents("b.p", "urn:f", cts.Token));
        Assert.Single(http.Requests);
    }

    [Fact]
    public void GetFolderContents_reports_a_timeout_as_a_failure()
    {
        var http = new FakeHttpClient(_ => throw new TaskCanceledException("timeout"));

        var e = Assert.Throws<AccRequestException>(() => new AccClient(http).GetFolderContents("b.p", "urn:f", CancellationToken.None));

        Assert.Contains("did not respond in time", e.Message);
    }

    [Fact]
    public void GetFolderContents_lets_a_user_cancel_through()
    {
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        var http = new FakeHttpClient(_ => throw new TaskCanceledException("cancelled"));

        Assert.Throws<TaskCanceledException>(() => new AccClient(http).GetFolderContents("b.p", "urn:f", cts.Token));
    }

    [Fact]
    public void GetTopFolders_reports_a_timeout_as_a_failure()
    {
        var http = new FakeHttpClient(_ => throw new TaskCanceledException("timeout"));

        var e = Assert.Throws<AccRequestException>(() => new AccClient(http).GetTopFolders("b.h", "b.p", CancellationToken.None));

        Assert.Contains("did not respond in time", e.Message);
    }

    [Fact]
    public void GetFolderContents_cancels_a_slow_request_right_away()
    {
        using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(100));
        var http = new FakeHttpClient(async (_, token) =>
        {
            await Task.Delay(TimeSpan.FromMinutes(5), token);
            return Ok(Page(null));
        });
        var watch = System.Diagnostics.Stopwatch.StartNew();

        Assert.ThrowsAny<OperationCanceledException>(() => new AccClient(http).GetFolderContents("b.p", "urn:f", cts.Token));

        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(30), $"Cancel took {watch.Elapsed}.");
    }

    [Fact]
    public void GetTopFolders_cancels_a_slow_request_right_away()
    {
        using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(100));
        var http = new FakeHttpClient(async (_, token) =>
        {
            await Task.Delay(TimeSpan.FromMinutes(5), token);
            return Ok("{}");
        });
        var watch = System.Diagnostics.Stopwatch.StartNew();

        Assert.ThrowsAny<OperationCanceledException>(() => new AccClient(http).GetTopFolders("b.h", "b.p", cts.Token));

        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(30), $"Cancel took {watch.Elapsed}.");
    }

    [Fact]
    public void GetFolderContents_disposes_the_response_when_reading_the_body_fails()
    {
        var response = new TrackingResponse { Content = new FailingContent() };
        var http = new FakeHttpClient(_ => response);

        var e = Assert.Throws<AccRequestException>(() => new AccClient(http).GetFolderContents("b.p", "urn:f"));

        Assert.Contains("Could not reach Autodesk Docs", e.Message);
        Assert.True(response.Disposed);
    }

    private sealed class TrackingResponse() : HttpResponseMessage(HttpStatusCode.OK)
    {
        public bool Disposed { get; private set; }

        protected override void Dispose(bool disposing)
        {
            Disposed = true;
            base.Dispose(disposing);
        }
    }

    /// <summary>Simulates a connection that drops while the body is being read.</summary>
    private sealed class FailingContent : HttpContent
    {
        protected override Task SerializeToStreamAsync(Stream stream, System.Net.TransportContext? context) =>
            Task.FromException(new HttpRequestException("connection dropped"));

        protected override bool TryComputeLength(out long length)
        {
            length = 0;
            return false;
        }
    }

    private static HttpResponseMessage Ok(string json) =>
        new(HttpStatusCode.OK) { Content = new StringContent(json, Encoding.UTF8, "application/json") };

    /// <summary>
    /// Stands in for the host's Autodesk HTTP client. Only the members AccClient uses are implemented.
    /// The async handler gets the request's cancellation token, so a test can simulate a slow request.
    /// </summary>
    private sealed class FakeHttpClient(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> handler) : IExtensionHttpClient
    {
        public FakeHttpClient(Func<HttpRequestMessage, HttpResponseMessage> handler)
            : this((request, _) => Task.FromResult(handler(request)))
        {
        }

        public List<string> Requests { get; } = [];

        public Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken = default)
        {
            Requests.Add(request.RequestUri!.OriginalString);
            return handler(request, cancellationToken);
        }

        public async Task<RequestResult<TResult>> GetAsJsonAsync<TResult>(string url, CancellationToken cancellationToken = default)
        {
            Requests.Add(url);
            using var request = new HttpRequestMessage(HttpMethod.Get, url);
            (await handler(request, cancellationToken)).Dispose();
            throw new NotSupportedException("The fake only supports GetAsJsonAsync handlers that throw.");
        }

        public HttpResponseMessage Send(HttpRequestMessage request) => throw new NotSupportedException();
        public RequestResult<TResult> GetAsJson<TResult>(string url) => throw new NotSupportedException();

        public void AddHeader(string key, string value) => throw new NotSupportedException();
        public void RemoveHeader(string key) => throw new NotSupportedException();
        public HttpStatusCode Delete(string url) => throw new NotSupportedException();
        public HttpStatusCode Delete(string url, Headers headers) => throw new NotSupportedException();
        public Task<HttpStatusCode> DeleteAsync(string url, Headers headers, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<HttpStatusCode> DeleteAsync(string url, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public RequestResult<TResult> GetAsJson<TResult>(string url, Headers headers) => throw new NotSupportedException();
        public Task<RequestResult<TResult>> GetAsJsonAsync<TResult>(string url, Headers headers, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public RequestResult<TResult> PostAsJson<TResult>(string url, HttpContent content) => throw new NotSupportedException();
        public RequestResult<TResult> PostAsJson<TResult>(string url, object body) => throw new NotSupportedException();
        public RequestResult<TResult> PostAsJson<TResult>(string url, object body, Headers headers) => throw new NotSupportedException();
        public Task<RequestResult<TResult>> PostAsJsonAsync<TResult>(string url, HttpContent content, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<RequestResult<TResult>> PostAsJsonAsync<TResult>(string url, object body, Headers headers, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<RequestResult<TResult>> PostAsJsonAsync<TResult>(string url, object body, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public HttpStatusCode Put(string url, HttpContent content) => throw new NotSupportedException();
        public HttpStatusCode Put(string url, object body) => throw new NotSupportedException();
        public HttpStatusCode Put(string url, object body, Headers headers) => throw new NotSupportedException();
        public Task<HttpStatusCode> PutAsync(string url, HttpContent content, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<HttpStatusCode> PutAsync(string url, object body, Headers headers, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<HttpStatusCode> PutAsync(string url, object body, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public RequestResult<TResult> SendAsJson<TResult>(HttpRequestMessage request) => throw new NotSupportedException();
        public Task<RequestResult<TResult>> SendAsJsonAsync<TResult>(HttpRequestMessage request, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }
}
