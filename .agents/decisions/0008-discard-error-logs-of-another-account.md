# 0008 Discard error logs of another account

## Status

Accepted.

## Context

The API attributes a log entry to the owner of the token that sends it. A
request of one account can fail after another account has signed in, and its
error was then recorded for the wrong account.

## Decision

- Services whose requests can outlive the session read the user id before the
  request and pass it to `SendLog`. `LoggerService` carries it in the request
  options.
- `AuthHandler` cancels the request if the current account is not that one. It
  checks after reading the token: `SetSession` writes the user id before the
  token, so no account change can slip in between.
- The id is an explicit parameter rather than state kept by the logger, so
  each call shows which account it reports for. Cancelling every pending
  request on sign-out was discarded because it would also cancel writes.

## Consequences

- The error of an account that has already signed out may not be logged.
- A new service method that can outlive the session must pass the user id.
