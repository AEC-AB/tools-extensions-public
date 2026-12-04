using System.IO;
using System.Net.Sockets;
using System.Runtime.Versioning;
using FluentFTP;
using FluentFTP.Exceptions;

namespace StreamBim;

[SupportedOSPlatform("windows")]
internal sealed class StreamBimBrowseConnection : IDisposable
{
    private AsyncFtpClient? _client;
    private string? _applicationName;
    private bool _disposed;

    internal async Task<T> ReadAsync<T>(string applicationName, Func<AsyncFtpClient, Task<T>> read, CancellationToken cancellationToken)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        bool retry = _applicationName == applicationName && _client?.IsConnected == true;
        if (!retry)
            ResetConnection();

        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (_client is null)
            {
                var credentials = StreamBimCredentialProvider.TryGetUserCredentials(applicationName)
                    ?? throw new InvalidOperationException("StreamBIM credentials were not found.");
                _client = await StreamBimFtpClientFactory.CreateAndConnectClientAsync(credentials, cancellationToken);
                _applicationName = applicationName;
            }

            bool completed = false;
            try
            {
                var result = await read(_client);
                completed = true;
                return result;
            }
            catch (FtpMissingSocketException) when (retry) { }
            catch (FtpCommandException exception) when (retry && exception.CompletionCode is "421" or "425" or "426") { }
            catch (IOException) when (retry) { }
            catch (SocketException) when (retry) { }
            catch (TimeoutException) when (retry) { }
            finally
            {
                if (!completed)
                    ResetConnection();
            }

            retry = false;
        }
    }

    public void Dispose()
    {
        _disposed = true;
        ResetConnection();
    }

    private void ResetConnection()
    {
        _client?.Dispose();
        _client = null;
        _applicationName = null;
    }
}
