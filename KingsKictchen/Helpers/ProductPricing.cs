using System.Text.Json;
using KingsKitchen.Api.DTOs.Orders;
using KingsKitchen.Api.Middleware;
using KingsKitchen.Api.Models;

namespace KingsKitchen.Api.Helpers;

public record PricedLine(
    decimal UnitPrice,
    int Available,
    string? Display,                    // "Capacity: 2.0 L", null when the product has no variations
    string SelectionsJson,              // canonical picks, in the product's own variation order
    List<VariationOption> Options);     // the live option objects, so stock can be adjusted on them

public static class ProductPricing
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static PricedLine Price(Product product, IReadOnlyList<VariationSelectionDto> selections)
    {
        if (selections.GroupBy(s => s.Name.Trim(), StringComparer.OrdinalIgnoreCase).Any(g => g.Count() > 1))
            throw new AppException("VARIATION_INVALID", "Each option can only be chosen once.");

        foreach (var s in selections)
        {
            if (!product.Variations.Any(v => string.Equals(v.Name, s.Name.Trim(), StringComparison.OrdinalIgnoreCase)))
                throw new AppException("VARIATION_INVALID", $"{product.Name} has no option called {s.Name}.");
        }

        var picked = new List<VariationSelection>();
        var options = new List<VariationOption>();

        foreach (var variation in product.Variations)
        {
            var sel = selections.FirstOrDefault(s =>
                string.Equals(s.Name.Trim(), variation.Name, StringComparison.OrdinalIgnoreCase));
            if (sel is null)
                throw new AppException("VARIATION_REQUIRED", $"Please choose a {variation.Name} for {product.Name}.");

            var option = variation.Options.FirstOrDefault(o =>
                string.Equals(o.Label, sel.Label.Trim(), StringComparison.OrdinalIgnoreCase))
                ?? throw new AppException("VARIATION_INVALID", $"{sel.Label} isn't available for {variation.Name}.");

            options.Add(option);
            picked.Add(new VariationSelection { Name = variation.Name, Label = option.Label });
        }

        var unitPrice = product.Price + options.Sum(o => o.PriceDelta);
        var available = options.Count > 0 ? options.Min(o => o.Stock) : product.Stock;
        var display = picked.Count == 0 ? null : string.Join(", ", picked.Select(p => $"{p.Name}: {p.Label}"));

        return new PricedLine(unitPrice, Math.Max(available, 0), display, JsonSerializer.Serialize(picked, Json), options);
    }

    /// <summary>delta is negative to take stock, positive to give it back.</summary>
    public static void AdjustStock(Product product, List<VariationOption> options, int delta)
    {
        if (options.Count == 0) product.Stock += delta;
        else foreach (var o in options) o.Stock += delta;
    }

    /// <summary>
    /// Finds the live options for picks stored on an order item.
    /// Returns null when the product's variations have changed since, in which case stock is left alone.
    /// </summary>
    public static List<VariationOption>? FindOptions(Product product, string selectionsJson)
    {
        List<VariationSelection> picked;
        try { picked = JsonSerializer.Deserialize<List<VariationSelection>>(selectionsJson, Json) ?? new(); }
        catch (JsonException) { return null; }

        var found = new List<VariationOption>();
        foreach (var s in picked)
        {
            var option = product.Variations.Where(v => v.Name == s.Name)
                .SelectMany(v => v.Options).FirstOrDefault(o => o.Label == s.Label);
            if (option is not null) found.Add(option);
        }
        return found.Count == picked.Count ? found : null;
    }
}