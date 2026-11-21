using KingsKitchen.Api.DTOs.Products;
using KingsKitchen.Api.Helpers;
using KingsKitchen.Api.Models;
using KingsKitchen.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace KingsKitchen.Api.Controllers;

[ApiController]
[Route("api/products")]
[Authorize]                                     // plan: the catalog needs a signed-in user
public class ProductsController(IProductService products) : ControllerBase
{
    // GET /api/products?q=&category=&brands=&maxPrice=&inStock=&featured=&sort=&page=&pageSize=
    [AllowAnonymous]
    [HttpGet]
    
    public async Task<IActionResult> List([FromQuery] ProductFilterParams filter, [FromQuery] bool includeInactive = false) =>
        Ok(await products.ListAsync(filter, includeInactive && User.IsAdmin()));   // only admins can see hidden products
    [AllowAnonymous]
    [HttpGet("{slug}")]
    
    public async Task<IActionResult> GetBySlug(string slug) =>
        Ok(await products.GetBySlugAsync(slug, User.IsAdmin()));

    [HttpPost]
    [Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> Create([FromBody] CreateProductRequest request) =>
        StatusCode(StatusCodes.Status201Created, await products.CreateAsync(request));

    [HttpPut("{id}")]
    [Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> Update(string id, [FromBody] CreateProductRequest request) =>
        Ok(await products.UpdateAsync(id, request));

    [HttpDelete("{id}")]
    [Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> Delete(string id)
    {
        await products.DeleteAsync(id);
        return Ok(new { message = "Product removed from the storefront." });
    }
}