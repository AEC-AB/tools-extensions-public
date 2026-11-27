using System;
using CW.Assistant.Extensions;

namespace ReLoadRevitLinkFrom.ACC;

public static class RequestResultExtensions
{
    public static T GetResult<T>(this RequestResult<T> response, string what, string check)
    {
        if ((int)response.StatusCode > 299)
            throw AccRequestException.FromStatus(response.StatusCode, what, check);

        return response.Result ?? throw new AccRequestException($"Autodesk Docs returned an empty response for {what}. Try again later.");
    }
}
