using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using KingsKitchen.Api.Models;
using Microsoft.IdentityModel.Tokens;

namespace KingsKitchen.Api.Helpers;

public class JwtHelper(IConfiguration config)
{
    public int AccessTokenMinutes => config.GetValue("Jwt:AccessTokenExpiryMinutes", 15);   // plan: 15 min
    public int RefreshTokenDays => config.GetValue("Jwt:RefreshTokenExpiryDays", 7);         // plan: 7 days

    public string CreateAccessToken(User user)
    {
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(config["Jwt:Secret"]!));

        var claims = new List<Claim>
        {
            new("sub", user.Id),
            new("email", user.Email),
            new("name", user.FullName),
            new("role", user.Role),                                  // "user" or "admin"
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
        };

        var token = new JwtSecurityToken(
            issuer: config["Jwt:Issuer"],
            audience: config["Jwt:Audience"],
            claims: claims,
            notBefore: DateTime.UtcNow,
            expires: DateTime.UtcNow.AddMinutes(AccessTokenMinutes),
            signingCredentials: new SigningCredentials(key, SecurityAlgorithms.HmacSha256));

        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    /// <summary>A random token for refresh and password-reset. Only its hash is ever stored.</summary>
    public static string GenerateOpaqueToken() =>
        Convert.ToBase64String(RandomNumberGenerator.GetBytes(32))
            .Replace('+', '-').Replace('/', '_').TrimEnd('=');

    public static string HashToken(string rawToken) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(rawToken)));
}