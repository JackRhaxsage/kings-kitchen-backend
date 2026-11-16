namespace KingsKitchen.Api.Models;

// These shapes are stored as JSON inside Product (the plan's "specs" and "variations" columns).

public class ProductSpec
{
    public string Label { get; set; } = string.Empty;
    public string Value { get; set; } = string.Empty;
}

public class VariationOption
{
    public string Label { get; set; } = string.Empty;          // "2.0 L"
    public decimal PriceDelta { get; set; }                    // added to the base price
    public int Stock { get; set; }
}

public class ProductVariation
{
    public string Name { get; set; } = string.Empty;           // "Capacity"
    public List<VariationOption> Options { get; set; } = new();
}

/// <summary>What the customer picked, sent when ordering: { name: "Capacity", label: "2.0 L" }.</summary>
public class VariationSelection
{
    public string Name { get; set; } = string.Empty;
    public string Label { get; set; } = string.Empty;
}