using System.Text.Json;
using KingsKitchen.Api.Data;
using KingsKitchen.Api.DTOs;
using KingsKitchen.Api.DTOs.Auth;
using KingsKitchen.Api.Helpers;
using KingsKitchen.Api.Middleware;
using KingsKitchen.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace KingsKitchen.Api.Services;

public class AuthService(AppDbContext db, JwtHelper jwt, IEmailSender email, IConfiguration config, IAuditService audit) : IAuthService
{
    // Checked when the email is unknown, so login takes the same time either way
    // and response speed can't be used to discover which emails have accounts.
    private static readonly string DummyHash = PasswordHasher.Hash("not-a-real-password");

    private static string Normalize(string e) => e.Trim().ToLowerInvariant();

    private static AppException SessionExpired() =>
        new("AUTH_REQUIRED", "Your session has expired. Please sign in again.", 401);

    // ---------------- Register / Login ----------------

    public async Task<AuthResponse> RegisterAsync(RegisterRequest r)
    {
        var emailAddress = Normalize(r.Email);

        if (await db.Users.AnyAsync(u => u.Email == emailAddress))
            throw new AppException("EMAIL_TAKEN", "An account with this email already exists. Try signing in.", 409);

        var user = new User
        {
            Email = emailAddress,
            FullName = r.FullName.Trim(),
            Phone = string.IsNullOrWhiteSpace(r.Phone) ? null : r.Phone.Trim(),
            PasswordHash = PasswordHasher.Hash(r.Password),
            Role = Roles.User,                     // anyone registering is a customer, never an admin
        };

        db.Users.Add(user);
        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            // Two sign-ups with the same email at the same moment: the database's unique index caught it.
            if (await db.Users.AnyAsync(u => u.Email == emailAddress))
                throw new AppException("EMAIL_TAKEN", "An account with this email already exists. Try signing in.", 409);
            throw;
        }
        audit.Event("auth.registered", "User", user.Id, $"New customer account: {user.Email}", actor: user);
        return await IssueTokensAsync(user);
    }

    public async Task<AuthResponse> LoginAsync(LoginRequest r)
    {
        var user = await db.Users.FirstOrDefaultAsync(u => u.Email == Normalize(r.Email));

        var valid = PasswordHasher.Verify(r.Password, user?.PasswordHash ?? DummyHash);
        if (user is null || !valid)
        {
            audit.Event("auth.login_failed", "User", user?.Id, $"Failed sign-in for {Normalize(r.Email)}",
                details: new { reason = user is null ? "unknown_email" : "wrong_password" }, success: false);
            throw new AppException("INVALID_CREDENTIALS", "Incorrect email or password.", 401);
        }

        audit.Event("auth.login", "User", user.Id, $"Signed in: {user.Email}", actor: user);
        return await IssueTokensAsync(user);
    }

    // ---------------- Refresh tokens ----------------

    public async Task<AuthResponse> RefreshAsync(string refreshToken)
    {
        var hash = JwtHelper.HashToken(refreshToken);
        var stored = await db.RefreshTokens.FirstOrDefaultAsync(t => t.TokenHash == hash);
        if (stored is null) throw SessionExpired();

        // A token that was already used is being replayed. Treat the whole chain as stolen and kill it.
        if (stored.RevokedAt is not null)
        {
            var family = await db.RefreshTokens
                .Where(t => t.FamilyId == stored.FamilyId && t.RevokedAt == null)
                .ToListAsync();
            foreach (var t in family) t.RevokedAt = DateTime.UtcNow;
            await db.SaveChangesAsync();
            audit.Event("auth.token_reuse_detected", "User", stored.UserId,
    "A used refresh token was presented again. Every session in that chain was revoked.",
    success: false);
            throw SessionExpired();
        }

        if (stored.ExpiresAt < DateTime.UtcNow) throw SessionExpired();

        var user = await db.Users.FindAsync(stored.UserId) ?? throw SessionExpired();

        stored.RevokedAt = DateTime.UtcNow;                         // each refresh token works once
        return await IssueTokensAsync(user, stored.FamilyId);
    }

    private async Task<AuthResponse> IssueTokensAsync(User user, string? familyId = null)
    {
        var rawRefresh = JwtHelper.GenerateOpaqueToken();

        db.RefreshTokens.Add(new RefreshToken
        {
            UserId = user.Id,
            TokenHash = JwtHelper.HashToken(rawRefresh),
            FamilyId = familyId ?? Guid.NewGuid().ToString(),
            ExpiresAt = DateTime.UtcNow.AddDays(jwt.RefreshTokenDays),
        });
        await db.SaveChangesAsync();

        return new AuthResponse(jwt.CreateAccessToken(user), rawRefresh, jwt.AccessTokenMinutes * 60, user.ToDto());
    }

    private async Task RevokeAllRefreshTokensAsync(string userId)
    {
        var active = await db.RefreshTokens
            .Where(t => t.UserId == userId && t.RevokedAt == null)
            .ToListAsync();
        foreach (var t in active) t.RevokedAt = DateTime.UtcNow;
        await db.SaveChangesAsync();
    }

    // ---------------- Profile ----------------

    private async Task<User> FindUserAsync(string userId) =>
        await db.Users.FindAsync(userId)
        ?? throw new AppException("AUTH_REQUIRED", "Please sign in again.", 401);

    public async Task<UserDto> GetMeAsync(string userId) => (await FindUserAsync(userId)).ToDto();

    public async Task<UserDto> UpdateProfileAsync(string userId, UpdateProfileRequest r)
    {
        var user = await FindUserAsync(userId);

        if (!string.IsNullOrWhiteSpace(r.FullName)) user.FullName = r.FullName.Trim();

        if (r.Phone is not null)
            user.Phone = string.IsNullOrWhiteSpace(r.Phone) ? null : r.Phone.Trim();

        if (r.SavedAddresses is { } addresses)
        {
            var raw = addresses.GetRawText();
            if (addresses.ValueKind != JsonValueKind.Array || addresses.GetArrayLength() > 20 || raw.Length > 20_000)
                throw new AppException("VALIDATION_ERROR", "Saved addresses must be a list of up to 20 addresses.");
            user.SavedAddresses = raw;
        }

        await db.SaveChangesAsync();
        return user.ToDto();
    }

    // ---------------- Passwords ----------------

    public async Task<AuthResponse> ChangePasswordAsync(string userId, ChangePasswordRequest r)
    {
        var user = await FindUserAsync(userId);

        if (!PasswordHasher.Verify(r.CurrentPassword, user.PasswordHash))
            throw new AppException("INVALID_CREDENTIALS", "Your current password is incorrect.");

        user.PasswordHash = PasswordHasher.Hash(r.NewPassword);
        await db.SaveChangesAsync();

        await RevokeAllRefreshTokensAsync(user.Id);                 // sign out every other device
        return await IssueTokensAsync(user);                        // fresh tokens for this one
    }

    public async Task ForgotPasswordAsync(string emailAddress)
    {
        var user = await db.Users.FirstOrDefaultAsync(u => u.Email == Normalize(emailAddress));
        if (user is null) return;      // say nothing: the answer is identical whether or not the account exists

        // Only the newest reset link should work.
        var older = await db.PasswordResetTokens
            .Where(t => t.UserId == user.Id && t.UsedAt == null).ToListAsync();
        foreach (var t in older) t.UsedAt = DateTime.UtcNow;

        var raw = JwtHelper.GenerateOpaqueToken();
        db.PasswordResetTokens.Add(new PasswordResetToken
        {
            UserId = user.Id,
            TokenHash = JwtHelper.HashToken(raw),
            ExpiresAt = DateTime.UtcNow.AddHours(1),
        });
        await db.SaveChangesAsync();
        audit.Event("auth.password_changed", "User", user.Id, "Password changed", actor: user);

        var baseUrl = (config["Storefront:Url"] ?? "http://localhost:5173").TrimEnd('/');
        await email.SendAsync(
            user.Email,
            "Reset your King's Kitchen password",
            $"Hi {user.FullName},\n\nUse this link within 1 hour to choose a new password:\n" +
            $"{baseUrl}/reset-password?token={raw}\n\n" +
            "If you didn't ask for this, you can ignore this email.");
    }

    public async Task ResetPasswordAsync(ResetPasswordRequest r)
    {
        var hash = JwtHelper.HashToken(r.Token);
        var token = await db.PasswordResetTokens.FirstOrDefaultAsync(t =>
            t.TokenHash == hash && t.UsedAt == null && t.ExpiresAt > DateTime.UtcNow);

        var user = token is null ? null : await db.Users.FindAsync(token.UserId);
        if (token is null || user is null)
            throw new AppException("RESET_TOKEN_INVALID", "This reset link is invalid or has expired.");

        user.PasswordHash = PasswordHasher.Hash(r.NewPassword);
        token.UsedAt = DateTime.UtcNow;
        await db.SaveChangesAsync();

        audit.Event("auth.password_reset", "User", user.Id, "Password reset with an emailed link", actor: user);
        await RevokeAllRefreshTokensAsync(user.Id);                 // anyone signed in with the old password is out
    }
}