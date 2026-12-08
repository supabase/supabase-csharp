using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Postgrest.Tests.Support;
using Postgrest.Tests.TypedQueries.Database;
using static Supabase.Postgrest.Constants;

namespace Postgrest.Tests.TypedQueries;

/// <summary>
///     Calls of the functions of the <c>typegen</c> schema against a live PostgREST through the function calls
///     supabase-typegen generated for them (<c>Generated.cs</c>, the approved file of Typegen.Tests): overloads, rows
///     of a table and of a <c>RETURNS TABLE</c> result, a value, a set of values, nothing, and a defaulted argument.
///     The functions live in <c>typegen</c>, not in the client's schema. Each test writes its own author and books and
///     removes them.
/// </summary>
[TestClass]
[TestCategory("E2E")]
public class TypedFunctionsTests
{
    private readonly string marker = $"fn-{Guid.NewGuid():N}";
    private readonly List<long> authors = new();

    [TestCleanup]
    public async Task RemoveTheWrittenRows()
    {
        foreach (var id in this.authors)
            await LocalStack.Client().Table<TypegenAuthors>().Where(author => author.Id == id).Delete();
    }

    private async Task<long> AuthorWithBooksAsync(params (string Title, TypegenGenre Genre)[] books)
    {
        var author = (await LocalStack.Client().Table<TypegenAuthors>().InsertAsync(new TypegenAuthorsInsert(this.marker))).Models.Single();
        this.authors.Add(author.Id);
        if (books.Length > 0)
            await LocalStack.Client().Table<TypegenBooks>().InsertManyAsync(books
                .Select(book => new TypegenBooksInsert(author.Id, $"{this.marker} {book.Title}") { Genre = book.Genre }).ToList());
        return author.Id;
    }

    [TestMethod]
    public async Task CallFunction_ShouldReturnTheRowsOfTheTable_GivenAnOverloadThatReturnsATable()
    {
        await this.AuthorWithBooksAsync(("Dune", TypegenGenre.SciFi), ("Emma", TypegenGenre.Fantasy));
        (await LocalStack.Client().CallFunction(TypegenFunctions.SearchBooks(query: this.marker))
                .Order(book => book.Title, Ordering.Ascending).Get()).Models
            .Select(book => book.Title).Should().Equal($"{this.marker} Dune", $"{this.marker} Emma");
    }

    [TestMethod]
    public async Task CallFunction_ShouldCallTheOverloadOfTheArguments_GivenAnotherOverload()
    {
        await this.AuthorWithBooksAsync(("Dune", TypegenGenre.SciFi), ("Persuasion", TypegenGenre.Fantasy));
        (await LocalStack.Client().CallFunction(TypegenFunctions.SearchBooks(maxLength: this.marker.Length + 5, query: this.marker)).Get())
            .Models.Select(book => book.Title).Should().Equal($"{this.marker} Dune");
    }

    [TestMethod]
    public async Task CallFunction_ShouldReturnTheRowsOfTheResult_GivenAFunctionThatReturnsATable()
    {
        var authorId = await this.AuthorWithBooksAsync(("Dune", TypegenGenre.SciFi), ("Emma", TypegenGenre.Fantasy));
        (await LocalStack.Client().CallFunction(TypegenFunctions.TitlesOf(authorId)).Filter(row => row.Title!, Operator.Like, "%Emma").Get())
            .Models.Should().ContainSingle().Which.Title.Should().Be($"{this.marker} Emma");
    }

    [TestMethod]
    public async Task CallFunctionAsync_ShouldReturnTheValue_GivenAFunctionThatReturnsAValue()
    {
        var authorId = await this.AuthorWithBooksAsync(("Dune", TypegenGenre.SciFi), ("Emma", TypegenGenre.Fantasy));
        (await LocalStack.Client().CallFunctionAsync(TypegenFunctions.CountBooks(authorId))).Should().Be(2, "the genre argument defaults to null");
    }

    [TestMethod]
    public async Task CallFunctionAsync_ShouldSendTheDefaultedArgument_GivenItIsSet()
    {
        var authorId = await this.AuthorWithBooksAsync(("Dune", TypegenGenre.SciFi), ("Emma", TypegenGenre.Fantasy));
        (await LocalStack.Client().CallFunctionAsync(TypegenFunctions.CountBooks(authorId, TypegenGenre.Fantasy))).Should().Be(1);
    }

    [TestMethod]
    public async Task CallFunctionAsync_ShouldReturnEachValue_GivenAFunctionThatReturnsASetOfValues()
    {
        var authorId = await this.AuthorWithBooksAsync(("Dune", TypegenGenre.SciFi), ("Emma", TypegenGenre.Fantasy));
        var books = (await LocalStack.Client().Table<TypegenBooks>().Where(book => book.AuthorId == authorId).Get()).Models;
        (await LocalStack.Client().CallFunctionAsync(TypegenFunctions.BookIds(authorId)))
            .Should().Equal(books.Select(book => (long?) book.Id).OrderBy(id => id));
    }

    [TestMethod]
    public async Task ExecuteFunctionAsync_ShouldRunTheFunction_GivenAFunctionThatReturnsNothing()
    {
        var authorId = await this.AuthorWithBooksAsync(("Draft", TypegenGenre.SciFi));
        var book = (await LocalStack.Client().Table<TypegenBooks>().Where(row => row.AuthorId == authorId).Single())!;
        await LocalStack.Client().ExecuteFunctionAsync(TypegenFunctions.RenameBook(book.Id, $"{this.marker} Final"));
        (await LocalStack.Client().Table<TypegenBooks>().Where(row => row.Id == book.Id).Single())!.Title.Should().Be($"{this.marker} Final");
    }
}
