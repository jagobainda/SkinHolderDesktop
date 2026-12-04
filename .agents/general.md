# General rules

## No comments in code

This is mandatory and applies to every file type: C# (`//`, `/* */`, `///`),
XAML (`<!-- -->`), project and solution files, workflows and scripts (`#`).

- Do not explain code with a comment. If the code needs an excuse, fix it in the
  simplest way: rename, extract a method, simplify the flow. Follow the
  minimal-change and DRY rules below.
- Do not record a decision in a comment. If the decision is not obvious from the
  code, add a short ADR; see [documentation.md](documentation.md).
- Do not document what the code already says, in comments or in ADRs.
- When you change code that carries a comment, remove the comment, including
  `TODO` markers and commented-out code.
- Existing comments are legacy. Do not copy their style into new code.

Why: agents tend to read comments instead of the code, trust them and stop
reviewing the code critically, so bugs that contradict a comment go unnoticed.

## Scope and language

- This is the WPF desktop client of the SkinHolderAPI repository. The API
  contract lives there; do not invent endpoints or payloads.
- Write code identifiers, commits, PRs and documentation in English. User-facing
  text in the app is Spanish today; match the surrounding text.

## Working rules

- Make the minimal change that solves the task. Do not reformat or refactor
  unrelated code.
- Keep code DRY: reuse existing services, helpers and styles before adding new ones.
- Follow the architecture in [architecture.md](architecture.md) and the syntax
  patterns of the surrounding code ([code-style.md](code-style.md)).
- Warnings are failures. Do not suppress diagnostics to make a build pass.
- Never log or display passwords or tokens, and never put secrets in versioned files.
- Do not change the app version in `SkinHolderDesktop.csproj` or the release
  packaging in feature or fix work; releases are a maintainer task
  ([Comandos.md](../SkinHolderDesktop/Comandos.md)).
- Do not commit, push or open a PR unless asked. See [workflow.md](workflow.md).
- Run the gates in [build-and-validation.md](build-and-validation.md) before
  handing off.
