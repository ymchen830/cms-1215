using System.Data;
using Microsoft.Data.SqlClient;

namespace CMS.API.Infrastructure;

public class SqlConnectionFactory(IConfiguration configuration) : IDbConnectionFactory
{
    private readonly string _connectionString =
        configuration.GetConnectionString("DefaultConnection")
        ?? throw new InvalidOperationException("Connection string 'DefaultConnection' is not configured.");

    public IDbConnection CreateConnection() => new SqlConnection(_connectionString);
}
