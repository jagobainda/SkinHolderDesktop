# MVVM and threading

Use CommunityToolkit.Mvvm as the existing ViewModels do.

- ViewModels derive from `ObservableObject` and use the partial-property form of
  `[ObservableProperty]` (`public partial string? X { get; set; }`) and `[RelayCommand]`.
- A ViewModel does not reference controls. Code-behind is limited to visual
  concerns; keep logic in the ViewModel.
- Windows are transient: each transition resolves a new window and ViewModel from
  DI. Do not cache window or ViewModel instances.
- ViewModels that start work or subscribe to the messenger implement `IDisposable`:
  cancel their `CancellationTokenSource`, unregister from `IMessenger` and dispose
  tracked content. Follow `MainViewModel` and `RegistrosViewModel`.

## Async and cancellation

- Services accept a `CancellationToken` for long operations and treat
  `OperationCanceledException` as cancellation, not as failure.
- Work started for a user session must be cancelled on sign-out so data never
  crosses accounts. Check the token before applying or saving results.
- Use `ConfigureAwait(false)` on every await in `Services/` and `Core/`, and never
  in ViewModels. See [ADR 0006](decisions/0006-responsive-ui.md).
- Do not block with `.Result` or `.Wait()`; the only exception is `App.OnExit`
  ([ADR 0007](decisions/0007-wait-for-sign-out-on-exit.md)). Do not add `async void`
  outside event handlers.

## UI thread

- Change window state only through `IWindowService`, which dispatches to the UI
  thread and tolerates a shutting-down application.
- When code running off the UI thread must touch bound state, dispatch through
  `Application.Current.Dispatcher`, guarding for a missing or shutting-down application.
