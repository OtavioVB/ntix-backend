using Application.UseCases.Base.Authentication;
using Application.UseCases.Base.Interfaces;
using Application.UseCases.GetProducerSalesOrders;
using Application.UseCases.GetProducerSalesOrders.Inputs;
using Application.UseCases.GetProducerSalesOrders.Outputs;
using Domain.CrossCutting.MethodResultContext;
using Domain.CrossCutting.NotificationContext;
using Domain.ValueObjects;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using NSubstitute;
using System.Security.Claims;
using UnitTests.Support;
using WebApi.Authentication;
using WebApi.Controllers;

namespace UnitTests.Controllers;

/// <summary>Tradução da listagem de vendas do produtor (REQ17) para o HTTP: status e os cinco headers X-* de paginação.</summary>
public sealed class ProducerSalesV1ControllerTests
{
    private const int CLIENT_CLOSED_REQUEST = 499;
    private const string INVALID_FILTER_CODE = "SALES_ORDER_FILTER_INVALID";

    private readonly IUseCase<GetProducerSalesOrdersUseCaseInput, ProducerSalesOrdersPageOutput> _useCase =
        Substitute.For<IUseCase<GetProducerSalesOrdersUseCaseInput, ProducerSalesOrdersPageOutput>>();

    private readonly ProducerSalesV1Controller _controller;
    private readonly DefaultHttpContext _httpContext;

    public ProducerSalesV1ControllerTests()
    {
        _httpContext = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity([
                new Claim(ProducerClaims.SUBJECT, Guid.NewGuid().ToString()),
                new Claim(ProducerClaims.PRODUCER_SLUG, ProducerSessionTestData.PRODUCER_SLUG),
            ], "Bearer")),
        };

        _controller = new ProducerSalesV1Controller { ControllerContext = new ControllerContext { HttpContext = _httpContext } };
    }

    private static MethodResult<T> Error<T>(string code)
        => MethodResult<T>.Error([Notification.Error(code, "mensagem")]);

    private static int? StatusOf(IActionResult result)
        => result switch
        {
            ObjectResult objectResult => objectResult.StatusCode,
            StatusCodeResult statusCodeResult => statusCodeResult.StatusCode,
            _ => null,
        };

    private Task<IActionResult> ListAsync(string? orderCode = null, string? eventId = null, string? channel = null, int? page = null, int? pageSize = null)
        => _controller.GetProducerSalesOrdersAsync(
            _useCase, ProducerSessionTestData.PRODUCER_SLUG, orderCode, eventId, channel, page, pageSize,
            ProducerSessionTestData.CORRELATION_ID, ProducerSessionTestData.ORIGIN_SERVICE, ProducerSessionTestData.REQUESTED_AT);

    [Fact]
    public async Task Given_ServedPage_When_Listing_Should_RespondOkWithTheFiveHeaders()
    {
        // Arrange: página 2 de 10, com 25 vendas no total (3 páginas).
        _useCase.ExecuteAsync(Arg.Any<GetProducerSalesOrdersUseCaseInput>(), Arg.Any<AuditableInfoValueObject>(), Arg.Any<CancellationToken>())
            .Returns(MethodResult<ProducerSalesOrdersPageOutput>.Success(new ProducerSalesOrdersPageOutput([], 2, 10, 25)));

        // Act
        var result = await ListAsync(page: 2, pageSize: 10);

        // Assert
        Assert.IsType<OkObjectResult>(result);
        var headers = _httpContext.Response.Headers;
        Assert.Equal("2", headers["X-Current-Page"].ToString());
        Assert.Equal("10", headers["X-Page-Size"].ToString());
        Assert.Equal("0", headers["X-Current-Items"].ToString());
        Assert.Equal("25", headers["X-Total-Items"].ToString());
        Assert.Equal("3", headers["X-Total-Pages"].ToString());
    }

    [Fact]
    public async Task Given_ServedPage_When_Listing_Should_ReturnOnlyTheItemsAsBody()
    {
        // Arrange
        var output = new ProducerSalesOrdersPageOutput([], 1, 20, 0);
        _useCase.ExecuteAsync(Arg.Any<GetProducerSalesOrdersUseCaseInput>(), Arg.Any<AuditableInfoValueObject>(), Arg.Any<CancellationToken>())
            .Returns(MethodResult<ProducerSalesOrdersPageOutput>.Success(output));

        // Act
        var result = Assert.IsType<OkObjectResult>(await ListAsync());

        // Assert (contrato: body é só o array de itens)
        Assert.Empty(Assert.IsAssignableFrom<IEnumerable<object>>(result.Value));
    }

    [Fact]
    public async Task Given_InvalidFilter_When_Listing_Should_RespondBadRequest()
    {
        // Arrange
        _useCase.ExecuteAsync(Arg.Any<GetProducerSalesOrdersUseCaseInput>(), Arg.Any<AuditableInfoValueObject>(), Arg.Any<CancellationToken>())
            .Returns(Error<ProducerSalesOrdersPageOutput>(INVALID_FILTER_CODE));

        // Act
        var result = await ListAsync(channel: "PDV");

        // Assert
        Assert.Equal(400, StatusOf(result));
    }

    [Fact]
    public async Task Given_CanceledListing_When_Listing_Should_RespondClientClosedRequest()
    {
        // Arrange
        _useCase.ExecuteAsync(Arg.Any<GetProducerSalesOrdersUseCaseInput>(), Arg.Any<AuditableInfoValueObject>(), Arg.Any<CancellationToken>())
            .Returns(Error<ProducerSalesOrdersPageOutput>(GetProducerSalesOrdersUseCase.GET_PRODUCER_SALES_ORDERS_CANCELED_NOTIFICATION_CODE));

        // Act
        var result = await ListAsync();

        // Assert
        Assert.Equal(CLIENT_CLOSED_REQUEST, StatusOf(result));
    }

    [Fact]
    public async Task Given_InvalidFilter_When_Listing_Should_NotSetPaginationHeaders()
    {
        // Arrange
        _useCase.ExecuteAsync(Arg.Any<GetProducerSalesOrdersUseCaseInput>(), Arg.Any<AuditableInfoValueObject>(), Arg.Any<CancellationToken>())
            .Returns(Error<ProducerSalesOrdersPageOutput>(INVALID_FILTER_CODE));

        // Act
        await ListAsync(pageSize: 100);

        // Assert
        Assert.False(_httpContext.Response.Headers.ContainsKey("X-Total-Items"));
    }
}
