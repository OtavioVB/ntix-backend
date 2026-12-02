namespace WebApi.Pagination;

/// <summary>
/// Nomes dos headers de paginação das listas novas (REQ17). É a única fonte dos nomes: o controller grava e o CORS expõe por estas constantes.
/// Sem total de itens nem total de páginas: quem precisa de um período específico filtra por data.
/// </summary>
public static class PaginationHeaders
{
    public const string CURRENT_PAGE = "X-Current-Page";
    public const string PAGE_SIZE = "X-Page-Size";
    public const string CURRENT_ITEMS = "X-Current-Items";

    public static readonly string[] ALL_HEADERS = [CURRENT_PAGE, PAGE_SIZE, CURRENT_ITEMS];
}
