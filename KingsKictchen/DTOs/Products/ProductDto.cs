namespace KingsKitchen.Api.DTOs.Products;

public record SpecDto(string Label, string Value);

public record VariationOptionDto(string Label, decimal PriceDelta, int Stock);

public record VariationDto(string Name, List<VariationOptionDto> Options);

/// <summary>The product shape from the API contract.</summary>
public record ProductDto(
    string Id,
    string Name,
    string? Brand,
    string Slug,
    string CategorySlug,
    string? Description,
    decimal Price,
    decimal? CompareAtPrice,
    List<string> Images,
    List<SpecDto> Specs,
    List<VariationDto> Variations,
    int Stock,
    bool Featured,
        string? Badge,
    bool IsActive);