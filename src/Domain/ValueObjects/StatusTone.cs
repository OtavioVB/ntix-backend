using System.Text.Json.Serialization;

namespace Domain.ValueObjects;

/// <summary>Tom visual de uma situação (RQ#0002). Sai em minúsculo na API, pelo nome de fio do membro, diferente do canal (maiúsculo).</summary>
public enum StatusTone
{
    [JsonStringEnumMemberName("success")]
    SUCCESS = 1,

    [JsonStringEnumMemberName("warning")]
    WARNING = 2,

    [JsonStringEnumMemberName("danger")]
    DANGER = 3,

    [JsonStringEnumMemberName("neutral")]
    NEUTRAL = 4,
}
