namespace KingsKitchen.Api.DTOs.Orders;

public record OrderItemDto(
    string ProductId,
    string ProductName,
    string? Brand,
    string? Variation,          // "Capacity: 2.0 L"
    decimal UnitPrice,          // frozen at purchase
    int Quantity,
    string? ImageUrl);

public record TrackingEntryDto(
    string Stage,
    DateTime Timestamp,
    string? Note,
    string? HandledBy);

/// <summary>
/// The order shape from the API contract: three independent statuses, never one generic field.
/// Discount is always 0 for now (the plan has no discounts) but kept so the frontend never sees undefined.
/// </summary>
public record OrderDto(
    string Id,
    string OrderNumber,
    DateTime CreatedAt,
    string CustomerName,
    string CustomerPhone,
    string CustomerEmail,
    string FulfillmentType,
    string? DeliveryAddress,
    string? PickupLocation,
    string? OrderNote,
    decimal Subtotal,
    decimal Discount,
    decimal ProcessingFee,
    decimal ShippingFee,
    decimal Total,
    string OrderStatus,
    string PaymentStatus,
    string DeliveryStatus,
    List<OrderItemDto> Items,
    List<TrackingEntryDto> Tracking);