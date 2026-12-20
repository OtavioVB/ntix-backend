using System.Collections.Concurrent;

namespace WebApi.RateLimit;

/// <summary>
/// Limite do check-in na portaria (REQ18): 5 requisições por segundo por sessão (claim <c>jti</c>), em memória do processo.
/// Dimensionado para um aparelho, que lê no máximo cerca de 2 por segundo. Janela fixa de 1 s por sessão.
/// Memória limitada: sessão sem requisição há 60 s sai do dicionário, varrido no máximo a cada 30 s dentro do <see cref="Acquire"/>.
/// </summary>
public sealed class CheckInRateLimiter
{
    public const int PERMIT_LIMIT = 5;

    private static readonly TimeSpan WINDOW = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan IDLE_TIMEOUT = TimeSpan.FromSeconds(60);
    private static readonly TimeSpan SWEEP_INTERVAL = TimeSpan.FromSeconds(30);

    private readonly ConcurrentDictionary<string, Window> _sessions = new();
    private readonly TimeProvider _timeProvider;
    private long _lastSweepUtcTicks;

    public CheckInRateLimiter(TimeProvider? timeProvider = null)
    {
        _timeProvider = timeProvider ?? TimeProvider.System;
        _lastSweepUtcTicks = _timeProvider.GetUtcNow().UtcTicks;
    }

    /// <summary>Conta uma requisição da sessão. Acima de <see cref="PERMIT_LIMIT"/> na janela de 1 s, recusa com o tempo de espera.</summary>
    public CheckInRateLimit Acquire(string sessionKey)
    {
        var now = _timeProvider.GetUtcNow();

        SweepIfDue(now);

        var window = _sessions.GetOrAdd(sessionKey, _ => new Window());

        return window.TryAcquire(now);
    }

    private void SweepIfDue(DateTimeOffset now)
    {
        var last = Interlocked.Read(ref _lastSweepUtcTicks);

        if (now.UtcTicks - last < SWEEP_INTERVAL.Ticks)
            return;

        if (Interlocked.CompareExchange(ref _lastSweepUtcTicks, now.UtcTicks, last) != last)
            return;

        var cutoff = now.UtcTicks - IDLE_TIMEOUT.Ticks;

        foreach (var session in _sessions)
        {
            if (session.Value.LastSeenUtcTicks < cutoff)
                _sessions.TryRemove(session);
        }
    }

    private sealed class Window
    {
        private readonly System.Threading.Lock _lock = new();
        private long _windowStartUtcTicks;
        private int _count;

        public long LastSeenUtcTicks { get; private set; }

        public CheckInRateLimit TryAcquire(DateTimeOffset now)
        {
            lock (_lock)
            {
                LastSeenUtcTicks = now.UtcTicks;

                if (now.UtcTicks - _windowStartUtcTicks >= WINDOW.Ticks)
                {
                    _windowStartUtcTicks = now.UtcTicks;
                    _count = 0;
                }

                if (_count < PERMIT_LIMIT)
                {
                    _count++;

                    return CheckInRateLimit.Allowed();
                }

                var retryAfter = TimeSpan.FromTicks(_windowStartUtcTicks + WINDOW.Ticks - now.UtcTicks);

                return CheckInRateLimit.Denied(Math.Max(1, (int)Math.Ceiling(retryAfter.TotalSeconds)));
            }
        }
    }
}

/// <summary>Resultado do limite do check-in: permitido, ou recusado com o tempo de espera em segundos.</summary>
public readonly record struct CheckInRateLimit(bool IsAllowed, int RetryAfterSeconds)
{
    public static CheckInRateLimit Allowed() => new(true, 0);

    public static CheckInRateLimit Denied(int retryAfterSeconds) => new(false, retryAfterSeconds);
}
