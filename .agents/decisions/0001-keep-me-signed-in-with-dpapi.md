# 0001 Keep me signed in with DPAPI

## Status

Accepted.

## Context

The API issues rotating refresh tokens. The old client saved credentials in
`last.json` next to the executable.

## Decision

When the user opts in, store only the refresh token, encrypted with DPAPI
(`CurrentUser`), plus the last username, in `%LOCALAPPDATA%\SkinHolder`. Never
save passwords. Delete the legacy `last.json` at startup.

## Consequences

- The file is outside the Velopack install folder, so updates keep the session.
- The token only decrypts for the same Windows user; if it cannot be read it is discarded.
- Without the opt-in, the session is revoked on exit.
