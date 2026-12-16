namespace CMS.API.Infrastructure;

/// <summary>SQL Server error numbers (SqlException.Number) that a repository turns into a result.</summary>
public static class SqlErrors
{
    /// <summary>The statement conflicted with a foreign key.</summary>
    public const int ForeignKeyViolation = 547;
}
