using System.Collections.Concurrent;

namespace WebApi.RateLimit;

/// <summary>
/// Segunda barreira da consulta de detalhe do pedido (RQ#0001): 10 requisições por segundo por sessão (claim <c>jti</c>), em memória do processo.
/// Janela fixa de 1 s por sessão. Sem IP e sem caso de uso: fica na borda da WebApi, depois da validação do token.
/// Memória limitada: sessão sem requisição há 60 s sai do dicionário; o total de sessões rastreadas tem teto de 50.000.
/// Sessão que estourou o limite nos últimos 60 s está protegida: nunca é despejada, para o atacante não ganhar janela nova forçando despejo.
/// A limpeza é amortizada no próprio <see cref="Acquire"/>, a cada 30 s no máximo, sem timer nem thread em segundo plano.
/// </summary>
public sealed class SalesOrderDetailRateLimiter
{
    public const int PERMIT_LIMIT = 10;
    public const int MAX_TRACKED_SESSIONS = 50_000;
    public const int MAX_UNTRACKED_ADMISSIONS_PER_SECOND = 100;

    public static readonly TimeSpan WINDOW = TimeSpan.FromSeconds(1);
    public static readonly TimeSpan IDLE_TIMEOUT = TimeSpan.FromSeconds(60);
    public static readonly TimeSpan SWEEP_INTERVAL = TimeSpan.FromSeconds(30);
    public static readonly TimeSpan BLOCK_PROTECTION = TimeSpan.FromSeconds(60);

    private readonly ConcurrentDictionary<string, SessionWindow> _sessions = new();
    private readonly TimeProvider _timeProvider;

    private long _lastSweepUtcTicks;

    // Admissões sem rastreio (teto cheio e tudo protegido): janela fixa global de 1 s, protegida por trava.
    private readonly System.Threading.Lock _untrackedLock = new();
    private long _untrackedWindowStartUtcTicks;
    private int _untrackedCount;

    public SalesOrderDetailRateLimiter(TimeProvider? timeProvider = null)
    {
        _timeProvider = timeProvider ?? TimeProvider.System;
        _lastSweepUtcTicks = _timeProvider.GetUtcNow().UtcTicks;
    }

    /// <summary>
    /// Conta uma requisição da sessão. Com o teto cheio e tudo protegido, a chave nova não é rastreada, mas entra no limite global
    /// de <see cref="MAX_UNTRACKED_ADMISSIONS_PER_SECOND"/> admissões por segundo; acima disso, recusa com o tempo de espera.
    /// </summary>
    public SalesOrderDetailRateLimit Acquire(string sessionKey)
    {
        var now = _timeProvider.GetUtcNow();

        SweepIfDue(now);

        var session = GetOrAddSession(sessionKey, now);

        return session is null
            ? AdmitUntracked(now)
            : session.TryAcquire(now);
    }

    private SalesOrderDetailRateLimit AdmitUntracked(DateTimeOffset now)
    {
        lock (_untrackedLock)
        {
            if (now.UtcTicks - _untrackedWindowStartUtcTicks >= WINDOW.Ticks)
            {
                _untrackedWindowStartUtcTicks = now.UtcTicks;
                _untrackedCount = 0;
            }

            if (_untrackedCount < MAX_UNTRACKED_ADMISSIONS_PER_SECOND)
            {
                _untrackedCount++;

                return SalesOrderDetailRateLimit.Allowed();
            }

            var retryAfter = TimeSpan.FromTicks(_untrackedWindowStartUtcTicks + WINDOW.Ticks - now.UtcTicks);

            return SalesOrderDetailRateLimit.Denied(Math.Max(1, (int)Math.Ceiling(retryAfter.TotalSeconds)));
        }
    }

    // Hook de inspeção para os testes unitários (InternalsVisibleTo): não faz parte da API pública.
    internal bool IsTracking(string sessionKey) => _sessions.ContainsKey(sessionKey);

    internal int TrackedSessionCount => _sessions.Count;

    // Uma thread só varre por intervalo: a CAS evita varreduras concorrentes.
    private void SweepIfDue(DateTimeOffset now)
    {
        var last = Interlocked.Read(ref _lastSweepUtcTicks);

        if (now.UtcTicks - last < SWEEP_INTERVAL.Ticks)
            return;

        if (Interlocked.CompareExchange(ref _lastSweepUtcTicks, now.UtcTicks, last) != last)
            return;

        RemoveIdleSessions(now);
    }

    // Devolve null só quando o teto está cheio e todas as sessões estão protegidas (bloqueadas há menos de 60 s).
    private SessionWindow? GetOrAddSession(string sessionKey, DateTimeOffset now)
    {
        if (_sessions.TryGetValue(sessionKey, out var existing))
            return existing;

        if (_sessions.Count >= MAX_TRACKED_SESSIONS)
        {
            // 1º: as ociosas. 2º: entre as ativas, a de menor atividade que não esteja bloqueada.
            RemoveIdleSessions(now);

            if (_sessions.Count >= MAX_TRACKED_SESSIONS && !EvictLeastActiveUnprotected(now))
                return null;
        }

        return _sessions.GetOrAdd(sessionKey, _ => new SessionWindow());
    }

    private void RemoveIdleSessions(DateTimeOffset now)
    {
        var idleCutoffUtcTicks = now.UtcTicks - IDLE_TIMEOUT.Ticks;

        foreach (var session in _sessions)
        {
            if (session.Value.LastSeenUtcTicks < idleCutoffUtcTicks)
                _sessions.TryRemove(session);
        }
    }

    private bool EvictLeastActiveUnprotected(DateTimeOffset now)
    {
        string? victimKey = null;
        var victimLastSeen = long.MaxValue;

        foreach (var session in _sessions)
        {
            if (session.Value.IsProtected(now, BLOCK_PROTECTION))
                continue;

            var lastSeen = session.Value.LastSeenUtcTicks;

            if (lastSeen < victimLastSeen)
            {
                victimLastSeen = lastSeen;
                victimKey = session.Key;
            }
        }

        return victimKey is not null && _sessions.TryRemove(victimKey, out _);
    }

    /// <summary>Janela fixa de uma sessão. Estado protegido por trava própria, sem afetar as outras sessões.</summary>
    private sealed class SessionWindow
    {
        private readonly System.Threading.Lock _lock = new();

        private long _windowStartUtcTicks;
        private int _count;
        private long _lastSeenUtcTicks;
        private long _lastDeniedUtcTicks;

        public long LastSeenUtcTicks => Volatile.Read(ref _lastSeenUtcTicks);

        public bool IsProtected(DateTimeOffset now, TimeSpan protection)
            => now.UtcTicks - Volatile.Read(ref _lastDeniedUtcTicks) < protection.Ticks
               && Volatile.Read(ref _lastDeniedUtcTicks) != 0;

        public SalesOrderDetailRateLimit TryAcquire(DateTimeOffset now)
        {
            lock (_lock)
            {
                _lastSeenUtcTicks = now.UtcTicks;

                if (now.UtcTicks - _windowStartUtcTicks >= WINDOW.Ticks)
                {
                    _windowStartUtcTicks = now.UtcTicks;
                    _count = 0;
                }

                if (_count < PERMIT_LIMIT)
                {
                    _count++;

                    return SalesOrderDetailRateLimit.Allowed();
                }

                _lastDeniedUtcTicks = now.UtcTicks;

                var retryAfter = TimeSpan.FromTicks(_windowStartUtcTicks + WINDOW.Ticks - now.UtcTicks);
                var retryAfterSeconds = Math.Max(1, (int)Math.Ceiling(retryAfter.TotalSeconds));

                return SalesOrderDetailRateLimit.Denied(retryAfterSeconds);
            }
        }
    }
}

/// <summary>Resultado de uma requisição no limite: liberada, ou recusada com o tempo de espera em segundos inteiros (mínimo 1).</summary>
public readonly record struct SalesOrderDetailRateLimit(bool IsAllowed, int RetryAfterSeconds)
{
    public static SalesOrderDetailRateLimit Allowed() => new(IsAllowed: true, RetryAfterSeconds: 0);

    public static SalesOrderDetailRateLimit Denied(int retryAfterSeconds) => new(IsAllowed: false, RetryAfterSeconds: retryAfterSeconds);
}
