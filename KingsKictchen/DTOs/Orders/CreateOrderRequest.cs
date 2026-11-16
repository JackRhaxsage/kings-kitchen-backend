using System.ComponentModel.DataAnnotations;
using KingsKitchen.Api.Models;

namespace KingsKitchen.Api.DTOs.Orders;

public class CustomerInfoRequest
{
    [Required, StringLength(150, MinimumLength = 2)] public string FullName { get; set; } = string.Empty;
    [Required, StringLength(30)] public string Phone { get; set; } = string.Empty;
    [Required, EmailAddress, StringLength(254)] public string Email { get; set; } = string.Empty;
}

public class VariationSelectionDto
{
    [Required, StringLength(100)] public string Name { get; set; } = string.Empty;    // "Capacity"
    [Required, StringLength(100)] public string Label { get; set; } = string.Empty;   // "2.0 L"
}

public class OrderItemRequest
{
    [Required] public string ProductId { get; set; } = string.Empty;
    public List<VariationSelectionDto> VariationSelections { get; set; } = new();
    [Range(1, 50)] public int Quantity { get; set; } = 1;
}

/// <summary>
/// The client only says WHAT it wants. Prices, fees, totals and statuses are never accepted from the client;
/// the server works them out from the database.
/// </summary>
public class CreateOrderRequest : IValidatableObject
{
    [Required] public CustomerInfoRequest Customer { get; set; } = new();

    [Required] public string FulfillmentType { get; set; } = FulfillmentTypes.AccraDelivery;   // accra_delivery | pickup

    [StringLength(500)] public string? DeliveryAddress { get; set; }
    [StringLength(200)] public string? PickupLocation { get; set; }
    [StringLength(1000)] public string? OrderNote { get; set; }

    [Required, MinLength(1), MaxLength(50)]
    public List<OrderItemRequest> Items { get; set; } = new();

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (FulfillmentType != FulfillmentTypes.AccraDelivery && FulfillmentType != FulfillmentTypes.Pickup)
            yield return new ValidationResult(
                "Fulfillment type must be accra_delivery or pickup.", new[] { nameof(FulfillmentType) });

        if (FulfillmentType == FulfillmentTypes.AccraDelivery && string.IsNullOrWhiteSpace(DeliveryAddress))
            yield return new ValidationResult(
                "A delivery address is required for Accra delivery.", new[] { nameof(DeliveryAddress) });

        if (FulfillmentType == FulfillmentTypes.Pickup && string.IsNullOrWhiteSpace(PickupLocation))
            yield return new ValidationResult(
                "Choose a pickup location.", new[] { nameof(PickupLocation) });
    }
}