using KingsKitchen.Api.DTOs.Audit;
using KingsKitchen.Api.Models;
using KingsKitchen.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace KingsKitchen.Api.Controllers;

[ApiController]
[Route("api/audit-logs")]
[Authorize(Roles = Roles.Admin)]
public class AuditLogsController(IAuditLogService logs) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List([FromQuery] AuditLogParams filter) =>
        Ok(await logs.ListAsync(filter));
}