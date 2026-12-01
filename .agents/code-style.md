# Code style

[`.editorconfig`](../.editorconfig) is authoritative and `dotnet format` enforces
it in CI. Listed below are the parts an agent is likely to get wrong; for anything
else, match the surrounding code. No comments of any kind; see [general.md](general.md).

- CRLF, UTF-8, 4 spaces, trailing whitespace trimmed, final newline (Markdown
  keeps trailing whitespace).
- File-scoped namespaces and Allman braces, including before `else`, `catch` and
  `finally`.
- No braces around single-statement bodies; keep them on one line when they fit
  (`csharp_prefer_braces = false`). Do not add braces back.
- Explicit accessibility modifiers everywhere, including interface members
  (`public Task LogoutAsync();`).
- `var` everywhere; no `this.` qualification.
- Expression-bodied members wherever they fit: methods, constructors, properties,
  accessors, operators.
- `using` directives are not System-first and not separated by groups. An unused
  `using` fails the build (`IDE0005` is an error).
- Nullable reference types are on. Model nulls instead of using `!`.
- Match existing patterns: primary constructors on services, partial properties
  for observable state, collection expressions.
