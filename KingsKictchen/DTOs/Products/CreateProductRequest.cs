using System.ComponentModel.DataAnnotations;

namespace KingsKitchen.Api.DTOs.Products;

public class SpecInput
{
    [Required, StringLength(100)] public string Label { get; set; } = string.Empty;
    [Required, StringLength(300)] public string Value { get; set; } = string.Empty;
}

public class VariationOptionInput
{
    [Required, StringLength(100)] public string Label { get; set; } = string.Empty;
    public decimal PriceDelta { get; set; }
    [Range(0, 1_000_000)] public int Stock { get; set; }
}

public class VariationInput
{
    [Required, StringLength(100)] public string Name { get; set; } = string.Empty;
    [MinLength(1)] public List<VariationOptionInput> Options { get; set; } = new();
}

/// <summary>Used for both POST (create) and PUT (update) of a product.</summary>
public class CreateProductRequest : IValidatableObject
{
    [Required, StringLength(200, MinimumLength = 2)]
    public string Name { get; set; } = string.Empty;

    [StringLength(100)]
    public string? Brand { get; set; }

    [StringLength(150)]
    public string? Slug { get; set; }                       // generated from Name when left empty

    [Required, StringLength(100)]
    public string CategorySlug { get; set; } = string.Empty;

    public string? Description { get; set; }

    [Range(0.01, 10_000_000)]
    public decimal Price { get; set; }

    public decimal? CompareAtPrice { get; set; }

    [Range(0, 1_000_000)]
    public int Stock { get; set; }

    public bool Featured { get; set; }
    public bool IsActive { get; set; } = true;

    [StringLength(50)]
    public string? Badge { get; set; }

    public List<string> Images { get; set; } = new();
    public List<SpecInput> Specs { get; set; } = new();
    public List<VariationInput> Variations { get; set; } = new();

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (CompareAtPrice.HasValue && CompareAtPrice.Value <= Price)
            yield return new ValidationResult(
                "Compare-at price must be higher than the price.", new[] { nameof(CompareAtPrice) });
    }
}