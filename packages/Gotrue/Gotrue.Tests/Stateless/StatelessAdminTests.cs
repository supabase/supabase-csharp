#region

using System.Collections.Generic;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Supabase.Gotrue;
using Supabase.Gotrue.Exceptions;
using static Gotrue.Tests.TestUtils;
using static Supabase.Gotrue.Constants;

#endregion

namespace Gotrue.Tests.Stateless;

/// <summary>
///     End-to-end service-role administration through the stateless client against the live stack: inviting,
///     creating, listing, reading, updating and deleting users with an explicit service-role key per call.
/// </summary>
[TestClass]
[TestCategory("E2E")]
public class StatelessAdminTests : StatelessFixture
{
    [TestMethod]
    public async Task InviteUserByEmail_ShouldSucceed() => (await this.Client.InviteUserByEmail(RandomEmail(), ServiceRoleKey, Options)).Should().BeTrue();

    [TestMethod]
    public async Task DeleteUser_ShouldRemoveTheUser()
    {
        var session = (await this.Client.SignUp(RandomEmail(), Password, Options))!;
        await this.Client.DeleteUserAsync(session.User!.Id!, ServiceRoleKey, Options);
        await FluentActions.Awaiting(() => this.Client.GetUserByIdAsync(ServiceRoleKey, Options, session.User.Id!))
            .Should().ThrowAsync<GotrueException>("a deleted user is no longer found");
    }

    [TestMethod]
    public async Task ListUsers_ShouldReturnRegisteredUsers() => (await this.Client.ListUsersAsync(ServiceRoleKey, Options))!.Users.Should().NotBeEmpty();

    [TestMethod]
    public async Task ListUsers_ShouldReturnDistinctPages_GivenPagination()
    {
        var page1 = (await this.Client.ListUsersAsync(ServiceRoleKey, Options, page: 1, perPage: 1))!;
        var page2 = (await this.Client.ListUsersAsync(ServiceRoleKey, Options, page: 2, perPage: 1))!;
        page1.Users.Should().ContainSingle();
        page2.Users.Should().ContainSingle();
        page1.Users[0].Id.Should().NotBe(page2.Users[0].Id);
    }

    [TestMethod]
    public async Task ListUsers_ShouldOrderResults_GivenSortOrder()
    {
        var descending = (await this.Client.ListUsersAsync(ServiceRoleKey, Options, sortBy: "created_at", sortOrder: SortOrder.Descending))!;
        var ascending = (await this.Client.ListUsersAsync(ServiceRoleKey, Options, sortBy: "created_at", sortOrder: SortOrder.Ascending))!;
        descending.Users[0].Id.Should().NotBe(ascending.Users[0].Id);
    }

    [TestMethod]
    public async Task ListUsers_ShouldMatchOnlyTheFilteredDomain_GivenEmailFilter()
    {
        var domain = $"{RandomString(12).ToLowerInvariant()}.test";
        var session = (await this.Client.SignUp($"{RandomString(12)}@{domain}", Password, Options))!;
        try
        {
            var matched = (await this.Client.ListUsersAsync(ServiceRoleKey, Options, $"@{domain}"))!;
            var unmatched = (await this.Client.ListUsersAsync(ServiceRoleKey, Options, $"@other-{domain}"))!;
            matched.Users.Should().ContainSingle().Which.Id.Should().Be(session.User!.Id);
            unmatched.Users.Should().BeEmpty();
        }
        finally
        {
            await this.Client.DeleteUserAsync(session.User!.Id!, ServiceRoleKey, Options);
        }
    }

    [TestMethod]
    public async Task GetUserById_ShouldReturnMatchingUser()
    {
        var listed = (await this.Client.ListUsersAsync(ServiceRoleKey, Options, page: 1, perPage: 1))!.Users[0];
        var byId = (await this.Client.GetUserByIdAsync(ServiceRoleKey, Options, listed.Id!))!;
        byId.Id.Should().Be(listed.Id);
        byId.Email.Should().Be(listed.Email);
    }

    [TestMethod]
    public async Task CreateUser_ShouldCreateUsersWithAndWithoutAttributes()
    {
        (await this.Client.CreateUserAsync(ServiceRoleKey, Options, RandomEmail(), Password)).Should().NotBeNull();
        var withMetadata = (await this.Client.CreateUserAsync(ServiceRoleKey, Options, RandomEmail(), Password, new AdminUserAttributes
        {
            UserMetadata = new Dictionary<string, object> { { "firstName", "123" } },
        }))!;
        withMetadata.UserMetadata["firstName"].Should().Be("123");
        (await this.Client.CreateUserAsync(ServiceRoleKey, Options, new AdminUserAttributes { Email = RandomEmail(), Password = Password }))
            .Should().NotBeNull();
    }

    [TestMethod]
    public async Task UpdateUserById_ShouldChangeEmail()
    {
        var created = (await this.Client.CreateUserAsync(ServiceRoleKey, Options, RandomEmail(), Password))!;
        var updated = (await this.Client.UpdateUserByIdAsync(ServiceRoleKey, Options, created.Id!, new AdminUserAttributes { Email = RandomEmail() }))!;
        updated.Id.Should().Be(created.Id);
        updated.Email.Should().NotBe(created.Email);
    }
}
