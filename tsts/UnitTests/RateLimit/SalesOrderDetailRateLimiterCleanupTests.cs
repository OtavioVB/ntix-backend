using UnitTests.Support;
using WebApi.RateLimit;

namespace UnitTests.RateLimit;

/// <summary>
/// Limpeza de sessões do limite do detalhe (RQ#0001): sessão sem requisição há 60 s sai, mas só numa varredura, e a varredura roda no máximo a cada 30 s.
/// Usa o hook de inspeção interno (<c>IsTracking</c>) e o relógio controlado de <see cref="FakeTimeProvider"/>.
/// </summary>
public sealed class SalesOrderDetailRateLimiterCleanupTests
{
    private static readonly DateTimeOffset START = new(2026, 12, 5, 12, 0, 0, TimeSpan.Zero);

    private readonly FakeTimeProvider _clock = new(START);
    private readonly SalesOrderDetailRateLimiter _rateLimiter;

    public SalesOrderDetailRateLimiterCleanupTests()
    {
        // A última varredura conta a partir da criação do limiter (t0).
        _rateLimiter = new SalesOrderDetailRateLimiter(_clock);
    }

    [Fact]
    public void Given_SessionIdleFor59Seconds_When_SweepRuns_Should_KeepTheSession()
    {
        // Arrange
        _rateLimiter.Acquire("sessao-a");
        _clock.Advance(TimeSpan.FromSeconds(59));

        // Act: outra requisição dispara a varredura (59 s desde a última, acima de 30 s).
        _rateLimiter.Acquire("sessao-b");

        // Assert (inatividade ainda não chegou a 60 s)
        Assert.True(_rateLimiter.IsTracking("sessao-a"));
    }

    [Fact]
    public void Given_SessionIdleFor61Seconds_When_SweepRuns_Should_RemoveTheSession()
    {
        // Arrange
        _rateLimiter.Acquire("sessao-a");
        _clock.Advance(TimeSpan.FromSeconds(61));

        // Act
        _rateLimiter.Acquire("sessao-b");

        // Assert
        Assert.False(_rateLimiter.IsTracking("sessao-a"));
        Assert.True(_rateLimiter.IsTracking("sessao-b"));
    }

    [Fact]
    public void Given_SessionIdleFor61SecondsButSweepNotDue_When_Acquiring_Should_KeepTheSession()
    {
        // Arrange: varredura em t=35 s; a sessão fica ociosa até t=61 s, mas só 26 s depois da última varredura.
        _rateLimiter.Acquire("sessao-a");
        _clock.Advance(TimeSpan.FromSeconds(35));
        _rateLimiter.Acquire("sessao-varredura");
        _clock.Advance(TimeSpan.FromSeconds(26));

        // Act
        _rateLimiter.Acquire("sessao-b");

        // Assert (intervalo de 30 s: ainda não há varredura)
        Assert.True(_rateLimiter.IsTracking("sessao-a"));
    }

    [Fact]
    public void Given_SweepIntervalElapsed_When_Acquiring_Should_SweepTheIdleSession()
    {
        // Arrange: mesma sequência, mas agora a varredura vence (31 s depois de t=35 s).
        _rateLimiter.Acquire("sessao-a");
        _clock.Advance(TimeSpan.FromSeconds(35));
        _rateLimiter.Acquire("sessao-varredura");
        _clock.Advance(TimeSpan.FromSeconds(31));

        // Act
        _rateLimiter.Acquire("sessao-b");

        // Assert: varredura de 30 s rodou e tirou a sessão ociosa há 66 s.
        Assert.False(_rateLimiter.IsTracking("sessao-a"));
    }

    [Fact]
    public void Given_ActiveSessionSpanningManySweeps_When_Sweeping_Should_KeepIt()
    {
        // Arrange: a sessão é usada a cada 20 s, então nunca fica ociosa por 60 s.
        _rateLimiter.Acquire("sessao-ativa");
        for (var i = 0; i < 5; i++)
        {
            _clock.Advance(TimeSpan.FromSeconds(20));
            _rateLimiter.Acquire("sessao-ativa");
        }

        // Act: varredura vencida no fim (t=100 s).
        _rateLimiter.Acquire("sessao-outra");

        // Assert
        Assert.True(_rateLimiter.IsTracking("sessao-ativa"));
    }
}
