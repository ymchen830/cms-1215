using System.Data;
using System.Reflection;
using System.Text.Json;
using CMS.API.Models;
using Dapper;

namespace CMS.API.Infrastructure;

/// <summary>
/// Generic (reflection-based) writer for dbo.RowAudit. Works for any entity type:
/// <list type="bullet">
/// <item>PrimaryKeyValues: the entity's <c>Pkid</c> property (name matched case-insensitively).</item>
/// <item>Insert / Delete ActionDesc: the value of the first string property, in declaration order.</item>
/// <item>Update ActionDesc: comma-separated names of the properties whose value differs between before and after.</item>
/// <item>UserName: the "name" claim of the current request's JWT, or "system" when nobody is signed in.</item>
/// </list>
/// The row is inserted on the caller's connection and transaction (see <see cref="IRowAuditWriter"/>).
/// The Build* methods only compute the row (no database), so the reflection rules are unit-testable.
/// </summary>
public class RowAuditWriter(IHttpContextAccessor httpContextAccessor) : IRowAuditWriter
{
    public const string SystemUserName = "system";
    public const int ActionDescMaxLength = 1000;   // RowAudit.ActionDesc varchar(1000)
    public const int UserNameMaxLength = 100;      // RowAudit.UserName nvarchar(100)
    public const int PrimaryKeyMaxLength = 100;    // RowAudit.PrimaryKeyValues nvarchar(100)

    /// <summary>The JWT claim holding UserName (see JwtTokenService / JwtAuthenticationSetup.NameClaimType).</summary>
    private const string NameClaimType = "name";

    // ---- IRowAuditWriter ----------------------------------------------------------------------

    public Task LogInsertAsync<T>(IDbTransaction transaction, string tableName, T entity) where T : class =>
        InsertAsync(transaction, BuildInsert(tableName, entity));

    public Task LogUpdateAsync<T>(IDbTransaction transaction, string tableName, T before, T after, string? userName = null) where T : class
    {
        var row = BuildUpdate(tableName, before, after, userName);
        // Nothing changed: an audit row saying "no columns" is just noise, so skip it.
        return string.IsNullOrEmpty(row.ActionDesc) ? Task.CompletedTask : InsertAsync(transaction, row);
    }

    public Task LogDeleteAsync<T>(IDbTransaction transaction, string tableName, T entity) where T : class =>
        InsertAsync(transaction, BuildDelete(tableName, entity));

    // ---- Row building (pure, no database) ------------------------------------------------------

    public RowAudit BuildInsert<T>(string tableName, T entity) where T : class =>
        Build(tableName, RowAuditActions.Insert, entity, GetFirstStringValue(entity));

    public RowAudit BuildDelete<T>(string tableName, T entity) where T : class =>
        Build(tableName, RowAuditActions.Delete, entity, GetFirstStringValue(entity));

    /// <summary>&lt;paramref name="userName"/&gt; overrides the current request's user as the operator.</summary>
    public RowAudit BuildUpdate<T>(string tableName, T before, T after, string? userName = null) where T : class =>
        Build(tableName, RowAuditActions.Update, after, string.Join(",", GetChangedPropertyNames(before, after)), userName);

    private RowAudit Build(string tableName, string actionType, object entity, string? actionDesc, string? userName = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tableName);
        ArgumentNullException.ThrowIfNull(entity);

        return new RowAudit
        {
            TableName = tableName,
            UserName = Truncate(string.IsNullOrWhiteSpace(userName) ? GetCurrentUserName() : userName.Trim(), UserNameMaxLength)!,
            PrimaryKeyValues = Truncate(GetPrimaryKeyValue(entity), PrimaryKeyMaxLength)!,
            ActionType = actionType,
            ActionDesc = Truncate(actionDesc, ActionDescMaxLength),
            DateTime = DateTime.Now,
        };
    }

    /// <summary>UserName from the current request's JWT ("name" claim); "system" when not signed in.</summary>
    public string GetCurrentUserName()
    {
        var user = httpContextAccessor.HttpContext?.User;
        if (user?.Identity?.IsAuthenticated != true)
        {
            return SystemUserName;
        }

        var name = user.FindFirst(NameClaimType)?.Value ?? user.Identity.Name;
        return string.IsNullOrWhiteSpace(name) ? SystemUserName : name.Trim();
    }

    /// <summary>The value of the Pkid property as a string; empty when the type has none.</summary>
    public static string GetPrimaryKeyValue(object entity)
    {
        var pkid = GetReadableProperties(entity.GetType())
            .FirstOrDefault(p => string.Equals(p.Name, "pkid", StringComparison.OrdinalIgnoreCase));
        return Convert.ToString(pkid?.GetValue(entity), System.Globalization.CultureInfo.InvariantCulture) ?? string.Empty;
    }

    /// <summary>The value of the first string property in declaration order (null when there is none or it is null).</summary>
    public static string? GetFirstStringValue(object entity)
    {
        var property = GetReadableProperties(entity.GetType()).FirstOrDefault(p => p.PropertyType == typeof(string));
        return (string?)property?.GetValue(entity);
    }

    /// <summary>Names of the properties whose values differ between before and after, in declaration order.</summary>
    public static IReadOnlyList<string> GetChangedPropertyNames(object before, object after)
    {
        ArgumentNullException.ThrowIfNull(before);
        ArgumentNullException.ThrowIfNull(after);
        if (before.GetType() != after.GetType())
        {
            throw new ArgumentException(
                $"before ({before.GetType().Name}) and after ({after.GetType().Name}) must be the same type.");
        }

        return GetReadableProperties(before.GetType())
            .Where(p => !ValuesEqual(p.PropertyType, p.GetValue(before), p.GetValue(after)))
            .Select(p => p.Name)
            .ToList();
    }

    /// <summary>Simple values compare with Equals; nested objects / collections compare by their JSON (by value, not by reference).</summary>
    private static bool ValuesEqual(Type type, object? a, object? b)
    {
        if (a is null || b is null)
        {
            return a is null && b is null;
        }

        var underlying = Nullable.GetUnderlyingType(type) ?? type;
        if (underlying.IsPrimitive || underlying.IsEnum || a is string || a is decimal || a is DateTime
            || a is DateTimeOffset || a is DateOnly || a is TimeOnly || a is TimeSpan || a is Guid)
        {
            return a.Equals(b);
        }

        return JsonSerializer.Serialize(a, a.GetType()) == JsonSerializer.Serialize(b, b.GetType());
    }

    /// <summary>Public readable instance properties (no indexers), in declaration order.</summary>
    private static IEnumerable<PropertyInfo> GetReadableProperties(Type type) =>
        type.GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(p => p.CanRead && p.GetIndexParameters().Length == 0);

    private static string? Truncate(string? value, int maxLength) =>
        value is { Length: var length } && length > maxLength ? value[..maxLength] : value;

    // ---- Database ------------------------------------------------------------------------------

    /// <summary>
    /// Inserts the row (pkid is IDENTITY, so it is not inserted) on the transaction's connection, inside that
    /// transaction. Virtual so tests can capture rows without a database.
    /// </summary>
    protected virtual async Task InsertAsync(IDbTransaction transaction, RowAudit row)
    {
        ArgumentNullException.ThrowIfNull(transaction);
        var connection = transaction.Connection
            ?? throw new InvalidOperationException("The transaction has already been committed or rolled back.");

        const string sql = """
            INSERT INTO dbo.RowAudit (TableName, UserName, PrimaryKeyValues, ActionType, ActionDesc, [DateTime])
            VALUES (@TableName, @UserName, @PrimaryKeyValues, @ActionType, @ActionDesc, @DateTime);
            """;

        await connection.ExecuteAsync(sql, new
        {
            TableName = new DbString { Value = row.TableName, IsAnsi = true, Length = 50 },
            UserName = new DbString { Value = row.UserName, IsAnsi = false, Length = UserNameMaxLength },
            PrimaryKeyValues = new DbString { Value = row.PrimaryKeyValues, IsAnsi = false, Length = PrimaryKeyMaxLength },
            ActionType = new DbString { Value = row.ActionType, IsAnsi = true, Length = 20 },
            ActionDesc = new DbString { Value = row.ActionDesc, IsAnsi = true, Length = ActionDescMaxLength },
            row.DateTime,
        }, transaction);
    }
}
