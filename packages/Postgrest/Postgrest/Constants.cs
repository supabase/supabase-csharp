using Supabase.Core.Attributes;
#pragma warning disable CS1591
namespace Supabase.Postgrest;


public static class Constants
{
    /// <summary>
    /// See: https://postgrest.org/en/v7.0.0/api.html?highlight=operators#operators
    /// </summary>
    public enum Operator
    {
        [MapTo("and")]
        And,
        [MapTo("or")]
        [ImplementedCapability("database.using_filters.or")]
        Or,
        [MapTo("eq")]
        [ImplementedCapability("database.using_filters.eq")]
        Equals,
        [MapTo("gt")]
        [ImplementedCapability("database.using_filters.gt")]
        GreaterThan,
        [MapTo("gte")]
        [ImplementedCapability("database.using_filters.gte")]
        GreaterThanOrEqual,
        [MapTo("lt")]
        [ImplementedCapability("database.using_filters.lt")]
        LessThan,
        [MapTo("lte")]
        [ImplementedCapability("database.using_filters.lte")]
        LessThanOrEqual,
        [MapTo("neq")]
        [ImplementedCapability("database.using_filters.neq")]
        NotEqual,
        [MapTo("like")]
        [ImplementedCapability("database.using_filters.like")]
        Like,
        [MapTo("ilike")]
        [ImplementedCapability("database.using_filters.ilike")]
        ILike,
        [MapTo("in")]
        [ImplementedCapability("database.using_filters.in")]
        In,
        [MapTo("is")]
        [ImplementedCapability("database.using_filters.is")]
        Is,
        [MapTo("fts")]
        [ImplementedCapability("database.using_filters.text_search", "FTS family: fts/plfts/phfts/wfts.")]
        FTS,
        [MapTo("plfts")]
        [ImplementedCapability("database.using_filters.text_search", "FTS family: fts/plfts/phfts/wfts.")]
        PLFTS,
        [MapTo("phfts")]
        [ImplementedCapability("database.using_filters.text_search", "FTS family: fts/plfts/phfts/wfts.")]
        PHFTS,
        [MapTo("wfts")]
        [ImplementedCapability("database.using_filters.text_search", "FTS family: fts/plfts/phfts/wfts.")]
        WFTS,
        [MapTo("cs")]
        [ImplementedCapability("database.using_filters.contains")]
        Contains,
        [MapTo("cd")]
        [ImplementedCapability("database.using_filters.contained_by")]
        ContainedIn,
        [MapTo("ov")]
        [ImplementedCapability("database.using_filters.overlaps")]
        Overlap,
        [MapTo("sl")]
        [ImplementedCapability("database.using_filters.range_lt")]
        StrictlyLeft,
        [MapTo("sr")]
        [ImplementedCapability("database.using_filters.range_gt")]
        StrictlyRight,
        [MapTo("nxr")]
        [ImplementedCapability("database.using_filters.range_lte")]
        NotRightOf,
        [MapTo("nxl")]
        [ImplementedCapability("database.using_filters.range_gte")]
        NotLeftOf,
        [MapTo("adj")]
        [ImplementedCapability("database.using_filters.range_adjacent")]
        Adjacent,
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

    public enum Ordering
    {
        [MapTo("asc")]
        Ascending,
        [MapTo("desc")]
        Descending,
    }

    /// <summary>
    /// See: https://postgrest.org/en/v7.0.0/api.html?highlight=nulls%20first#ordering
    /// </summary>
    public enum NullPosition
    {
        [MapTo("nullsfirst")]
        First,
        [MapTo("nullslast")]
        Last
    }

    /// <summary>
    /// See: https://postgrest.org/en/v7.0.0/api.html?highlight=count#estimated-count
    /// </summary>
    public enum CountType
    {
        [MapTo("exact")]
        Exact,
        [MapTo("planned")]
        Planned,
        [MapTo("estimated")]
        Estimated
    }
}
