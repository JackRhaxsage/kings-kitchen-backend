using KingsKitchen.Api.DTOs.Cart;
using KingsKitchen.Api.Helpers;
using KingsKitchen.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace KingsKitchen.Api.Controllers;

[ApiController]
[Route("api/cart")]
[Authorize]
public class CartController(ICartService cart) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Get() => Ok(await cart.GetAsync(User.UserId()));

    // Send the whole cart; the server replaces its copy and returns what it kept.
    [HttpPut]
    public async Task<IActionResult> Replace([FromBody] ReplaceCartRequest request) =>
        Ok(await cart.ReplaceAsync(User.UserId(), request));

    [HttpDelete]
    public async Task<IActionResult> Clear()
    {
        await cart.ClearAsync(User.UserId());
        return Ok(new { message = "Cart cleared." });
    }
}