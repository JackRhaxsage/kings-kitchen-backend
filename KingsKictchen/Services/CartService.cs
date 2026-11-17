using System.Text.Json;
using KingsKitchen.Api.Data;
using KingsKitchen.Api.DTOs;
using KingsKitchen.Api.DTOs.Cart;
using KingsKitchen.Api.DTOs.Orders;
using KingsKitchen.Api.Helpers;
using KingsKitchen.Api.Middleware;
using KingsKitchen.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace KingsKitchen.Api.Services;

public class CartService(AppDbContext db) : ICartService
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private static List<VariationSelectionDto> ParseSelections(string stored)
    {
        if (string.IsNullOrWhiteSpace(stored)) return new();
        try
        {
            var picks = JsonSerializer.Deserialize<List<VariationSelection>>(stored, Json) ?? new();
            return picks.Select(p => new VariationSelectionDto { Name = p.Name, Label = p.Label }).ToList();
        }
        catch (JsonException) { return new(); }
    }

    public async Task<CartDto> GetAsync(string userId)
    {
        var rows = await db.CartItems.AsNoTracking()
            .Include(c => c.Product)
            .Where(c => c.UserId == userId)
            .OrderBy(c => c.CreatedDate).ThenBy(c => c.Id)
            .ToListAsync();

        var items = new List<CartItemDto>();
        foreach (var c in rows)
        {
            var product = c.Product!;
            var selections = ParseSelections(c.Variation);
            decimal? unitPrice = null;
            var available = 0;
            var isAvailable = false;

            if (product.IsActive)
            {
                try
                {
                    var priced = ProductPricing.Price(product, selections);
                    unitPrice = priced.UnitPrice;
                    available = priced.Available;
                    isAvailable = available > 0;
                }
                catch (AppException) { /* the product's options changed since it was added */ }
            }

            items.Add(new CartItemDto(c.Id, c.ProductId, selections, c.Quantity, unitPrice, available, isAvailable, product.ToDto()));
        }

        var subtotal = items.Where(i => i.IsAvailable && i.UnitPrice.HasValue).Sum(i => i.UnitPrice!.Value * i.Quantity);
        return new CartDto(items, items.Sum(i => i.Quantity), subtotal);
    }

    /// <summary>
    /// Lenient on purpose: items for products that no longer exist, or with options that don't fit, are dropped
    /// instead of failing the whole sync. The returned cart shows what actually survived.
    /// </summary>
    public async Task<CartDto> ReplaceAsync(string userId, ReplaceCartRequest request)
    {
        var ids = request.Items.Select(i => i.ProductId).Distinct().ToList();
        var products = await db.Products.AsNoTracking()
            .Where(p => p.IsActive && ids.Contains(p.Id))
            .ToDictionaryAsync(p => p.Id);

        var merged = new Dictionary<(string ProductId, string Variation), CartItem>();
        foreach (var line in request.Items)
        {
            if (!products.TryGetValue(line.ProductId, out var product)) continue;

            PricedLine priced;
            try { priced = ProductPricing.Price(product, line.VariationSelections); }
            catch (AppException) { continue; }

            var variation = priced.Display is null ? string.Empty : priced.SelectionsJson;
            if (variation.Length > 250) continue;

            var key = (product.Id, variation);
            if (merged.TryGetValue(key, out var existing))
                existing.Quantity = Math.Min(50, existing.Quantity + line.Quantity);
            else
                merged[key] = new CartItem
                {
                    UserId = userId,
                    ProductId = product.Id,
                    Variation = variation,
                    Quantity = Math.Clamp(line.Quantity, 1, 50),
                };
        }

        // Delete first, save, then insert: the (user, product, variation) unique index must never see both at once.
        await using var tx = await db.Database.BeginTransactionAsync();
        var old = await db.CartItems.Where(c => c.UserId == userId).ToListAsync();
        db.CartItems.RemoveRange(old);
        await db.SaveChangesAsync();

        db.CartItems.AddRange(merged.Values);
        await db.SaveChangesAsync();
        await tx.CommitAsync();

        return await GetAsync(userId);
    }

    public async Task ClearAsync(string userId)
    {
        var old = await db.CartItems.Where(c => c.UserId == userId).ToListAsync();
        db.CartItems.RemoveRange(old);
        await db.SaveChangesAsync();
    }
}