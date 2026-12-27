using Microsoft.AspNetCore.Mvc.Testing;
using Infra.Http.Payments.Interfaces;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Reqnroll;
using TestSupport;
using WebApi;

namespace FunctionalTests.Support;

[Binding]
public sealed class NtixApiHooks
{
    public static WebApplicationFactory<Program> Factory { get; private set; } = null!;
    public static PostgreSqlTestDatabase Database { get; private set; } = null!;

    /// <summary>Fornecedor de Pix falso: a esteira nunca chama o AbacatePay (REQ7). Limpo a cada cenário.</summary>
    public static FakePixChargeClient PixClient { get; } = new();

    public static readonly string PAYMENT_CREDENTIAL_ENCRYPTION_KEY = Convert.ToBase64String(System.Security.Cryptography.RandomNumberGenerator.GetBytes(32));

    /// <summary>Chave de assinatura do access token do usuário da produtora (REQ5) na API sob teste.</summary>
    public static readonly string JWT_SIGNING_KEY = Convert.ToBase64String(System.Security.Cryptography.RandomNumberGenerator.GetBytes(32));

    /// <summary>Pasta de whitelabel da API sob teste: cada cenário grava nela os arquivos de que precisa.</summary>
    public static string WhitelabelDirectory { get; } = Path.Combine(Path.GetTempPath(), "ntix-functional-whitelabel-" + Guid.NewGuid().ToString("N"));

    [BeforeTestRun]
    public static async Task StartApi()
    {
        Database = await PostgreSqlTestDatabase.CreateAsync();

        Environment.SetEnvironmentVariable(PostgreSqlTestDatabase.CONNECTION_STRING_ENVIRONMENT_VARIABLE, Database.ConnectionString);
        Environment.SetEnvironmentVariable("PasswordConfiguration__PrivateKey", "chave-de-teste");
        Environment.SetEnvironmentVariable("PaymentCredentialConfiguration__EncryptionKey", PAYMENT_CREDENTIAL_ENCRYPTION_KEY);
        Environment.SetEnvironmentVariable("JwtConfiguration__SigningKey", JWT_SIGNING_KEY);
        Environment.SetEnvironmentVariable("OTEL_SDK_DISABLED", bool.TrueString);

        // Chave do webhook de teste: os cenários de vendas (REQ14) confirmam o pagamento pelo webhook assinado, como o AbacatePay.
        Environment.SetEnvironmentVariable("AbacatePayConfiguration__WebhookPublicKey", UnitTests.Support.WebhookTestData.PUBLIC_KEY);

        Directory.CreateDirectory(WhitelabelDirectory);
        Environment.SetEnvironmentVariable("WhitelabelConfiguration__DirectoryPath", WhitelabelDirectory);

        Factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IPixChargeClient>();
            services.AddSingleton<IPixChargeClient>(PixClient);
        }));
    }

    [AfterTestRun]
    public static async Task StopApi()
    {
        await Factory.DisposeAsync();
        await Database.DisposeAsync();

        if (Directory.Exists(WhitelabelDirectory))
            Directory.Delete(WhitelabelDirectory, recursive: true);
    }

    [BeforeScenario]
    public Task RemoveDataFromPreviousScenarios()
        => Database.ExecuteAsync("""
            DELETE FROM payments.payment_webhook_event;
            DELETE FROM payments.payment;
            DELETE FROM orders.ticket_check_in_refusal;
            DELETE FROM orders.ticket_check_in;
            DELETE FROM orders.ticket;
            DELETE FROM orders.sale_entry;
            DELETE FROM orders.ticket_batch_sales;
            DELETE FROM orders.event_sales;
            DELETE FROM orders.order_item;
            DELETE FROM orders.orders;
            DELETE FROM customers.producer_customer;
            DELETE FROM customers.customer_session;
            DELETE FROM customers.customer;
            DELETE FROM events.ticket_batch;
            DELETE FROM events.event;
            DELETE FROM outbox.outbox_event;
            DELETE FROM payments.producer_payment_route;
            DELETE FROM payments.producer_integration_credential;
            DELETE FROM payments.producer_integration;
            DELETE FROM payments.provider_payment_method WHERE id_provider IN (SELECT id_provider FROM payments.provider WHERE code <> 'ABACATEPAY');
            DELETE FROM payments.provider_credential_key WHERE id_provider IN (SELECT id_provider FROM payments.provider WHERE code <> 'ABACATEPAY');
            DELETE FROM payments.provider WHERE code <> 'ABACATEPAY';
            UPDATE payments.provider SET status = 'ENABLED';
            DELETE FROM producers.producer_user_session;
            DELETE FROM producers.fee_plan;
            DELETE FROM producers.producer_user;
            DELETE FROM producers.producer;
            """);

    [BeforeScenario]
    public void ResetThePixProviderFake()
        => PixClient.Reset();

    [BeforeScenario]
    public void RemoveWhitelabelFilesFromPreviousScenarios()
    {
        foreach (var file in Directory.EnumerateFiles(WhitelabelDirectory))
            File.Delete(file);
    }
}
