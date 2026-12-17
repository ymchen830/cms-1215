namespace CMS.API.Repositories;

/// <summary>
/// Parameter values for the optional filters of a search. The search SQL is a fixed constant in which every filter
/// reads "(@X IS NULL OR ...)", so a filter the user left empty is passed as NULL and matches every row. The SQL text
/// never depends on the input, and every value reaches SQL Server as a parameter.
/// </summary>
internal static class SqlFilter
{
    /// <summary>The trimmed text, or NULL when it is empty.</summary>
    public static string? Text(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    /// <summary>A LIKE pattern matching the trimmed text anywhere, with its wildcards escaped; NULL when it is empty.</summary>
    public static string? Contains(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : $"%{EscapeLike(value.Trim())}%";

    /// <summary>For a <c>date</c> parameter, added with <c>DbType.Date</c>.</summary>
    public static DateTime? Date(DateOnly? value) => value?.ToDateTime(TimeOnly.MinValue);

    public static string EscapeLike(string value) =>
        value.Replace("[", "[[]").Replace("%", "[%]").Replace("_", "[_]");
}
