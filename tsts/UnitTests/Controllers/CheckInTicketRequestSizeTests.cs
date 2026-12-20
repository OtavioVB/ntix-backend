using System.Reflection;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.Mvc;
using WebApi.Controllers;

namespace UnitTests.Controllers;

/// <summary>
/// Limite do corpo da leitura da portaria (REQ18 v2): a rota de check-in aceita no máximo 4 KB, e o excedente é recusado (413) antes do
/// caso de uso. Verificado no atributo, para o teste não depender do servidor HTTP.
/// </summary>
public sealed class CheckInTicketRequestSizeTests
{
    private const long MAX_BODY_BYTES = 4096;

    [Fact]
    public void Given_CheckInRoute_When_Reading_Should_LimitBodyTo4Kilobytes()
    {
        // Arrange
        var method = typeof(ProducerCheckInsV1Controller).GetMethod(nameof(ProducerCheckInsV1Controller.CheckInTicketAsync))!;

        // Act
        var limit = method.GetCustomAttribute<RequestSizeLimitAttribute>();

        // Assert (a propriedade é implementada explicitamente pela interface de metadados)
        Assert.NotNull(limit);
        Assert.Equal(MAX_BODY_BYTES, ((IRequestSizeLimitMetadata)limit).MaxRequestBodySize);
    }
}
