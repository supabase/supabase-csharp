using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using FluentAssertions;
using FluentAssertions.Execution;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Postgrest.Tests.Support;
using Postgrest.Tests.TypedQueries.Database;
using Supabase.Postgrest.WriteServerTime;

namespace Postgrest.Tests.TypedQueries;

/// <summary>
///     The database server's time written through the insert and update records supabase-typegen generated for the
///     <c>typegen</c> schema, against a live PostgREST. PostgreSQL reads <c>now</c> at the start of the transaction, so a
///     column set to the server's time holds the same time as <c>created_at</c>, whose default is <c>now()</c>. Each
///     test writes its own author and books and removes them.
/// </summary>
[TestClass]
[TestCategory("E2E")]
public class GeneratedServerTimeTests
{
    private static readonly TimeSpan ClockSkew = TimeSpan.FromMinutes(1);

    private readonly string marker = $"now-{Guid.NewGuid():N}";
    private readonly List<long> authors = new();

    [TestCleanup]
    public async Task RemoveTheWrittenRows()
    {
        foreach (var id in this.authors)
            await LocalStack.Client().Table<TypegenAuthors>().Where(author => author.Id == id).Delete();
    }

    private async Task<long> AuthorAsync()
    {
        var author = (await LocalStack.Client().Table<TypegenAuthors>().InsertAsync(new TypegenAuthorsInsert(this.marker))).Models.Single();
        this.authors.Add(author.Id);
        return author.Id;
    }

    [TestMethod]
    public async Task InsertAsync_ShouldWriteTheServerTime_GivenADateAndATimestamp()
    {
        var book = (await LocalStack.Client().Table<TypegenBooks>().InsertAsync(new TypegenBooksInsert(await this.AuthorAsync(), "Now")
        {
            UpdatedAt = ServerTime.Now,
            PublishedOn = ServerTime.Now
        })).Models.Single();
        using var scope = new AssertionScope();
        book.UpdatedAt.Should().Be(book.CreatedAt.UtcDateTime, "now and now() are both the start of the transaction");
        book.PublishedOn.Should().Be(book.CreatedAt.UtcDateTime.Date);
    }

    [TestMethod]
    public async Task InsertManyAsync_ShouldWriteOneServerTimeIntoEveryRow()
    {
        var authorId = await this.AuthorAsync();
        var books = (await LocalStack.Client().Table<TypegenBooks>().InsertManyAsync(new[]
        {
            new TypegenBooksInsert(authorId, "First") { UpdatedAt = ServerTime.Now },
            new TypegenBooksInsert(authorId, "Second") { UpdatedAt = ServerTime.Now }
        })).Models;
        books.Select(book => book.UpdatedAt).Should().HaveCount(2).And.OnlyContain(time => time == books[0].CreatedAt.UtcDateTime);
    }

    [TestMethod]
    public async Task UpdateAsync_ShouldReplaceTheColumnWithTheServerTime()
    {
        var book = (await LocalStack.Client().Table<TypegenBooks>().InsertAsync(new TypegenBooksInsert(await this.AuthorAsync(), "Old")
        {
            UpdatedAt = new DateTime(2000, 1, 1)
        })).Models.Single();
        (await LocalStack.Client().Table<TypegenBooks>().Where(row => row.Id == book.Id)
                .UpdateAsync(new TypegenBooksUpdate { UpdatedAt = ServerTime.Now })).Models.Single().UpdatedAt!.Value
            .Should().BeCloseTo(DateTime.UtcNow, ClockSkew);
    }

    [TestMethod]
    public async Task InsertAsync_ShouldWriteTheServerTimeOfDay_GivenATimeColumn()
    {
        var book = (await LocalStack.Client().Table<TypegenBooks>().InsertAsync(new TypegenBooksInsert(await this.AuthorAsync(), "Clock"))).Models.Single();
        var review = (await LocalStack.Client().Table<TypegenReviews>().InsertAsync(new TypegenReviewsInsert(book.Id, 4) { ReadTime = ServerTime.Now }))
            .Models.Single();
        review.ReadTime!.Value.Should().BeCloseTo(book.CreatedAt.UtcDateTime.TimeOfDay, ClockSkew);
    }
}
