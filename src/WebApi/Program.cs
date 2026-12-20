using System.Text.Json.Serialization;
using Application.UseCases;
using Infra.Cryptography.Credentials;
using Infra.FileSystem.Whitelabels;
using Infra.Http.Payments;
using Infra.PostgreSql.Base.UnitOfWork;
using Infra.PostgreSql.Repositories.Customers;
using Infra.PostgreSql.Repositories.Events;
using Infra.PostgreSql.Repositories.Orders;
using Infra.PostgreSql.Repositories.Outbox;
using Infra.PostgreSql.Repositories.Payments;
using Infra.PostgreSql.Repositories.Producers;
using WebApi.Authentication;
using WebApi.Cors;
using WebApi.Observability;

namespace WebApi;

public class Program
{
    public static void Main(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);

        builder.AddTelemetry();

        builder.Services.AddControllers(options =>
        {
            options.SuppressImplicitRequiredAttributeForNonNullableReferenceTypes = true;
        }).AddJsonOptions(options =>
        {
            // Campo opcional ausente fica fora da resposta, em vez de sair como null (ex.: whitelabel parcial).
            options.JsonSerializerOptions.DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull;
            // Objeto de valor (RN10) sai como o valor simples, sem IsValid nem MethodResult.
            options.JsonSerializerOptions.Converters.Add(new WebApi.Json.ValueObjectJsonConverterFactory());
        });
        builder.Services.AddOpenApi();
        builder.Services.AddCorsConfiguration(builder.Configuration);
        builder.Services.AddProducerAuthentication(builder.Configuration);
        builder.Services.AddSingleton<WebApi.RateLimit.SalesOrderDetailRateLimiter>();
        builder.Services.AddSingleton<WebApi.RateLimit.CheckInRateLimiter>();

        builder.Services
            .AddPostgreSqlConfiguration(builder.Configuration)
            .AddCustomerRepositoryConfiguration(builder.Configuration)
            .AddProducerRepositoryConfiguration(builder.Configuration)
            .AddOutboxRepositoryConfiguration(builder.Configuration)
            .AddPaymentRepositoriesConfiguration(builder.Configuration)
            .AddEventRepositoriesConfiguration(builder.Configuration)
            .AddOrderRepositoriesConfiguration(builder.Configuration)
            .AddPixChargeClientsConfiguration(builder.Configuration)
            .AddCredentialCipherConfiguration(builder.Configuration)
            .AddWhitelabelReaderConfiguration(builder.Configuration);

        builder.Services
            .AddUseCasesConfiguration(builder.Configuration);

        var app = builder.Build();

        app.UseCors(CorsExtensions.WEB_POLICY_NAME);
        app.UseAuthentication();
        app.UseAuthorization();

        app.MapOpenApi();
        app.MapControllers();

        app.Run();
    }
}
