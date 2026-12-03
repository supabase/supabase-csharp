using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Postgrest.Tests.Models;
using Postgrest.Tests.Support;
using Supabase.Postgrest.Interfaces;
using static Supabase.Postgrest.Constants;

namespace Postgrest.Tests.IsDistinct;

/// <summary>
///     <see cref="Operator.IsDistinct" /> selecting rows against a live PostgREST. Each test inserts its own user
///     under a unique name, scopes the query to it and deletes it afterwards.
/// </summary>
[TestClass]
[TestCategory("E2E")]
public class IsDistinctFilterTests
{
    private const string FavoriteName = "Rex";
    private static readonly string Username = $"is-distinct-{Guid.NewGuid():N}";

    private static IPostgrestTable<User> OwnUser() =>
        LocalStack.Client().Table<User>().Filter("username", Operator.Equals, Username);

    private static async Task<List<string>> Usernames(IPostgrestTable<User> query) =>
        (await query.Get()).Models.Select(user => user.Username!).ToList();

    private static async Task SeedOwnUser(string? favoriteName) =>
        await LocalStack.Client().Table<User>()
            .Insert(new User { Username = Username, Status = "ONLINE", FavoriteName = favoriteName });

    [TestCleanup]
    public async Task DeleteOwnUser() => await OwnUser().Delete();

    [TestMethod]
    public async Task IsDistinct_ShouldKeepARowWhoseColumnIsNull_GivenAValue()
    {
        await SeedOwnUser(null);
        (await Usernames(OwnUser().Filter("favorite_name", Operator.IsDistinct, FavoriteName))).Should()
            .Equal(new[] { Username }, "a null column IS DISTINCT FROM any value, unlike neq");
    }

    [TestMethod]
    public async Task NotEqual_ShouldDropARowWhoseColumnIsNull_GivenAValue()
    {
        await SeedOwnUser(null);
        (await Usernames(OwnUser().Filter("favorite_name", Operator.NotEqual, FavoriteName))).Should()
            .BeEmpty("neq compares with null as unknown, which is the difference is_distinct removes");
    }

    [TestMethod]
    public async Task IsDistinct_ShouldDropARowWhoseColumnEqualsTheValue()
    {
        await SeedOwnUser(FavoriteName);
        (await Usernames(OwnUser().Filter("favorite_name", Operator.IsDistinct, FavoriteName))).Should().BeEmpty();
    }

    [TestMethod]
    public async Task IsDistinct_ShouldDropARowWhoseColumnIsNull_GivenNull()
    {
        await SeedOwnUser(null);
        (await Usernames(OwnUser().Filter<string>("favorite_name", Operator.IsDistinct, null))).Should()
            .BeEmpty("null IS NOT DISTINCT FROM null");
    }

    [TestMethod]
    public async Task IsDistinct_ShouldKeepARowWhoseColumnHasAValue_GivenNull()
    {
        await SeedOwnUser(FavoriteName);
        (await Usernames(OwnUser().Filter<string>("favorite_name", Operator.IsDistinct, null))).Should()
            .Equal(Username);
    }

    [TestMethod]
    public async Task IsDistinct_ShouldDropARowWhoseNonTextColumnIsNull_GivenNull()
    {
        await SeedOwnUser(null);
        (await Usernames(OwnUser().Filter<string>("age_range", Operator.IsDistinct, null))).Should()
            .BeEmpty("a null criterion means SQL NULL, not the text null a range column would reject");
    }

    [TestMethod]
    public async Task Not_ShouldKeepARowWhoseColumnEqualsTheValue_GivenIsDistinct()
    {
        await SeedOwnUser(FavoriteName);
        (await Usernames(OwnUser().Not("favorite_name", Operator.IsDistinct, FavoriteName))).Should().Equal(Username);
    }
}
