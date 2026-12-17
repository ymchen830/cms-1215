using System.Data;
using CMS.API.Infrastructure;

namespace CMS.API.Tests.Fakes;

/// <summary>Records audit calls in memory instead of writing dbo.RowAudit.</summary>
public class FakeRowAuditWriter : IRowAuditWriter
{
    public List<(string Action, string TableName, object Entity)> Calls { get; } = [];

    /// <summary>Every LogUpdateAsync call's userName override (null = the request's user), in call order.</summary>
    public List<string?> UpdateUserNames { get; } = [];

    public Task LogInsertAsync<T>(IDbTransaction transaction, string tableName, T entity) where T : class
    {
        lock (Calls) Calls.Add(("Insert", tableName, entity));
        return Task.CompletedTask;
    }

    public Task LogUpdateAsync<T>(IDbTransaction transaction, string tableName, T before, T after, string? userName = null) where T : class
    {
        lock (Calls)
        {
            Calls.Add(("Update", tableName, after));
            UpdateUserNames.Add(userName);
        }
        return Task.CompletedTask;
    }

    public Task LogDeleteAsync<T>(IDbTransaction transaction, string tableName, T entity) where T : class
    {
        lock (Calls) Calls.Add(("Delete", tableName, entity));
        return Task.CompletedTask;
    }
}
