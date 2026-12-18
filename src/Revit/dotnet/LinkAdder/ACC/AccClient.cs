using CW.Assistant.Extensions;
using LinkAdder.ACC.GetFileMetaData;

namespace LinkAdder.ACC;

public class AccClient(IExtensionHttpClient client)
{
    private void ThrowIfError<T>(RequestResult<T> response)
    {
        if ((int)response.StatusCode > 299)
            throw new Exception(response.ReasonPhrase);
    }

    public GetFileMetaDataResponse? GetFileMetaData(string projectId, string itemId)
    {
        var response = client.GetAsJson<GetFileMetaDataResponse>($"data/v1/projects/{projectId}/items/{itemId}");
        ThrowIfError(response);
        return response.Result;
    }
}