namespace CMS.API.Infrastructure;

/// <summary>SQL Server error numbers (SqlException.Number) that a repository turns into a result.</summary>
public static class SqlErrors
{
    /// <summary>The statement conflicted with a foreign key.</summary>
    public const int ForeignKeyViolation = 547;

    /// <summary>A duplicate key in a unique index (2601) or a unique / primary key constraint (2627).</summary>
    public static bool IsDuplicateKey(int number) => number is 2601 or 2627;
}
