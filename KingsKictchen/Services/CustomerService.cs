using KingsKitchen.Api.Data;
using KingsKitchen.Api.DTOs.Common;
using KingsKitchen.Api.DTOs.Customers;
using KingsKitchen.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace KingsKitchen.Api.Services;

public class CustomerService(AppDbContext db) : ICustomerService
{
    public async Task<PagedResult<CustomerDto>> ListAsync(string? q, int page, int pageSize)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var query = db.Users.AsNoTracking().Where(u => u.Role == Roles.User);   // customers, not staff
        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim();
            query = query.Where(u => u.Email.Contains(term) || u.FullName.Contains(term)
                                  || (u.Phone != null && u.Phone.Contains(term)));
        }

        var ordered = query.OrderByDescending(u => u.CreatedDate).ThenBy(u => u.Id);
        var total = await ordered.CountAsync();
        var users = await ordered.Skip((page - 1) * pageSize).Take(pageSize).ToListAsync();

        // Order counts and spend for just this page of customers, in one query.
        var ids = users.Select(u => u.Id).ToList();
        var stats = await db.Orders.AsNoTracking()
            .Where(o => ids.Contains(o.CreatedById))
            .GroupBy(o => o.CreatedById)
            .Select(g => new
            {
                UserId = g.Key,
                Count = g.Count(),
                Spent = g.Sum(o => o.PaymentStatus == PaymentStatuses.Paid ? o.Total : 0m),   // paid orders only
            })
            .ToDictionaryAsync(x => x.UserId);

        var items = users.Select(u =>
        {
            stats.TryGetValue(u.Id, out var s);
            return new CustomerDto(
                u.Id, u.Email, u.FullName, u.Phone,
                DateTime.SpecifyKind(u.CreatedDate, DateTimeKind.Utc),
                s?.Count ?? 0, s?.Spent ?? 0m);
        }).ToList();

        return new PagedResult<CustomerDto>
        {
            Items = items,
            Page = page,
            PageSize = pageSize,
            TotalItems = total,
        };
    }
}