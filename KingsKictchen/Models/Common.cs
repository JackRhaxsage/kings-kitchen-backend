namespace KingsKitchen.Api.Models;

/// <summary>Entities with created/updated timestamps. AppDbContext fills these automatically.</summary>
public interface IAuditable
{
    DateTime CreatedDate { get; set; }
    DateTime UpdatedDate { get; set; }
}

public static class Roles
{
    public const string User = "user";
    public const string Admin = "admin";
}

public static class FulfillmentTypes
{
    public const string AccraDelivery = "accra_delivery";
    public const string Pickup = "pickup";
}

public static class OrderStatuses
{
    public const string PendingPayment = "pending_payment";
    public const string Confirmed = "confirmed";
    public const string Processing = "processing";
    public const string Completed = "completed";
    public const string Cancelled = "cancelled";
    public const string UnableToFulfill = "unable_to_fulfill";
}

public static class PaymentStatuses
{
    public const string Pending = "pending";
    public const string Processing = "processing";
    public const string Paid = "paid";
    public const string Failed = "failed";
    public const string Expired = "expired";
    public const string Refunded = "refunded";
}

public static class DeliveryStatuses
{
    public const string NotStarted = "not_started";
    public const string Arranging = "arranging";
    public const string Confirmed = "confirmed";
    public const string Dispatched = "dispatched";
    public const string OutForDelivery = "out_for_delivery";
    public const string ReadyForPickup = "ready_for_pickup";
    public const string PickedUp = "picked_up";
    public const string Delivered = "delivered";

    public static readonly string[] AccraFlow =
        [NotStarted, Arranging, Confirmed, Dispatched, OutForDelivery, Delivered];

    public static readonly string[] PickupFlow =
        [NotStarted, Arranging, ReadyForPickup, PickedUp];

    public static string[] FlowFor(string fulfillmentType) =>
        fulfillmentType == FulfillmentTypes.Pickup ? PickupFlow : AccraFlow;
}