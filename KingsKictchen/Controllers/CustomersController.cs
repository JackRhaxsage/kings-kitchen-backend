using KingsKitchen.Api.Models;
using KingsKitchen.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace KingsKitchen.Api.Controllers;

[ApiController]
[Route("api/customers")]
[Authorize(Roles = Roles.Admin)]
public class CustomersController(ICustomerService customers) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List([FromQuery] string? q, [FromQuery] int page = 1, [FromQuery] int pageSize = 20) =>
        Ok(await customers.ListAsync(q, page, pageSize));
}