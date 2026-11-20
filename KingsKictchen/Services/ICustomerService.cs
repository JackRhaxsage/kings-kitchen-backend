using KingsKitchen.Api.DTOs.Common;
using KingsKitchen.Api.DTOs.Customers;

namespace KingsKitchen.Api.Services;

public interface ICustomerService
{
    Task<PagedResult<CustomerDto>> ListAsync(string? q, int page, int pageSize);
}