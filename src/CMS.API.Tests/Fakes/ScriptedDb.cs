using System.Data;
using System.Data.Common;
using System.Diagnostics.CodeAnalysis;
using Microsoft.Data.SqlClient;

namespace CMS.API.Tests.Fakes;

/// <summary>
/// A minimal ADO.NET connection for testing real repositories (their Dapper SQL) without SQL Server.
/// Every command is answered by <c>handler</c>: return a <see cref="DataTable"/> for queries, an int for
/// rows affected, or the scalar value. Like SqlClient, it refuses a command that does not use the
/// connection's pending transaction, and it reports Commit / Rollback so the handler can keep or undo work.
/// </summary>
public sealed class ScriptedDbConnection(Func<ScriptedDbCommand, object?> handler) : DbConnection
{
    private ConnectionState _state = ConnectionState.Closed;

    public ScriptedDbTransaction? PendingTransaction { get; private set; }
    public event Action? Committed;
    public event Action? RolledBack;

    [AllowNull]
    public override string ConnectionString { get; set; } = "Scripted";
    public override string Database => "Scripted";
    public override string DataSource => "Scripted";
    public override string ServerVersion => "16.0";
    public override ConnectionState State => _state;

    public override void ChangeDatabase(string databaseName) { }
    public override void Open() => _state = ConnectionState.Open;

    public override void Close()
    {
        PendingTransaction?.Dispose();
        _state = ConnectionState.Closed;
    }

    protected override DbTransaction BeginDbTransaction(IsolationLevel isolationLevel)
    {
        if (_state != ConnectionState.Open) throw new InvalidOperationException("The connection is not open.");
        if (PendingTransaction is not null) throw new InvalidOperationException("Parallel transactions are not supported.");
        return PendingTransaction = new ScriptedDbTransaction(this, isolationLevel);
    }

    protected override DbCommand CreateDbCommand() => new ScriptedDbCommand(this);

    internal object? Execute(ScriptedDbCommand command)
    {
        if (_state != ConnectionState.Open) throw new InvalidOperationException("The connection is not open.");
        if (PendingTransaction is not null && !ReferenceEquals(command.Transaction, PendingTransaction))
        {
            throw new InvalidOperationException(
                "The command must use the connection's pending transaction: " + command.CommandText);
        }

        return handler(command);
    }

    internal void End(bool committed)
    {
        PendingTransaction = null;
        (committed ? Committed : RolledBack)?.Invoke();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) Close();
        base.Dispose(disposing);
    }
}

public sealed class ScriptedDbTransaction(ScriptedDbConnection connection, IsolationLevel isolationLevel) : DbTransaction
{
    private bool _completed;

    public override IsolationLevel IsolationLevel => isolationLevel;
    protected override DbConnection? DbConnection => _completed ? null : connection;

    public override void Commit() => Complete(true);
    public override void Rollback() => Complete(false);

    private void Complete(bool commit)
    {
        if (_completed) throw new InvalidOperationException("The transaction has already completed.");
        _completed = true;
        connection.End(commit);
    }

    /// <summary>Like SqlTransaction: disposing an uncommitted transaction rolls it back.</summary>
    protected override void Dispose(bool disposing)
    {
        if (disposing && !_completed) Rollback();
        base.Dispose(disposing);
    }
}

public sealed class ScriptedDbCommand(ScriptedDbConnection connection) : DbCommand
{
    // SqlCommand supplies a ready-made parameter collection.
    private readonly SqlCommand _parameterHost = new();

    [AllowNull]
    public override string CommandText { get; set; } = string.Empty;
    public override int CommandTimeout { get; set; }
    public override CommandType CommandType { get; set; } = CommandType.Text;
    public override bool DesignTimeVisible { get; set; }
    public override UpdateRowSource UpdatedRowSource { get; set; }
    protected override DbConnection? DbConnection { get => connection; set { } }
    protected override DbParameterCollection DbParameterCollection => _parameterHost.Parameters;
    protected override DbTransaction? DbTransaction { get; set; }

    /// <summary>The value of parameter @name (DBNull becomes null).</summary>
    public object? Param(string name)
    {
        foreach (DbParameter p in Parameters)
        {
            if (string.Equals(p.ParameterName.TrimStart('@'), name, StringComparison.OrdinalIgnoreCase))
            {
                return p.Value is DBNull ? null : p.Value;
            }
        }

        throw new KeyNotFoundException($"No parameter @{name} in: {CommandText}");
    }

    public bool HasParam(string name) =>
        Parameters.Cast<DbParameter>().Any(p => string.Equals(p.ParameterName.TrimStart('@'), name, StringComparison.OrdinalIgnoreCase));

    public override void Cancel() { }
    public override void Prepare() { }
    protected override DbParameter CreateDbParameter() => new SqlParameter();

    public override int ExecuteNonQuery() => Convert.ToInt32(connection.Execute(this) ?? 0);
    public override object? ExecuteScalar() => connection.Execute(this);

    protected override DbDataReader ExecuteDbDataReader(CommandBehavior behavior) =>
        ((DataTable)(connection.Execute(this) ?? throw new InvalidOperationException("Query returned no table.")))
        .CreateDataReader();
}
