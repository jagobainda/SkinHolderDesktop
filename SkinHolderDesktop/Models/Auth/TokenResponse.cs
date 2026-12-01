namespace SkinHolderDesktop.Models.Auth;

public class TokenResponse
{
    public string AccessToken { get; set; } = string.Empty;
    public DateTimeOffset AccessTokenExpiresAt { get; set; }
    public string RefreshToken { get; set; } = string.Empty;
    public DateTimeOffset RefreshTokenExpiresAt { get; set; }
    public string SessionId { get; set; } = string.Empty;
    public AuthUser User { get; set; } = new();
}

public class AuthUser
{
    public int Id { get; set; }
    public string Username { get; set; } = string.Empty;
}
