using System.Net;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Postgrest.Tests.Models;
using Postgrest.Tests.Support;
using Supabase.Postgrest;
using Supabase.Postgrest.Exceptions;
using static Supabase.Postgrest.Constants;

namespace Postgrest.Tests.WithSchema;

/// <summary>
///     A client derived with <see cref="Client.WithSchema" /> against the local stack: its table queries and function
///     calls resolve in the selected schema, the client it came from keeps its own schema, and a schema the API does
///     not expose is rejected.
/// </summary>
[TestClass]
[TestCategory("E2E")]
public class WithSchemaTests
{
    private const string PersonalSchema = "personal";
    private const string PersonalOnlyUser = "leroyjenkins";

    [TestMethod]
    public async Task Get_ShouldReadRowsOfTheSelectedSchema()
    {
        var response = await LocalStack.Client().WithSchema(PersonalSchema).Table<User>().Filter(x => x.Username!, Operator.Equals, PersonalOnlyUser).Get();
        response.Models.Should().ContainSingle("leroyjenkins exists only in the personal schema").Which.Username.Should().Be(PersonalOnlyUser);
    }

    [TestMethod]
    public async Task Rpc_ShouldCallTheFunctionOfTheSelectedSchema()
    {
        var status = await LocalStack.Client().WithSchema(PersonalSchema).Rpc<string>("get_status", new { name_param = PersonalOnlyUser });
        status.Should().Be("OFFLINE", "personal.get_status reads personal.users, where leroyjenkins is OFFLINE");
    }

    [TestMethod]
    public async Task Get_ShouldKeepTheOriginalSchema_GivenAClientWasDerivedFromIt()
    {
        var client = LocalStack.Client();
        client.WithSchema(PersonalSchema);
        var response = await client.Table<User>().Filter(x => x.Username!, Operator.Equals, PersonalOnlyUser).Get();
        response.Models.Should().BeEmpty("the original client still reads the public schema, which has no leroyjenkins");
    }

    [TestMethod]
    public async Task Get_ShouldThrowInvalidSchema_GivenTheSchemaIsNotExposed()
    {
        var act = () => LocalStack.Client().WithSchema("not_exposed").Table<User>().Get();
        var failure = (await act.Should().ThrowAsync<PostgrestException>()).Which;
        failure.StatusCode.Should().Be((int) HttpStatusCode.NotAcceptable);
        failure.Reason.Should().Be(FailureHint.Reason.InvalidSchema, "PostgREST answers a schema outside db-schemas with PGRST106");
    }
}
