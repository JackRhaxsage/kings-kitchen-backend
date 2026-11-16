namespace KingsKitchen.Api.DTOs.Products;

/// <summary>Bound from the query string: ?q=&amp;category=&amp;brands=&amp;maxPrice=&amp;inStock=&amp;featured=&amp;sort=&amp;page=&amp;pageSize=</summary>
public class ProductFilterParams
{
    public string? Q { get; set; }                          // search text
    public string? Category { get; set; }                   // category slug
    public string? Brands { get; set; }                     // comma-separated list
    public decimal? MaxPrice { get; set; }
    public bool InStock { get; set; }
    public bool Featured { get; set; }
    public string Sort { get; set; } = "featured";          // featured | newest | price_asc | price_desc

    private int _page = 1;
    private int _pageSize = 24;

    public int Page { get => _page; set => _page = Math.Max(1, value); }
    public int PageSize { get => _pageSize; set => _pageSize = Math.Clamp(value, 1, 100); }

    public List<string> BrandList => string.IsNullOrWhiteSpace(Brands)
        ? new List<string>()
        : Brands.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();
}