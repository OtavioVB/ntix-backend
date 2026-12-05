namespace Domain.ValueObjects;

/// <summary>Tipo de dado pessoal que sai ofuscado na API (RQ#0001). Cada tipo tem a sua regra em <see cref="OffuscatedValueObject"/>.</summary>
public enum OffuscatedDataType
{
    CPF = 1,
}
