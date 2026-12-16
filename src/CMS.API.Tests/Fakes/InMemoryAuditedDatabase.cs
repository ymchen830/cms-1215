using System.Data;
using CMS.API.Infrastructure;
using CMS.API.Models;

namespace CMS.API.Tests.Fakes;

/// <summary>
/// For testing a real repository together with the real RowAuditWriter: the rows it changes and dbo.RowAudit, in
/// memory. Work done in a transaction is kept only when it commits. A subclass answers the repository's own SQL.
/// </summary>
public abstract class InMemoryAuditedDatabase<TRow> : IDbConnectionFactory
{
    private readonly Func<TRow, TRow> _copy;
    private List<TRow> _committedRows;
    private List<RowAudit> _committedAudit = [];
    private List<RowAudit> _audit = [];
    private (string Sql, Action Action)? _before;

    protected InMemoryAuditedDatabase(IEnumerable<TRow> rows, Func<TRow, TRow> copy)
    {
        _copy = copy;
        _committedRows = [.. rows];
        Rows = Copy(_committedRows);
    }

    /// <summary>Includes the uncommitted changes of the open transaction.</summary>
    protected List<TRow> Rows { get; private set; }

    protected IReadOnlyList<TRow> CommittedRows => _committedRows;

    /// <summary>Committed audit rows only.</summary>
    public IReadOnlyList<RowAudit> Audit => _committedAudit;

    /// <summary>Runs an action once, just before the first command containing this SQL: a concurrent change or a failure.</summary>
    public void Before(string sql, Action action) => _before = (sql, action);

    /// <summary>Another user's committed delete, which a rollback here does not undo.</summary>
    protected void DeleteElsewhere(Predicate<TRow> match)
    {
        Rows.RemoveAll(match);
        _committedRows.RemoveAll(match);
    }

    public IDbConnection CreateConnection()
    {
        var connection = new ScriptedDbConnection(Handle);
        connection.Committed += () =>
        {
            _committedRows = Copy(Rows);
            _committedAudit = [.. _audit];
        };
        connection.RolledBack += () =>
        {
            Rows = Copy(_committedRows);
            _audit = [.. _committedAudit];
        };
        return connection;
    }

    /// <summary>Answers one command, as described at <see cref="ScriptedDbConnection"/>.</summary>
    protected abstract object? Execute(ScriptedDbCommand cmd);

    private object? Handle(ScriptedDbCommand cmd)
    {
        if (_before is { } before && cmd.CommandText.Contains(before.Sql))
        {
            _before = null;
            before.Action();
        }

        if (!cmd.CommandText.Contains("INSERT INTO dbo.RowAudit"))
        {
            return Execute(cmd);
        }

        _audit.Add(new RowAudit
        {
            TableName = (string)cmd.Param("TableName")!,
            UserName = (string)cmd.Param("UserName")!,
            PrimaryKeyValues = (string)cmd.Param("PrimaryKeyValues")!,
            ActionType = (string)cmd.Param("ActionType")!,
            ActionDesc = (string?)cmd.Param("ActionDesc"),
            DateTime = (DateTime)cmd.Param("DateTime")!,
        });
        return 1;
    }

    private List<TRow> Copy(List<TRow> rows) => rows.Select(_copy).ToList();
}
