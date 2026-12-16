using System.Data;
using System.Data.Common;

namespace CMS.API.Infrastructure;

public static class DbConnectionExtensions
{
    /// <summary>
    /// Opens the connection (when closed) and begins a transaction on it. Disposing the transaction without
    /// calling Commit rolls it back, so an early return or an exception undoes the change and its audit row.
    /// </summary>
    public static async Task<IDbTransaction> OpenTransactionAsync(this IDbConnection connection)
    {
        if (connection is DbConnection dbConnection)
        {
            if (dbConnection.State != ConnectionState.Open)
            {
                await dbConnection.OpenAsync();
            }

            return await dbConnection.BeginTransactionAsync();
        }

        if (connection.State != ConnectionState.Open)
        {
            connection.Open();
        }

        return connection.BeginTransaction();
    }
}
