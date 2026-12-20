using UnitTests.Support;
using WebApi.RateLimit;

namespace UnitTests.RateLimit;

/// <summary>
/// Limite do check-in na portaria (REQ18): 5 requisições por segundo por sessão (jti), janela fixa de 1 s, com relógio controlado.
/// A limpeza de sessões ociosas não aparece fora da memória e não é testada aqui.
/// </summary>
public sealed class CheckInRateLimiterTests
{
    private static readonly DateTimeOffset START = new(2026, 12, 20, 21, 0, 0, TimeSpan.Zero);

    private readonly FakeTimeProvider _clock = new(START);
    private readonly CheckInRateLimiter _rateLimiter;

    public CheckInRateLimiterTests()
    {
        _rateLimiter = new CheckInRateLimiter(_clock);
    }

    [Fact]
    public void Given_FiveRequestsInTheWindow_When_Acquiring_Should_AllowAll()
    {
        // Act
        var results = Enumerable.Range(0, CheckInRateLimiter.PERMIT_LIMIT)
            .Select(_ => _rateLimiter.Acquire("sessao-a"))
            .ToArray();

        // Assert
        Assert.All(results, result => Assert.True(result.IsAllowed));
    }

    [Fact]
    public void Given_SixthRequestInTheWindow_When_Acquiring_Should_DenyWithRetryAfterOfOneSecond()
    {
        // Arrange
        for (var i = 0; i < CheckInRateLimiter.PERMIT_LIMIT; i++)
            _rateLimiter.Acquire("sessao-a");

        // Act
        var sixth = _rateLimiter.Acquire("sessao-a");

        // Assert (REQ18: 429 RATE_LIMIT_EXCEEDED com Retry-After)
        Assert.False(sixth.IsAllowed);
        Assert.Equal(1, sixth.RetryAfterSeconds);
    }

    [Fact]
    public void Given_LimitReachedAndWindowPassed_When_Acquiring_Should_AllowAgain()
    {
        // Arrange
        for (var i = 0; i < CheckInRateLimiter.PERMIT_LIMIT; i++)
            _rateLimiter.Acquire("sessao-a");

        _clock.Advance(TimeSpan.FromSeconds(1));

        // Act
        var next = _rateLimiter.Acquire("sessao-a");

        // Assert
        Assert.True(next.IsAllowed);
    }

    [Fact]
    public void Given_SessionAtLimit_When_AnotherSessionAcquires_Should_AllowIt()
    {
        // Arrange (o limite é por sessão, não global)
        for (var i = 0; i < CheckInRateLimiter.PERMIT_LIMIT; i++)
            _rateLimiter.Acquire("sessao-a");

        // Act
        var other = _rateLimiter.Acquire("sessao-b");

        // Assert
        Assert.True(other.IsAllowed);
    }

    [Fact]
    public void Given_RequestsWithoutSessionKey_When_Acquiring_Should_ShareTheFallbackLimit()
    {
        // Arrange (o controller usa a chave de fallback quando o token não tem jti)
        for (var i = 0; i < CheckInRateLimiter.PERMIT_LIMIT; i++)
            _rateLimiter.Acquire("sem-jti");

        // Act
        var result = _rateLimiter.Acquire("sem-jti");

        // Assert
        Assert.False(result.IsAllowed);
    }
}
