using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Messaging;
using SkinHolderDesktop.Core;
using SkinHolderDesktop.Models.Auth;

namespace SkinHolderDesktop.ViewModels;

public partial class GlobalViewModel(IMessenger messenger) : ObservableObject, IAuthSession
{
    [ObservableProperty]
    public partial string? CurrentUsername { get; set; }

    [ObservableProperty]
    public partial string? Token { get; set; }

    [ObservableProperty]
    public partial string? RefreshToken { get; set; }

    [ObservableProperty]
    public partial bool KeepSignedIn { get; set; }

    [ObservableProperty]
    public partial int UserId { get; set; }

    [ObservableProperty]
    public partial bool IsAuthenticated { get; set; }

    public void SetSession(TokenResponse response, bool keepSignedIn)
    {
        RefreshToken = response.RefreshToken;
        KeepSignedIn = keepSignedIn;
        CurrentUsername = response.User.Username;
        UserId = response.User.Id;
        IsAuthenticated = true;
        Token = response.AccessToken;
    }

    public void Clear()
    {
        Token = null;
        RefreshToken = null;
        KeepSignedIn = false;
        CurrentUsername = null;
        UserId = 0;
        IsAuthenticated = false;
        messenger.Send(new SessionClearedMessage());
    }
}
