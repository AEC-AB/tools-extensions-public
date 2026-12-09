using System;
using System.Net;

namespace ReLoadRevitLinkFrom.ACC;

/// <summary>
/// Thrown when an Autodesk Docs (ACC/BIM 360) request fails. The message is shown to the user.
/// </summary>
public class AccRequestException(string message, Exception? innerException = null) : Exception(message, innerException)
{
    /// <summary>
    /// Builds a user message for a failed request. <paramref name="what"/> names what was requested, for example "the folder".
    /// </summary>
    public static AccRequestException FromStatus(HttpStatusCode statusCode, string what, string check)
    {
        var code = (int)statusCode;
        var reason = statusCode switch
        {
            HttpStatusCode.Unauthorized => $"Autodesk Docs did not accept your sign-in (HTTP {code}). Sign in to Autodesk again and rerun the task.",
            HttpStatusCode.Forbidden => $"Your Autodesk account has no access to {what} (HTTP {code}). Ask the project admin for access, or {check}.",
            HttpStatusCode.NotFound => $"Autodesk Docs could not find {what} (HTTP {code}). {Capitalize(check)}.",
            HttpStatusCode.BadRequest => $"Autodesk Docs rejected the request for {what} (HTTP {code}). {Capitalize(check)}.",
            _ when code >= 500 => $"Autodesk Docs had a server error while reading {what} (HTTP {code}). Try again later.",
            _ => $"Autodesk Docs could not return {what} (HTTP {code}). {Capitalize(check)}.",
        };

        return new AccRequestException(reason);
    }

    private static string Capitalize(string text) => text.Length == 0 ? text : char.ToUpperInvariant(text[0]) + text.Substring(1);
}
