using KingsKitchen.Api.DTOs.Messages;
using KingsKitchen.Api.Helpers;
using KingsKitchen.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace KingsKitchen.Api.Controllers;

[ApiController]
[Route("api/orders/{orderId}/messages")]
[Authorize]
public class OrderMessagesController(IOrderMessageService messages) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List(string orderId) =>
        Ok(await messages.ListAsync(orderId, User.UserId(), User.IsAdmin()));

    [HttpPost]
    public async Task<IActionResult> Send(string orderId, [FromBody] SendMessageRequest request)
    {
        var senderName = string.IsNullOrWhiteSpace(User.UserName()) ? User.UserEmail() : User.UserName();
        var created = await messages.SendAsync(orderId, User.UserId(), senderName, User.IsAdmin(), request.Body);
        return StatusCode(StatusCodes.Status201Created, created);
    }
}
