using Application.UseCases.GetProducerSalesOrders;
using Application.UseCases.GetProducerSalesOrders.Inputs;
using Infra.PostgreSql.Base.UnitOfWork.Interfaces;
using Infra.PostgreSql.Repositories.Orders.Interfaces;
using Infra.PostgreSql.Repositories.Orders.Models;
using Infra.PostgreSql.Repositories.Producers.Interfaces;
using NSubstitute;
using UnitTests.Support;

namespace UnitTests.UseCases.GetProducerSalesOrders;

/// <summary>Vendas do produtor (REQ17): filtro validado antes do banco, produtora sem vendas, paginação e log sem código completo.</summary>
public sealed class GetProducerSalesOrdersUseCaseTests
{
    private const string PRODUCER_SLUG = "mare-cultural";
    private const string INVALID_FILTER_CODE = "SALES_ORDER_FILTER_INVALID";
    private const string ORDER_CODE = "NX7K2QH9MP";

    private static readonly Guid PRODUCER_ID = Guid.Parse("8e7f6a5b-4c3d-4e2f-9a1b-0c9d8e7f6a5b");

    private readonly IProducerRepository _producerRepository = Substitute.For<IProducerRepository>();
    private readonly ISalesRepository _salesRepository = Substitute.For<ISalesRepository>();
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();
    private readonly CapturingLogger<GetProducerSalesOrdersUseCase> _logger = new();
    private readonly GetProducerSalesOrdersUseCase _useCase;

    public GetProducerSalesOrdersUseCaseTests()
    {
        _producerRepository.GetIdBySlugAsync(PRODUCER_SLUG, Arg.Any<CancellationToken>()).Returns(PRODUCER_ID);
        _salesRepository
            .ListOrdersByProducerAsync(PRODUCER_ID, Arg.Any<SalesOrderFilterModel>(), Arg.Any<int>(), Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(Array.Empty<SalesOrderRowModel>());
        _salesRepository
            .CountOrdersByProducerAsync(PRODUCER_ID, Arg.Any<SalesOrderFilterModel>(), Arg.Any<CancellationToken>())
            .Returns(0);

        _useCase = new GetProducerSalesOrdersUseCase(_producerRepository, _salesRepository, _unitOfWork, _logger);
    }

    private static GetProducerSalesOrdersUseCaseInput Input(string? orderCode = null, string? channel = null, int? page = null, int? pageSize = null)
        => GetProducerSalesOrdersUseCaseInput.Create(PRODUCER_SLUG, orderCode, null, channel, page, pageSize);

    [Fact]
    public async Task Given_InvalidChannel_When_Executing_Should_ReturnSalesOrderFilterCodeWithoutOpeningTransaction()
    {
        // Act
        var result = await _useCase.ExecuteAsync(Input(channel: "PDV"), ProducerSessionTestData.BuildAuditableInfo());

        // Assert
        Assert.True(result.IsError);
        Assert.Equal(INVALID_FILTER_CODE, Assert.Single(result.Notifications).Code);
        await _unitOfWork.DidNotReceive().BeginTransactionAsync(Arg.Any<CancellationToken>());
        await _salesRepository.DidNotReceive().ListOrdersByProducerAsync(Arg.Any<Guid>(), Arg.Any<SalesOrderFilterModel>(), Arg.Any<int>(), Arg.Any<int>(), Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData("NX7K!")]
    [InlineData("NX 7K")]
    public async Task Given_InvalidOrderCode_When_Executing_Should_ReturnSalesOrderFilterCodeWithoutTheDatabase(string orderCode)
    {
        // Act
        var result = await _useCase.ExecuteAsync(Input(orderCode: orderCode), ProducerSessionTestData.BuildAuditableInfo());

        // Assert
        Assert.Equal(INVALID_FILTER_CODE, Assert.Single(result.Notifications).Code);
        await _unitOfWork.DidNotReceive().BeginTransactionAsync(Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(1, 100)]
    [InlineData(0, 20)]
    public async Task Given_PageOutOfRange_When_Executing_Should_ReturnSalesOrderFilterCode(int page, int pageSize)
    {
        // Act
        var result = await _useCase.ExecuteAsync(Input(page: page, pageSize: pageSize), ProducerSessionTestData.BuildAuditableInfo());

        // Assert (RN2)
        Assert.Equal(INVALID_FILTER_CODE, Assert.Single(result.Notifications).Code);
        await _unitOfWork.DidNotReceive().BeginTransactionAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Given_ProducerWithoutSales_When_Executing_Should_ReturnEmptyPageWithZeroTotal()
    {
        // Act
        var result = await _useCase.ExecuteAsync(Input(), ProducerSessionTestData.BuildAuditableInfo());

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Empty(result.Output!.Items);
        Assert.Equal(0, result.Output.TotalItems);
        Assert.Equal(1, result.Output.Page);
        Assert.Equal(20, result.Output.PageSize);
        await _salesRepository.DidNotReceive().ListOrdersByProducerAsync(Arg.Any<Guid>(), Arg.Any<SalesOrderFilterModel>(), Arg.Any<int>(), Arg.Any<int>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Given_UnknownProducerSlug_When_Executing_Should_ReturnProducerNotFound()
    {
        // Arrange
        _producerRepository.GetIdBySlugAsync(PRODUCER_SLUG, Arg.Any<CancellationToken>()).Returns((Guid?)null);

        // Act
        var result = await _useCase.ExecuteAsync(Input(), ProducerSessionTestData.BuildAuditableInfo());

        // Assert
        Assert.Equal(GetProducerSalesOrdersUseCase.PRODUCER_NOT_FOUND_NOTIFICATION_CODE, Assert.Single(result.Notifications).Code);
    }

    [Fact]
    public async Task Given_ThirdPageOfTen_When_Executing_Should_AskTheRepositoryForOffsetTwentyAndReturnTheTotal()
    {
        // Arrange
        _salesRepository
            .CountOrdersByProducerAsync(PRODUCER_ID, Arg.Any<SalesOrderFilterModel>(), Arg.Any<CancellationToken>())
            .Returns(25);

        // Act
        var result = await _useCase.ExecuteAsync(Input(page: 3, pageSize: 10), ProducerSessionTestData.BuildAuditableInfo());

        // Assert (RN2)
        Assert.True(result.IsSuccess);
        Assert.Equal(3, result.Output!.Page);
        Assert.Equal(10, result.Output.PageSize);
        Assert.Equal(25, result.Output.TotalItems);
        Assert.Equal(3, result.Output.TotalPages);
        await _salesRepository.Received(1).ListOrdersByProducerAsync(
            PRODUCER_ID, Arg.Any<SalesOrderFilterModel>(), 20, 10, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Given_ValidQuery_When_Executing_Should_RollbackTheReadOnlyTransactionWithoutCommit()
    {
        // Act
        await _useCase.ExecuteAsync(Input(), ProducerSessionTestData.BuildAuditableInfo());

        // Assert
        await _unitOfWork.Received(1).RollbackAsync(Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().CommitAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Given_ExactOrderCode_When_Executing_Should_LogTheFilterMaskedWithoutTheFullCode()
    {
        // Act
        await _useCase.ExecuteAsync(Input(orderCode: ORDER_CODE), ProducerSessionTestData.BuildAuditableInfo());

        // Assert (observabilidade, RN7): o log tem o filtro e a quantidade, sem o código completo.
        Assert.NotEmpty(_logger.Logs);
        Assert.All(_logger.Logs, log => Assert.DoesNotContain(ORDER_CODE, log.Message));
    }
}
