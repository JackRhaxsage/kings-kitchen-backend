using KingsKitchen.Api.Data;
using KingsKitchen.Api.DTOs;
using KingsKitchen.Api.DTOs.Common;
using KingsKitchen.Api.DTOs.Products;
using KingsKitchen.Api.Helpers;
using KingsKitchen.Api.Middleware;
using KingsKitchen.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace KingsKitchen.Api.Services;

public class ProductService(AppDbContext db, IAuditService audit) : IProductService
{
    private static AppException NotFound() =>
        new("PRODUCT_NOT_FOUND", "We couldn't find that product.", 404);

    // ---------------- Reading ----------------

    public async Task<PagedResult<ProductDto>> ListAsync(ProductFilterParams f, bool includeInactive)
    {
        var query = db.Products.AsNoTracking().AsQueryable();

        if (!includeInactive) query = query.Where(p => p.IsActive);

        if (!string.IsNullOrWhiteSpace(f.Category))
        {
            var slug = f.Category.Trim();
            query = query.Where(p => p.CategorySlug == slug);
        }

        var brands = f.BrandList;
        if (brands.Count > 0)
            query = query.Where(p => p.Brand != null && brands.Contains(p.Brand));

        if (f.MaxPrice is decimal max) query = query.Where(p => p.Price <= max);
        if (f.InStock) query = query.Where(p => p.Stock > 0);
        if (f.Featured) query = query.Where(p => p.Featured);

        // Search: every word typed must appear in the name, brand, description or category.
        if (!string.IsNullOrWhiteSpace(f.Q))
        {
            var terms = f.Q.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Take(6);
            foreach (var term in terms)
            {
                var t = term;
                query = query.Where(p =>
                    p.Name.Contains(t) ||
                    (p.Brand != null && p.Brand.Contains(t)) ||
                    (p.Description != null && p.Description.Contains(t)) ||
                    p.Category!.Name.Contains(t));
            }
        }

        // The Id tiebreaker keeps paging stable when several products share a price or date.
        IQueryable<Product> ordered = f.Sort switch
        {
            "newest" => query.OrderByDescending(p => p.CreatedDate).ThenBy(p => p.Id),
            "price_asc" => query.OrderBy(p => p.Price).ThenBy(p => p.Id),
            "price_desc" => query.OrderByDescending(p => p.Price).ThenBy(p => p.Id),
            _ => query.OrderByDescending(p => p.Featured).ThenByDescending(p => p.CreatedDate).ThenBy(p => p.Id),
        };

        var total = await ordered.CountAsync();
        var items = await ordered.Skip((f.Page - 1) * f.PageSize).Take(f.PageSize).ToListAsync();

        return new PagedResult<ProductDto>
        {
            Items = items.Select(p => p.ToDto()).ToList(),
            Page = f.Page,
            PageSize = f.PageSize,
            TotalItems = total,
        };
    }

    public async Task<ProductDto> GetBySlugAsync(string slug, bool isAdmin)
    {
        var s = slug.Trim().ToLowerInvariant();
        var product = await db.Products.AsNoTracking().FirstOrDefaultAsync(p => p.Slug == s);

        // Hidden products look like they don't exist, except to admins.
        if (product is null || (!product.IsActive && !isAdmin)) throw NotFound();
        return product.ToDto();
    }

    // ---------------- Writing (admin) ----------------

    public async Task<ProductDto> CreateAsync(CreateProductRequest r)
    {
        var categorySlug = await ResolveCategoryAsync(r.CategorySlug);
        var slug = await ResolveSlugAsync(r.Slug, r.Name, excludeId: null);

        var product = new Product();
        r.ApplyTo(product, slug);
        product.CategorySlug = categorySlug;

        db.Products.Add(product);
        await db.SaveChangesAsync();
        audit.Event("product.created", "Product", product.Id, $"Created {product.Name} at GHS {product.Price:N2}");
        return product.ToDto();
    }

    public async Task<ProductDto> UpdateAsync(string id, CreateProductRequest r)
    {
        var product = await db.Products.FindAsync(id) ?? throw NotFound();
        var was = new { product.Name, product.Price, product.Stock, product.IsActive };

        var categorySlug = await ResolveCategoryAsync(r.CategorySlug);

        // Leaving the slug blank keeps the existing one, so editing a name never breaks old links.
        var slug = string.IsNullOrWhiteSpace(r.Slug)
            ? product.Slug
            : await ResolveSlugAsync(r.Slug, r.Name, excludeId: product.Id);

        r.ApplyTo(product, slug);
        product.CategorySlug = categorySlug;

        await db.SaveChangesAsync();
        audit.Event("product.updated", "Product", product.Id, $"Updated {product.Name}",
            details: new { before = was, after = new { product.Name, product.Price, product.Stock, product.IsActive } });
        return product.ToDto();
    }

    /// <summary>
    /// Hides the product instead of erasing it. Past orders keep pointing at a real product,
    /// and "Restore" is just a PUT with IsActive = true.
    /// </summary>
    public async Task DeleteAsync(string id)
    {
        var product = await db.Products.FindAsync(id) ?? throw NotFound();
        product.IsActive = false;
        await db.SaveChangesAsync();
        audit.Event("product.hidden", "Product", product.Id, $"Removed {product.Name} from the storefront");
    }

    // ---------------- Helpers ----------------

    /// <summary>Checks the category exists and returns its exact slug (so "Cookware" becomes "cookware").</summary>
    private async Task<string> ResolveCategoryAsync(string requestedSlug)
    {
        var s = requestedSlug.Trim();
        var category = await db.Categories.AsNoTracking().FirstOrDefaultAsync(c => c.Slug == s);
        return category?.Slug
            ?? throw new AppException("CATEGORY_NOT_FOUND", "That category doesn't exist.");
    }

    private async Task<string> ResolveSlugAsync(string? requested, string name, string? excludeId)
    {
        var explicitSlug = !string.IsNullOrWhiteSpace(requested);
        var baseSlug = SlugHelper.Slugify(explicitSlug ? requested! : name);
        if (baseSlug.Length == 0)
            throw new AppException("VALIDATION_ERROR", "Enter a name or slug using letters or numbers.");

        var exclude = excludeId ?? string.Empty;
        var slug = baseSlug;
        var n = 1;
        while (await db.Products.AnyAsync(p => p.Slug == slug && p.Id != exclude))
        {
            if (explicitSlug)
                throw new AppException("SLUG_TAKEN", "Another product already uses that slug.", 409);
            n++;
            slug = $"{baseSlug}-{n}";
        }
        return slug;
    }
}