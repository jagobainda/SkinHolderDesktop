# Agent documentation index

Read the documents below before the corresponding work. Follow links explicitly;
this index does not load their contents. Paths are relative to this repository.

## Mandatory rule: no comments in code

Never write a single comment in source code: no `//`, `/* */`, `///` XML doc
comments, `<!-- -->` in XAML, or `#` in build files and scripts.

- If a comment would excuse or explain confusing code, fix the code instead in
  the simplest way (rename, extract, simplify).
- If it would record a technical decision that is not obvious from the code,
  add a short ADR in [.agents/decisions/](.agents/decisions/) instead.
- When you change code that carries an existing comment, remove the comment.

Why: agents read comments instead of the code, trust them and stop reviewing the
code critically, so bugs that contradict a comment go unnoticed. Details in
[.agents/general.md](.agents/general.md).

## Topics

| When | Read |
| --- | --- |
| Every task | [.agents/general.md](.agents/general.md) |
| Branching, committing or opening a PR | [.agents/workflow.md](.agents/workflow.md) |
| Changing application code, DI, HTTP clients, sessions or windows | [.agents/architecture.md](.agents/architecture.md) |
| Changing ViewModels, async code, cancellation or the UI thread | [.agents/mvvm-and-threading.md](.agents/mvvm-and-threading.md) |
| Writing source, XAML or build files | [.agents/code-style.md](.agents/code-style.md) |
| Building, changing CI or dependencies, or validating changes | [.agents/build-and-validation.md](.agents/build-and-validation.md) |
| Changing documentation, agent instructions or recording a decision | [.agents/documentation.md](.agents/documentation.md) |

## References

| Topic | Read |
| --- | --- |
| Product overview and requirements | [README.md](README.md) |
| Maintainer release and deployment commands | [SkinHolderDesktop/Comandos.md](SkinHolderDesktop/Comandos.md) |
| Recorded technical decisions | [.agents/decisions/](.agents/decisions/) |
