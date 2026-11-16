using KingsKitchen.Api.DTOs.Auth;
using KingsKitchen.Api.Helpers;
using KingsKitchen.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace KingsKitchen.Api.Controllers;

[ApiController]
[Route("api/auth")]
public class AuthController(IAuthService auth) : ControllerBase
{
    [AllowAnonymous]
    [HttpPost("register")]
    public async Task<IActionResult> Register([FromBody] RegisterRequest request) =>
        StatusCode(StatusCodes.Status201Created, await auth.RegisterAsync(request));

    [AllowAnonymous]
    [HttpPost("login")]
    public async Task<IActionResult> Login([FromBody] LoginRequest request) =>
        Ok(await auth.LoginAsync(request));

    [AllowAnonymous]
    [HttpPost("refresh")]
    public async Task<IActionResult> Refresh([FromBody] RefreshRequest request) =>
        Ok(await auth.RefreshAsync(request.RefreshToken));

    [Authorize]
    [HttpGet("me")]
    public async Task<IActionResult> Me() =>
        Ok(await auth.GetMeAsync(User.UserId()));

    [Authorize]
    [HttpPut("me")]
    public async Task<IActionResult> UpdateMe([FromBody] UpdateProfileRequest request) =>
        Ok(await auth.UpdateProfileAsync(User.UserId(), request));

    [Authorize]
    [HttpPost("change-password")]
    public async Task<IActionResult> ChangePassword([FromBody] ChangePasswordRequest request) =>
        Ok(await auth.ChangePasswordAsync(User.UserId(), request));

    [AllowAnonymous]
    [HttpPost("forgot-password")]
    public async Task<IActionResult> ForgotPassword([FromBody] ForgotPasswordRequest request)
    {
        await auth.ForgotPasswordAsync(request.Email);
        // Same answer whether or not the email has an account.
        return Ok(new { message = "If that account exists, we've sent reset instructions." });
    }

    [AllowAnonymous]
    [HttpPost("reset-password")]
    public async Task<IActionResult> ResetPassword([FromBody] ResetPasswordRequest request)
    {
        await auth.ResetPasswordAsync(request);
        return Ok(new { message = "Password updated. Please sign in." });
    }
}