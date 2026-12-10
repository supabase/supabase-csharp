using System;
using System.Collections.Generic;
using System.Linq.Expressions;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Web;
using Supabase.Core.Attributes;
using Supabase.Core.Extensions;
using Supabase.Postgrest.Common;
using Supabase.Postgrest.Extensions;
using Supabase.Postgrest.Interfaces;
using Supabase.Postgrest.Models;
using Supabase.Postgrest.Responses;
using static Supabase.Postgrest.Constants;

namespace Supabase.Postgrest.CallFunction;

internal sealed class FunctionCall<TModel> : IPostgrestFunctionCall<TModel> where TModel : BaseModel, new()
{
    private readonly FunctionName name;
    private readonly object? parameters;
    private readonly string baseUrl;
    private readonly HttpClient? httpClient;
    private readonly JsonSerializerOptions serializerSettings;
    private readonly ClientOptions options;
    private readonly Func<Dictionary<string, string>>? getHeaders;
    private readonly PendingQuery pending = new();

    internal FunctionCall(FunctionName name, object? parameters, string baseUrl, HttpClient? httpClient,
        JsonSerializerOptions serializerSettings, ClientOptions options, Func<Dictionary<string, string>>? getHeaders)
    {
        this.name = name;
        this.parameters = parameters;
        this.baseUrl = baseUrl;
        this.httpClient = httpClient;
        this.serializerSettings = serializerSettings;
        this.options = options;
        this.getHeaders = getHeaders;
    }

    public IPostgrestFunctionCall<TModel> Filter<TCriterion>(string columnName, Operator op, TCriterion? criterion) =>
        this.Add(FilterCriteria.For(columnName, op, criterion));

    public IPostgrestFunctionCall<TModel> Filter<TCriterion>(Expression<Func<TModel, object>> predicate, Operator op,
        TCriterion? criterion) =>
        this.Filter(ModelColumns.Only(predicate), op, criterion);

    public IPostgrestFunctionCall<TModel> Filter(string columnName, string op, string criterion)
    {
        this.pending.AddRawFilter(columnName, op, criterion);
        return this;
    }

    public IPostgrestFunctionCall<TModel> Not(IPostgrestQueryFilter filter) =>
        this.Add(new QueryFilter(Operator.Not, filter ?? throw new ArgumentNullException(nameof(filter))));

    public IPostgrestFunctionCall<TModel> Not<TCriterion>(string columnName, Operator op, TCriterion? criterion) =>
        this.Not(new QueryFilter(columnName, op, criterion));

    public IPostgrestFunctionCall<TModel> And(List<IPostgrestQueryFilter> filters) =>
        this.Add(new QueryFilter(Operator.And, filters));

    public IPostgrestFunctionCall<TModel> Or(List<IPostgrestQueryFilter> filters) =>
        this.Add(new QueryFilter(Operator.Or, filters));

    public IPostgrestFunctionCall<TModel> Match(Dictionary<string, string> query)
    {
        this.pending.Filters.AddRange(FilterCriteria.ForEntries(query));
        return this;
    }

    public IPostgrestFunctionCall<TModel> Match(TModel model)
    {
        this.pending.Filters.AddRange(FilterCriteria.ForPrimaryKey(model));
        return this;
    }

    public IPostgrestFunctionCall<TModel> Where(Expression<Func<TModel, bool>> predicate) =>
        ModelColumns.Condition(predicate) is { } filter ? this.Add(filter) : this;

    public IPostgrestFunctionCall<TModel> Select(string columnQuery)
    {
        this.pending.ColumnQuery = columnQuery;
        return this;
    }

    public IPostgrestFunctionCall<TModel> Embed(RelatedRows relatedRows)
    {
        this.pending.Embeds.Add(relatedRows ?? throw new ArgumentNullException(nameof(relatedRows)));
        return this;
    }

    public IPostgrestFunctionCall<TModel> Select(Expression<Func<TModel, object[]>> predicate) =>
        this.Select(string.Join(",", ModelColumns.Selected(predicate)));

    public IPostgrestFunctionCall<TModel> Order(string column, Ordering ordering) =>
        this.Order(column, ordering, NullPosition.First);

    public IPostgrestFunctionCall<TModel> Order(string column, Ordering ordering, NullPosition nullPosition) =>
        this.AddOrderer(null, column, ordering, nullPosition);

    public IPostgrestFunctionCall<TModel> Order(Expression<Func<TModel, object>> predicate, Ordering ordering) =>
        this.Order(predicate, ordering, NullPosition.First);

    public IPostgrestFunctionCall<TModel> Order(Expression<Func<TModel, object>> predicate, Ordering ordering,
        NullPosition nullPosition) =>
        this.Order(ModelColumns.Only(predicate), ordering, nullPosition);

    public IPostgrestFunctionCall<TModel> Order(string foreignTable, string column, Ordering ordering) =>
        this.Order(foreignTable, column, ordering, NullPosition.First);

    public IPostgrestFunctionCall<TModel> Order(string foreignTable, string column, Ordering ordering,
        NullPosition nullPosition) =>
        this.AddOrderer(foreignTable, column, ordering, nullPosition);

    public IPostgrestFunctionCall<TModel> Limit(int limit, string? foreignTableName = null) =>
        this.Within(this.pending.Window.LimitedTo(limit, foreignTableName));

    public IPostgrestFunctionCall<TModel> Offset(int offset, string? foreignTableName = null) =>
        this.Within(this.pending.Window.StartingAfter(offset, foreignTableName));

    public IPostgrestFunctionCall<TModel> Range(int from) => this.Within(this.pending.Window.RangeStartingAt(from));

    public IPostgrestFunctionCall<TModel> Range(int from, int to) =>
        this.Within(this.pending.Window.RangeBetween(from, to));

    public Task<ModeledResponse<TModel>> Get(CancellationToken cancellationToken = default,
        CountType countType = CountType.Estimated) =>
        this.SendRows(CountPreference(countType), cancellationToken);

    public async Task<int> Count(CountType type, CancellationToken cancellationToken = default)
    {
        this.Within(this.pending.Window.LimitedTo(0, null));
        return ContentRange.TotalOf(await this.Send(CountPreference(type), cancellationToken).ConfigureAwait(false));
    }

    public async Task<TModel?> Single(CancellationToken cancellationToken = default) =>
        SingleRow.AtMostOneOf(await this.SendRows(null, cancellationToken).ConfigureAwait(false));

    public async Task<TModel> SingleOrThrowAsync(CancellationToken cancellationToken = default)
    {
        this.pending.Representation = this.pending.Representation.AsSingleObject();
        return SingleRow.ExactlyOneOf(await this.SendRows(null, cancellationToken).ConfigureAwait(false));
    }

    private IPostgrestFunctionCall<TModel> Add(IPostgrestQueryFilter filter)
    {
        this.pending.Filters.Add(filter);
        return this;
    }

    private IPostgrestFunctionCall<TModel> AddOrderer(string? foreignTable, string column, Ordering ordering,
        NullPosition nullPosition)
    {
        this.pending.Orderers.Add(new QueryOrderer(foreignTable, column, ordering, nullPosition));
        return this;
    }

    private IPostgrestFunctionCall<TModel> Within(RowWindow window)
    {
        this.pending.Window = window;
        return this;
    }

    private static Dictionary<string, string> CountPreference(CountType type) =>
        new() { { "Prefer", $"count={type.GetAttribute<MapToAttribute>()?.Mapping}" } };

    private Task<ModeledResponse<TModel>> SendRows(Dictionary<string, string>? headers,
        CancellationToken cancellationToken)
    {
        var request = this.Prepare(headers);
        var response = Helpers.MakeRequestAsync<TModel>(this.options, this.httpClient, HttpMethod.Post, request.Call, null,
            request.Url, this.serializerSettings, request.Data, request.Headers, this.getHeaders, cancellationToken);
        return new ModelAttachment(this.baseUrl, this.options, this.getHeaders, relation: null).ApplyToModelsOfAsync(response);
    }

    private Task<BaseResponse> Send(Dictionary<string, string>? headers, CancellationToken cancellationToken)
    {
        var request = this.Prepare(headers);
        return Helpers.MakeRequestAsync(this.options, this.httpClient, HttpMethod.Post, request.Call, null, request.Url,
            this.serializerSettings, request.Data, request.Headers, cancellationToken);
    }

    private PreparedCall Prepare(Dictionary<string, string>? headers)
    {
        var window = this.pending.Window;
        var requestHeaders = Helpers.PrepareRequestHeaders(HttpMethod.Post, headers, this.options,
            window.RangeFrom ?? int.MinValue, window.RangeTo ?? int.MinValue);

        if (this.getHeaders != null)
            requestHeaders = this.getHeaders().MergeLeft(requestHeaders);

        this.pending.Representation.ApplyTo(requestHeaders);

        var prepared = new PreparedCall(PostgrestCall.ToTypedFunction(this.name.Value), this.Url(),
            FunctionArguments.From(this.parameters, this.serializerSettings), requestHeaders);
        this.pending.Clear();
        return prepared;
    }

    private string Url()
    {
        var builder = new UriBuilder($"{this.baseUrl}/rpc/{this.name.Segment}");
        var query = HttpUtility.ParseQueryString(builder.Query);
        this.pending.WriteConstraintsTo(query);
        this.pending.Window.WriteTo(query);
        builder.Query = query.ToString();
        return builder.Uri.AbsoluteUri;
    }

    private sealed record PreparedCall(
        PostgrestCall Call,
        string Url,
        Dictionary<string, object>? Data,
        Dictionary<string, string> Headers);
}
