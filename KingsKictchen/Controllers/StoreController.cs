using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace KingsKitchen.Api.Controllers;

[ApiController]
[Route("api/store")]
[AllowAnonymous]                                // fees and pickup points aren't sensitive
public class StoreController(IConfiguration config) : ControllerBase
{
    [HttpGet]
    public IActionResult Get() => Ok(new
    {
        deliveryFee = config.GetValue("Fees:AccraDeliveryFee", 40m),
        processingFeePercent = config.GetValue("Fees:ProcessingFeePercent", 0m),
        pickupLocations = config.GetSection("Pickup:Locations").Get<string[]>() ?? Array.Empty<string>(),
    });
}