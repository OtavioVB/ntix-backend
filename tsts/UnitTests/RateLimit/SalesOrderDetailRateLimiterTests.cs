using UnitTests.Support;
using WebApi.RateLimit;

namespace UnitTests.RateLimit;

/// <summary>
/// Limite do detalhe do pedido (RQ#0001): 10 requisições por segundo por sessão (jti), janela fixa, sem IP, com relógio controlado.
/// Limpeza de sessões: só o efeito observável (teto e despejo da mais antiga, sessão protegida) é testado; inatividade e intervalo de varredura
/// não aparecem fora da memória, então pedem um contador interno para serem verificados.
/// </summary>
public sealed class SalesOrderDetailRateLimiterTests
{
    private static readonly DateTimeOffset START = new(2026, 12, 5, 12, 0, 0, TimeSpan.Zero);
    // Um tick: a varredura de 50 mil sessões fica dentro da janela de 1 s, para a sessão bloqueada continuar recusada.
    private static readonly TimeSpan ONE_TICK = TimeSpan.FromTicks(1);

    private readonly FakeTimeProvider _clock = new(START);
    private readonly SalesOrderDetailRateLimiter _rateLimiter;

    public SalesOrderDetailRateLimiterTests()
    {
        _rateLimiter = new SalesOrderDetailRateLimiter(_clock);
    }

    [Fact]
    public void Given_TenRequestsInTheWindow_When_Acquiring_Should_AllowAll()
    {
        // Act
        var results = Enumerable.Range(0, SalesOrderDetailRateLimiter.PERMIT_LIMIT)
            .Select(_ => _rateLimiter.Acquire("sessao-a"))
            .ToArray();

        // Assert
        Assert.All(results, result => Assert.True(result.IsAllowed));
    }

    [Fact]
    public void Given_EleventhRequestInTheWindow_When_Acquiring_Should_DenyWithRetryAfterOfAtLeastOneSecond()
    {
        // Arrange
        for (var i = 0; i < SalesOrderDetailRateLimiter.PERMIT_LIMIT; i++)
            _rateLimiter.Acquire("sessao-a");

        // Act
        var eleventh = _rateLimiter.Acquire("sessao-a");

        // Assert (RQ#0001: 429 RATE_LIMIT_EXCEEDED com Retry-After)
        Assert.False(eleventh.IsAllowed);
        Assert.True(eleventh.RetryAfterSeconds >= 1);
        Assert.True(eleventh.RetryAfterSeconds <= 1);
    }

    [Fact]
    public void Given_LimitReached_When_OneSecondPasses_Should_AllowAgain()
    {
        // Arrange
        for (var i = 0; i < SalesOrderDetailRateLimiter.PERMIT_LIMIT; i++)
            _rateLimiter.Acquire("sessao-a");
        Assert.False(_rateLimiter.Acquire("sessao-a").IsAllowed);

        // Act
        _clock.Advance(SalesOrderDetailRateLimiter.WINDOW);
        var result = _rateLimiter.Acquire("sessao-a");

        // Assert
        Assert.True(result.IsAllowed);
    }

    [Fact]
    public void Given_LimitReachedInOneSession_When_AnotherSessionAcquires_Should_AllowIndependently()
    {
        // Arrange
        for (var i = 0; i < SalesOrderDetailRateLimiter.PERMIT_LIMIT + 1; i++)
            _rateLimiter.Acquire("sessao-a");

        // Act
        var other = _rateLimiter.Acquire("sessao-b");

        // Assert
        Assert.True(other.IsAllowed);
    }

    [Fact]
    public void Given_CapFullWithUnprotectedSessions_When_NewSessionArrives_Should_EvictTheLeastActiveOne()
    {
        // Arrange: a mais antiga usou 10 e nunca estourou, então não está protegida.
        for (var i = 0; i < SalesOrderDetailRateLimiter.PERMIT_LIMIT; i++)
            _rateLimiter.Acquire("sessao-mais-antiga");
        _clock.Advance(ONE_TICK);

        FillToCap(exceptKey: "sessao-mais-antiga");

        // Act: uma sessão nova entra no teto cheio e despeja a mais antiga.
        var newcomer = _rateLimiter.Acquire("sessao-nova");

        // Assert: a mais antiga voltou sem a contagem anterior, então a próxima requisição passa.
        Assert.True(newcomer.IsAllowed);
        Assert.True(_rateLimiter.Acquire("sessao-mais-antiga").IsAllowed);
    }

    [Fact]
    public void Given_CapFullWithAProtectedSession_When_NewSessionArrives_Should_KeepTheProtectedSessionBlocked()
    {
        // Arrange: a mais antiga estourou o limite agora (protegida por 60 s).
        for (var i = 0; i < SalesOrderDetailRateLimiter.PERMIT_LIMIT + 1; i++)
            _rateLimiter.Acquire("sessao-bloqueada");
        _clock.Advance(ONE_TICK);

        FillToCap(exceptKey: "sessao-bloqueada");

        // Act
        _rateLimiter.Acquire("sessao-nova");

        // Assert: despejar a bloqueada daria uma janela nova ao atacante; ela continua recusada.
        Assert.False(_rateLimiter.Acquire("sessao-bloqueada").IsAllowed);
    }

    /// <summary>Enche o teto com sessões de uso único, cada uma 1 tick depois da anterior, para a ordem de atividade ser determinística.</summary>
    private void FillToCap(string exceptKey)
    {
        for (var i = 0; i < SalesOrderDetailRateLimiter.MAX_TRACKED_SESSIONS - 1; i++)
        {
            _rateLimiter.Acquire($"sessao-{i:D6}-{exceptKey.Length}");
            _clock.Advance(ONE_TICK);
        }
    }
}
