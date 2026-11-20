namespace KingsKitchen.Api.DTOs.Orders;

/// <summary>GET /api/orders?orderStatus=&amp;paymentStatus=&amp;deliveryStatus=&amp;q=&amp;page=&amp;pageSize=</summary>
public class OrderListParams
{
    public string? OrderStatus { get; set; }
    public string? PaymentStatus { get; set; }
    public string? DeliveryStatus { get; set; }
    public string? Q { get; set; }                      // order number, customer name or email

    private int _page = 1;
    private int _pageSize = 20;
    public int Page { get => _page; set => _page = Math.Max(1, value); }
    public int PageSize { get => _pageSize; set => _pageSize = Math.Clamp(value, 1, 100); }
}