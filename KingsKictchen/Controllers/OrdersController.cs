using KingsKitchen.Api.DTOs.Orders;
using KingsKitchen.Api.Helpers;
using KingsKitchen.Api.Models;
using KingsKitchen.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace KingsKitchen.Api.Controllers;

[ApiController]
[Route("api/orders")]
[Authorize]
public class OrdersController(IOrderService orders) : ControllerBase
{
    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreateOrderRequest request) =>
        StatusCode(StatusCodes.Status201Created, await orders.CreateAsync(User.UserId(), request));

    // Customers get their own orders; admins get everyone's.
    [HttpGet]
    public async Task<IActionResult> List([FromQuery] OrderListParams filter) =>
        Ok(await orders.ListAsync(User.UserId(), User.IsAdmin(), filter));

    [HttpGet("{id}")]
    public async Task<IActionResult> Get(string id) =>
        Ok(await orders.GetAsync(id, User.UserId(), User.IsAdmin()));

    [HttpPut("{id}")]
    [Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> Update(string id, [FromBody] UpdateOrderRequest request)
    {
        var admin = string.IsNullOrWhiteSpace(User.UserName()) ? User.UserEmail() : User.UserName();
        return Ok(await orders.AdminUpdateAsync(id, request, admin));
    }

    [HttpPost("{id}/cancel")]
    public async Task<IActionResult> Cancel(string id) =>
        Ok(await orders.CancelAsync(id, User.UserId(), User.IsAdmin()));
}