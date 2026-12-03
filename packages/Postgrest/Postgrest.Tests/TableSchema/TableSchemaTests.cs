using System;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Postgrest.Tests.Models;
using Postgrest.Tests.Support;
using static Supabase.Postgrest.Constants;

namespace Postgrest.Tests.TableSchema;

/// <summary>
///     A model whose <c>[Table]</c> names a schema, read and written against a live PostgREST from a client whose
///     schema is <c>public</c>. Each test writes a user of its own to <c>personal.users</c> and removes it.
/// </summary>
[TestClass]
[TestCategory("E2E")]
public class TableSchemaTests
{
    private string username = null!;

    [TestInitialize]
    public async Task InsertAPersonalUser()
    {
        this.username = $"schema-{Guid.NewGuid():N}";
        await LocalStack.Client().Table<PersonalUser>().Insert(new PersonalUser { Username = this.username, Status = "ONLINE" });
    }

    [TestCleanup]
    public Task DeleteThePersonalUser() =>
        LocalStack.Client().Table<PersonalUser>().Filter("username", Operator.Equals, this.username).Delete();

    [TestMethod]
    public async Task Insert_ShouldWriteToTheSchemaOfTheTable() =>
        (await LocalStack.Client().Table<User>().Filter("username", Operator.Equals, this.username).Get()).Models
        .Should().BeEmpty("the row went to personal.users, not to public.users");

    [TestMethod]
    public async Task Get_ShouldReadFromTheSchemaOfTheTable() =>
        (await LocalStack.Client().Table<PersonalUser>().Filter("username", Operator.Equals, this.username).Single())!
        .Status.Should().Be("ONLINE");

    [TestMethod]
    public async Task Update_ShouldWriteToTheSchemaOfTheTable_GivenAModelReadFromIt()
    {
        var user = await LocalStack.Client().Table<PersonalUser>().Filter("username", Operator.Equals, this.username).Single();
        user!.Status = "OFFLINE";
        await user.Update<PersonalUser>();
        (await LocalStack.Client().Table<PersonalUser>().Filter("username", Operator.Equals, this.username).Single())!
            .Status.Should().Be("OFFLINE");
    }

    [TestMethod]
    public async Task Get_ShouldReadFromTheClientSchema_GivenAClientDerivedForAnotherSchema() =>
        (await LocalStack.Client().WithSchema("public").Table<PersonalUser>()
            .Filter("username", Operator.Equals, this.username).Get()).Models
        .Should().BeEmpty("a schema chosen with WithSchema wins over the schema of the table");
}
