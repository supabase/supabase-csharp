using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Postgrest.Tests.Models;
using Supabase.Postgrest;
using Supabase.Postgrest.Responses;

namespace Postgrest.Tests.Responses;

/// <summary>
///     A <c>ModeledResponse</c> built by hand, as a unit test does to fake what a table returns, reads its
///     models from the content even though no request was ever sent.
/// </summary>
[TestClass]
[TestCategory("Unit")]
public class ModeledResponseTests
{
    [TestMethod]
    [DataRow("[{\"username\":\"fake\"}]")]
    [DataRow("{\"username\":\"fake\"}")]
    public void ModeledResponse_ShouldReadTheModels_GivenContentWithoutARequest(string content)
    {
        var response = new ModeledResponse<User>(new BaseResponse(new ClientOptions(), null, content), Client.SerializerSettings());

        response.Model!.Username.Should().Be("fake", "a test fakes a response this way, with no request behind it");
    }
}
