namespace WebApi.Cors;

public sealed record CorsConfiguration(string[] AllowedOrigins);

public static class CorsExtensions
{
    public const string WEB_POLICY_NAME = "ntix-web";

    /// <summary>Libera o front (ntix-web), que chama a API de outra origem, para as origens configuradas.</summary>
    public static IServiceCollection AddCorsConfiguration(this IServiceCollection services, IConfiguration configuration)
    {
        var corsConfiguration = configuration.GetRequiredSection("CorsConfiguration").Get<CorsConfiguration>()!;

        services.AddCors(options => options.AddPolicy(WEB_POLICY_NAME, policy => policy
            .WithOrigins(corsConfiguration.AllowedOrigins)
            .WithMethods(HttpMethods.Get, HttpMethods.Post, HttpMethods.Put, HttpMethods.Patch, HttpMethods.Delete)
            .AllowAnyHeader()
            // O front lê o Retry-After do 429 do login (REQ5, RN12) para dizer quando tentar de novo.
            // A paginação das listas novas (REQ17) vem nos X-* do mesmo deploy; sem eles o navegador não lê o total.
            .WithExposedHeaders("Retry-After", "X-Current-Page", "X-Page-Size", "X-Current-Items", "X-Total-Items", "X-Total-Pages")));

        return services;
    }
}
