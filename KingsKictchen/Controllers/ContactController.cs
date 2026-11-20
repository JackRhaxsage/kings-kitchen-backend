using KingsKitchen.Api.DTOs.Contact;
using KingsKitchen.Api.Models;
using KingsKitchen.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace KingsKitchen.Api.Controllers;

[ApiController]
[Route("api/contact")]
[Authorize]                                     // plan: the contact form needs a signed-in user
public class ContactController(IContactService contact) : ControllerBase
{
    [HttpPost]
    public async Task<IActionResult> Submit([FromBody] ContactRequest request)
    {
        await contact.SubmitAsync(request);
        return StatusCode(StatusCodes.Status201Created,
            new { message = "Thanks for reaching out. Our team will get back to you soon." });
    }

    // The support team's inbox, newest first.
    [HttpGet]
    [Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> Inbox([FromQuery] string? q, [FromQuery] int page = 1, [FromQuery] int pageSize = 20) =>
        Ok(await contact.ListAsync(q, page, pageSize));
}