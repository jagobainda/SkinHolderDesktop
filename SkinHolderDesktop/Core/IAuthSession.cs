using SkinHolderDesktop.Models.Auth;

namespace SkinHolderDesktop.Core;

public class SessionClearedMessage { }

public interface IAuthSession
{
    public string? Token { get; set; }
    public string? RefreshToken { get; set; }
    public bool KeepSignedIn { get; set; }
    public string? CurrentUsername { get; set; }
    public int UserId { get; set; }
    public bool IsAuthenticated { get; set; }

    public void SetSession(TokenResponse response, bool keepSignedIn);
    public void Clear();
}
