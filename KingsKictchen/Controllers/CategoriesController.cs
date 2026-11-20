using KingsKitchen.Api.DTOs.Categories;
using KingsKitchen.Api.Models;
using KingsKitchen.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace KingsKitchen.Api.Controllers;

[ApiController]
[Route("api/categories")]
[Authorize]                                     // plan: the catalog needs a signed-in user
public class CategoriesController(ICategoryService categories) : ControllerBase
{
    [HttpGet]
    [AllowAnonymous]
    public async Task<IActionResult> List() => Ok(await categories.ListAsync());

    [HttpPost]
    [Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> Create([FromBody] CategoryRequest request) =>
        StatusCode(StatusCodes.Status201Created, await categories.CreateAsync(request));

    [HttpPut("{id}")]
    [Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> Update(string id, [FromBody] CategoryRequest request) =>
        Ok(await categories.UpdateAsync(id, request));
}