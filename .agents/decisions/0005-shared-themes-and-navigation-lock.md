# 0005 Shared themes and navigation lock during a query

## Status

Accepted.

## Context

Each view repeated colors as hex values and kept local copies of title bar,
sort header and button styles, and two dictionaries defined
`TitleTextBlockStyle` with different sizes. The account view is the visual
reference for the rest of the app. While `ConsultarCommand` runs, the sidebar
let the user leave Registros, which kept the query running in a view that was
no longer shown, or sign out in the middle of it.

## Decision

- Palette brushes live only in `Themes/Colors.xaml` and are named by role
  (`CardBrush`, `ForegroundBrush`, `DangerBrush`...). Views reference brushes
  and never hex values.
- One dictionary per control family, merged in `App.xaml` after `Colors.xaml`:
  buttons (including title bar, sidebar and sort header buttons), text boxes,
  text blocks, containers, progress bars, lists and table rows, scroll bars
  (implicit `ScrollBar` style) and skeletons. A style used by a single view
  stays local to it.
- Loading states that have a flag in their ViewModel show skeletons built from
  `SkeletonBlockStyle` with the same layout and sizes as the content they
  replace. The pulse animation runs only while the block is visible. While
  loading, the real list is collapsed and its actions are disabled. Lists and
  their skeletons always reserve the vertical scroll bar, so both have the
  same width.
- `RegistrosViewModel` sends `ConsultaEnCursoMessage` with itself as origin
  through the existing `IMessenger` when a query starts and in its `finally`,
  outside the `_disposed` guard. `MainViewModel` keeps the origins of the
  queries it saw start, ignores an end from an unknown origin (a query from a
  previous session) and sets `IsConsultaEnCurso` while any is active. The four
  sidebar commands use it as `CanExecute`. Rejected: a shared service with
  query state, which would add a singleton for one flag.

## Consequences

- Restyling means editing `Themes/`; new views must reuse its brushes and styles.
- The sidebar is disabled until the query finishes, fails or is cancelled,
  which can take minutes while Steam rate-limits requests.
- Closing the main window during a query still disposes it, as before.
