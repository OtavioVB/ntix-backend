using Infra.PostgreSql.Base.Connection.Interfaces;
using Infra.PostgreSql.Base.UnitOfWork;
using Infra.PostgreSql.Repositories.Orders.Interfaces;
using Infra.PostgreSql.Repositories.Orders.Models;
using Npgsql;
using NpgsqlTypes;
using System.Diagnostics;

namespace Infra.PostgreSql.Repositories.Orders;

/// <summary>Check-in dos ingressos na portaria (REQ18). Escrita dentro da transação do caso de uso; o resumo é leitura sem <c>IUnitOfWork</c>.</summary>
public sealed class TicketCheckInRepository : ITicketCheckInRepository
{
    private const int TICKET_CODE_MAX_LENGTH = 12;
    private const int EVENT_TITLE_MAX_LENGTH = 120;
    private const int PRODUCER_USER_NAME_MAX_LENGTH = 256;
    private const int CUSTOMER_NAME_MAX_LENGTH = 256;
    private const int BATCH_NAME_MAX_LENGTH = 64;
    private const int IP_ADDRESS_MAX_LENGTH = 45;
    private const int USER_AGENT_MAX_LENGTH = 512;
    private const int BROWSER_NAME_MAX_LENGTH = 64;
    private const int BROWSER_VERSION_MAX_LENGTH = 32;
    private const int OPERATING_SYSTEM_MAX_LENGTH = 64;
    private const int OPERATING_SYSTEM_VERSION_MAX_LENGTH = 32;
    private const int DEVICE_BRAND_MAX_LENGTH = 64;
    private const int DEVICE_MODEL_MAX_LENGTH = 64;
    private const int REFUSAL_CODE_MAX_LENGTH = 40;

    // FOR UPDATE OF t: a trava cai só no ingresso; evento, lote e cliente são lidos sem trava.
    private const string SELECT_TICKET_FOR_CHECK_IN_SQL = """
        SELECT t.id_ticket, t.id_order_item, t.id_order, t.id_customer, t.id_event, t.code, t.holder_name, t.status, t.created_at, t.created_correlation_id,
               e.title, oi.batch_name, c.full_name
        FROM orders.ticket AS t
        JOIN orders.orders AS o ON o.id_order = t.id_order
        JOIN orders.order_item AS oi ON oi.id_order_item = t.id_order_item
        JOIN customers.customer AS c ON c.id_customer = t.id_customer
        JOIN events.event AS e ON e.id_event = t.id_event
        WHERE t.code = @code AND o.id_producer = @id_producer
        FOR UPDATE OF t;
        """;

    // Condicional: se outra transação já marcou o ingresso, nenhuma linha muda e o caso de uso recusa como já utilizado (RN12).
    private const string MARK_AS_USED_SQL = """
        UPDATE orders.ticket SET status = 'USED'
        WHERE id_ticket = @id_ticket AND status = 'VALID';
        """;

    private const string SELECT_BY_TICKET_SQL = """
        SELECT id_ticket_check_in, id_ticket, ticket_code, id_event, id_producer, event_title, id_producer_user, producer_user_name,
               id_customer, customer_name, batch_name, checked_in_at, ip_address, user_agent, browser_name, browser_version,
               operating_system, operating_system_version, device_brand, device_model, created_correlation_id, latitude, longitude, accuracy_meters
        FROM orders.ticket_check_in
        WHERE id_ticket = @id_ticket;
        """;

    private const string INSERT_SQL = """
        INSERT INTO orders.ticket_check_in (
            id_ticket_check_in, id_ticket, ticket_code, id_event, id_producer, event_title, id_producer_user, producer_user_name,
            id_customer, customer_name, batch_name, checked_in_at, ip_address, user_agent, browser_name, browser_version,
            operating_system, operating_system_version, device_brand, device_model, created_correlation_id, latitude, longitude, accuracy_meters)
        VALUES (
            @id_ticket_check_in, @id_ticket, @ticket_code, @id_event, @id_producer, @event_title, @id_producer_user, @producer_user_name,
            @id_customer, @customer_name, @batch_name, @checked_in_at, @ip_address, @user_agent, @browser_name, @browser_version,
            @operating_system, @operating_system_version, @device_brand, @device_model, @created_correlation_id, @latitude, @longitude, @accuracy_meters);
        """;

    private const string INSERT_REFUSAL_SQL = """
        INSERT INTO orders.ticket_check_in_refusal (
            id_ticket_check_in_refusal, refusal_code, refused_at, id_ticket, ticket_code, id_event, id_producer, event_title, ticket_event_title,
            id_producer_user, producer_user_name, id_customer, customer_name, batch_name, ip_address, user_agent, browser_name, browser_version,
            operating_system, operating_system_version, device_brand, device_model, latitude, longitude, accuracy_meters, created_correlation_id)
        VALUES (
            @id_ticket_check_in_refusal, @refusal_code, @refused_at, @id_ticket, @ticket_code, @id_event, @id_producer, @event_title, @ticket_event_title,
            @id_producer_user, @producer_user_name, @id_customer, @customer_name, @batch_name, @ip_address, @user_agent, @browser_name, @browser_version,
            @operating_system, @operating_system_version, @device_brand, @device_model, @latitude, @longitude, @accuracy_meters, @created_correlation_id);
        """;

    // Contagem por evento com o índice ix_ticket_check_in_id_event; a venda vem do contador do evento (REQ14), sem ler pedidos.
    private const string SELECT_SUMMARY_SQL = """
        SELECT COALESCE(s.sold_quantity, 0),
               (SELECT COUNT(*) FROM orders.ticket_check_in AS c WHERE c.id_event = e.id_event AND c.id_producer = @id_producer)
        FROM events.event AS e
        LEFT JOIN orders.event_sales AS s ON s.id_event = e.id_event AND s.id_producer = @id_producer
        WHERE e.id_event = @id_event AND e.id_producer = @id_producer;
        """;

    private static readonly ActivitySource ACTIVITY_SOURCE = new("Ntix.PostgreSql");

    private readonly PostgreSqlUnitOfWork _unitOfWork;
    private readonly IReadConnectionFactory _readConnections;

    public TicketCheckInRepository(PostgreSqlUnitOfWork unitOfWork, IReadConnectionFactory readConnections)
    {
        _unitOfWork = unitOfWork;
        _readConnections = readConnections;
    }

    // Span manual, sem valores de parâmetros (código do ingresso e nomes ficam de fora).
    private static Activity? StartDatabaseActivity(string operation, string collection)
        => ACTIVITY_SOURCE
            .StartActivity($"{nameof(TicketCheckInRepository)}.{operation}", ActivityKind.Client)
            ?.SetTag("db.system.name", "postgresql")
            .SetTag("db.collection.name", collection);

    public async Task<TicketForCheckInModel?> GetTicketForCheckInAsync(Guid producerId, string ticketCode, CancellationToken cancellationToken = default)
    {
        using var activity = StartDatabaseActivity(nameof(GetTicketForCheckInAsync), "orders.ticket");

        await using var command = _unitOfWork.CreateCommand(SELECT_TICKET_FOR_CHECK_IN_SQL);

        command.Parameters.Add("@code", NpgsqlDbType.Varchar, TICKET_CODE_MAX_LENGTH).Value = ticketCode;
        command.Parameters.Add("@id_producer", NpgsqlDbType.Uuid).Value = producerId;

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);

        if (!await reader.ReadAsync(cancellationToken))
            return null;

        return new TicketForCheckInModel(
            Id: reader.GetGuid(0),
            OrderItemId: reader.GetGuid(1),
            OrderId: reader.GetGuid(2),
            CustomerId: reader.GetGuid(3),
            EventId: reader.GetGuid(4),
            Code: reader.GetString(5),
            HolderName: reader.GetString(6),
            Status: reader.GetString(7),
            CreatedAt: reader.GetDateTime(8),
            CreatedCorrelationId: reader.GetGuid(9),
            EventTitle: reader.GetString(10),
            BatchName: reader.GetString(11),
            CustomerName: reader.GetString(12));
    }

    public async Task<bool> MarkAsUsedAsync(Guid ticketId, CancellationToken cancellationToken = default)
    {
        using var activity = StartDatabaseActivity(nameof(MarkAsUsedAsync), "orders.ticket");

        await using var command = _unitOfWork.CreateCommand(MARK_AS_USED_SQL);

        command.Parameters.Add("@id_ticket", NpgsqlDbType.Uuid).Value = ticketId;

        return await command.ExecuteNonQueryAsync(cancellationToken) == 1;
    }

    public async Task<TicketCheckInModel?> GetByTicketAsync(Guid ticketId, CancellationToken cancellationToken = default)
    {
        using var activity = StartDatabaseActivity(nameof(GetByTicketAsync), "orders.ticket_check_in");

        await using var command = _unitOfWork.CreateCommand(SELECT_BY_TICKET_SQL);

        command.Parameters.Add("@id_ticket", NpgsqlDbType.Uuid).Value = ticketId;

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);

        if (!await reader.ReadAsync(cancellationToken))
            return null;

        return new TicketCheckInModel(
            Id: reader.GetGuid(0),
            TicketId: reader.GetGuid(1),
            TicketCode: reader.GetString(2),
            EventId: reader.GetGuid(3),
            ProducerId: reader.GetGuid(4),
            EventTitle: reader.GetString(5),
            ProducerUserId: reader.GetGuid(6),
            ProducerUserName: reader.GetString(7),
            CustomerId: reader.GetGuid(8),
            CustomerName: reader.GetString(9),
            BatchName: reader.GetString(10),
            CheckedInAt: reader.GetDateTime(11),
            IpAddress: reader.IsDBNull(12) ? null : reader.GetString(12),
            UserAgent: reader.IsDBNull(13) ? null : reader.GetString(13),
            BrowserName: reader.IsDBNull(14) ? null : reader.GetString(14),
            BrowserVersion: reader.IsDBNull(15) ? null : reader.GetString(15),
            OperatingSystem: reader.IsDBNull(16) ? null : reader.GetString(16),
            OperatingSystemVersion: reader.IsDBNull(17) ? null : reader.GetString(17),
            DeviceBrand: reader.IsDBNull(18) ? null : reader.GetString(18),
            DeviceModel: reader.IsDBNull(19) ? null : reader.GetString(19),
            CreatedCorrelationId: reader.GetGuid(20),
            Latitude: reader.IsDBNull(21) ? null : reader.GetDecimal(21),
            Longitude: reader.IsDBNull(22) ? null : reader.GetDecimal(22),
            AccuracyMeters: reader.IsDBNull(23) ? null : reader.GetDecimal(23));
    }

    public async Task InsertAsync(TicketCheckInModel checkIn, CancellationToken cancellationToken = default)
    {
        using var activity = StartDatabaseActivity(nameof(InsertAsync), "orders.ticket_check_in");

        await using var command = _unitOfWork.CreateCommand(INSERT_SQL);

        command.Parameters.Add("@id_ticket_check_in", NpgsqlDbType.Uuid).Value = checkIn.Id;
        command.Parameters.Add("@id_ticket", NpgsqlDbType.Uuid).Value = checkIn.TicketId;
        command.Parameters.Add("@ticket_code", NpgsqlDbType.Varchar, TICKET_CODE_MAX_LENGTH).Value = checkIn.TicketCode;
        command.Parameters.Add("@id_event", NpgsqlDbType.Uuid).Value = checkIn.EventId;
        command.Parameters.Add("@id_producer", NpgsqlDbType.Uuid).Value = checkIn.ProducerId;
        command.Parameters.Add("@event_title", NpgsqlDbType.Varchar, EVENT_TITLE_MAX_LENGTH).Value = checkIn.EventTitle;
        command.Parameters.Add("@id_producer_user", NpgsqlDbType.Uuid).Value = checkIn.ProducerUserId;
        command.Parameters.Add("@producer_user_name", NpgsqlDbType.Varchar, PRODUCER_USER_NAME_MAX_LENGTH).Value = checkIn.ProducerUserName;
        command.Parameters.Add("@id_customer", NpgsqlDbType.Uuid).Value = checkIn.CustomerId;
        command.Parameters.Add("@customer_name", NpgsqlDbType.Varchar, CUSTOMER_NAME_MAX_LENGTH).Value = checkIn.CustomerName;
        command.Parameters.Add("@batch_name", NpgsqlDbType.Varchar, BATCH_NAME_MAX_LENGTH).Value = checkIn.BatchName;
        command.Parameters.Add("@checked_in_at", NpgsqlDbType.TimestampTz).Value = checkIn.CheckedInAt;
        command.Parameters.Add("@ip_address", NpgsqlDbType.Varchar, IP_ADDRESS_MAX_LENGTH).Value = (object?)checkIn.IpAddress ?? DBNull.Value;
        command.Parameters.Add("@user_agent", NpgsqlDbType.Varchar, USER_AGENT_MAX_LENGTH).Value = (object?)checkIn.UserAgent ?? DBNull.Value;
        command.Parameters.Add("@browser_name", NpgsqlDbType.Varchar, BROWSER_NAME_MAX_LENGTH).Value = (object?)checkIn.BrowserName ?? DBNull.Value;
        command.Parameters.Add("@browser_version", NpgsqlDbType.Varchar, BROWSER_VERSION_MAX_LENGTH).Value = (object?)checkIn.BrowserVersion ?? DBNull.Value;
        command.Parameters.Add("@operating_system", NpgsqlDbType.Varchar, OPERATING_SYSTEM_MAX_LENGTH).Value = (object?)checkIn.OperatingSystem ?? DBNull.Value;
        command.Parameters.Add("@operating_system_version", NpgsqlDbType.Varchar, OPERATING_SYSTEM_VERSION_MAX_LENGTH).Value = (object?)checkIn.OperatingSystemVersion ?? DBNull.Value;
        command.Parameters.Add("@device_brand", NpgsqlDbType.Varchar, DEVICE_BRAND_MAX_LENGTH).Value = (object?)checkIn.DeviceBrand ?? DBNull.Value;
        command.Parameters.Add("@device_model", NpgsqlDbType.Varchar, DEVICE_MODEL_MAX_LENGTH).Value = (object?)checkIn.DeviceModel ?? DBNull.Value;
        command.Parameters.Add("@created_correlation_id", NpgsqlDbType.Uuid).Value = checkIn.CreatedCorrelationId;
        command.Parameters.Add("@latitude", NpgsqlDbType.Numeric).Value = (object?)checkIn.Latitude ?? DBNull.Value;
        command.Parameters.Add("@longitude", NpgsqlDbType.Numeric).Value = (object?)checkIn.Longitude ?? DBNull.Value;
        command.Parameters.Add("@accuracy_meters", NpgsqlDbType.Numeric).Value = (object?)checkIn.AccuracyMeters ?? DBNull.Value;

        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    public async Task InsertRefusalAsync(TicketCheckInRefusalModel refusal, CancellationToken cancellationToken = default)
    {
        using var activity = StartDatabaseActivity(nameof(InsertRefusalAsync), "orders.ticket_check_in_refusal");

        await using var command = _unitOfWork.CreateCommand(INSERT_REFUSAL_SQL);

        command.Parameters.Add("@id_ticket_check_in_refusal", NpgsqlDbType.Uuid).Value = refusal.Id;
        command.Parameters.Add("@refusal_code", NpgsqlDbType.Varchar, REFUSAL_CODE_MAX_LENGTH).Value = refusal.RefusalCode;
        command.Parameters.Add("@refused_at", NpgsqlDbType.TimestampTz).Value = refusal.RefusedAt;
        command.Parameters.Add("@id_ticket", NpgsqlDbType.Uuid).Value = (object?)refusal.TicketId ?? DBNull.Value;
        command.Parameters.Add("@ticket_code", NpgsqlDbType.Varchar, TICKET_CODE_MAX_LENGTH).Value = (object?)refusal.TicketCode ?? DBNull.Value;
        command.Parameters.Add("@id_event", NpgsqlDbType.Uuid).Value = (object?)refusal.EventId ?? DBNull.Value;
        command.Parameters.Add("@id_producer", NpgsqlDbType.Uuid).Value = refusal.ProducerId;
        command.Parameters.Add("@event_title", NpgsqlDbType.Varchar, EVENT_TITLE_MAX_LENGTH).Value = (object?)refusal.EventTitle ?? DBNull.Value;
        command.Parameters.Add("@ticket_event_title", NpgsqlDbType.Varchar, EVENT_TITLE_MAX_LENGTH).Value = (object?)refusal.TicketEventTitle ?? DBNull.Value;
        command.Parameters.Add("@id_producer_user", NpgsqlDbType.Uuid).Value = refusal.ProducerUserId;
        command.Parameters.Add("@producer_user_name", NpgsqlDbType.Varchar, PRODUCER_USER_NAME_MAX_LENGTH).Value = refusal.ProducerUserName;
        command.Parameters.Add("@id_customer", NpgsqlDbType.Uuid).Value = (object?)refusal.CustomerId ?? DBNull.Value;
        command.Parameters.Add("@customer_name", NpgsqlDbType.Varchar, CUSTOMER_NAME_MAX_LENGTH).Value = (object?)refusal.CustomerName ?? DBNull.Value;
        command.Parameters.Add("@batch_name", NpgsqlDbType.Varchar, BATCH_NAME_MAX_LENGTH).Value = (object?)refusal.BatchName ?? DBNull.Value;
        command.Parameters.Add("@ip_address", NpgsqlDbType.Varchar, IP_ADDRESS_MAX_LENGTH).Value = (object?)refusal.IpAddress ?? DBNull.Value;
        command.Parameters.Add("@user_agent", NpgsqlDbType.Varchar, USER_AGENT_MAX_LENGTH).Value = (object?)refusal.UserAgent ?? DBNull.Value;
        command.Parameters.Add("@browser_name", NpgsqlDbType.Varchar, BROWSER_NAME_MAX_LENGTH).Value = (object?)refusal.BrowserName ?? DBNull.Value;
        command.Parameters.Add("@browser_version", NpgsqlDbType.Varchar, BROWSER_VERSION_MAX_LENGTH).Value = (object?)refusal.BrowserVersion ?? DBNull.Value;
        command.Parameters.Add("@operating_system", NpgsqlDbType.Varchar, OPERATING_SYSTEM_MAX_LENGTH).Value = (object?)refusal.OperatingSystem ?? DBNull.Value;
        command.Parameters.Add("@operating_system_version", NpgsqlDbType.Varchar, OPERATING_SYSTEM_VERSION_MAX_LENGTH).Value = (object?)refusal.OperatingSystemVersion ?? DBNull.Value;
        command.Parameters.Add("@device_brand", NpgsqlDbType.Varchar, DEVICE_BRAND_MAX_LENGTH).Value = (object?)refusal.DeviceBrand ?? DBNull.Value;
        command.Parameters.Add("@device_model", NpgsqlDbType.Varchar, DEVICE_MODEL_MAX_LENGTH).Value = (object?)refusal.DeviceModel ?? DBNull.Value;
        command.Parameters.Add("@latitude", NpgsqlDbType.Numeric).Value = (object?)refusal.Latitude ?? DBNull.Value;
        command.Parameters.Add("@longitude", NpgsqlDbType.Numeric).Value = (object?)refusal.Longitude ?? DBNull.Value;
        command.Parameters.Add("@accuracy_meters", NpgsqlDbType.Numeric).Value = (object?)refusal.AccuracyMeters ?? DBNull.Value;
        command.Parameters.Add("@created_correlation_id", NpgsqlDbType.Uuid).Value = refusal.CreatedCorrelationId;

        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    public async Task<TicketCheckInSummaryModel?> GetSummaryAsync(Guid producerId, Guid eventId, CancellationToken cancellationToken = default)
    {
        using var activity = StartDatabaseActivity(nameof(GetSummaryAsync), "orders.ticket_check_in");

        // Leitura sem transação: a conexão é própria desta consulta.
        await using var connection = await _readConnections.OpenAsync(cancellationToken);
        await using var command = new NpgsqlCommand(SELECT_SUMMARY_SQL, connection);

        command.Parameters.Add("@id_producer", NpgsqlDbType.Uuid).Value = producerId;
        command.Parameters.Add("@id_event", NpgsqlDbType.Uuid).Value = eventId;

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);

        if (!await reader.ReadAsync(cancellationToken))
            return null;

        return new TicketCheckInSummaryModel(
            IssuedQuantity: reader.GetInt32(0),
            AdmittedQuantity: (int)reader.GetInt64(1));
    }
}
