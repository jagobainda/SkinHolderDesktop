# 0006 Responsive UI: requests, search and lists

## Status

Accepted. Complements [0005](0005-shared-themes-and-navigation-lock.md).

## Context

Requests started and resumed on the UI thread, the Items search rebuilt every
card on each key press and normalized every catalog name again, and lists
rendered all their rows. Scroll thumbs were cut off because the WPF `Track`
ignores the `MinHeight` of its `Thumb`.

## Decision

- Requests run off the UI thread. `AuthHandler`, `LoginService` and the market
  services start with `ConfigureAwaitOptions.ForceYielding`, because
  `HttpClient` does synchronous work (system proxy, serialization) before its
  first await. Everything in `Services/` and `Core/` uses
  `ConfigureAwait(false)`; ViewModels never do, so bound state stays on the UI
  thread.
- `AuthHandler` reads the user id and the token before yielding and retries
  after a refresh only if the account is still the same. A request never
  carries the token of another account.
- Item names are normalized once per load, in the background. Filtering updates
  the existing collections instead of replacing the cards.
- `IsSearching` is separate from `IsLoading`: it shows the skeletons after
  150 ms without disabling the panel, which would take the focus from the
  search box.
- Long lists use `VirtualizedItemsStyle`, with recycling and pixel scrolling.
- The scroll bar style overrides the system button size keys with 48 because
  `Track` uses half of that value as the minimum thumb length.

## Consequences

- Windows open at once and fill in when the response arrives, so their
  ViewModels implement `IDisposable` and clear their collections: the root
  container keeps every disposable transient until the app exits.
- Clearing the search scrolls the cards back to the top.
- The search box accepts 256 characters; the WPF `TextBox` hangs with very long
  pasted text.
