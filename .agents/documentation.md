# Maintaining documentation

- Keep the root [AGENTS.md](../AGENTS.md) as the only agent index: reading
  conditions and links, plus the no-comments rule. No secondary indexes in `.agents/`.
- One coherent topic per file. Link instead of copying; the code, `.editorconfig`,
  csproj and CI are the source of truth.
- Verify claims against source and configuration. Avoid package versions and
  counts that have a maintained source.
- When moving or deleting a document, update inbound links.
- Check that relative links resolve after any documentation change.

## Decisions (ADRs)

Add an ADR in [decisions/](decisions/) only for a technical decision that is not
obvious from the code. Do not document what the code already says. This replaces
code comments; see [general.md](general.md).

- File name: `NNNN-kebab-title.md`, numbered in order.
- Sections, a few lines each: Status, Context, Decision, Consequences.
- Do not edit an accepted ADR to change the decision; add a new one that
  supersedes it and update the old Status.
