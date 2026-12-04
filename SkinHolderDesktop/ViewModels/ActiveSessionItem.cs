using SkinHolderDesktop.Models.Auth;

namespace SkinHolderDesktop.ViewModels;

public sealed record ActiveSessionItem(Guid Id, string DeviceName, string ClientName, string IpAddress, string LastUsedText, string ExpiresText, bool IsCurrent)
{
    private const string DateFormat = "dd/MM/yyyy HH:mm";

    public static ActiveSessionItem FromResponse(AuthSessionResponse session) => new(
        session.Id,
        string.IsNullOrWhiteSpace(session.DeviceName) ? "Sin nombre de dispositivo" : session.DeviceName,
        session.Client switch
        {
            "web" => "Web",
            "desktop" => "Escritorio",
            "android" => "Android",
            _ => session.Client
        },
        session.IpAddress,
        session.LastUsedAt.ToLocalTime().ToString(DateFormat),
        session.ExpiresAt.ToLocalTime().ToString(DateFormat),
        session.Current);
}
