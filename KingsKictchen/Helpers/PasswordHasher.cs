namespace KingsKitchen.Api.Helpers;

/// <summary>BCrypt, as the plan specifies. Each hash carries its own salt.</summary>
public static class PasswordHasher
{
    public static string Hash(string password) =>
        BCrypt.Net.BCrypt.HashPassword(password, workFactor: 12);

    public static bool Verify(string password, string hash)
    {
        try { return BCrypt.Net.BCrypt.Verify(password, hash); }
        catch { return false; }       // a malformed or empty hash simply fails the check
    }
}