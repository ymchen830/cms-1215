using CMS.API.Models;

namespace CMS.API.Repositories;

/// <summary>Reads dbo.RowAudit. Writing is done by <see cref="Infrastructure.IRowAuditWriter"/>.</summary>
public interface IRowAuditRepository
{
    /// <summary>Every audit row of one record, newest first; empty when it has no history.</summary>
    Task<IEnumerable<RowAuditEntry>> GetHistoryAsync(string tableName, int pkid);
}
