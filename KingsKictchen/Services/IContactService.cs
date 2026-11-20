using KingsKitchen.Api.DTOs.Common;
using KingsKitchen.Api.DTOs.Contact;

namespace KingsKitchen.Api.Services;

public interface IContactService
{
    Task SubmitAsync(ContactRequest request);
    Task<PagedResult<ContactInquiryDto>> ListAsync(string? q, int page, int pageSize);
}