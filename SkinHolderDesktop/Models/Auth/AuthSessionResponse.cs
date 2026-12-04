namespace SkinHolderDesktop.Models.Auth;

public class AuthSessionResponse
{
    public Guid Id { get; set; }
    public string Client { get; set; } = string.Empty;
    public string? DeviceName { get; set; }
    public string IpAddress { get; set; } = string.Empty;
    public string? UserAgent { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset LastUsedAt { get; set; }
    public DateTimeOffset ExpiresAt { get; set; }
    public bool Current { get; set; }
}
