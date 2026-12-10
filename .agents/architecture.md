# Architecture

The app is WPF with MVVM. Application code lives in
[SkinHolderDesktop/](../SkinHolderDesktop/); the solution is at the repository
root. Paths below are relative to that folder.

| Layer | Location | Responsibility |
| --- | --- | --- |
| Views | `Views/` | XAML and minimal code-behind; `Partials/` are content shown inside `MainWindow`, `Shared/` are reused views, `Dialogs/` are custom dialogs |
| ViewModels | `ViewModels/` | Bindable state and commands; call services; no knowledge of concrete controls |
| Services | `Services/` | HTTP calls to the API and external sites, session storage, window transitions |
| Models | `Models/` | DTOs and data shapes, no behavior |
| Core | `Core/` | Composition root, `AuthHandler`, `IAuthSession` |
| Utils, Behaviors, Enums, Themes | same names | Converters and helpers, attached behaviors, enums, resource dictionaries |

`Mappers/` is empty and excluded from compilation in the csproj; do not add code there.

## Composition root

- Register every service, ViewModel, view and factory in
  [DependencyInjection.cs](../SkinHolderDesktop/Core/DependencyInjection.cs).
  Do not construct services with `new`.
- ViewModels and views are transient, except `GlobalViewModel`; services are
  singletons. Partial views are created through the registered `Func<T>` factories.
- `GlobalViewModel` holds the session state and is exposed as `IAuthSession`.
  Depend on `IAuthSession`, not on `GlobalViewModel`.
- `App.Services` is the existing service locator used at startup and exit; do
  not use it elsewhere.

## HTTP clients

- The unkeyed `HttpClient` is the API client: it goes through `AuthHandler`,
  which attaches the bearer token, refreshes once under a lock on `401`, retries
  if the account is still the same, and expires the session if the retry is still
  rejected. Its inner handler decompresses gzip and Brotli responses.
- The keyed `auth` client has no handler. Only `LoginService` uses it, for login,
  refresh and logout, so `AuthHandler` never recurses.
- The keyed `steam`, `csfloat` and `buff` clients talk to third parties and
  never carry the API token. Market prices follow
  [ADR 0002](decisions/0002-steam-market-requests.md),
  [ADR 0003](decisions/0003-csfloat-public-price-list.md) and
  [ADR 0004](decisions/0004-buff-prices-and-api-contract-v2.md).
- Inject keyed clients with `[FromKeyedServices("...")]`. Services derive from
  `BaseService`, which provides JSON helpers and problem-details error mapping.
- `GetUserItemsAsync`, `GetItemsAsync` and `GetRegistrosAsync` return `null` when
  the load fails and an empty list when there is no data.

## Sessions and windows

- Window transitions go only through `IWindowService`
  ([WindowService.cs](../SkinHolderDesktop/Services/WindowService.cs)): it
  marshals to the UI thread and closes the previous windows.
- `ISessionStorage` persists the session with DPAPI under
  `%LOCALAPPDATA%\SkinHolder`, outside the Velopack install folder so updates keep it.
  See [ADR 0001](decisions/0001-keep-me-signed-in-with-dpapi.md).
- `GlobalViewModel.Clear` sends `SessionClearedMessage`. `ItemsService` keeps the
  item catalog in memory for the session and drops it on that message.
- On exit the app waits briefly for a sign-out in progress; see
  [ADR 0007](decisions/0007-wait-for-sign-out-on-exit.md).
- Error logs are discarded when the account has changed since the failed request;
  see [ADR 0008](decisions/0008-discard-error-logs-of-another-account.md).
- Authentication behavior (tokens, rotation, errors) follows the `docs/auth.md` of
  the SkinHolderAPI repository. Check it there before changing `LoginService` or
  `AuthHandler`.
