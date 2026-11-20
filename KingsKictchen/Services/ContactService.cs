using KingsKitchen.Api.Data;
using KingsKitchen.Api.DTOs;
using KingsKitchen.Api.DTOs.Common;
using KingsKitchen.Api.DTOs.Contact;
using KingsKitchen.Api.Middleware;
using KingsKitchen.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace KingsKitchen.Api.Services;

public class ContactService(AppDbContext db, INotificationService notifier) : IContactService
{
    private const int MaxPerHour = 5;

    public async Task SubmitAsync(ContactRequest r)
    {
        var email = r.Email.Trim().ToLowerInvariant();

        // A simple brake so the form can't be used to flood the support inbox.
        var since = DateTime.UtcNow.AddHours(-1);
        if (await db.ContactInquiries.CountAsync(c => c.Email == email && c.CreatedDate > since) >= MaxPerHour)
            throw new AppException("RATE_LIMITED",
                "You've sent several messages recently. Please wait a little before sending another.", 429);

        var inquiry = new ContactInquiry
        {
            Name = r.FullName.Trim(),
            Email = email,
            Phone = string.IsNullOrWhiteSpace(r.Phone) ? null : r.Phone.Trim(),
            Subject = r.Subject.Trim(),
            Message = r.Message.Trim(),
        };

        db.ContactInquiries.Add(inquiry);
        notifier.Notify(null, $"New enquiry: {inquiry.Subject}", $"{inquiry.Name} sent a message.",
            "contact_inquiry", inquiry.Id);
        await db.SaveChangesAsync();
    }

    public async Task<PagedResult<ContactInquiryDto>> ListAsync(string? q, int page, int pageSize)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var query = db.ContactInquiries.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim();
            query = query.Where(c => c.Name.Contains(term) || c.Email.Contains(term)
                                  || c.Subject.Contains(term) || c.Message.Contains(term));
        }

        var ordered = query.OrderByDescending(c => c.CreatedDate).ThenBy(c => c.Id);
        var total = await ordered.CountAsync();
        var items = await ordered.Skip((page - 1) * pageSize).Take(pageSize).ToListAsync();

        return new PagedResult<ContactInquiryDto>
        {
            Items = items.Select(c => c.ToDto()).ToList(),
            Page = page,
            PageSize = pageSize,
            TotalItems = total,
        };
    }
}