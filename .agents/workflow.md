# Workflow

- The default branch is `master`. Do not commit to it directly; CI runs on pushes
  and PRs targeting it.
- Branch names are `<type>/<kebab-description>` in English, where `<type>` is one
  of `feat`, `fix`, `security`, `chore`, `docs`, `refactor`, `perf`, `test`, `ci`
  or `build`.
- Commits follow Conventional Commits in English (`type(scope): summary`; add `!`
  for breaking changes), as in `git log`.
- One logical change per PR. Do not mix features with dependency bumps or
  unrelated cleanups.
- Do not commit, push or open a PR unless the user asks.
- Dependabot owns dependency and action bumps ([dependabot.yml](../.github/dependabot.yml)).
  Do not bump versions by hand in feature work. Velopack is excluded from
  Dependabot on purpose and is updated manually by the maintainer.
