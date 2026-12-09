using static Supabase.Postgrest.Constants;
#pragma warning disable CS1591

namespace Supabase.Postgrest;


/// <summary>
/// One ordering of a query: the column, its direction and where null values go. Created by the <c>Order</c>
/// methods of a table or function call.
/// </summary>
public class QueryOrderer
{
    /// <summary>
    /// The embedded table whose rows are ordered, or null to order the top-level rows.
    /// </summary>
    public string? ForeignTable { get; }
    /// <summary>
    /// The column to order by.
    /// </summary>
    public string Column { get; }
    /// <summary>
    /// Ascending or descending.
    /// </summary>
    public Ordering Ordering { get; }
    /// <summary>
    /// Whether null values come first or last.
    /// </summary>
    public NullPosition NullPosition { get; }

    /// <summary>
    /// Creates an ordering.
    /// </summary>
    /// <param name="foreignTable">The embedded table whose rows are ordered, or null to order the top-level rows.</param>
    /// <param name="column">The column to order by.</param>
    /// <param name="ordering">Ascending or descending.</param>
    /// <param name="nullPosition">Whether null values come first or last.</param>
    public QueryOrderer(string? foreignTable, string column, Ordering ordering, NullPosition nullPosition)
    {
        this.ForeignTable = foreignTable;
        this.Column = column;
        this.Ordering = ordering;
        this.NullPosition = nullPosition;
    }
}
