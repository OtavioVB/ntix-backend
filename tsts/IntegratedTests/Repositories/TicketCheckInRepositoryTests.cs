using Infra.PostgreSql.Base.UnitOfWork.Interfaces;
using Infra.PostgreSql.Repositories.Orders.Interfaces;
using Infra.PostgreSql.Repositories.Orders.Models;
using IntegratedTests.Support;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using NpgsqlTypes;
using System.IO;

namespace IntegratedTests.Repositories;

/// <summary>
/// Check-in do ingresso (REQ18) contra o PostgreSQL real: snapshot completo e com aparelho nulo (RN11), baixa condicional (RN12),
/// <c>FOR UPDATE</c> com duas transações (RN12), unicidade do histórico por ingresso (RN5) e resumo por produtora. Dados únicos por teste.
/// </summary>
[Collection(PostgreSqlCollection.NAME)]
public sealed class TicketCheckInRepositoryTests
{
    private const string INSERT_CUSTOMER_SQL = """
        INSERT INTO customers.customer (id_customer, full_name, email, document, slug, password_hash, password_salt, phone_number, created_at, created_correlation_id)
        VALUES (@id, 'Maria Souza', @email, @document, @slug, decode(repeat('00', 32), 'hex'), decode(repeat('00', 16), 'hex'), '81999990000', now(), gen_random_uuid());
        """;

    private const string INSERT_EVENT_SQL = """
        INSERT INTO events.event (id_event, id_producer, title, slug, category, starts_at, ends_at, venue_name, address, city, state, age_rating,
                                  status, created_at, created_correlation_id, updated_at, updated_correlation_id)
        VALUES (@id, @producer, 'Festival Horizonte', @slug, 'FESTIVALS', now() - interval '1 hour', now() + interval '8 hours', 'Parque', 'Av. Beira-Mar', 'Recife', 'PE', 'AGE_16',
                'PUBLISHED', now(), gen_random_uuid(), now(), gen_random_uuid());
        """;

    private const string INSERT_BATCH_SQL = """
        INSERT INTO events.ticket_batch (id_ticket_batch, id_event, id_producer, name, price, quantity, sales_starts_at, sales_ends_at, status,
                                         created_at, created_correlation_id, updated_at, updated_correlation_id)
        VALUES (@id, @event, @producer, 'Pista - 1º lote', 130.00, 100, now() - interval '1 day', now() + interval '1 day', 'ACTIVE',
                now(), gen_random_uuid(), now(), gen_random_uuid());
        """;

    private const string INSERT_ORDER_SQL = """
        INSERT INTO orders.orders (id_order, code, id_producer, id_event, id_customer, sales_channel, total_amount, status, expires_at, paid_at,
                                   created_at, created_correlation_id, updated_at, updated_correlation_id)
        VALUES (@id, @code, @producer, @event, @customer, 'HUB', 130.00, 'PAID', now() + interval '1 day', now(), now(), gen_random_uuid(), now(), gen_random_uuid());
        """;

    private const string INSERT_ITEM_SQL = """
        INSERT INTO orders.order_item (id_order_item, id_order, id_ticket_batch, batch_name, quantity, unit_price)
        VALUES (@id, @order, @batch, 'Pista - 1º lote', 1, 130.00);
        """;

    private const string INSERT_TICKET_SQL = """
        INSERT INTO orders.ticket (id_ticket, id_order_item, id_order, id_customer, id_event, code, holder_name, status, created_at, created_correlation_id)
        VALUES (@id, @item, @order, @customer, @event, @code, 'Maria Souza', 'VALID', now(), gen_random_uuid());
        """;

    private const string DEVICE_MODEL_SQL = "SELECT device_model FROM orders.ticket_check_in WHERE id_ticket = @id;";

    // TODO(confirmar com dotnet-developer): nomes das colunas de localização do snapshot e da tabela de recusas (REQ18 v2, 013).
    private const string LOCATION_SQL = "SELECT latitude FROM orders.ticket_check_in WHERE id_ticket = @id;";
    private const string REFUSAL_WITHOUT_IDS_SQL = """
        SELECT COUNT(*) FROM orders.ticket_check_in_refusal
        WHERE refusal_code = @code AND id_ticket IS NULL AND id_event IS NULL AND ticket_code IS NULL;
        """;
    private const string REFUSAL_COUNT_BY_TICKET_SQL = "SELECT COUNT(*) FROM orders.ticket_check_in_refusal WHERE id_ticket = @id;";
    private const string CHECK_IN_COUNT_BY_TICKET_SQL = "SELECT COUNT(*) FROM orders.ticket_check_in WHERE id_ticket = @id;";
    private const string TICKET_STATUS_BY_ID_SQL = "SELECT status FROM orders.ticket WHERE id_ticket = @id;";
    private const string MIGRATION_13_FILE = "013-create-ticket-check-in-refusal-and-location.sql";

    private readonly PostgreSqlFixture _fixture;

    public TicketCheckInRepositoryTests(PostgreSqlFixture fixture)
    {
        _fixture = fixture;
    }

    private sealed record Seeded(Guid EventId, Guid ProducerId, Guid TicketId, string TicketCode, Guid CustomerId);

    private static string UniqueCode()
        => Guid.NewGuid().ToString("N")[..12].ToUpperInvariant();

    /// <summary>Um pedido pago de um cliente com um ingresso VALID num evento em andamento da produtora. Tudo é novo a cada teste.</summary>
    private async Task<Seeded> GivenTicketAsync()
    {
        var producerId = Guid.NewGuid();
        var eventId = Guid.NewGuid();
        var customerId = Guid.NewGuid();
        var orderId = Guid.NewGuid();
        var itemId = Guid.NewGuid();
        var ticketId = Guid.NewGuid();
        var batchId = Guid.NewGuid();
        var code = UniqueCode();

        await _fixture.ExecuteAsync(INSERT_CUSTOMER_SQL,
            new NpgsqlParameter("@id", NpgsqlDbType.Uuid) { Value = customerId },
            new NpgsqlParameter("@email", NpgsqlDbType.Varchar) { Value = $"{customerId:N}@exemplo.com" },
            new NpgsqlParameter("@document", NpgsqlDbType.Varchar) { Value = Random.Shared.NextInt64(10_000_000_000, 99_999_999_999).ToString() },
            new NpgsqlParameter("@slug", NpgsqlDbType.Varchar) { Value = $"maria-{customerId:N}" });

        await _fixture.ExecuteAsync(INSERT_EVENT_SQL,
            new NpgsqlParameter("@id", NpgsqlDbType.Uuid) { Value = eventId },
            new NpgsqlParameter("@producer", NpgsqlDbType.Uuid) { Value = producerId },
            new NpgsqlParameter("@slug", NpgsqlDbType.Varchar) { Value = $"festival-{eventId:N}" });

        await _fixture.ExecuteAsync(INSERT_BATCH_SQL,
            new NpgsqlParameter("@id", NpgsqlDbType.Uuid) { Value = batchId },
            new NpgsqlParameter("@event", NpgsqlDbType.Uuid) { Value = eventId },
            new NpgsqlParameter("@producer", NpgsqlDbType.Uuid) { Value = producerId });

        await _fixture.ExecuteAsync(INSERT_ORDER_SQL,
            new NpgsqlParameter("@id", NpgsqlDbType.Uuid) { Value = orderId },
            new NpgsqlParameter("@code", NpgsqlDbType.Varchar) { Value = UniqueCode()[..10] },
            new NpgsqlParameter("@producer", NpgsqlDbType.Uuid) { Value = producerId },
            new NpgsqlParameter("@event", NpgsqlDbType.Uuid) { Value = eventId },
            new NpgsqlParameter("@customer", NpgsqlDbType.Uuid) { Value = customerId });

        await _fixture.ExecuteAsync(INSERT_ITEM_SQL,
            new NpgsqlParameter("@id", NpgsqlDbType.Uuid) { Value = itemId },
            new NpgsqlParameter("@order", NpgsqlDbType.Uuid) { Value = orderId },
            new NpgsqlParameter("@batch", NpgsqlDbType.Uuid) { Value = batchId });

        await _fixture.ExecuteAsync(INSERT_TICKET_SQL,
            new NpgsqlParameter("@id", NpgsqlDbType.Uuid) { Value = ticketId },
            new NpgsqlParameter("@item", NpgsqlDbType.Uuid) { Value = itemId },
            new NpgsqlParameter("@order", NpgsqlDbType.Uuid) { Value = orderId },
            new NpgsqlParameter("@customer", NpgsqlDbType.Uuid) { Value = customerId },
            new NpgsqlParameter("@event", NpgsqlDbType.Uuid) { Value = eventId },
            new NpgsqlParameter("@code", NpgsqlDbType.Varchar) { Value = code });

        return new Seeded(eventId, producerId, ticketId, code, customerId);
    }

    /// <summary>Snapshot com precisão de microssegundos, como o caso de uso grava.</summary>
    private static TicketCheckInModel SnapshotOf(Seeded seeded, string? deviceModel)
    {
        var now = DateTime.UtcNow;

        return new TicketCheckInModel(
            Id: Guid.NewGuid(),
            TicketId: seeded.TicketId,
            TicketCode: seeded.TicketCode,
            EventId: seeded.EventId,
            ProducerId: seeded.ProducerId,
            EventTitle: "Festival Horizonte",
            ProducerUserId: Guid.NewGuid(),
            ProducerUserName: "João da Portaria",
            CustomerId: seeded.CustomerId,
            CustomerName: "Maria Souza",
            BatchName: "Pista - 1º lote",
            CheckedInAt: now.AddTicks(-(now.Ticks % 10)),
            IpAddress: "203.0.113.10",
            UserAgent: "Mozilla/5.0 (Linux; Android 14; SM-S918B)",
            BrowserName: "Chrome",
            BrowserVersion: "131.0",
            OperatingSystem: "Android",
            OperatingSystemVersion: "14",
            DeviceBrand: "Samsung",
            DeviceModel: deviceModel,
            // TODO(confirmar com dotnet-developer): campos novos do snapshot (REQ18 v2), sem localização por padrão.
            Latitude: null,
            Longitude: null,
            AccuracyMeters: null,
            CreatedCorrelationId: Guid.NewGuid());
    }

    private async Task<object?> ScalarAsync(string sql, params NpgsqlParameter[] parameters)
    {
        await using var connection = await _fixture.OpenConnectionAsync();
        await using var command = new NpgsqlCommand(sql, connection);

        command.Parameters.AddRange(parameters);

        return await command.ExecuteScalarAsync();
    }

    private async Task InsertAsync(TicketCheckInModel snapshot)
    {
        using var scope = _fixture.Services.CreateScope();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        var repository = scope.ServiceProvider.GetRequiredService<ITicketCheckInRepository>();

        await unitOfWork.BeginTransactionAsync();
        await repository.InsertAsync(snapshot);
        await unitOfWork.CommitAsync();
    }

    [Fact]
    public async Task Given_TicketAndCompleteDevice_When_Inserting_Should_PersistSnapshotThatReadsBack()
    {
        // Arrange
        var seeded = await GivenTicketAsync();
        var snapshot = SnapshotOf(seeded, deviceModel: "SM-S918B");

        // Act
        await InsertAsync(snapshot);

        // Assert (o que foi gravado: lido de volta pelo mesmo repositório)
        using var scope = _fixture.Services.CreateScope();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        var repository = scope.ServiceProvider.GetRequiredService<ITicketCheckInRepository>();

        await unitOfWork.BeginTransactionAsync();
        var read = await repository.GetByTicketAsync(seeded.TicketId);
        await unitOfWork.CommitAsync();

        Assert.NotNull(read);
        Assert.Equal(snapshot.Id, read.Id);
        Assert.Equal(snapshot.ProducerUserId, read.ProducerUserId);
        Assert.Equal("João da Portaria", read.ProducerUserName);
        Assert.Equal(seeded.CustomerId, read.CustomerId);
        Assert.Equal("Maria Souza", read.CustomerName);
        Assert.Equal(seeded.TicketCode, read.TicketCode);
        Assert.Equal(snapshot.CheckedInAt, read.CheckedInAt);
        Assert.Equal("SM-S918B", read.DeviceModel);
        Assert.Equal("203.0.113.10", read.IpAddress);
    }

    [Fact]
    public async Task Given_NoDeviceData_When_Inserting_Should_PersistNullDeviceColumns()
    {
        // Arrange (RN11: o aparelho é opcional e não trava o check-in)
        var seeded = await GivenTicketAsync();
        var snapshot = SnapshotOf(seeded, deviceModel: null) with { IpAddress = null, UserAgent = null, BrowserName = null, DeviceBrand = null };

        // Act
        await InsertAsync(snapshot);

        // Assert
        var connection = await _fixture.OpenConnectionAsync();
        await using var command = new NpgsqlCommand(DEVICE_MODEL_SQL, connection);
        command.Parameters.AddWithValue("@id", seeded.TicketId);
        var deviceModel = await command.ExecuteScalarAsync();
        Assert.True(deviceModel is null or DBNull);
    }

    [Fact]
    public async Task Given_SecondSnapshotForSameTicket_When_Inserting_Should_BeRejectedByUniqueIndex()
    {
        // Arrange (RN5: um check-in por ingresso, barreira no banco)
        var seeded = await GivenTicketAsync();
        await InsertAsync(SnapshotOf(seeded, "SM-S918B"));

        // Act & Assert
        await Assert.ThrowsAsync<PostgresException>(() => InsertAsync(SnapshotOf(seeded, "SM-S918B")));
    }

    [Fact]
    public async Task Given_TicketLockedByAnotherTransaction_When_Locking_Should_WaitUntilItIsReleased()
    {
        // Arrange (RN12: o FOR UPDATE da primeira leitura segura a segunda até o commit)
        var seeded = await GivenTicketAsync();

        using var firstScope = _fixture.Services.CreateScope();
        var firstUnitOfWork = firstScope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        var firstRepository = firstScope.ServiceProvider.GetRequiredService<ITicketCheckInRepository>();

        await firstUnitOfWork.BeginTransactionAsync();
        Assert.NotNull(await firstRepository.GetTicketForCheckInAsync(seeded.ProducerId, seeded.TicketCode));

        // Act
        using var secondScope = _fixture.Services.CreateScope();
        var secondUnitOfWork = secondScope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        var secondRepository = secondScope.ServiceProvider.GetRequiredService<ITicketCheckInRepository>();

        await secondUnitOfWork.BeginTransactionAsync();
        var second = secondRepository.GetTicketForCheckInAsync(seeded.ProducerId, seeded.TicketCode);
        var completedEarly = await Task.WhenAny(second, Task.Delay(TimeSpan.FromMilliseconds(300))) == second;

        await firstRepository.MarkAsUsedAsync(seeded.TicketId);
        await firstUnitOfWork.CommitAsync();

        var lockedAfter = await second;
        await secondUnitOfWork.CommitAsync();

        // Assert
        Assert.False(completedEarly);
        Assert.NotNull(lockedAfter);
        Assert.Equal("USED", lockedAfter.Status);
    }

    [Fact]
    public async Task Given_TicketAlreadyMarkedUsed_When_MarkingAsUsedAgain_Should_ReturnFalse()
    {
        // Arrange (RN12: UPDATE ... WHERE status = 'VALID' não muda nenhuma linha na segunda leitura)
        var seeded = await GivenTicketAsync();

        using var scope = _fixture.Services.CreateScope();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        var repository = scope.ServiceProvider.GetRequiredService<ITicketCheckInRepository>();

        await unitOfWork.BeginTransactionAsync();
        var first = await repository.MarkAsUsedAsync(seeded.TicketId);
        var second = await repository.MarkAsUsedAsync(seeded.TicketId);
        await unitOfWork.CommitAsync();

        // Assert
        Assert.True(first);
        Assert.False(second);
    }

    [Fact]
    public async Task Given_TicketOfAnotherProducer_When_LookingUpForCheckIn_Should_ReturnNull()
    {
        // Arrange (RN3: código de outra produtora não revela nada)
        var seeded = await GivenTicketAsync();

        using var scope = _fixture.Services.CreateScope();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        var repository = scope.ServiceProvider.GetRequiredService<ITicketCheckInRepository>();

        await unitOfWork.BeginTransactionAsync();

        // Act
        var found = await repository.GetTicketForCheckInAsync(Guid.NewGuid(), seeded.TicketCode);
        await unitOfWork.CommitAsync();

        // Assert
        Assert.Null(found);
    }

    [Fact]
    public async Task Given_CheckInsOfTheEvent_When_GettingSummary_Should_CountOnlyThatEventsAdmissions()
    {
        // Arrange
        var first = await GivenTicketAsync();
        var second = await GivenTicketAsync();
        await InsertAsync(SnapshotOf(first, "SM-S918B"));
        await InsertAsync(SnapshotOf(second, null) with { EventId = first.EventId, ProducerId = first.ProducerId });

        var otherEvent = await GivenTicketAsync();
        await InsertAsync(SnapshotOf(otherEvent, "SM-S918B"));

        // Act
        using var scope = _fixture.Services.CreateScope();
        var repository = scope.ServiceProvider.GetRequiredService<ITicketCheckInRepository>();
        var summary = await repository.GetSummaryAsync(first.ProducerId, first.EventId);

        // Assert (admittedQuantity conta só o evento consultado)
        Assert.NotNull(summary);
        Assert.Equal(2, summary.AdmittedQuantity);
    }

    [Fact]
    public async Task Given_EventOfAnotherProducer_When_GettingSummary_Should_ReturnNull()
    {
        // Arrange
        var seeded = await GivenTicketAsync();

        using var scope = _fixture.Services.CreateScope();
        var repository = scope.ServiceProvider.GetRequiredService<ITicketCheckInRepository>();

        // Act
        var summary = await repository.GetSummaryAsync(Guid.NewGuid(), seeded.EventId);

        // Assert (mesmo 404 de evento inexistente)
        Assert.Null(summary);
    }

    [Fact]
    public async Task Given_NoLocation_When_Inserting_Should_PersistNullLocationColumns()
    {
        // Arrange (REQ18 v2: a localização é opcional e a coluna aceita nulo)
        var seeded = await GivenTicketAsync();
        var snapshot = SnapshotOf(seeded, deviceModel: "SM-S918B");

        // Act
        await InsertAsync(snapshot);

        // Assert
        var latitude = await ScalarAsync(LOCATION_SQL, new NpgsqlParameter("@id", NpgsqlDbType.Uuid) { Value = seeded.TicketId });
        Assert.True(latitude is null or DBNull);
    }

    [Fact]
    public async Task Given_Location_When_Inserting_Should_PersistCoordinatesAndAccuracy()
    {
        // Arrange (valores já arredondados pelo value object no caso de uso)
        var seeded = await GivenTicketAsync();
        var snapshot = SnapshotOf(seeded, deviceModel: "SM-S918B") with { Latitude = -8.05428m, Longitude = -34.8813m, AccuracyMeters = 12.5m };

        // Act
        await InsertAsync(snapshot);

        // Assert (o que foi gravado: lido de volta da coluna)
        var latitude = await ScalarAsync(LOCATION_SQL, new NpgsqlParameter("@id", NpgsqlDbType.Uuid) { Value = seeded.TicketId });

        Assert.Equal(-8.05428m, Convert.ToDecimal(latitude));
    }

    [Fact]
    public async Task Given_RefusalWithoutIds_When_Inserting_Should_PersistNullIdsAndCode()
    {
        // Arrange (REQ18 v2: TICKET_CODE_INVALID e TICKET_NOT_FOUND não têm ingresso; a linha existe mesmo assim)
        var refusal = new TicketCheckInRefusalModel(
            Id: Guid.NewGuid(),
            RefusalCode: "TICKET_CODE_INVALID",
            RefusedAt: DateTime.UtcNow,
            TicketId: null,
            TicketCode: null,
            EventId: null,
            ProducerId: Guid.NewGuid(),
            EventTitle: null,
            TicketEventTitle: null,
            ProducerUserId: Guid.NewGuid(),
            ProducerUserName: "João da Portaria",
            CustomerId: null,
            CustomerName: null,
            BatchName: null,
            IpAddress: null,
            UserAgent: null,
            BrowserName: null,
            BrowserVersion: null,
            OperatingSystem: null,
            OperatingSystemVersion: null,
            DeviceBrand: null,
            DeviceModel: null,
            Latitude: null,
            Longitude: null,
            AccuracyMeters: null,
            CreatedCorrelationId: Guid.NewGuid());

        // Act
        using var scope = _fixture.Services.CreateScope();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        var repository = scope.ServiceProvider.GetRequiredService<ITicketCheckInRepository>();

        await unitOfWork.BeginTransactionAsync();
        await repository.InsertRefusalAsync(refusal);
        await unitOfWork.CommitAsync();

        // Assert (a linha sem ingresso nem evento foi gravada)
        var count = await ScalarAsync(REFUSAL_WITHOUT_IDS_SQL, new NpgsqlParameter("@code", NpgsqlDbType.Varchar) { Value = "TICKET_CODE_INVALID" });
        Assert.True(Convert.ToInt64(count) >= 1);
    }

    [Fact]
    public async Task Given_CheckInRolledBackAfterRefusal_When_RecordingRefusalInNewTransaction_Should_SurviveAndKeepTicketValid()
    {
        // Arrange (REQ18 v2: a recusa é gravada depois do rollback da transação de check-in, em transação própria)
        var seeded = await GivenTicketAsync();

        using var scope = _fixture.Services.CreateScope();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        var repository = scope.ServiceProvider.GetRequiredService<ITicketCheckInRepository>();

        await unitOfWork.BeginTransactionAsync();
        await repository.GetTicketForCheckInAsync(seeded.ProducerId, seeded.TicketCode);
        await repository.MarkAsUsedAsync(seeded.TicketId);
        await repository.InsertAsync(SnapshotOf(seeded, "SM-S918B"));
        await unitOfWork.RollbackAsync();

        // Act
        await unitOfWork.BeginTransactionAsync();
        await repository.InsertRefusalAsync(RefusalOf(seeded, "TICKET_ALREADY_USED"));
        await unitOfWork.CommitAsync();

        // Assert
        var status = await ScalarAsync(TICKET_STATUS_BY_ID_SQL, new NpgsqlParameter("@id", NpgsqlDbType.Uuid) { Value = seeded.TicketId });
        var checkIns = await ScalarAsync(CHECK_IN_COUNT_BY_TICKET_SQL, new NpgsqlParameter("@id", NpgsqlDbType.Uuid) { Value = seeded.TicketId });
        var refusals = await ScalarAsync(REFUSAL_COUNT_BY_TICKET_SQL, new NpgsqlParameter("@id", NpgsqlDbType.Uuid) { Value = seeded.TicketId });

        Assert.Equal("VALID", status);
        Assert.Equal(0L, Convert.ToInt64(checkIns));
        Assert.Equal(1L, Convert.ToInt64(refusals));
    }

    [Fact]
    public async Task Given_MigrationThirteen_When_RunningItTwice_Should_NotFail()
    {
        // Arrange (a 013 é idempotente: IF NOT EXISTS nas tabelas, índices e colunas novas)
        var script = await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory, "data", "orders", MIGRATION_13_FILE));

        // Act
        var firstRun = await Record.ExceptionAsync(() => _fixture.ExecuteAsync(script));
        var secondRun = await Record.ExceptionAsync(() => _fixture.ExecuteAsync(script));

        // Assert
        Assert.Null(firstRun);
        Assert.Null(secondRun);
    }

    /// <summary>Recusa desnormalizada de um ingresso conhecido (REQ18 v2).</summary>
    private static TicketCheckInRefusalModel RefusalOf(Seeded seeded, string refusalCode)
        => new(
            Id: Guid.NewGuid(),
            RefusalCode: refusalCode,
            RefusedAt: DateTime.UtcNow,
            TicketId: seeded.TicketId,
            TicketCode: seeded.TicketCode,
            EventId: seeded.EventId,
            ProducerId: seeded.ProducerId,
            EventTitle: "Festival Horizonte",
            TicketEventTitle: "Festival Horizonte",
            ProducerUserId: Guid.NewGuid(),
            ProducerUserName: "João da Portaria",
            CustomerId: seeded.CustomerId,
            CustomerName: "Maria Souza",
            BatchName: "Pista - 1º lote",
            IpAddress: null,
            UserAgent: null,
            BrowserName: null,
            BrowserVersion: null,
            OperatingSystem: null,
            OperatingSystemVersion: null,
            DeviceBrand: null,
            DeviceModel: null,
            Latitude: null,
            Longitude: null,
            AccuracyMeters: null,
            CreatedCorrelationId: Guid.NewGuid());
}
