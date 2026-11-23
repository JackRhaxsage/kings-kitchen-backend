using KingsKitchen.Api.DTOs.Payments;
using KingsKitchen.Api.Helpers;
using KingsKitchen.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace KingsKitchen.Api.Controllers;

[ApiController]
[Route("api/payments")]
public class PaymentsController(IPaymentService payments) : ControllerBase
{
    // Returns the Paystack checkout address; the frontend redirects the customer there.
    [Authorize]
    [HttpPost("initialize")]
    public async Task<IActionResult> Initialize([FromBody] InitializePaymentRequest request) =>
        Ok(await payments.InitializeAsync(User.UserId(), request));

    // Called when Paystack sends the customer back: ?reference=...
    [Authorize]
    [HttpGet("verify/{reference}")]
    public async Task<IActionResult> Verify(string reference) =>
        Ok(await payments.VerifyAsync(reference, User.UserId(), User.IsAdmin()));

    // Called by Paystack's servers. No token: the signature on the raw body is the proof.
    [AllowAnonymous]
    [HttpPost("webhook")]
    public async Task<IActionResult> Webhook()
    {
        using var buffer = new MemoryStream();
        await Request.Body.CopyToAsync(buffer);
        if (buffer.Length > 1_000_000) return StatusCode(StatusCodes.Status413PayloadTooLarge);

        await payments.HandleWebhookAsync(buffer.ToArray(), Request.Headers["x-paystack-signature"].FirstOrDefault());
        return Ok(new { received = true });
    }
}