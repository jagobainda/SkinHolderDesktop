# 0007 Wait for sign-out on exit

## Status

Accepted. Complements [0001](0001-keep-me-signed-in-with-dpapi.md).

## Context

Signing out clears the local session at once and revokes the refresh token on
the server in the background. Closing the app right after signing out, or
without "keep me signed in", ended the process before a slow request finished
and left the session active on the server.

## Decision

- `LoginService` keeps the revocations in progress in `PendingRevocation`, and
  `App.OnExit` waits for them up to 5 seconds before it releases the
  single-instance mutex.
- Blocking there is safe: the revocation never resumes on the UI thread and it
  has its own 5-second limit.
- Discarded: saving the token to retry at the next start. It would keep on disk
  the credential of a session the user has just closed.

## Consequences

- The process can stay alive without windows for up to 5 seconds, and opening
  the app again meanwhile reports that it is already running.
- If the network takes longer, or Windows ends the process first, the session
  stays active on the server until it expires or is revoked from the account view.
