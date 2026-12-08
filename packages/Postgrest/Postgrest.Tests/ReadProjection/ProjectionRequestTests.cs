using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Postgrest.Tests.Models;
using Postgrest.Tests.Support;
using Supabase.Postgrest.Attributes;
using Supabase.Postgrest.Common;
using Supabase.Postgrest.Models;

namespace Postgrest.Tests.ReadProjection;

/// <summary>
///     The <c>select</c> parameter a read narrowed to a selection sends, derived from the columns and relations the
///     selection reads, and the selections rejected before any request.
/// </summary>
[TestClass]
[TestCategory("Contract")]
public class ProjectionRequestTests : RequestApprovalFixture
{
    [Table("labels")]
    private sealed class Label : BaseModel
    {
        [PrimaryKey("id")][Column("label_id")] public int Id { get; set; }
    }

    private sealed class Tags
    {
        public List<string?> Values { get; } = new();
    }

    [TestMethod]
    public async Task GetAsync_ShouldSelectEachColumnOnceInReadingOrder()
    {
        await this.Client.Table<Movie>().GetAsync(movie => new { movie.Name, movie.Id, Again = movie.Name });
        this.EmittedRequestQuery["select"].Should().Be("name,id");
    }

    [TestMethod]
    public async Task GetAsync_ShouldSelectThePrimaryKeyColumn_GivenAPrimaryKey()
    {
        await this.Client.Table<Profile>().GetAsync(profile => profile.PersonId);
        this.EmittedRequestQuery["select"].Should().Be("person_id");
    }

    [TestMethod]
    public async Task GetAsync_ShouldSelectTheColumnName_GivenAColumnThatIsAlsoThePrimaryKey()
    {
        await this.Client.Table<Label>().GetAsync(label => label.Id);
        this.EmittedRequestQuery["select"].Should().Be("label_id", "the column name is the one the row is read back under");
    }

    [TestMethod]
    public async Task GetAsync_ShouldSelectEveryColumnWithoutTheDeclaredRelations_GivenTheRowItself()
    {
        await this.Client.Table<Movie>().GetAsync(movie => movie);
        this.EmittedRequestQuery["select"].Should().Be("*", "the selection replaces the relations a model embeds by default");
    }

    [TestMethod]
    public async Task GetAsync_ShouldSelectEveryColumn_GivenTheRowAndOneOfItsColumns()
    {
        await this.Client.Table<Movie>().GetAsync(movie => new { movie, movie.Name });
        this.EmittedRequestQuery["select"].Should().Be("*");
    }

    [TestMethod]
    public async Task GetAsync_ShouldEmbedTheColumnsReadThroughARelation()
    {
        await this.Client.Table<Person>().GetAsync(person => new { person.FirstName, person.Profile!.Email });
        this.EmittedRequestQuery["select"].Should().Be("first_name,profile!inner(email)");
    }

    [TestMethod]
    public async Task GetAsync_ShouldEmbedOnlyTheRelation_GivenNoColumnOfTheRow()
    {
        await this.Client.Table<Person>().GetAsync(person => person.Profile!.Email);
        this.EmittedRequestQuery["select"].Should().Be("profile!inner(email)");
    }

    [TestMethod]
    public async Task GetAsync_ShouldEmbedEveryRelatedColumn_GivenTheRelationItself()
    {
        await this.Client.Table<Person>().GetAsync(person => new { person.Profile, person.Profile!.Email });
        this.EmittedRequestQuery["select"].Should().Be("profile!inner(*)");
    }

    [TestMethod]
    public async Task GetAsync_ShouldEmbedEveryRelatedColumn_GivenAMemberOfAToManyRelation()
    {
        await this.Client.Table<Movie>().GetAsync(movie => movie.People.Count);
        this.EmittedRequestQuery["select"].Should().Be("person(*)");
    }

    [TestMethod]
    public async Task GetAsync_ShouldEmbedTheColumnsReadFromEachRelatedRow_GivenASelectionOverAToManyRelation()
    {
        await this.Client.Table<Movie>().GetAsync(movie => movie.People.Select(person => new { person.FirstName, person.Id }));
        this.EmittedRequestQuery["select"].Should().Be("person(first_name,id)");
    }

    [TestMethod]
    public async Task GetAsync_ShouldNestTheEmbeds_GivenASelectionOverAToManyRelationOfEachRelatedRow()
    {
        await this.Client.Table<Person>()
            .GetAsync(person => person.Movies.Select(movie => movie.People.Select(other => other.LastName)));
        this.EmittedRequestQuery["select"].Should().Be("movie!inner(person(last_name))");
    }

    [TestMethod]
    public async Task GetAsync_ShouldEmbedEveryRelatedColumn_GivenASelectionOfEachRelatedRowItself()
    {
        await this.Client.Table<Movie>().GetAsync(movie => movie.People.Select(person => person));
        this.EmittedRequestQuery["select"].Should().Be("person(*)");
    }

    [TestMethod]
    public async Task GetAsync_ShouldEmbedEveryRelatedColumn_GivenASelectionThatReadsNothingOfEachRelatedRow()
    {
        await this.Client.Table<Movie>().GetAsync(movie => movie.People.Select(_ => 1));
        this.EmittedRequestQuery["select"].Should().Be("person(*)", "the relation is still read to know its rows");
    }

    [TestMethod]
    public async Task GetAsync_ShouldThrowBeforeAnyRequest_GivenASelectionOverAToManyRelationThatReadsTheEnclosingRow()
    {
        await this.Client.Table<Movie>().Invoking(table => table.GetAsync(movie => movie.People.Select(_ => movie.Name)))
            .Should().ThrowAsync<ArgumentException>().WithMessage("*enclosing*").WithParameterName("selection");
        this.EmittedRequestCount.Should().Be(0);
    }

    [TestMethod]
    public Task GetAsync_ShouldThrow_GivenASelectionOverAValueThatIsNotRead() =>
        this.Client.Table<Movie>().Invoking(table => table.GetAsync(movie => new[] { movie.Name }.Select(name => name)))
            .Should().ThrowAsync<ArgumentException>().WithMessage("*not a relation*").WithParameterName("selection");

    [TestMethod]
    public Task GetAsync_ShouldThrow_GivenAQueryOtherThanASelectionOverAToManyRelation() =>
        this.Client.Table<Movie>().Invoking(table => table.GetAsync(movie => movie.People.Where(person => person.Id != null)))
            .Should().ThrowAsync<ArgumentException>().WithMessage("*Call*").WithParameterName("selection");

    [TestMethod]
    public Task GetAsync_ShouldThrow_GivenASelectionWithTheIndexOfEachRelatedRow() =>
        this.Client.Table<Movie>().Invoking(table => table.GetAsync(movie => movie.People.Select((person, index) => index)))
            .Should().ThrowAsync<ArgumentException>().WithMessage("*Call*").WithParameterName("selection");

    [TestMethod]
    public async Task GetAsync_ShouldNestTheEmbeds_GivenARelationOfARelation()
    {
        await this.Client.Table<Profile>().GetAsync(profile => profile.Person!.Movies);
        this.EmittedRequestQuery["select"].Should().Be("person!inner(movie!inner(*))");
    }

    [TestMethod]
    public async Task GetAsync_ShouldEmbedEachRelationThroughItsForeignKey_GivenTwoKeysToOneTable()
    {
        await this.Client.Table<ForeignKeyTestModel>()
            .GetAsync(row => new { First = row.MovieFK1.Name, Second = row.MovieFK2.Name });
        this.EmittedRequestQuery["select"].Should()
            .Be("MovieFK1:foreign_key_test_relation_1!inner(name),MovieFK2:foreign_key_test_relation_2!inner(name)");
    }

    [TestMethod]
    public async Task GetAsync_ShouldSelectTheColumn_GivenAMemberOfItsValue()
    {
        await this.Client.Table<Movie>().GetAsync(movie => movie.Name!.Length);
        this.EmittedRequestQuery["select"].Should().Be("name");
    }

    [TestMethod]
    public async Task GetAsync_ShouldReplaceAnEarlierSelectAndEmbed()
    {
        await this.Client.Table<Movie>().Select("name").Embed(RelatedRows.Of("person")).GetAsync(movie => movie.Id);
        this.EmittedRequestQuery["select"].Should().Be("id");
    }

    [TestMethod]
    public async Task GetAsync_ShouldKeepTheFilters()
    {
        await this.Client.Table<Movie>().Where(movie => movie.Name == "Dune").GetAsync(movie => movie.Id);
        this.EmittedRequestQuery["name"].Should().Be("eq.Dune");
    }

    [TestMethod]
    public async Task GetAsync_ShouldDropTheSelection_GivenALaterRead()
    {
        var table = this.Client.Table<Message>();
        await table.GetAsync(message => message.Id);
        await table.Get();
        this.EmittedRequestQueryOfLast.AllKeys.Should().NotContain("select");
    }

    [TestMethod]
    public async Task GetAsync_ShouldThrowBeforeAnyRequest_GivenNoSelection()
    {
        await this.Client.Table<Movie>().Invoking(table => table.GetAsync<string>(null!))
            .Should().ThrowAsync<ArgumentNullException>();
        this.EmittedRequestCount.Should().Be(0);
    }

    [TestMethod]
    public async Task GetAsync_ShouldThrowBeforeAnyRequest_GivenASelectionThatReadsNoColumn()
    {
        const string fixedValue = "constant";
        await this.Client.Table<Movie>().Invoking(table => table.GetAsync(_ => fixedValue))
            .Should().ThrowAsync<ArgumentException>().WithMessage("*no column*").WithParameterName("selection");
        this.EmittedRequestCount.Should().Be(0);
    }

    [TestMethod]
    public Task GetAsync_ShouldThrow_GivenAMemberThatIsNeitherAColumnNorARelation() =>
        this.Client.Table<Movie>().Invoking(table => table.GetAsync(movie => movie.BaseUrl))
            .Should().ThrowAsync<ArgumentException>().WithMessage("*Movie.BaseUrl*").WithParameterName("selection");

    [TestMethod]
    public Task GetAsync_ShouldThrow_GivenAMethodCall() =>
        this.Client.Table<Movie>().Invoking(table => table.GetAsync(movie => movie.Name!.ToUpperInvariant()))
            .Should().ThrowAsync<ArgumentException>().WithMessage("*Call*").WithParameterName("selection");

    [TestMethod]
    public Task GetAsync_ShouldThrow_GivenAnOperator() =>
        this.Client.Table<Movie>().Invoking(table => table.GetAsync(movie => movie.Name + "!"))
            .Should().ThrowAsync<ArgumentException>().WithMessage("*Add*");

    [TestMethod]
    public Task GetAsync_ShouldThrow_GivenACollectionInitializerOnAMember() =>
        this.Client.Table<Movie>().Invoking(table => table.GetAsync(movie => new Tags { Values = { movie.Name } }))
            .Should().ThrowAsync<ArgumentException>().WithMessage("*ListBinding*");
}
