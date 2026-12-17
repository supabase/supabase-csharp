using System;
using System.Net;
using Microsoft.IdentityModel.Tokens;

namespace Supabase.AspNetCore.Authentication;

internal sealed class AuthServerRejectedTokenException : SecurityTokenValidationException
{
    internal AuthServerRejectedTokenException(HttpStatusCode statusCode)
        : base($"The project's Auth server answered {(int) statusCode} when asked to verify the token.") =>
        this.StatusCode = statusCode;

    internal AuthServerRejectedTokenException(Exception unreachable)
        : base("The project's Auth server could not be reached to verify the token.", unreachable)
    {
    }

    internal HttpStatusCode? StatusCode { get; }
}
