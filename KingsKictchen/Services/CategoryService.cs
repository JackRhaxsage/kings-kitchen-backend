using KingsKitchen.Api.Data;
using KingsKitchen.Api.DTOs;
using KingsKitchen.Api.DTOs.Categories;
using KingsKitchen.Api.Helpers;
using KingsKitchen.Api.Middleware;
using KingsKitchen.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace KingsKitchen.Api.Services;

public class CategoryService(AppDbContext db) : ICategoryService
{
    public async Task<List<CategoryDto>> ListAsync()
    {
        var items = await db.Categories.AsNoTracking()
            .OrderBy(c => c.SortOrder).ThenBy(c => c.Name)
            .ToListAsync();
        return items.Select(c => c.ToDto()).ToList();
    }

    public async Task<CategoryDto> CreateAsync(CategoryRequest r)
    {
        var slug = await ResolveSlugAsync(r.Slug, r.Name);

        var category = new Category
        {
            Name = r.Name.Trim(),
            Slug = slug,
            Description = r.Description?.Trim(),
            ImageUrl = r.ImageUrl?.Trim(),
            SortOrder = r.SortOrder,
        };

        db.Categories.Add(category);
        await db.SaveChangesAsync();
        return category.ToDto();
    }

    /// <summary>
    /// The slug is deliberately NOT changed here. Products point at a category by its slug,
    /// so it stays fixed for the life of the category. Name, description, image and order can change.
    /// </summary>
    public async Task<CategoryDto> UpdateAsync(string id, CategoryRequest r)
    {
        var category = await db.Categories.FindAsync(id)
            ?? throw new AppException("CATEGORY_NOT_FOUND", "Category not found.", 404);

        category.Name = r.Name.Trim();
        category.Description = r.Description?.Trim();
        category.ImageUrl = r.ImageUrl?.Trim();
        category.SortOrder = r.SortOrder;

        await db.SaveChangesAsync();
        return category.ToDto();
    }

    private async Task<string> ResolveSlugAsync(string? requested, string name)
    {
        var explicitSlug = !string.IsNullOrWhiteSpace(requested);
        var baseSlug = SlugHelper.Slugify(explicitSlug ? requested! : name);
        if (baseSlug.Length == 0)
            throw new AppException("VALIDATION_ERROR", "Enter a name or slug using letters or numbers.");

        var slug = baseSlug;
        var n = 1;
        while (await db.Categories.AnyAsync(c => c.Slug == slug))
        {
            if (explicitSlug)
                throw new AppException("SLUG_TAKEN", "Another category already uses that slug.", 409);
            n++;
            slug = $"{baseSlug}-{n}";
        }
        return slug;
    }
}