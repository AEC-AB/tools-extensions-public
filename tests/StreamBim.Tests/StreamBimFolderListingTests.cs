using FluentFTP;
using FluentFTP.Exceptions;
using NSubstitute;
using Xunit;

namespace StreamBim.Tests;

public class StreamBimFolderListingTests
{
    [Theory]
    [InlineData("550")]
    [InlineData("426")]
    public async Task RejectedListingReportsTheServerCodeAndAllowsAnotherRead(string code)
    {
        using var cancellation = new CancellationTokenSource();
        using var client = Substitute.For<IAsyncFtpClient>();
        const string path = "/project";
        var files = new[] { new FtpListItem() };
        client.GetListing(path, cancellation.Token).Returns(
            Task.FromResult(Array.Empty<FtpListItem>()), Task.FromResult(files));
        client.LastReply.Returns(new FtpReply { Code = code }, new FtpReply { Code = "226" });

        var error = await Assert.ThrowsAsync<FtpCommandException>(() =>
            StreamBimFolderListing.ReadAsync(client, path, cancellation.Token));
        Assert.Equal(code, error.CompletionCode);
        Assert.Contains("Check folder access", error.Message);
        await client.Received(1).GetListing(path, cancellation.Token);

        Assert.Same(files, await StreamBimFolderListing.ReadAsync(client, path, cancellation.Token));
        await client.Received(2).GetListing(path, cancellation.Token);
    }

    [Fact]
    public async Task SuccessfulEmptyListingReturnsWithoutAnotherRequest()
    {
        using var cancellation = new CancellationTokenSource();
        using var client = Substitute.For<IAsyncFtpClient>();
        client.GetListing("/", cancellation.Token).Returns(Array.Empty<FtpListItem>());
        client.LastReply.Returns(new FtpReply { Code = "226" });

        Assert.Empty(await StreamBimFolderListing.ReadAsync(client, "/", cancellation.Token));
        await client.Received(1).GetListing("/", cancellation.Token);
    }
}
