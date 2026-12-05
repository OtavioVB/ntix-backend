using Application.UseCases.GetProducerSalesOrders;
using Application.UseCases.GetProducerSalesOrders.Inputs;
using Domain.BoundedContexts.OrderContext.Enums;
using Infra.PostgreSql.Repositories.Orders.Interfaces;
using Infra.PostgreSql.Repositories.Orders.Models;
using Infra.PostgreSql.Repositories.Producers.Interfaces;
using NSubstitute;
using UnitTests.Support;

namespace UnitTests.UseCases.GetProducerSalesOrders;

/// <summary>Vendas do produtor (REQ17): filtro validado antes do banco, leitura sem transação, período, paginação e mapeamento para objetos de valor.</summary>
public sealed class GetProducerSalesOrdersUseCaseTests
{
    private const string PRODUCER_SLUG = "mare-cultural";
    private const string INVALID_FILTER_CODE = "SALES_ORDER_FILTER_INVALID";
    private const string ORDER_CODE = "NX7K2QH9MP";

    private static readonly Guid PRODUCER_ID = Guid.Parse("8e7f6a5b-4c3d-4e2f-9a1b-0c9d8e7f6a5b");

    private readonly IProducerRepository _producerRepository = Substitute.For<IProducerRepository>();
    private readonly ISalesRepository _salesRepository = Substitute.For<ISalesRepository>();
    private readonly CapturingLogger<GetProducerSalesOrdersUseCase> _logger = new();
    private readonly GetProducerSalesOrdersUseCase _useCase;

    public GetProducerSalesOrdersUseCaseTests()
    {
        _producerRepository.GetIdBySlugForReadAsync(PRODUCER_SLUG, Arg.Any<CancellationToken>()).Returns(PRODUCER_ID);
        _salesRepository
            .ListOrdersByProducerAsync(PRODUCER_ID, Arg.Any<SalesOrderFilterModel>(), Arg.Any<int>(), Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(Array.Empty<SalesOrderRowModel>());

        _useCase = new GetProducerSalesOrdersUseCase(_producerRepository, _salesRepository, _logger);
    }

    private static GetProducerSalesOrdersUseCaseInput Input(
        string? orderCode = null,
        string? channel = null,
        string? dataInicio = null,
        string? dataFim = null,
        int? page = null,
        int? pageSize = null)
        => GetProducerSalesOrdersUseCaseInput.Create(PRODUCER_SLUG, orderCode, null, channel, dataInicio, dataFim, page, pageSize);

    [Fact]
    public async Task Given_InvalidChannel_When_Executing_Should_ReturnSalesOrderFilterCodeWithoutTheDatabase()
    {
        // Act
        var result = await _useCase.ExecuteAsync(Input(channel: "PDV"), ProducerSessionTestData.BuildAuditableInfo());

        // Assert
        Assert.True(result.IsError);
        Assert.Equal(INVALID_FILTER_CODE, Assert.Single(result.Notifications).Code);
        await _producerRepository.DidNotReceive().GetIdBySlugForReadAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());
        await _salesRepository.DidNotReceive().ListOrdersByProducerAsync(Arg.Any<Guid>(), Arg.Any<SalesOrderFilterModel>(), Arg.Any<int>(), Arg.Any<int>(), Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData("NX7K!")]
    [InlineData("NX 7K")]
    [InlineData("NXO7K")]
    public async Task Given_InvalidOrderCode_When_Executing_Should_ReturnSalesOrderFilterCodeWithoutTheDatabase(string orderCode)
    {
        // Act
        var result = await _useCase.ExecuteAsync(Input(orderCode: orderCode), ProducerSessionTestData.BuildAuditableInfo());

        // Assert
        Assert.Contains(result.Notifications, notification => notification.Code == INVALID_FILTER_CODE);
        await _producerRepository.DidNotReceive().GetIdBySlugForReadAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(1, 100)]
    [InlineData(0, 20)]
    [InlineData(10001, 20)]
    public async Task Given_PageOutOfRange_When_Executing_Should_ReturnSalesOrderFilterCode(int page, int pageSize)
    {
        // Act
        var result = await _useCase.ExecuteAsync(Input(page: page, pageSize: pageSize), ProducerSessionTestData.BuildAuditableInfo());

        // Assert (RN2): a página recusada sai com o código do filtro da lista.
        Assert.True(result.IsError);
        Assert.Equal(INVALID_FILTER_CODE, Assert.Single(result.Notifications).Code);
        await _producerRepository.DidNotReceive().GetIdBySlugForReadAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData("31/12/2026", null)]
    [InlineData("2026-12-31", "2026-01-01")]
    public async Task Given_PeriodInvalid_When_Executing_Should_ReturnSalesOrderFilterCodeWithoutTheDatabase(string? dataInicio, string? dataFim)
    {
        // Act
        var result = await _useCase.ExecuteAsync(Input(dataInicio: dataInicio, dataFim: dataFim), ProducerSessionTestData.BuildAuditableInfo());

        // Assert (RN8)
        Assert.Equal(INVALID_FILTER_CODE, Assert.Single(result.Notifications).Code);
        await _producerRepository.DidNotReceive().GetIdBySlugForReadAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Given_InclusivePeriod_When_Executing_Should_PassTheBrasiliaDaysAsUtcToTheRepository()
    {
        // Act
        await _useCase.ExecuteAsync(Input(dataInicio: "2026-11-01", dataFim: "2026-11-03"), ProducerSessionTestData.BuildAuditableInfo());

        // Assert (RN8): 01/11 a 03/11 em Brasília é [01/11 03h, 04/11 03h) em UTC.
        await _salesRepository.Received(1).ListOrdersByProducerAsync(
            PRODUCER_ID,
            Arg.Is<SalesOrderFilterModel>(filter =>
                filter.PaidFromUtc == new DateTime(2026, 11, 1, 3, 0, 0, DateTimeKind.Utc)
                && filter.PaidBeforeUtc == new DateTime(2026, 11, 4, 3, 0, 0, DateTimeKind.Utc)),
            0,
            20,
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Given_ProducerWithoutSales_When_Executing_Should_ReturnEmptyPageWithDefaults()
    {
        // Act
        var result = await _useCase.ExecuteAsync(Input(), ProducerSessionTestData.BuildAuditableInfo());

        // Assert
        Assert.True(result.IsSuccess, string.Join("; ", result.Notifications.Select(notification => notification.Code + " " + notification.Message)));
        Assert.Empty(result.Output!.Items);
        Assert.Equal(1, result.Output.Page.Page);
        Assert.Equal(20, result.Output.Page.PageSize);
    }

    [Fact]
    public async Task Given_UnknownProducerSlug_When_Executing_Should_ReturnProducerNotFound()
    {
        // Arrange
        _producerRepository.GetIdBySlugForReadAsync(PRODUCER_SLUG, Arg.Any<CancellationToken>()).Returns((Guid?)null);

        // Act
        var result = await _useCase.ExecuteAsync(Input(), ProducerSessionTestData.BuildAuditableInfo());

        // Assert
        Assert.Equal(GetProducerSalesOrdersUseCase.PRODUCER_NOT_FOUND_NOTIFICATION_CODE, Assert.Single(result.Notifications).Code);
    }

    [Fact]
    public async Task Given_ThirdPageOfTen_When_Executing_Should_AskTheRepositoryForOffsetTwenty()
    {
        // Act
        var result = await _useCase.ExecuteAsync(Input(page: 3, pageSize: 10), ProducerSessionTestData.BuildAuditableInfo());

        // Assert (RN2)
        Assert.True(result.IsSuccess, string.Join("; ", result.Notifications.Select(notification => notification.Code + " " + notification.Message)));
        Assert.Equal(3, result.Output!.Page.Page);
        Assert.Equal(10, result.Output.Page.PageSize);
        await _salesRepository.Received(1).ListOrdersByProducerAsync(
            PRODUCER_ID, Arg.Any<SalesOrderFilterModel>(), 20, 10, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Given_SaleRow_When_Executing_Should_MapToValueObjectsWithTheSaleValues()
    {
        // Arrange (RN6): o valor unitário é o da venda, e taxa e comissão saem zeradas.
        var row = new SalesOrderRowModel(
            OrderCode: ORDER_CODE,
            PaidAt: new DateTime(2026, 11, 2, 15, 0, 0, DateTimeKind.Unspecified),
            SalesChannel: "HUB",
            BuyerName: "Marina Souza",
            BuyerEmail: "marina@exemplo.com",
            EventId: Guid.Parse("5f0c1d2e-3a4b-4c5d-8e9f-0a1b2c3d4e5f"),
            EventTitle: "Festival Horizonte",
            BatchName: "1º lote - Pista",
            Quantity: 2,
            UnitPrice: 120.00m);

        _salesRepository
            .ListOrdersByProducerAsync(PRODUCER_ID, Arg.Any<SalesOrderFilterModel>(), Arg.Any<int>(), Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns([row]);

        // Act
        var result = await _useCase.ExecuteAsync(Input(), ProducerSessionTestData.BuildAuditableInfo());

        // Assert
        var item = Assert.Single(result.Output!.Items);
        Assert.Equal(ORDER_CODE, item.OrderCode.Value);
        Assert.Equal(SalesChannel.HUB, item.Channel.Value);
        Assert.Equal(new DateTime(2026, 11, 2, 15, 0, 0, DateTimeKind.Utc), item.PaidAt.Value);
        Assert.Equal("Marina Souza", item.Buyer.Name.Value);
        Assert.Equal("marina@exemplo.com", item.Buyer.Email.Value);
        Assert.Equal("Festival Horizonte", item.Event.Name.Value);
        Assert.Equal("1º lote - Pista", item.BatchName.Value);
        Assert.Equal(2, item.Quantity.Value);
        Assert.Equal(12000, item.UnitPriceCents.Value);
        Assert.Equal(24000, item.TotalCents.Value);
        Assert.Equal(0, item.FeeCents.Value);
        Assert.Equal(0, item.CommissionCents.Value);
    }

    [Fact]
    public async Task Given_ExactOrderCode_When_Executing_Should_LogTheFilterWithTheFullCodeProducerAndEventId9151()
    {
        // Act
        await _useCase.ExecuteAsync(Input(orderCode: ORDER_CODE), ProducerSessionTestData.BuildAuditableInfo());

        // Assert (RQ#0001, reviewer: código completo, slug e ID da produtora; evento 9151; sem nome nem e-mail)
        var served = Assert.Single(_logger.Logs, log => log.EventId == 9151);
        Assert.Contains(ORDER_CODE, served.Message);
        Assert.Contains(PRODUCER_SLUG, served.Message);
        Assert.Contains(PRODUCER_ID.ToString(), served.Message);
    }

    [Fact]
    public async Task Given_UnknownProducerSlug_When_Executing_Should_LogProducerNotFoundWithEventId9153()
    {
        // Arrange
        _producerRepository.GetIdBySlugForReadAsync(PRODUCER_SLUG, Arg.Any<CancellationToken>()).Returns((Guid?)null);

        // Act
        await _useCase.ExecuteAsync(Input(), ProducerSessionTestData.BuildAuditableInfo());

        // Assert
        var notFound = Assert.Single(_logger.Logs, log => log.EventId == 9153);
        Assert.Contains(PRODUCER_SLUG, notFound.Message);
    }
}
