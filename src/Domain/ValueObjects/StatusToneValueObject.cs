using Domain.CrossCutting.MethodResultContext;

namespace Domain.ValueObjects;

/// <summary>Tom de uma situação exibida (RQ#0002). Sempre válido: o tom vem do mapa da Application, não da entrada.</summary>
public readonly struct StatusToneValueObject
{
    public bool IsValid => true;

    public StatusTone Value { get; }

    public MethodResult MethodResult => MethodResult.Success();

    private StatusToneValueObject(StatusTone value) => Value = value;

    public static StatusToneValueObject Build(StatusTone tone) => new(tone);
}
