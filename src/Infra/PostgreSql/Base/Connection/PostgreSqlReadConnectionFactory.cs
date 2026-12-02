using Infra.PostgreSql.Base.Configuration;
using Infra.PostgreSql.Base.Connection.Interfaces;
using Npgsql;

namespace Infra.PostgreSql.Base.Connection;

public sealed class PostgreSqlReadConnectionFactory : IReadConnectionFactory
{
    private readonly PostgreSqlConfiguration _configuration;

    public PostgreSqlReadConnectionFactory(PostgreSqlConfiguration configuration)
    {
        _configuration = configuration;
    }

    public async Task<NpgsqlConnection> OpenAsync(CancellationToken cancellationToken = default)
    {
        var connection = new NpgsqlConnection(_configuration.ConnectionString);

        try
        {
            await connection.OpenAsync(cancellationToken);

            return connection;
        }
        catch
        {
            await connection.DisposeAsync();

            throw;
        }
    }
}
