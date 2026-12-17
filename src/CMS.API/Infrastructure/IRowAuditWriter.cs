using System.Data;

namespace CMS.API.Infrastructure;

/// <summary>
/// Writes one dbo.RowAudit row per change to a business table. Repositories call it right after their own
/// Insert / Update / Delete, passing the SAME transaction: the audit row is committed together with the change,
/// and a rolled-back change leaves no audit row.
/// </summary>
public interface IRowAuditWriter
{
    /// <summary>ActionDesc = the value of the entity's first string property.</summary>
    Task LogInsertAsync<T>(IDbTransaction transaction, string tableName, T entity) where T : class;

    /// <summary>
    /// ActionDesc = comma-separated names of the properties that changed. Nothing changed: no row is written.
    /// UserName = &lt;paramref name="userName"/&gt; when given, else the current request's user (or "system").
    /// </summary>
    Task LogUpdateAsync<T>(IDbTransaction transaction, string tableName, T before, T after, string? userName = null) where T : class;

    /// <summary>ActionDesc = the value of the deleted entity's first string property.</summary>
    Task LogDeleteAsync<T>(IDbTransaction transaction, string tableName, T entity) where T : class;
}
