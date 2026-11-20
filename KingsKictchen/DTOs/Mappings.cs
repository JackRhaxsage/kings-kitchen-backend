using KingsKitchen.Api.DTOs.Auth;
using KingsKitchen.Api.DTOs.Categories;
using KingsKitchen.Api.DTOs.Contact;
using KingsKitchen.Api.DTOs.Messages;
using KingsKitchen.Api.DTOs.Notifications;
using KingsKitchen.Api.DTOs.Orders;
using KingsKitchen.Api.DTOs.Products;
using KingsKitchen.Api.Models;
using System.Text.Json;

namespace KingsKitchen.Api.DTOs;

public static class Mappings
{
    // MySQL hands dates back with no timezone marker. Everything we store is UTC, so say so,
    // otherwise browsers read "2026-11-11T19:00:00" as local time.
    private static DateTime Utc(DateTime d) => DateTime.SpecifyKind(d, DateTimeKind.Utc);

    private static JsonElement ParseJson(string raw)
    {
        try { return JsonSerializer.Deserialize<JsonElement>(raw); }
        catch (JsonException) { return JsonSerializer.Deserialize<JsonElement>("[]"); }
    }

    public static UserDto ToDto(this User u) =>
        new(u.Id, u.Email, u.FullName, u.Phone, u.Role, ParseJson(u.SavedAddresses));

    public static CategoryDto ToDto(this Category c) =>
        new(c.Id, c.Name, c.Slug, c.Description, c.ImageUrl, c.SortOrder);

    public static ProductDto ToDto(this Product p) => new(
        p.Id, p.Name, p.Brand, p.Slug, p.CategorySlug, p.Description,
        p.Price, p.CompareAtPrice,
        p.Images,
        p.Specs.Select(s => new SpecDto(s.Label, s.Value)).ToList(),
        p.Variations.Select(v => new VariationDto(
            v.Name,
            v.Options.Select(o => new VariationOptionDto(o.Label, o.PriceDelta, o.Stock)).ToList())).ToList(),
            p.Stock, p.Featured, p.Badge, p.IsActive);

    /// <summary>Copies a validated request onto a product. The controller works out the slug first.</summary>
    public static void ApplyTo(this CreateProductRequest r, Product p, string slug)
    {
        p.Name = r.Name.Trim();
        p.Brand = r.Brand?.Trim();
        p.Slug = slug;
        p.CategorySlug = r.CategorySlug.Trim();
        p.Description = r.Description;
        p.Price = r.Price;
        p.CompareAtPrice = r.CompareAtPrice;
        p.Stock = r.Stock;
        p.Featured = r.Featured;
        p.IsActive = r.IsActive;
        p.Badge = r.Badge?.Trim();
        p.Images = r.Images.Select(i => i.Trim()).Where(i => i.Length > 0).ToList();
        p.Specs = r.Specs.Select(s => new ProductSpec { Label = s.Label.Trim(), Value = s.Value.Trim() }).ToList();
        p.Variations = r.Variations.Select(v => new ProductVariation
        {
            Name = v.Name.Trim(),
            Options = v.Options.Select(o => new VariationOption
            {
                Label = o.Label.Trim(),
                PriceDelta = o.PriceDelta,
                Stock = o.Stock,
            }).ToList(),
        }).ToList();
    }

    /// <summary>Items and Tracking must be loaded (Include) before calling this.</summary>
    public static OrderDto ToDto(this Order o) => new(
        o.Id, o.OrderNumber, Utc(o.CreatedDate),
        o.CustomerName, o.CustomerPhone, o.CustomerEmail,
        o.FulfillmentType, o.DeliveryAddress, o.PickupLocation, o.OrderNote,
        o.Subtotal, 0m, o.ProcessingFee, o.ShippingFee, o.Total,
        o.OrderStatus, o.PaymentStatus, o.DeliveryStatus,
        o.Items.Select(i => new OrderItemDto(
            i.ProductId, i.ProductName, i.Brand, i.Variation, i.UnitPrice, i.Quantity, i.ImageUrl)).ToList(),
        o.Tracking.OrderBy(t => t.Timestamp)
            .Select(t => new TrackingEntryDto(t.Stage, Utc(t.Timestamp), t.Note, t.HandledBy)).ToList());

    public static OrderMessageDto ToDto(this OrderMessage m) =>
        new(m.Id, m.OrderId, m.SenderId, m.SenderName, m.SenderRole, m.Body, Utc(m.CreatedDate));

    public static NotificationDto ToDto(this Notification n) =>
        new(n.Id, n.Title, n.Body, n.Type, n.ReferenceId, n.IsRead, Utc(n.CreatedDate));

    public static ContactInquiryDto ToDto(this ContactInquiry c) =>
    new(c.Id, c.Name, c.Email, c.Phone, c.Subject, c.Message, Utc(c.CreatedDate));
}