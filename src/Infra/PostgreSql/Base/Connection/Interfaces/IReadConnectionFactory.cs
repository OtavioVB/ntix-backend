using Npgsql;

namespace Infra.PostgreSql.Base.Connection.Interfaces;

/// <summary>
/// Conexão de leitura sem transação (consultas de tela). Quem abre descarta a conexão ao fim da consulta.
/// A escrita e as leituras que precisam de transação continuam no <c>IUnitOfWork</c>.
/// </summary>
public interface IReadConnectionFactory
{
    Task<NpgsqlConnection> OpenAsync(CancellationToken cancellationToken = default);
}
