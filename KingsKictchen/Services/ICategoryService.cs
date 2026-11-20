using KingsKitchen.Api.DTOs.Categories;

namespace KingsKitchen.Api.Services;

public interface ICategoryService
{
    Task<List<CategoryDto>> ListAsync();
    Task<CategoryDto> CreateAsync(CategoryRequest request);
    Task<CategoryDto> UpdateAsync(string id, CategoryRequest request);
}