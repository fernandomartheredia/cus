using MySqlConnector;

namespace Cus.Api.Data;

public sealed class DbConnectionFactory
{
    private readonly string _connectionString;

    public DbConnectionFactory(IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("CusDatabase")
            ?? throw new InvalidOperationException("ConnectionStrings:CusDatabase is required.");

        var builder = new MySqlConnectionStringBuilder(connectionString)
        {
            GuidFormat = MySqlGuidFormat.None
        };

        _connectionString = builder.ConnectionString;
    }

    public MySqlConnection CreateConnection() => new(_connectionString);
}
