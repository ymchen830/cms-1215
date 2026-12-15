using System.Data;

namespace CMS.API.Infrastructure;

public interface IDbConnectionFactory
{
    IDbConnection CreateConnection();
}
