using Supabase.Core.Attributes;
#pragma warning disable CS1591
namespace Supabase.Postgrest;


/// <summary>
/// The operators, orderings and count kinds used to build queries.
/// </summary>
public static class Constants
{
    /// <summary>
    /// The filter operators PostgREST supports.
    /// See <see href="https://postgrest.org/en/stable/references/api/tables_views.html#operators"/>.
    /// </summary>
    public enum Operator
    {
        /// <summary>
        /// Combines filters so a row must match all of them. Used by <see cref="Interfaces.IPostgrestTable{TModel}.And"/>.
        /// </summary>
        [MapTo("and")]
        And,
        /// <summary>
        /// Combines filters so a row must match at least one of them. Used by <see cref="Interfaces.IPostgrestTable{TModel}.Or"/>.
        /// </summary>
        [MapTo("or")]
        [ImplementedCapability("database.using_filters.or")]
        Or,
        /// <summary>
        /// Keeps the rows where the column equals the value (<c>=</c>).
        /// </summary>
        [MapTo("eq")]
        [ImplementedCapability("database.using_filters.eq")]
        Equals,
        /// <summary>
        /// Keeps the rows where the column is greater than the value (<c>&gt;</c>).
        /// </summary>
        [MapTo("gt")]
        [ImplementedCapability("database.using_filters.gt")]
        GreaterThan,
        /// <summary>
        /// Keeps the rows where the column is greater than or equal to the value (<c>&gt;=</c>).
        /// </summary>
        [MapTo("gte")]
        [ImplementedCapability("database.using_filters.gte")]
        GreaterThanOrEqual,
        /// <summary>
        /// Keeps the rows where the column is less than the value (<c>&lt;</c>).
        /// </summary>
        [MapTo("lt")]
        [ImplementedCapability("database.using_filters.lt")]
        LessThan,
        /// <summary>
        /// Keeps the rows where the column is less than or equal to the value (<c>&lt;=</c>).
        /// </summary>
        [MapTo("lte")]
        [ImplementedCapability("database.using_filters.lte")]
        LessThanOrEqual,
        /// <summary>
        /// Keeps the rows where the column does not equal the value (<c>&lt;&gt;</c>).
        /// </summary>
        [MapTo("neq")]
        [ImplementedCapability("database.using_filters.neq")]
        NotEqual,
        /// <summary>
        /// Keeps the rows where the column matches the pattern, case-sensitively (<c>LIKE</c>). <c>%</c> is the wildcard.
        /// </summary>
        [MapTo("like")]
        [ImplementedCapability("database.using_filters.like")]
        Like,
        /// <summary>
        /// Keeps the rows where the column matches the pattern, case-insensitively (<c>ILIKE</c>). <c>%</c> is the wildcard.
        /// </summary>
        [MapTo("ilike")]
        [ImplementedCapability("database.using_filters.ilike")]
        ILike,
        /// <summary>
        /// Keeps the rows where the column equals one of the values in a list.
        /// </summary>
        [MapTo("in")]
        [ImplementedCapability("database.using_filters.in")]
        In,
        /// <summary>
        /// Keeps the rows where the column is <c>null</c>, <c>true</c> or <c>false</c> (<c>IS</c>).
        /// </summary>
        [MapTo("is")]
        [ImplementedCapability("database.using_filters.is")]
        Is,
        /// <summary>
        /// Full text search with <c>to_tsquery</c>. The criterion is a <see cref="FullTextSearchConfig"/>.
        /// </summary>
        [MapTo("fts")]
        [ImplementedCapability("database.using_filters.text_search", "FTS family: fts/plfts/phfts/wfts.")]
        FTS,
        /// <summary>
        /// Full text search with <c>plainto_tsquery</c>. The criterion is a <see cref="FullTextSearchConfig"/>.
        /// </summary>
        [MapTo("plfts")]
        [ImplementedCapability("database.using_filters.text_search", "FTS family: fts/plfts/phfts/wfts.")]
        PLFTS,
        /// <summary>
        /// Full text search with <c>phraseto_tsquery</c>. The criterion is a <see cref="FullTextSearchConfig"/>.
        /// </summary>
        [MapTo("phfts")]
        [ImplementedCapability("database.using_filters.text_search", "FTS family: fts/plfts/phfts/wfts.")]
        PHFTS,
        /// <summary>
        /// Full text search with <c>websearch_to_tsquery</c>. The criterion is a <see cref="FullTextSearchConfig"/>.
        /// </summary>
        [MapTo("wfts")]
        [ImplementedCapability("database.using_filters.text_search", "FTS family: fts/plfts/phfts/wfts.")]
        WFTS,
        /// <summary>
        /// Keeps the rows where the array, range or JSON column contains every given value (<c>@&gt;</c>). The criterion is a
        /// list, a dictionary, an <see cref="IntRange"/>, or a string sent as a literal of the column's type, such as a
        /// <c>tsrange</c> or a <c>circle</c>.
        /// </summary>
        [MapTo("cs")]
        [ImplementedCapability("database.using_filters.contains")]
        Contains,
        /// <summary>
        /// Keeps the rows where every element of the array, range or JSON column is among the given values (<c>&lt;@</c>). The
        /// criterion is a list, a dictionary, an <see cref="IntRange"/>, or a string sent as a literal of the column's type.
        /// </summary>
        [MapTo("cd")]
        [ImplementedCapability("database.using_filters.contained_by")]
        ContainedIn,
        /// <summary>
        /// Keeps the rows where the array or range column shares at least one element with the given values (<c>&amp;&amp;</c>).
        /// The criterion is a list, an <see cref="IntRange"/>, or a string sent as a literal of the column's type.
        /// </summary>
        [MapTo("ov")]
        [ImplementedCapability("database.using_filters.overlaps")]
        Overlap,
        /// <summary>
        /// Keeps the rows where the range column is strictly left of the given range (<c>&lt;&lt;</c>).
        /// </summary>
        [MapTo("sl")]
        [ImplementedCapability("database.using_filters.range_lt")]
        StrictlyLeft,
        /// <summary>
        /// Keeps the rows where the range column is strictly right of the given range (<c>&gt;&gt;</c>).
        /// </summary>
        [MapTo("sr")]
        [ImplementedCapability("database.using_filters.range_gt")]
        StrictlyRight,
        /// <summary>
        /// Keeps the rows where the range column does not extend to the right of the given range (<c>&amp;&lt;</c>).
        /// </summary>
        [MapTo("nxr")]
        [ImplementedCapability("database.using_filters.range_lte")]
        NotRightOf,
        /// <summary>
        /// Keeps the rows where the range column does not extend to the left of the given range (<c>&amp;&gt;</c>).
        /// </summary>
        [MapTo("nxl")]
        [ImplementedCapability("database.using_filters.range_gte")]
        NotLeftOf,
        /// <summary>
        /// Keeps the rows where the range column is adjacent to the given range (<c>-|-</c>).
        /// </summary>
        [MapTo("adj")]
        [ImplementedCapability("database.using_filters.range_adjacent")]
        Adjacent,
        /// <summary>
        /// Negates a filter. Used by <see cref="Interfaces.IPostgrestTable{TModel}.Not(Interfaces.IPostgrestQueryFilter)"/>.
        /// </summary>
        [MapTo("not")]
        [ImplementedCapability("database.using_filters.not")]
        Not,
        /// <summary>
        /// Keeps the rows where the column matches any of the patterns, case-sensitively. <c>%</c> is the wildcard.
        /// The criterion is a <c>List&lt;string&gt;</c> of patterns; it is sent as <c>like(any).{...}</c>.
        /// </summary>
        /// <example>
        /// <code><![CDATA[
        /// var users = await client.Table<User>()
        ///     .Filter("username", Operator.LikeAny, new List<string> { "super%", "kiwi%" })
        ///     .Get();
        /// ]]></code>
        /// </example>
        [MapTo("like(any)")]
        [ImplementedCapability("database.using_filters.like_any")]
        LikeAny,
        /// <summary>
        /// Keeps the rows where the column matches all of the patterns, case-sensitively. <c>%</c> is the wildcard.
        /// The criterion is a <c>List&lt;string&gt;</c> of patterns; it is sent as <c>like(all).{...}</c>.
        /// </summary>
        /// <example>
        /// <code><![CDATA[
        /// var users = await client.Table<User>()
        ///     .Filter("username", Operator.LikeAll, new List<string> { "super%", "%bot" })
        ///     .Get();
        /// ]]></code>
        /// </example>
        [MapTo("like(all)")]
        [ImplementedCapability("database.using_filters.like_all")]
        LikeAll,
        /// <summary>
        /// Keeps the rows where the column matches any of the patterns, case-insensitively. <c>%</c> is the wildcard.
        /// The criterion is a <c>List&lt;string&gt;</c> of patterns; it is sent as <c>ilike(any).{...}</c>.
        /// </summary>
        /// <example>
        /// <code><![CDATA[
        /// var users = await client.Table<User>()
        ///     .Filter("username", Operator.ILikeAny, new List<string> { "SUPER%", "KIWI%" })
        ///     .Get();
        /// ]]></code>
        /// </example>
        [MapTo("ilike(any)")]
        [ImplementedCapability("database.using_filters.ilike_any")]
        ILikeAny,
        /// <summary>
        /// Keeps the rows where the column matches all of the patterns, case-insensitively. <c>%</c> is the wildcard.
        /// The criterion is a <c>List&lt;string&gt;</c> of patterns; it is sent as <c>ilike(all).{...}</c>.
        /// </summary>
        /// <example>
        /// <code><![CDATA[
        /// var users = await client.Table<User>()
        ///     .Filter("username", Operator.ILikeAll, new List<string> { "%SUPER%", "%BOT%" })
        ///     .Get();
        /// ]]></code>
        /// </example>
        [MapTo("ilike(all)")]
        [ImplementedCapability("database.using_filters.ilike_all")]
        ILikeAll,
        /// <summary>
        /// Keeps the rows where the column matches a POSIX regular expression, case-sensitively (the <c>~</c> operator).
        /// The criterion is the pattern, sent as is; it is sent as <c>match.pattern</c>.
        /// </summary>
        /// <example>
        /// <code><![CDATA[
        /// var users = await client.Table<User>()
        ///     .Filter("username", Operator.RegexMatch, "^kiwi")
        ///     .Get();
        /// ]]></code>
        /// </example>
        [MapTo("match")]
        [ImplementedCapability("database.using_filters.regex")]
        RegexMatch,
        /// <summary>
        /// Keeps the rows where the column matches a POSIX regular expression, case-insensitively (the <c>~*</c> operator).
        /// The criterion is the pattern, sent as is; it is sent as <c>imatch.pattern</c>.
        /// </summary>
        /// <example>
        /// <code><![CDATA[
        /// var users = await client.Table<User>()
        ///     .Filter("username", Operator.RegexIMatch, "^KIWI")
        ///     .Get();
        /// ]]></code>
        /// </example>
        [MapTo("imatch")]
        [ImplementedCapability("database.using_filters.regex_icase")]
        RegexIMatch,
        /// <summary>
        /// Keeps the rows where the column IS DISTINCT FROM the value: a null-safe inequality, where a null column
        /// differs from any value. It is sent as <c>isdistinct.value</c>; a <c>null</c> criterion is sent as
        /// <c>not.is.null</c>, since PostgREST reads <c>isdistinct.null</c> as the text <c>null</c>.
        /// </summary>
        /// <example>
        /// <code><![CDATA[
        /// var users = await client.Table<User>()
        ///     .Filter("favorite_name", Operator.IsDistinct, "Rex")
        ///     .Get();
        /// ]]></code>
        /// </example>
        [MapTo("isdistinct")]
        [ImplementedCapability("database.using_filters.is_distinct")]
        IsDistinct,
    }

    /// <summary>
    /// The direction rows are ordered in.
    /// </summary>
    public enum Ordering
    {
        /// <summary>
        /// Smallest values first.
        /// </summary>
        [MapTo("asc")]
        Ascending,
        /// <summary>
        /// Largest values first.
        /// </summary>
        [MapTo("desc")]
        Descending,
    }

    /// <summary>
    /// Where null values come when rows are ordered.
    /// See <see href="https://postgrest.org/en/stable/references/api/tables_views.html#ordering"/>.
    /// </summary>
    public enum NullPosition
    {
        /// <summary>
        /// Null values come before the others.
        /// </summary>
        [MapTo("nullsfirst")]
        First,
        /// <summary>
        /// Null values come after the others.
        /// </summary>
        [MapTo("nullslast")]
        Last
    }

    /// <summary>
    /// How Postgres counts the rows a query matches.
    /// See <see href="https://postgrest.org/en/stable/references/api/pagination_count.html"/>.
    /// </summary>
    public enum CountType
    {
        /// <summary>
        /// Counts the rows exactly, with <c>COUNT(*)</c>. Slow on large tables.
        /// </summary>
        [MapTo("exact")]
        Exact,
        /// <summary>
        /// Uses the row count the Postgres planner estimates. Fast but approximate.
        /// </summary>
        [MapTo("planned")]
        Planned,
        /// <summary>
        /// Counts exactly up to the server's <c>db-max-rows</c>, and uses the planner's estimate beyond it.
        /// </summary>
        [MapTo("estimated")]
        Estimated
    }
}
