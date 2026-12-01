namespace BocciaCoaching.Models.DTO.General;

/// <summary>ES: Página de resultados para los listados del back office.</summary>
public class PagedResult<T>
{
    public List<T> Items { get; set; } = new();
    public int Page { get; set; }
    public int PageSize { get; set; }
    public int TotalItems { get; set; }
    public int TotalPages => PageSize <= 0 ? 0 : (int)Math.Ceiling(TotalItems / (double)PageSize);
}

/// <summary>ES: Parámetros comunes de paginación (<c>?page=1&amp;pageSize=20</c>, máximo 100).</summary>
public class PageQuery
{
    private int _page = 1;
    private int _pageSize = 20;

    public int Page
    {
        get => _page;
        set => _page = value < 1 ? 1 : value;
    }

    public int PageSize
    {
        get => _pageSize;
        set => _pageSize = value is < 1 ? 20 : Math.Min(value, 100);
    }

    public int Skip => (Page - 1) * PageSize;
}
