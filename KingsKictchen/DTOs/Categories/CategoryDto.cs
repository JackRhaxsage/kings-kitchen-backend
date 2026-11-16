using System.ComponentModel.DataAnnotations;

namespace KingsKitchen.Api.DTOs.Categories;

public record CategoryDto(
    string Id,
    string Name,
    string Slug,
    string? Description,
    string? ImageUrl,
    int SortOrder);

/// <summary>Used for both POST and PUT.</summary>
public class CategoryRequest
{
    [Required, StringLength(100, MinimumLength = 2)]
    public string Name { get; set; } = string.Empty;

    [StringLength(100)]
    public string? Slug { get; set; }                       // generated from Name when left empty

    [StringLength(2000)]
    public string? Description { get; set; }

    [StringLength(500)]
    public string? ImageUrl { get; set; }

    public int SortOrder { get; set; }
}