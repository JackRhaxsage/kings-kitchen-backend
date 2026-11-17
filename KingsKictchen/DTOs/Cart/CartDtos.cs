using System.ComponentModel.DataAnnotations;
using KingsKitchen.Api.DTOs.Orders;
using KingsKitchen.Api.DTOs.Products;

namespace KingsKitchen.Api.DTOs.Cart;

public class CartItemInput
{
    [Required] public string ProductId { get; set; } = string.Empty;
    public List<VariationSelectionDto> VariationSelections { get; set; } = new();
    [Range(1, 50)] public int Quantity { get; set; } = 1;
}

/// <summary>PUT /api/cart: the whole cart as the frontend currently holds it. The server replaces its copy.</summary>
public class ReplaceCartRequest
{
    [Required, MaxLength(50)]
    public List<CartItemInput> Items { get; set; } = new();
}

public record CartItemDto(
    string Id,
    string ProductId,
    List<VariationSelectionDto> VariationSelections,
    int Quantity,
    decimal? UnitPrice,         // today's price for this choice, null when the item can no longer be bought
    int Available,              // units in stock for this choice
    bool IsAvailable,           // false when hidden, removed or sold out
    ProductDto Product);

public record CartDto(List<CartItemDto> Items, int ItemCount, decimal Subtotal);