using KingsKitchen.Api.DTOs.Common;
using KingsKitchen.Api.DTOs.Products;

namespace KingsKitchen.Api.Services;

public interface IProductService
{
    Task<PagedResult<ProductDto>> ListAsync(ProductFilterParams filter, bool includeInactive);
    Task<ProductDto> GetBySlugAsync(string slug, bool isAdmin);
    Task<ProductDto> CreateAsync(CreateProductRequest request);
    Task<ProductDto> UpdateAsync(string id, CreateProductRequest request);
    Task DeleteAsync(string id);
}