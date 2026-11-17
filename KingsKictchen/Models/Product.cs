namespace KingsKitchen.Api.Models;

public class Product : IAuditable
{
    public string Id { get; set; } = Guid.NewGuid().ToString();
    public string Name { get; set; } = string.Empty;
    public string? Brand { get; set; }
    public string Slug { get; set; } = string.Empty;

    public string CategorySlug { get; set; } = string.Empty;   // FK -> Category.Slug (as in the plan)
    public Category? Category { get; set; }

    public decimal Price { get; set; }
    public decimal? CompareAtPrice { get; set; }
    public int Stock { get; set; }
    public bool Featured { get; set; }
    public string? Badge { get; set; }
    public string? Description { get; set; }
    public bool IsActive { get; set; } = true;                 // false = hidden from the storefront (soft delete)

    // JSON columns
    public List<string> Images { get; set; } = new();
    public List<ProductSpec> Specs { get; set; } = new();
    public List<ProductVariation> Variations { get; set; } = new();

    public DateTime CreatedDate { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedDate { get; set; } = DateTime.UtcNow;
}