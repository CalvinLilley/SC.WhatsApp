using Microsoft.Data.SqlClient;
using System.Data;

namespace SC.WhatsApp.Data.Repositories;

public interface IDbConnectionFactory
{
    IDbConnection CreateConnection();
}

public sealed class SqlDbConnectionFactory : IDbConnectionFactory
{
    private readonly string _connectionString;

    public SqlDbConnectionFactory(string connectionString)
    {
        _connectionString = connectionString;
    }

    public IDbConnection CreateConnection() => new SqlConnection(_connectionString);
}
