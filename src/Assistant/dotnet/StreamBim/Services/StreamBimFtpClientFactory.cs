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
            var client = new AsyncFtpClient();
            client.Config.RetryAttempts = 5;
            bool connected = false;
            try
            {
                await client.Connect(profile, cancellationToken);
                connected = true;
                return client;
            }
            catch (Exception exception) when (attempt < 2 && StreamBimExceptionHelper.IsTransientFtpFailure(exception))
            {
            }
            finally
            {
                if (!connected)
                    client.Dispose();
            }
            await Task.Delay(1000, cancellationToken);
        }
    }
}
