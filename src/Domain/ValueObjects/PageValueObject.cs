using Domain.CrossCutting.MethodResultContext;
using Domain.CrossCutting.NotificationContext;

namespace Domain.ValueObjects;

/// <summary>
/// Paginação das listas (REQ17, RN2): <c>page</c> de 1 a 10000 e <c>pageSize</c> de 1 a 50 (padrão 20), como nas listas do comprador (REQ13).
/// O teto de <c>page</c> mantém o offset dentro de <c>int</c> mesmo no maior <c>pageSize</c>. Valor fora do intervalo recusa a consulta,
/// com <see cref="INVALID_NOTIFICATION_CODE"/>. Código do contrato de vendas (REQ17), usado pela lista de vendas.
/// </summary>
public readonly struct PageValueObject
{
    public const int DEFAULT_PAGE_SIZE = 20;
    public const int MAX_PAGE_SIZE = 50;
    public const int MAX_PAGE = 10000;

    public const string INVALID_NOTIFICATION_CODE = "SALES_ORDER_FILTER_INVALID";
    private const string INVALID_NOTIFICATION_MESSAGE = "A página deve ser de 1 a 10000 e o tamanho da página de 1 a 50.";

    public bool IsValid { get; }

    public int Page { get; }

    public int PageSize { get; }

    // Cálculo em long; com o teto de página o resultado cabe em int.
    public int Offset => (int)((long)(Page - 1) * PageSize);

    public MethodResult MethodResult { get; }

    private PageValueObject(bool isValid, int page, int pageSize, MethodResult methodResult)
    {
        IsValid = isValid;
        Page = page;
        PageSize = pageSize;
        MethodResult = methodResult;
    }

    public static PageValueObject Build(int? page, int? pageSize)
    {
        var resolvedPage = page ?? 1;
        var resolvedPageSize = pageSize ?? DEFAULT_PAGE_SIZE;

        if (resolvedPage < 1 || resolvedPage > MAX_PAGE || resolvedPageSize < 1 || resolvedPageSize > MAX_PAGE_SIZE)
        {
            var notification = Notification.Error(INVALID_NOTIFICATION_CODE, INVALID_NOTIFICATION_MESSAGE);

            return new PageValueObject(isValid: false, page: 1, pageSize: DEFAULT_PAGE_SIZE, methodResult: MethodResult.Error([notification]));
        }

        return new PageValueObject(isValid: true, page: resolvedPage, pageSize: resolvedPageSize, methodResult: MethodResult.Success());
    }
}
