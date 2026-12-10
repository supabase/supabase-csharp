using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Web;
using Supabase.Core.Attributes;
using Supabase.Core.Extensions;
using Supabase.Postgrest.Attributes;
using Supabase.Postgrest.Common;
using Supabase.Postgrest.Explain;
using Supabase.Postgrest.Extensions;
using Supabase.Postgrest.GetGeoJson;
using Supabase.Postgrest.Interfaces;
using Supabase.Postgrest.LimitAffectedRows;
using Supabase.Postgrest.Linq;
using Supabase.Postgrest.Models;
using Supabase.Postgrest.QueryTableByName;
using Supabase.Postgrest.ReadProjection;
using Supabase.Postgrest.Responses;
using Supabase.Postgrest.RetryTransientFailures;
using Supabase.Postgrest.WriteRowValues;
using static Supabase.Postgrest.Constants;

namespace Supabase.Postgrest;

/// <summary>
/// The query builder for one table or view, created from a model derived from <see cref="BaseModel"/>.
/// </summary>
/// <typeparam name="TModel">Model derived from `BaseModel`.</typeparam>
public class Table<TModel> : IPostgrestTable<TModel> where TModel : BaseModel, new()
{
    /// <inheritdoc />
    public string BaseUrl { get; }

    /// <inheritdoc />
    public string TableName { get; }

    /// <inheritdoc />
    public string Schema => this.options.Schema;

    /// <inheritdoc />
    public Func<Dictionary<string, string>>? GetHeaders { get; set; }

    private readonly ClientOptions options;
    private readonly JsonSerializerOptions serializerSettings;
    private readonly HttpClient? httpClient;
    private readonly RelationName? relation;

    private HttpMethod method = HttpMethod.Get;

    #region Pending Query State

    private readonly PendingQuery pending = new();
    private readonly List<string> columns = new();

    private readonly Dictionary<object, object?> setData = new();

    private readonly List<ReferenceAttribute> references = new();

    private string? onConflict;

    private AffectedRowsLimit? affectedRowsLimit;

    private bool dryRun;

    private AutoRetry? requestedRetry;

    #endregion

    /// <summary>
    /// Creates a query builder for the table <typeparamref name="TModel"/> maps. Usually obtained from
    /// <see cref="IPostgrestClient.Table{T}()"/> instead, which passes the client's settings.
    /// </summary>
    /// <param name="baseUrl">The PostgREST API URL, such as <c>http://localhost:3000</c>, without a trailing slash.</param>
    /// <param name="serializerSettings">The JSON options used to read and write rows, such as <see cref="Client.SerializerSettings"/> returns.</param>
    /// <param name="options">Optional client configuration.</param>
    public Table(string baseUrl, JsonSerializerOptions serializerSettings, ClientOptions? options = null)
    {
        this.BaseUrl = baseUrl;
        this.options = (options ?? new ClientOptions()).ForTableIn(FindTableSchema());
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

    /// <summary>
    /// Creates a query builder for the table or view named <paramref name="tableName"/>, whose rows have the shape
    /// <typeparamref name="TModel"/> maps. Usually obtained from <see cref="IPostgrestClient.From{T}(string)"/> instead,
    /// which passes the client's settings.
    /// </summary>
    /// <param name="baseUrl">The PostgREST API URL, such as <c>http://localhost:3000</c>, without a trailing slash.</param>
    /// <param name="tableName">The table or view to query, in place of the one the model's <see cref="TableAttribute"/> names.</param>
    /// <param name="serializerSettings">The JSON options used to read and write rows, such as <see cref="Client.SerializerSettings"/> returns.</param>
    /// <param name="options">The client configuration, or null for the defaults.</param>
    /// <exception cref="ArgumentException"><paramref name="tableName"/> is null, empty, whitespace, <c>.</c> or <c>..</c>.</exception>
    protected internal Table(string baseUrl, string tableName, JsonSerializerOptions serializerSettings, ClientOptions? options)
        : this(baseUrl, serializerSettings, options)
    {
        this.relation = RelationName.Of(tableName);
        this.TableName = this.relation.Value;
    }

    /// <inheritdoc />
    [ImplementedCapability("database.using_filters.eq")]
    public IPostgrestTable<TModel> Filter<TCriterion>(Expression<Func<TModel, object>> predicate, Operator op,
        TCriterion? criterion)
    {
        var column = ModelColumns.Only(predicate);

        return this.Filter(column, op, criterion);
    }

    /// <inheritdoc />
    public IPostgrestTable<TModel> Filter<TCriterion>(string columnName, Operator op, TCriterion? criterion)
    {
        this.pending.Filters.Add(FilterCriteria.For(columnName, op, criterion));
        return this;
    }

    /// <inheritdoc />
    [ImplementedCapability("database.using_filters.raw")]
    public IPostgrestTable<TModel> Filter(string columnName, string op, string criterion)
    {
        this.pending.AddRawFilter(columnName, op, criterion);
        return this;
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
        var column = ModelColumns.Only(predicate);

        return this.Not(new QueryFilter(column, op, criterion));
    }

    /// <inheritdoc />
    public IPostgrestTable<TModel> Not<TCriterion>(string columnName, Operator op, List<TCriterion> criteria) => this.Not(new QueryFilter(columnName, op, criteria.Cast<object>().ToList()));

    /// <inheritdoc />
    public IPostgrestTable<TModel> Not<TCriterion>(Expression<Func<TModel, object>> predicate, Operator op,
        List<TCriterion> criteria)
    {
        var column = ModelColumns.Only(predicate);

        return this.Not(new QueryFilter(column, op, criteria.Cast<object>().ToList()));
    }

    /// <inheritdoc />
    public IPostgrestTable<TModel> Not(string columnName, Operator op, Dictionary<string, object> criteria) => this.Not(new QueryFilter(columnName, op, criteria));

    /// <inheritdoc />
    public IPostgrestTable<TModel> Not(Expression<Func<TModel, object>> predicate, Operator op,
        Dictionary<string, object> criteria)
    {
        var column = ModelColumns.Only(predicate);

        return this.Not(new QueryFilter(column, op, criteria));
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
        this.pending.Filters.AddRange(FilterCriteria.ForPrimaryKey(model));
        return this;
    }

    /// <inheritdoc />
    public IPostgrestTable<TModel> Match(Dictionary<string, string> query)
    {
        this.pending.Filters.AddRange(FilterCriteria.ForEntries(query));
        return this;
    }

    /// <inheritdoc />
    [ImplementedCapability("database.using_modifiers.order", "Capability at parity, but the primary Order(\"col\", ...) form is stringly-typed (breaks silently on a property rename).")]
    public IPostgrestTable<TModel> Order(Expression<Func<TModel, object>> predicate, Ordering ordering,
        NullPosition nullPosition = NullPosition.First)
    {
        var column = ModelColumns.Only(predicate);

        return this.Order(column, ordering, nullPosition);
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
    public IPostgrestTable<TModel> Select(string columnQuery)
    {
        this.method = HttpMethod.Get;
        this.pending.ColumnQuery = columnQuery;
        return this;
    }

    /// <inheritdoc />
    public IPostgrestTable<TModel> Select(Expression<Func<TModel, object[]>> predicate) =>
        this.Select(string.Join(",", ModelColumns.Selected(predicate)));

    /// <inheritdoc />
    [ImplementedCapability("database.using_modifiers.relationship_embed")]
    public IPostgrestTable<TModel> Embed(RelatedRows relatedRows)
    {
        this.pending.Embeds.Add(relatedRows ?? throw new ArgumentNullException(nameof(relatedRows)));
        return this;
    }

    /// <inheritdoc />
    [ImplementedCapability("database.using_filters.eq")]
    public IPostgrestTable<TModel> Where(Expression<Func<TModel, bool>> predicate)
    {
        if (ModelColumns.Condition(predicate) is { } filter)
            this.pending.Filters.Add(filter);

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
        var column = ModelColumns.Only(predicate);
        this.OnConflict(column);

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
    [ImplementedCapability("database.configuration.auto_retry")]
    public IPostgrestTable<TModel> Retry(AutoRetry autoRetry)
    {
        this.requestedRetry = autoRetry;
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
    public Task<ModeledResponse<TModel>> InsertAsync(IPostgrestInsert<TModel> values, QueryOptions? options = null,
        CancellationToken cancellationToken = default) =>
        this.PostRows(this.OneRow(values?.Values, nameof(values)), Inserting(options), cancellationToken);

    /// <inheritdoc />
    public Task<ModeledResponse<TModel>> InsertManyAsync(IReadOnlyCollection<IPostgrestInsert<TModel>> values,
        QueryOptions? options = null, CancellationToken cancellationToken = default) =>
        this.PostRows(this.SeveralRows(values), Inserting(options), cancellationToken);

    /// <inheritdoc />
    public Task<ModeledResponse<TModel>> UpsertAsync(IPostgrestInsert<TModel> values, QueryOptions? options = null,
        CancellationToken cancellationToken = default) =>
        this.PostRows(this.OneRow(values?.Values, nameof(values)), Upserting(options), cancellationToken);

    /// <inheritdoc />
    public Task<ModeledResponse<TModel>> UpsertManyAsync(IReadOnlyCollection<IPostgrestInsert<TModel>> values,
        QueryOptions? options = null, CancellationToken cancellationToken = default) =>
        this.PostRows(this.SeveralRows(values), Upserting(options), cancellationToken);

    /// <inheritdoc />
    public Task<ModeledResponse<TModel>> UpdateAsync(IPostgrestUpdate<TModel> changes, QueryOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        var body = this.OneRow(changes?.Values, nameof(changes));
        this.method = new HttpMethod("PATCH");
        var request = this.Send<TModel>(this.method, body, (options ?? new QueryOptions()).ToHeaders(), cancellationToken, isUpdate: true);
        this.Clear();
        return request;
    }

    private RowValues OneRow(IReadOnlyDictionary<string, object?>? values, string parameter) =>
        RowValues.OfOneRow(values ?? throw new ArgumentNullException(parameter), this.serializerSettings);

    private RowValues SeveralRows(IReadOnlyCollection<IPostgrestInsert<TModel>>? values) =>
        RowValues.OfRows((values ?? throw new ArgumentNullException(nameof(values)))
            .Select(row => row?.Values ?? throw new ArgumentNullException(nameof(values)))
            .ToList(), this.serializerSettings);

    private Task<ModeledResponse<TModel>> PostRows(RowValues rows, QueryOptions options, CancellationToken cancellationToken)
    {
        if (rows.HoldsSeveralRows)
            options.MissingFields = QueryOptions.MissingFieldType.ColumnDefault;

        this.columns.AddRange(rows.Columns);
        return this.PerformInsert(rows, options, cancellationToken);
    }

    private static QueryOptions Inserting(QueryOptions? options)
    {
        var inserting = options?.Clone() ?? new QueryOptions();
        inserting.Upsert = false;
        return inserting;
    }

    private static QueryOptions Upserting(QueryOptions? options)
    {
        var upserting = options?.Clone() ?? new QueryOptions();
        upserting.Upsert = true;
        return upserting;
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

        return ContentRange.TotalOf(await request.ConfigureAwait(false));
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

        return SingleRow.AtMostOneOf(await request.ConfigureAwait(false));
    }

    /// <inheritdoc />
    [ImplementedCapability("database.using_modifiers.single_row")]
    public async Task<TModel> SingleOrThrowAsync(CancellationToken cancellationToken = default)
    {
        this.method = HttpMethod.Get;
        this.pending.Representation = this.pending.Representation.AsSingleObject();
        var request = this.Send<TModel>(this.method, null, null, cancellationToken);
        this.Clear();
        return SingleRow.ExactlyOneOf(await request.ConfigureAwait(false));
    }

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
            this.AttachToThisTable(feature.Properties);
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

    /// <inheritdoc />
    public async Task<IReadOnlyList<TResult>> GetAsync<TResult>(Expression<Func<TModel, TResult>> selection,
        CancellationToken cancellationToken = default)
    {
        var projection = Projection<TModel, TResult>.Of(selection);
        this.method = HttpMethod.Get;
        this.pending.ProjectedSelect = projection.Select;
        var request = this.Send<TModel>(this.method, null, null, cancellationToken);
        this.Clear();
        return (await request.ConfigureAwait(false)).Models.Select(projection.ApplyTo).ToList();
    }

    /// <inheritdoc />
    public string GenerateUrl()
    {
        var builder = new UriBuilder($"{this.BaseUrl}/{this.PathToTable}");
        var query = HttpUtility.ParseQueryString(builder.Query);

        foreach (var param in this.options.QueryParams)
            query.Add(param.Key, param.Value);

        if (this.columns.Count > 0)
            query["columns"] = string.Join(",", this.columns);

        this.pending.WriteConstraintsTo(query);

        if (this.references.Count > 0 && this.pending.ProjectedSelect is null)
        {
            query["select"] ??= "*";

            foreach (var reference in this.references)
            {
                if ((this.method == HttpMethod.Get && !reference.IncludeInQuery) ||
                    (this.method == HttpMethod.Post && reference.IgnoreOnInsert) ||
                    (this.method == new HttpMethod("PATCH") && reference.IgnoreOnUpdate) || this.method == HttpMethod.Delete) continue;

                query["select"] += $",{RelatedRows.For(reference).Render()}";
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

        if (data is RowValues) return data;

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
        this.requestedRetry = null;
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
        return Helpers.MakeRequestAsync(this.options, this.httpClient, method, call, this.requestedRetry, url, this.serializerSettings, preparedData, requestHeaders,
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
        var response = Helpers.MakeRequestAsync<TU>(this.options, this.httpClient, method, call, this.requestedRetry, url, this.serializerSettings, preparedData, requestHeaders, this.GetHeaders, cancellationToken);
        // Stryker disable once Conditional : re-attaching a model of the [Table] table to this table gives the URL, options and headers ModeledResponse already attached
        return this.relation is null ? response : this.AttachToThisTable(response);
    }

    private string PathToTable => this.relation?.Segment ?? this.TableName;

    private async Task<ModeledResponse<TU>> AttachToThisTable<TU>(Task<ModeledResponse<TU>> pending) where TU : BaseModel, new()
    {
        var response = await pending.ConfigureAwait(false);
        foreach (var model in response.Models)
            this.AttachToThisTable(model);
        return response;
    }

    private void AttachToThisTable(BaseModel model) => model.AttachTo(this.BaseUrl, this.options, this.GetHeaders, this.relation);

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

    private static string? FindTableSchema() =>
        (Attribute.GetCustomAttribute(typeof(TModel), typeof(TableAttribute)) as TableAttribute)?.Schema;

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
