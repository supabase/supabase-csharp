using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Web;
using Supabase.Core.Attributes;
using Supabase.Core.Extensions;
using Supabase.Postgrest.Attributes;
using Supabase.Postgrest.BulkWrite;
using Supabase.Postgrest.Common;
using Supabase.Postgrest.Exceptions;
using Supabase.Postgrest.Explain;
using Supabase.Postgrest.Extensions;
using Supabase.Postgrest.GetGeoJson;
using Supabase.Postgrest.Interfaces;
using Supabase.Postgrest.LimitAffectedRows;
using Supabase.Postgrest.Linq;
using Supabase.Postgrest.Models;
using Supabase.Postgrest.Responses;
using static Supabase.Postgrest.Constants;

namespace Supabase.Postgrest;

/// <summary>
/// Class created from a model derived from `BaseModel` that can generate query requests to a Postgrest Endpoint.
///
/// Representative of a `USE $TABLE` command.
/// </summary>
/// <typeparam name="TModel">Model derived from `BaseModel`.</typeparam>
public class Table<TModel> : IPostgrestTable<TModel> where TModel : BaseModel, new()
{
    /// <inheritdoc />
    public string BaseUrl { get; }

    /// <inheritdoc />
    public string TableName { get; }

    /// <inheritdoc />
    public Func<Dictionary<string, string>>? GetHeaders { get; set; }

    private readonly ClientOptions options;
    private readonly JsonSerializerOptions serializerSettings;
    private readonly HttpClient? httpClient;

    private HttpMethod method = HttpMethod.Get;

    #region Pending Query State

    private readonly PendingQuery pending = new();
    private readonly List<string> columns = new();

    private readonly Dictionary<object, object?> setData = new();

    private readonly List<ReferenceAttribute> references = new();

    private string? onConflict;

    private AffectedRowsLimit? affectedRowsLimit;

    private bool dryRun;

    #endregion

    /// <summary>
    /// Typically called from the Client `new Client.Table&lt;ModelType&gt;`
    /// </summary>
    /// <param name="baseUrl">Api Endpoint (ex: "http://localhost:8000"), no trailing slash required.</param>
    /// <param name="serializerSettings"></param>
    /// <param name="options">Optional client configuration.</param>
    public Table(string baseUrl, JsonSerializerOptions serializerSettings, ClientOptions? options = null)
    {
        this.BaseUrl = baseUrl;
        this.options = options ?? new ClientOptions();
        this.serializerSettings = serializerSettings;
        this.httpClient = Helpers.ResolveHttpClient(this.options);

        foreach (var property in typeof(TModel).GetProperties())
        {
            var attrs = property.GetCustomAttributes(typeof(ReferenceAttribute), true);

            foreach (ReferenceAttribute attr in attrs)
            {
                attr.ParseProperties(new List<ReferenceAttribute> { attr });
                this.references.Add(attr);
            }
        }

        this.TableName = FindTableName();
    }

    /// <inheritdoc />
    [ImplementedCapability("database.using_filters.eq")]
    public IPostgrestTable<TModel> Filter<TCriterion>(Expression<Func<TModel, object>> predicate, Operator op,
        TCriterion? criterion)
    {
        var visitor = new SelectExpressionVisitor();
        visitor.Visit(predicate);

        if (visitor.Columns.Count == 0)
            throw new ArgumentException("Expected predicate to return a reference to a Model column.");

        if (visitor.Columns.Count > 1)
            throw new ArgumentException("Only one column should be returned from the predicate.");

        return this.Filter(visitor.Columns.First(), op, criterion);
    }

    /// <inheritdoc />
    public IPostgrestTable<TModel> Filter<TCriterion>(string columnName, Operator op, TCriterion? criterion)
    {
        switch (criterion)
        {
            case null:
                switch (op)
                {
                    case Operator.Equals:
                    case Operator.Is:
                        this.pending.Filters.Add(new QueryFilter(columnName, Operator.Is, QueryFilter.NullVal));
                        break;
                    case Operator.Not:
                    case Operator.NotEqual:
                        this.pending.Filters.Add(new QueryFilter(columnName, Operator.Not,
                            new QueryFilter(columnName, Operator.Is, QueryFilter.NullVal)));
                        break;
                    default:
                        throw new PostgrestException(
                                "NOT filters must use the `Equals`, `Is`, `Not` or `NotEqual` operators")
                        { Reason = FailureHint.Reason.InvalidArgument };
                }

                return this;
            case string stringCriterion:
                this.pending.Filters.Add(new QueryFilter(columnName, op, stringCriterion));
                return this;
            case int intCriterion:
                this.pending.Filters.Add(new QueryFilter(columnName, op, intCriterion));
                return this;
            case long longCriterion:
                this.pending.Filters.Add(new QueryFilter(columnName, op, longCriterion));
                return this;
            case float floatCriterion:
                this.pending.Filters.Add(new QueryFilter(columnName, op, floatCriterion));
                return this;
            case IDictionary dictCriteria:
                this.pending.Filters.Add(new QueryFilter(columnName, op, dictCriteria));
                return this;
            case IList listCriteria:
                this.pending.Filters.Add(new QueryFilter(columnName, op, listCriteria));
                return this;
            case IntRange rangeCriteria:
                this.pending.Filters.Add(new QueryFilter(columnName, op, rangeCriteria));
                return this;
            case FullTextSearchConfig fullTextSearchCriteria:
                this.pending.Filters.Add(new QueryFilter(columnName, op, fullTextSearchCriteria));
                return this;
            case DateTime dtSearchCriteria:
                this.pending.Filters.Add(new QueryFilter(columnName, op, dtSearchCriteria));
                return this;
            case DateTimeOffset dtoSearchCriteria:
                this.pending.Filters.Add(new QueryFilter(columnName, op, dtoSearchCriteria));
                return this;
            default:
                throw new PostgrestException(
                    "Unknown criterion type, is it of type `string`, `int`, `long`, `float`, `List`, `DateTime`, `DateTimeOffset`, `Dictionary<string, object>`, `FullTextSearchConfig`, or `Range`?")
                {
                    Reason = FailureHint.Reason.InvalidArgument
                };
        }
    }

    /// <inheritdoc />
    [ImplementedCapability("database.using_filters.not")]
    [ImplementedCapability("database.using_filters.not_in", "Composed via the Not(column, Operator.In, list) overload.")]
    public IPostgrestTable<TModel> Not(IPostgrestQueryFilter filter)
    {
        this.pending.Filters.Add(new QueryFilter(Operator.Not, filter));
        return this;
    }

    /// <inheritdoc />
    public IPostgrestTable<TModel> Not<TCriterion>(string columnName, Operator op, TCriterion? criterion) => this.Not(new QueryFilter(columnName, op, criterion));

    /// <inheritdoc />
    public IPostgrestTable<TModel> Not<TCriterion>(Expression<Func<TModel, object>> predicate, Operator op,
        TCriterion? criterion)
    {
        var visitor = new SelectExpressionVisitor();
        visitor.Visit(predicate);

        if (visitor.Columns.Count == 0)
            throw new ArgumentException("Expected predicate to return a reference to a Model column.");

        if (visitor.Columns.Count > 1)
            throw new ArgumentException("Only one column should be returned from the predicate.");

        return this.Not(new QueryFilter(visitor.Columns.First(), op, criterion));
    }

    /// <inheritdoc />
    public IPostgrestTable<TModel> Not<TCriterion>(string columnName, Operator op, List<TCriterion> criteria) => this.Not(new QueryFilter(columnName, op, criteria.Cast<object>().ToList()));

    /// <inheritdoc />
    public IPostgrestTable<TModel> Not<TCriterion>(Expression<Func<TModel, object>> predicate, Operator op,
        List<TCriterion> criteria)
    {
        var visitor = new SelectExpressionVisitor();
        visitor.Visit(predicate);

        if (visitor.Columns.Count == 0)
            throw new ArgumentException("Expected predicate to return a reference to a Model column.");

        if (visitor.Columns.Count > 1)
            throw new ArgumentException("Only one column should be returned from the predicate.");

        return this.Not(new QueryFilter(visitor.Columns.First(), op, criteria.Cast<object>().ToList()));
    }

    /// <inheritdoc />
    public IPostgrestTable<TModel> Not(string columnName, Operator op, Dictionary<string, object> criteria) => this.Not(new QueryFilter(columnName, op, criteria));

    /// <inheritdoc />
    public IPostgrestTable<TModel> Not(Expression<Func<TModel, object>> predicate, Operator op,
        Dictionary<string, object> criteria)
    {
        var visitor = new SelectExpressionVisitor();
        visitor.Visit(predicate);

        if (visitor.Columns.Count == 0)
            throw new ArgumentException("Expected predicate to return a reference to a Model column.");

        if (visitor.Columns.Count > 1)
            throw new ArgumentException("Only one column should be returned from the predicate.");

        return this.Not(new QueryFilter(visitor.Columns.First(), op, criteria));
    }


    /// <inheritdoc />
    public IPostgrestTable<TModel> And(List<IPostgrestQueryFilter> filters)
    {
        this.pending.Filters.Add(new QueryFilter(Operator.And, filters));
        return this;
    }

    /// <inheritdoc />
    [ImplementedCapability("database.using_filters.or")]
    public IPostgrestTable<TModel> Or(List<IPostgrestQueryFilter> filters)
    {
        this.pending.Filters.Add(new QueryFilter(Operator.Or, filters));
        return this;
    }

    /// <inheritdoc />
    [ImplementedCapability("database.using_filters.match")]
    public IPostgrestTable<TModel> Match(TModel model)
    {
        foreach (var kvp in model.PrimaryKey)
        {
            this.pending.Filters.Add(new QueryFilter(kvp.Key.ColumnName, Operator.Equals, kvp.Value));
        }

        return this;
    }

    /// <inheritdoc />
    public IPostgrestTable<TModel> Match(Dictionary<string, string> query)
    {
        foreach (var param in query)
        {
            this.pending.Filters.Add(new QueryFilter(param.Key, Operator.Equals, param.Value));
        }

        return this;
    }

    /// <inheritdoc />
    [ImplementedCapability("database.using_modifiers.order", "Capability at parity, but the primary Order(\"col\", ...) form is stringly-typed (breaks silently on a property rename).")]
    public IPostgrestTable<TModel> Order(Expression<Func<TModel, object>> predicate, Ordering ordering,
        NullPosition nullPosition = NullPosition.First)
    {
        var visitor = new SelectExpressionVisitor();
        visitor.Visit(predicate);

        if (visitor.Columns.Count == 0)
            throw new ArgumentException("Expected predicate to return a reference to a Model column.");

        if (visitor.Columns.Count > 1)
            throw new ArgumentException("Only one column should be returned from the predicate.");

        return this.Order(visitor.Columns.First(), ordering, nullPosition);
    }


    /// <inheritdoc />
    public IPostgrestTable<TModel> Order(string column, Ordering ordering, NullPosition nullPosition = NullPosition.First)
    {
        this.pending.Orderers.Add(new QueryOrderer(null, column, ordering, nullPosition));
        return this;
    }

    /// <inheritdoc />
    public IPostgrestTable<TModel> Order(string foreignTable, string column, Ordering ordering,
        NullPosition nullPosition = NullPosition.First)
    {
        this.pending.Orderers.Add(new QueryOrderer(foreignTable, column, ordering, nullPosition));
        return this;
    }

    /// <inheritdoc />
    [ImplementedCapability("database.using_modifiers.range")]
    public IPostgrestTable<TModel> Range(int from)
    {
        this.pending.Window = this.pending.Window.RangeStartingAt(from);
        return this;
    }

    /// <inheritdoc />
    public IPostgrestTable<TModel> Range(int from, int to)
    {
        this.pending.Window = this.pending.Window.RangeBetween(from, to);
        return this;
    }

    /// <inheritdoc />
    [ImplementedCapability("database.query.select")]
    [PartialCapability("database.using_modifiers.relationship_embed", "Embeds expressible via PostgREST string syntax in Select(); no typed relationship builder (LINQ embed mapping is weak).")]
    public IPostgrestTable<TModel> Select(string columnQuery)
    {
        this.method = HttpMethod.Get;
        this.pending.ColumnQuery = columnQuery;
        return this;
    }

    /// <inheritdoc />
    public IPostgrestTable<TModel> Select(Expression<Func<TModel, object[]>> predicate)
    {
        var visitor = new SelectExpressionVisitor();
        visitor.Visit(predicate);

        if (visitor.Columns.Count == 0)
            throw new ArgumentException(
                "Unable to find column(s) to select from the given predicate, did you return an array of Model Properties?");

        return this.Select(string.Join(",", visitor.Columns));
    }

    /// <inheritdoc />
    [ImplementedCapability("database.using_filters.eq")]
    public IPostgrestTable<TModel> Where(Expression<Func<TModel, bool>> predicate)
    {
        var visitor = new WhereExpressionVisitor();
        visitor.Visit(predicate);

        if (visitor.ConstantValue == true)
            return this;

        if (visitor.ConstantValue == false)
            throw new ArgumentException(
                "The supplied predicate always evaluates to false, so no row would ever match. Evaluate the condition outside of `Where` and build the query conditionally instead.");

        if (visitor.Filter == null)
            throw new ArgumentException(
                "Unable to parse the supplied predicate, did you return a predicate where each left hand of the condition is a Model property?");
        this.pending.Filters.Add(visitor.Filter);

        return this;
    }


    /// <inheritdoc />
    [ImplementedCapability("database.using_modifiers.limit")]
    public IPostgrestTable<TModel> Limit(int limit, string? foreignTableName = null)
    {
        this.pending.Window = this.pending.Window.LimitedTo(limit, foreignTableName);
        return this;
    }


    /// <inheritdoc />
    [ImplementedCapability("database.mutate.upsert")]
    public IPostgrestTable<TModel> OnConflict(string columnName)
    {
        this.onConflict = columnName;
        return this;
    }

    /// <inheritdoc />
    public IPostgrestTable<TModel> OnConflict(Expression<Func<TModel, object>> predicate)
    {
        var visitor = new SelectExpressionVisitor();
        visitor.Visit(predicate);

        if (visitor.Columns.Count == 0)
            throw new ArgumentException("Expected predicate to return a reference to a Model column.");

        if (visitor.Columns.Count > 1)
            throw new ArgumentException("Only one column should be returned from the predicate.");
        this.OnConflict(visitor.Columns.First());

        return this;
    }


    /// <inheritdoc />
    public IPostgrestTable<TModel> Columns(string[] columns)
    {
        foreach (var column in columns) this.columns.Add(column);

        return this;
    }


    /// <inheritdoc />
    public IPostgrestTable<TModel> Columns(Expression<Func<TModel, object[]>> predicate)
    {
        var visitor = new SelectExpressionVisitor();
        visitor.Visit(predicate);

        if (visitor.Columns.Count == 0)
            throw new ArgumentException("Expected predicate to return an array of references to a Model column.");

        return this.Columns(visitor.Columns.ToArray());
    }


    /// <inheritdoc />
    [ImplementedCapability("database.using_modifiers.limit")]
    public IPostgrestTable<TModel> Offset(int offset, string? foreignTableName = null)
    {
        this.pending.Window = this.pending.Window.StartingAfter(offset, foreignTableName);
        return this;
    }


    /// <inheritdoc />
    [ImplementedCapability("database.using_modifiers.max_affected_rows")]
    public IPostgrestTable<TModel> MaxAffected(int rows)
    {
        this.affectedRowsLimit = AffectedRowsLimit.Of(rows);
        return this;
    }


    /// <inheritdoc />
    [ImplementedCapability("database.using_modifiers.dry_run")]
    public IPostgrestTable<TModel> DryRun()
    {
        this.dryRun = true;
        return this;
    }


    /// <inheritdoc />
    [ImplementedCapability("database.using_modifiers.strip_nulls")]
    public IPostgrestTable<TModel> StripNulls()
    {
        this.pending.Representation = this.pending.Representation.WithNullsStripped();
        return this;
    }


    /// <inheritdoc />
    [ImplementedCapability("database.mutate.insert")]
    public Task<ModeledResponse<TModel>> Insert(TModel model, QueryOptions? options = null,
        CancellationToken cancellationToken = default) =>
        this.PerformInsert(model, options, cancellationToken);


    /// <inheritdoc />
    [ImplementedCapability("database.mutate.bulk_rows_with_differing_fields")]
    public Task<ModeledResponse<TModel>> Insert(ICollection<TModel> models, QueryOptions? options = null,
        CancellationToken cancellationToken = default) =>
        this.PerformInsert(models, options, cancellationToken);


    /// <inheritdoc />
    [ImplementedCapability("database.mutate.upsert")]
    public Task<ModeledResponse<TModel>> Upsert(TModel model, QueryOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        options = options?.Clone() ?? new QueryOptions();

        // Enforce Upsert
        options.Upsert = true;

        return this.PerformInsert(model, options, cancellationToken);
    }


    /// <inheritdoc />
    [ImplementedCapability("database.mutate.bulk_rows_with_differing_fields")]
    public Task<ModeledResponse<TModel>> Upsert(ICollection<TModel> model, QueryOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        options = options?.Clone() ?? new QueryOptions();

        // Enforce Upsert
        options.Upsert = true;

        return this.PerformInsert(model, options, cancellationToken);
    }


    /// <inheritdoc />
    [ImplementedCapability("database.mutate.update")]
    public IPostgrestTable<TModel> Set(Expression<Func<TModel, object>> keySelector, object? value)
    {
        var visitor = new SetExpressionVisitor();
        visitor.Visit(keySelector);

        if (visitor.Column == null || visitor.ExpectedType == null)
            throw new ArgumentException(
                "Expression should return a KeyValuePair with a key of a Model Property and a value.");

        if (value == null && visitor.ExpectedType.IsValueType)
        {
            if (Nullable.GetUnderlyingType(visitor.ExpectedType) == null)
                throw new ArgumentException(
                    $"Expected Value to be of Type: {visitor.ExpectedType.Name}, instead received: {null}.");
        }
        else if (value != null && !visitor.ExpectedType.IsInstanceOfType(value))
        {
            throw new ArgumentException(string.Format("Expected Value to be of Type: {0}, instead received: {1}.",
                visitor.ExpectedType.Name, value.GetType().Name));
        }

        this.setData.Add(visitor.Column, value);

        return this;
    }


    /// <inheritdoc />
    public IPostgrestTable<TModel> Set(Expression<Func<TModel, KeyValuePair<object, object?>>> keyValuePairExpression)
    {
        var visitor = new SetExpressionVisitor();
        visitor.Visit(keyValuePairExpression);

        if (visitor.Column == null || visitor.Value == default)
            throw new ArgumentException(
                "Expression should return a KeyValuePair with a key of a Model Property and a value.");
        this.setData.Add(visitor.Column, visitor.Value);

        return this;
    }


    /// <inheritdoc />
    [ImplementedCapability("database.mutate.update")]
    public Task<ModeledResponse<TModel>> Update(QueryOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        options ??= new QueryOptions();

        if (this.setData.Keys.Count == 0)
            throw new ArgumentException("No data has been set to update, was `Set` called?");
        this.method = new HttpMethod("PATCH");

        var request = this.Send<TModel>(this.method, this.setData, options.ToHeaders(), cancellationToken, isUpdate: true);
        this.Clear();

        return request;
    }


    /// <inheritdoc />
    public Task<ModeledResponse<TModel>> Update(TModel model, QueryOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        options ??= new QueryOptions();
        this.method = new HttpMethod("PATCH");
        this.Match(model);

        var request = this.Send<TModel>(this.method, model, options.ToHeaders(), cancellationToken, isUpdate: true);
        this.Clear();

        return request;
    }


    /// <inheritdoc />
    [ImplementedCapability("database.mutate.delete")]
    public Task<ModeledResponse<TModel>> Delete(QueryOptions? options = null, CancellationToken cancellationToken = default)
    {
        options ??= new QueryOptions();
        this.method = HttpMethod.Delete;
        var request = this.Send<TModel>(this.method, null, options.ToHeaders(), cancellationToken);
        this.Clear();
        return request;
    }


    /// <inheritdoc />
    public Task<ModeledResponse<TModel>> Delete(TModel model, QueryOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        this.Match(model);
        return this.Delete(options, cancellationToken);
    }


    /// <inheritdoc />
    public async Task<int> Count(CountType type, CancellationToken cancellationToken = default)
    {
        this.method = HttpMethod.Head;

        var attr = type.GetAttribute<MapToAttribute>();

        var headers = new Dictionary<string, string>
        {
            { "Prefer", $"count={attr?.Mapping}" }
        };

        var request = this.Send(this.method, null, headers, cancellationToken);
        this.Clear();

        var response = await request;
        var countStr = response.ResponseMessage?.Content.Headers.GetValues("Content-Range").FirstOrDefault();

        // Returns X-Y/COUNT [0-3/4]
        return int.Parse(countStr?.Split('/')[1] ?? throw new InvalidOperationException());
    }


    /// <inheritdoc />
    [ImplementedCapability("database.using_modifiers.maybe_single_row")]
    public async Task<TModel?> Single(CancellationToken cancellationToken = default)
    {
        this.method = HttpMethod.Get;

        // Fetch a list and enforce cardinality client-side, as postgrest-js's maybeSingle() does:
        // asking PostgREST for a single object answers zero rows and several rows with the same 406.
        var request = this.Send<TModel>(this.method, null, null, cancellationToken);
        this.Clear();

        var result = await request;

        if (result.Models.Count > 1)
            throw new PostgrestException($"The query matched {result.Models.Count} rows when at most one was expected.")
            {
                Response = result.ResponseMessage,
                StatusCode = (int) HttpStatusCode.NotAcceptable
            };

        return result.Models.FirstOrDefault();
    }

    /// <inheritdoc />
    [ImplementedCapability("database.using_modifiers.single_row")]
    public async Task<TModel> SingleOrThrowAsync(CancellationToken cancellationToken = default)
    {
        this.method = HttpMethod.Get;
        this.pending.Representation = this.pending.Representation.AsSingleObject();
        var request = this.Send<TModel>(this.method, null, null, cancellationToken);
        this.Clear();
        return OnlyRowOf(await request.ConfigureAwait(false));
    }

    private static TModel OnlyRowOf(ModeledResponse<TModel> response) =>
        response.Models.Count == 1
            ? response.Models[0]
            : throw new PostgrestException($"The query matched {response.Models.Count} rows when exactly one was expected.")
            {
                Response = response.ResponseMessage,
                StatusCode = (int) HttpStatusCode.NotAcceptable,
                Reason = FailureHint.Reason.UnexpectedRowCount
            };

    /// <inheritdoc />
    [ImplementedCapability("database.using_modifiers.format_csv")]
    public async Task<string> GetCsvAsync(CancellationToken cancellationToken = default)
    {
        this.method = HttpMethod.Get;
        this.pending.Representation = this.pending.Representation.AsCsv();
        var request = this.Send(this.method, null, null, cancellationToken);
        this.Clear();
        return (await request.ConfigureAwait(false)).Content!;
    }

    /// <inheritdoc />
    [ImplementedCapability("database.using_modifiers.format_geojson")]
    public async Task<GeoJsonFeatureCollection<TModel>> GetGeoJsonAsync(CancellationToken cancellationToken = default)
    {
        this.method = HttpMethod.Get;
        this.pending.Representation = this.pending.Representation.AsGeoJson();
        var request = this.Send(this.method, null, null, cancellationToken);
        this.Clear();
        var collection = Helpers.DeserializeBody<GeoJsonFeatureCollection<TModel>>(await request.ConfigureAwait(false), this.serializerSettings)!;
        foreach (var feature in collection.Features)
            feature.Properties.AttachTo(this.BaseUrl, this.options, this.GetHeaders);
        return collection;
    }

    /// <inheritdoc />
    [ImplementedCapability("database.using_modifiers.explain")]
    public async Task<JsonElement> ExplainAsync(ExplainOptions? options = null, CancellationToken cancellationToken = default)
    {
        this.method = HttpMethod.Get;
        var request = this.Send(this.method, null, PlanRequestHeaders(options ?? new ExplainOptions()), cancellationToken);
        this.Clear();
        return Helpers.DeserializeBody<JsonElement>(await request.ConfigureAwait(false), this.serializerSettings);
    }

    private static Dictionary<string, string> PlanRequestHeaders(ExplainOptions options) =>
        new() { ["Accept"] = options.MediaType };

    /// <inheritdoc />
    [ImplementedCapability("database.using_modifiers.request_cancellation", "Every terminal (Get/Insert/Update/Delete/Single/Count) accepts a CancellationToken.")]
    public Task<ModeledResponse<TModel>> Get(CancellationToken cancellationToken = default, CountType type = CountType.Estimated)
    {
        var attr = type.GetAttribute<MapToAttribute>();

        var headers = new Dictionary<string, string>
        {
            { "Prefer", $"count={attr?.Mapping}" }
        };

        var request = this.Send<TModel>(this.method, null, headers, cancellationToken);
        this.Clear();

        return request;
    }

    /// <summary>
    /// Generates the encoded URL with defined query parameters that will be sent to the Postgrest API.
    /// </summary>
    /// <returns></returns>
    public string GenerateUrl()
    {
        var builder = new UriBuilder($"{this.BaseUrl}/{this.TableName}");
        var query = HttpUtility.ParseQueryString(builder.Query);

        foreach (var param in this.options.QueryParams)
            query.Add(param.Key, param.Value);

        if (this.options.Headers.TryGetValue("apikey", out var header))
            query.Add("apikey", header);

        if (this.columns.Count > 0)
            query["columns"] = string.Join(",", this.columns);

        this.pending.WriteConstraintsTo(query);

        if (this.references.Count > 0)
        {
            query["select"] ??= "*";

            foreach (var reference in this.references)
            {
                if ((this.method == HttpMethod.Get && !reference.IncludeInQuery) ||
                    (this.method == HttpMethod.Post && reference.IgnoreOnInsert) ||
                    (this.method == new HttpMethod("PATCH") && reference.IgnoreOnUpdate) || this.method == HttpMethod.Delete) continue;

                var columns = string.Join(",", reference.Columns.ToArray());

                if (!string.IsNullOrEmpty(reference.ForeignKey))
                {
                    if (reference.UseInnerJoin)
                        query["select"] += $",{reference.ColumnName}:{reference.ForeignKey}!inner({columns})";
                    else
                        query["select"] += $",{reference.ColumnName}:{reference.ForeignKey}({columns})";
                }
                else
                {
                    if (reference.UseInnerJoin)
                        query["select"] += $",{reference.TableName}!inner({columns})";
                    else
                        query["select"] += $",{reference.TableName}({columns})";
                }
            }
        }

        if (!string.IsNullOrEmpty(this.onConflict))
            query["on_conflict"] = this.onConflict;

        this.pending.Window.WriteTo(query);

        builder.Query = query.ToString();
        return builder.Uri.ToString();
    }

    /// <summary>
    /// Transforms an object into a string mapped list/dictionary using the per-operation
    /// <see cref="JsonSerializerOptions"/>. The serialized payload is re-parsed into the loose object
    /// graph sent on the wire; <see cref="PostgrestSerializerOptions.Passthrough"/> keeps date/time values
    /// as their serialized strings so the column converters' formatting passes through verbatim (parsing
    /// them back into <see cref="DateTime"/> would let the default handling shift an unspecified-kind
    /// `date` to the previous day in timezones ahead of UTC).
    /// </summary>
    /// <param name="data"></param>
    /// <param name="isInsert"></param>
    /// <param name="isUpdate"></param>
    /// <param name="isUpsert"></param>
    /// <returns></returns>
    private object? PrepareRequestData(object? data, bool isInsert = false, bool isUpdate = false,
        bool isUpsert = false)
    {
        if (data == null) return new Dictionary<string, string>();

        var operation = isUpsert ? PostgrestOperation.Upsert :
            isInsert ? PostgrestOperation.Insert :
            isUpdate ? PostgrestOperation.Update : PostgrestOperation.None;

        var writeOptions = PostgrestSerializerOptions.Build(this.options.SerializeEnumsAsStrings, operation);

        var serialized = JsonSerializer.Serialize(data, data.GetType(), writeOptions);

        // Check if data is a Collection for the Insert Bulk case
        if (data is ICollection<TModel>)
            return JsonSerializer.Deserialize<List<object>>(serialized, PostgrestSerializerOptions.Passthrough);

        return JsonSerializer.Deserialize<Dictionary<string, object>>(serialized, PostgrestSerializerOptions.Passthrough);
    }

    internal KeyValuePair<string, string> PrepareFilter(IPostgrestQueryFilter filter) => FilterParameter.From(filter);

    /// <inheritdoc />
    public void Clear()
    {
        this.pending.Clear();
        this.columns.Clear();
        this.setData.Clear();
        this.onConflict = null;
        this.affectedRowsLimit = null;
        this.dryRun = false;
    }


    /// <summary>
    /// Performs an INSERT Request.
    /// </summary>
    /// <param name="data"></param>
    /// <param name="options"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    private Task<ModeledResponse<TModel>> PerformInsert(object data, QueryOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        this.method = HttpMethod.Post;
        options ??= new QueryOptions();

        if (!string.IsNullOrEmpty(options.OnConflict)) this.OnConflict(options.OnConflict!);

        var request = this.Send<TModel>(this.method, data, options.ToHeaders(), cancellationToken, isInsert: true,
            isUpsert: options.Upsert);
        this.Clear();

        return request;
    }

    private Task<BaseResponse> Send(HttpMethod method, object? data, Dictionary<string, string>? headers = null,
        CancellationToken cancellationToken = default, bool isInsert = false,
        bool isUpdate = false, bool isUpsert = false)
    {
        var requestHeaders = Helpers.PrepareRequestHeaders(method, headers, this.options, this.pending.Window.RangeFrom ?? int.MinValue, this.pending.Window.RangeTo ?? int.MinValue);

        if (this.GetHeaders != null)
        {
            requestHeaders = this.GetHeaders().MergeLeft(requestHeaders);
        }

        this.affectedRowsLimit?.ApplyTo(method, requestHeaders);
        this.RequestRollbackOnDryRun(requestHeaders);

        this.pending.Representation.ApplyTo(requestHeaders);

        var url = this.GenerateUrl();
        var preparedData = this.PrepareRequestData(data, isInsert, isUpdate, isUpsert);

        Hooks.Instance.NotifyOnRequestPreparedHandlers(this, this.options, method, url, this.serializerSettings,
            preparedData, requestHeaders);

        Debugger.Instance.Log(this,
            $"Request [{method}] at {DateTime.Now.ToLocalTime()}\n" +
            $"Headers:\n\t{JsonSerializer.Serialize(requestHeaders, PostgrestSerializerOptions.Passthrough)}\n" +
            $"Data:\n\t{JsonSerializer.Serialize(preparedData, PostgrestSerializerOptions.Passthrough)}");

        var call = PostgrestCall.OnTable(PostgrestInstrumentation.ResolveOperation(method, isInsert, isUpdate, isUpsert), this.TableName);
        return Helpers.MakeRequestAsync(this.options, this.httpClient, method, call, url, this.serializerSettings, preparedData, requestHeaders,
            cancellationToken);
    }

    private Task<ModeledResponse<TU>> Send<TU>(HttpMethod method, object? data,
        Dictionary<string, string>? headers = null, CancellationToken cancellationToken = default,
        bool isInsert = false,
        bool isUpdate = false, bool isUpsert = false) where TU : BaseModel, new()
    {
        var requestHeaders = Helpers.PrepareRequestHeaders(method, headers, this.options, this.pending.Window.RangeFrom ?? int.MinValue, this.pending.Window.RangeTo ?? int.MinValue);

        if (this.GetHeaders != null)
            requestHeaders = this.GetHeaders().MergeLeft(requestHeaders);

        this.affectedRowsLimit?.ApplyTo(method, requestHeaders);
        this.RequestRollbackOnDryRun(requestHeaders);

        this.pending.Representation.ApplyTo(requestHeaders);

        var preparedData = this.PrepareRequestData(data, isInsert, isUpdate, isUpsert);
        this.SpecifyColumnsOfBulkRows(preparedData);
        var url = this.GenerateUrl();

        Hooks.Instance.NotifyOnRequestPreparedHandlers(this, this.options, method, url, this.serializerSettings,
            preparedData, requestHeaders);

        Debugger.Instance.Log(this,
            $"Request [{method}] at {DateTime.Now.ToLocalTime()}\n" +
            $"Headers:\n\t{JsonSerializer.Serialize(requestHeaders, PostgrestSerializerOptions.Passthrough)}\n" +
            $"Data:\n\t{JsonSerializer.Serialize(preparedData, PostgrestSerializerOptions.Passthrough)}");

        var call = PostgrestCall.OnTable(PostgrestInstrumentation.ResolveOperation(method, isInsert, isUpdate, isUpsert), this.TableName);
        return Helpers.MakeRequestAsync<TU>(this.options, this.httpClient, method, call, url, this.serializerSettings, preparedData, requestHeaders, this.GetHeaders, cancellationToken);
    }

    private void RequestRollbackOnDryRun(Dictionary<string, string> headers)
    {
        if (this.dryRun)
            PreferHeader.Append(headers, "tx=rollback");
    }

    private void SpecifyColumnsOfBulkRows(object? preparedData)
    {
        if (this.columns.Count == 0)
            this.columns.AddRange(BulkColumns.UnionOf(preparedData));
    }

    private static string FindTableName(object? obj = null)
    {
        var type = obj == null ? typeof(TModel) : obj is Type t ? t : obj.GetType();
        var attr = Attribute.GetCustomAttribute(type, typeof(TableAttribute));

        if (attr is TableAttribute tableAttr)
        {
            return tableAttr.Name;
        }

        return type.Name;
    }
}
