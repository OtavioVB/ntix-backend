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
using System.Collections;
using System.Security.Claims;
using UnitTests.Support;
using WebApi.Authentication;
using WebApi.Controllers;

namespace UnitTests.Controllers;

/// <summary>Tradução da listagem de vendas do produtor (REQ17) para o HTTP: status, headers de paginação sem total e Cache-Control de dado pessoal.</summary>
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

    private Task<IActionResult> ListAsync(string? orderCode = null, string? channel = null, string? dataInicio = null, string? dataFim = null, int? page = null, int? pageSize = null)
        => _controller.GetProducerSalesOrdersAsync(
            _useCase, ProducerSessionTestData.PRODUCER_SLUG, orderCode, null, channel, dataInicio, dataFim, page, pageSize,
            ProducerSessionTestData.CORRELATION_ID, ProducerSessionTestData.ORIGIN_SERVICE, ProducerSessionTestData.REQUESTED_AT);

    [Fact]
    public async Task Given_ServedPage_When_Listing_Should_RespondOkWithThePaginationHeaders()
    {
        // Arrange: página 2 de 10, sem total de itens nem de páginas.
        _useCase.ExecuteAsync(Arg.Any<GetProducerSalesOrdersUseCaseInput>(), Arg.Any<AuditableInfoValueObject>(), Arg.Any<CancellationToken>())
            .Returns(MethodResult<ProducerSalesOrdersPageOutput>.Success(new ProducerSalesOrdersPageOutput([], PageValueObject.Build(2, 10))));

        // Act
        var result = await ListAsync(page: 2, pageSize: 10);

        // Assert
        Assert.IsType<OkObjectResult>(result);
        var headers = _httpContext.Response.Headers;
        Assert.Equal("2", headers["X-Current-Page"].ToString());
        Assert.Equal("10", headers["X-Page-Size"].ToString());
        Assert.Equal("0", headers["X-Current-Items"].ToString());
    }

    [Fact]
    public async Task Given_ServedPage_When_Listing_Should_NotExposeTotals()
    {
        // Arrange
        _useCase.ExecuteAsync(Arg.Any<GetProducerSalesOrdersUseCaseInput>(), Arg.Any<AuditableInfoValueObject>(), Arg.Any<CancellationToken>())
            .Returns(MethodResult<ProducerSalesOrdersPageOutput>.Success(new ProducerSalesOrdersPageOutput([], PageValueObject.Build(null, null))));

        // Act
        await ListAsync();

        // Assert (RN9): sem X-Total-Items nem X-Total-Pages
        Assert.False(_httpContext.Response.Headers.ContainsKey("X-Total-Items"));
        Assert.False(_httpContext.Response.Headers.ContainsKey("X-Total-Pages"));
    }

    [Fact]
    public async Task Given_ServedPage_When_Listing_Should_SetNoStoreCacheControl()
    {
        // Arrange: traz nome e e-mail do comprador.
        _useCase.ExecuteAsync(Arg.Any<GetProducerSalesOrdersUseCaseInput>(), Arg.Any<AuditableInfoValueObject>(), Arg.Any<CancellationToken>())
            .Returns(MethodResult<ProducerSalesOrdersPageOutput>.Success(new ProducerSalesOrdersPageOutput([], PageValueObject.Build(null, null))));

        // Act
        await ListAsync();

        // Assert
        Assert.Equal("no-store", _httpContext.Response.Headers["Cache-Control"].ToString());
    }

    [Fact]
    public async Task Given_ServedPage_When_Listing_Should_ReturnOnlyTheItemsAsBody()
    {
        // Arrange
        var output = new ProducerSalesOrdersPageOutput([], PageValueObject.Build(null, null));
        _useCase.ExecuteAsync(Arg.Any<GetProducerSalesOrdersUseCaseInput>(), Arg.Any<AuditableInfoValueObject>(), Arg.Any<CancellationToken>())
            .Returns(MethodResult<ProducerSalesOrdersPageOutput>.Success(output));

        // Act
        var result = Assert.IsType<OkObjectResult>(await ListAsync());

        // Assert (contrato: body é só o array de itens)
        Assert.Empty(Assert.IsAssignableFrom<IEnumerable>(result.Value));
    }

    [Fact]
    public async Task Given_InvalidFilter_When_Listing_Should_RespondBadRequestWithoutPaginationHeaders()
    {
        // Arrange
        _useCase.ExecuteAsync(Arg.Any<GetProducerSalesOrdersUseCaseInput>(), Arg.Any<AuditableInfoValueObject>(), Arg.Any<CancellationToken>())
            .Returns(Error<ProducerSalesOrdersPageOutput>(INVALID_FILTER_CODE));

        // Act
        var result = await ListAsync(channel: "PDV");

        // Assert
        Assert.Equal(400, StatusOf(result));
        Assert.False(_httpContext.Response.Headers.ContainsKey("X-Current-Page"));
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
}
