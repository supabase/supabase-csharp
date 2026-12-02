using System;
using System.Net;
using System.Threading;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using Postgrest.Tests.Models;
using Postgrest.Tests.Support;
using Supabase.Postgrest.Exceptions;

namespace Postgrest.Tests.AccessToken;

/// <summary>
///     Renewal of a rejected access token against the local stack: when PostgREST answers <c>401</c> to a token from a
///     callback, the callback is asked again and the request succeeds with the new token, and a token that stays invalid
///     ends with the server's 401 after the request's retries are spent.
/// </summary>
[TestClass]
[TestCategory("E2E")]
public class RenewAccessTokenTests
{
    private const string InvalidToken = "not-a-jwt";
    private const int MaxAttempts = 4;

    [TestMethod]
    public async Task Get_ShouldReturnRows_GivenTheRenewedTokenIsValid()
    {
        var retrieveAccessToken = Substitute.For<Func<CancellationToken, Task<string?>>>();
        retrieveAccessToken(Arg.Any<CancellationToken>()).Returns(InvalidToken, LocalStack.AnonKey);
        var response = await LocalStack.Client().WithAccessToken(retrieveAccessToken).Table<User>().Get();
        response.Models.Should().NotBeEmpty("PostgREST rejects the first token and accepts the renewed one");
    }

    [TestMethod]
    public async Task Get_ShouldThrowUnauthorized_GivenTheTokenStaysInvalid()
    {
        var retrieveAccessToken = Substitute.For<Func<CancellationToken, Task<string?>>>();
        retrieveAccessToken(Arg.Any<CancellationToken>()).Returns(InvalidToken);
        var act = () => LocalStack.Client().WithAccessToken(retrieveAccessToken).Table<User>().Get();
        (await act.Should().ThrowAsync<PostgrestException>()).Which.StatusCode.Should().Be((int) HttpStatusCode.Unauthorized);
        await retrieveAccessToken.Received(MaxAttempts).Invoke(Arg.Any<CancellationToken>());
    }
}
