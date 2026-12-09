using System.Net;
using System.Text;
using FluentFTP;

namespace StreamBim;

internal static class StreamBimFtpClientFactory
{
    internal static async Task<AsyncFtpClient> CreateAndConnectClientAsync(UserCredentials credentials, CancellationToken cancellationToken)
    {
        var profile = new FtpProfile
        {
            Host = "ftp.streambim.com",
            Encoding = Encoding.UTF8,
            Encryption = FtpEncryptionMode.Explicit,
            Protocols = System.Security.Authentication.SslProtocols.Tls12,
            Credentials = new NetworkCredential(credentials.UserName, credentials.Password),
        };

        for (var attempt = 0; ; attempt++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            AsyncFtpClient? pendingClient = new();
            try
            {
                pendingClient.Config.RetryAttempts = 5;
                await pendingClient.Connect(profile, cancellationToken);
                // The caller owns the connected client.
                var client = pendingClient;
                pendingClient = null;
                return client;
            }
            catch (Exception exception) when (attempt < 2 && StreamBimExceptionHelper.IsTransientFtpFailure(exception))
            {
            }
            finally
            {
                pendingClient?.Dispose();
            }
            await Task.Delay(1000, cancellationToken);
        }
    }
}
