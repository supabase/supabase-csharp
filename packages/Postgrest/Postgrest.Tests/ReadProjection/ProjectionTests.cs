using System.Linq;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Postgrest.Tests.Models;
using Postgrest.Tests.Support;

namespace Postgrest.Tests.ReadProjection;

/// <summary>
///     Reading rows narrowed to a selection against a live PostgREST on the seeded tables. Other E2E classes change
///     the shared rows, so each test asserts the shape of the result and the relation between its parts rather than
///     fixed values.
/// </summary>
[TestClass]
[TestCategory("E2E")]
public class ProjectionTests
{
    [TestMethod]
    public async Task GetAsync_ShouldReturnTheSelectedColumns_GivenAnAnonymousSelection() =>
        (await LocalStack.Client().Table<Movie>().GetAsync(movie => new { movie.Id, movie.Name }))
        .Should().NotBeEmpty().And.OnlyContain(movie => !string.IsNullOrEmpty(movie.Id) && movie.Name != null);

    [TestMethod]
    public async Task GetAsync_ShouldReturnTheRowsTheFiltersMatch_GivenAFilter()
    {
        var movie = (await LocalStack.Client().Table<Movie>().Get()).Models.First();
        (await LocalStack.Client().Table<Movie>().Where(row => row.Id == movie.Id).GetAsync(row => row.Id))
            .Should().Equal(movie.Id);
    }

    [TestMethod]
    public async Task GetAsync_ShouldReadTheColumnsOfTheRelatedRow_GivenAToOneRelation() =>
        (await LocalStack.Client().Table<Person>().GetAsync(person => new { person.FirstName, person.Profile!.Email }))
        .Should().NotBeEmpty().And.OnlyContain(person => person.Email!.Contains('@'));

    [TestMethod]
    public async Task GetAsync_ShouldReadEveryRelatedRow_GivenAToManyRelation() =>
        (await LocalStack.Client().Table<Movie>().GetAsync(movie => new { movie.Name, movie.People }))
        .Should().Contain(movie => movie.People.Count > 0).And
        .OnlyContain(movie => movie.People.All(person => !string.IsNullOrEmpty(person.Id)));

    [TestMethod]
    public async Task GetAsync_ShouldReadTheSelectedColumnsOfEachRelatedRow_GivenASelectionOverAToManyRelation() =>
        (await LocalStack.Client().Table<Movie>()
            .GetAsync(movie => new { movie.Name, People = movie.People.Select(person => new { person.FirstName }) }))
        .Should().Contain(movie => movie.People.Any()).And
        .OnlyContain(movie => movie.People.All(person => !string.IsNullOrEmpty(person.FirstName)));

    [TestMethod]
    public async Task GetAsync_ShouldReadEachRelationUnderItsForeignKey_GivenTwoKeysToOneTable() =>
        (await LocalStack.Client().Table<ForeignKeyTestModel>()
            .GetAsync(row => new { First = row.MovieFK1.Name, Second = row.MovieFK2.Name }))
        .Should().NotBeEmpty().And.OnlyContain(row => row.First != null && row.Second != null);

    [TestMethod]
    public async Task GetAsync_ShouldReturnWholeRows_GivenTheRowItself() =>
        (await LocalStack.Client().Table<Movie>().GetAsync(movie => movie))
        .Should().NotBeEmpty().And.OnlyContain(movie => !string.IsNullOrEmpty(movie.Id));
}
