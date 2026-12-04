using System.Threading;
using System.Threading.Tasks;
using FluentFTP;
using FluentFTP.Exceptions;

namespace StreamBim;

internal static class StreamBimFolderListing
{
    internal static async Task<FtpListItem[]> ReadAsync(IAsyncFtpClient client, string path, CancellationToken cancellationToken)
    {
        var items = await client.GetListing(path, cancellationToken);
        var reply = client.LastReply;
        // FluentFTP can return an empty array when the server rejects LIST or MLSD.
        if (items.Length == 0 && reply.Type is FtpResponseType.TransientNegativeCompletion or FtpResponseType.PermanentNegativeCompletion)
        {
            throw new FtpCommandException(reply.Code,
                "StreamBIM rejected the folder listing. Check folder access and try again.");
        }

        return items;
    }
}
