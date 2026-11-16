namespace KingsKitchen.Api.DTOs.Customers;

/// <summary>One row of the admin customers list (GET /api/customers).</summary>
public record CustomerDto(
    string Id,
    string Email,
    string FullName,
    string? Phone,
    DateTime JoinedAt,
    int OrderCount,
    decimal TotalSpent);        // sum of PAID orders only