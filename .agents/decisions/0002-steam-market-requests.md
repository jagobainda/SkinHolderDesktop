# 0002 Steam market price requests

## Status

Accepted.

## Context

Registros reads prices from Steam `market/priceoverview` directly. Measurements
against Steam on 2026-12-06 showed two independent limits:

| Request | Result |
| --- | --- |
| .NET `new HttpClient()` without extra headers | 200 |
| .NET with `User-Agent` and `Accept` together | 429 |
| .NET with a Chrome `User-Agent` | 429 |
| Android default `HttpsURLConnection` (`Dalvik/2.1.0` agent) | 200 |
| Android with a custom `User-Agent` only | 429 |
| 21st request within 60 s from the same IP | 429 |

- A WAF rejects requests by header and TLS fingerprint with `429` and a `null` body.
- Each IP may send 20 requests per 60 s window. It recovers 60 s after the first
  request of the window, `429` responses do not consume quota and there is no
  `Retry-After`. Users behind a shared IP share this quota.

## Decision

- Use the `steam` client as `new HttpClient` with a 15 s timeout and no handler,
  headers or decompression, so the default fingerprint is kept.
- Escape the item name with `Uri.EscapeDataString`.
- `SteamRequestService` serializes every request, retries included, and starts
  them at least 3 400 ms apart on a monotonic clock: at most 18 requests in any
  60 s window, leaving margin under the limit.
- On `429`, wait 65 s and retry the same item, at most 3 times. Any other status,
  network error or timeout is transient: at most 3 attempts, 5 s apart.
- Parse with culture-invariant rules: `lowest_price`, otherwise `median_price`
  as a warning, otherwise no price (`-1`) as a warning. Exhausted retries are an
  error with price `-1`. A success after retries or `429` waits is not a warning.
- Discarded: the new market's internal API (`/market/actions?q=Search` with
  `x-valve-request-type: queryAction`, `/market/orderbook?q=Load`) is
  undocumented, returns USD without a session and cannot request several exact
  names at once; third-party feeds such as `prices.csgotrader.app` publish daily
  USD sale averages, not the lowest listing.
- The removed backend queue sent `User-Agent: SkinHolderAPI/1.0`, a fingerprint
  that now gets `429`.

## Consequences

- Adding headers or a custom handler to the `steam` client brings back the `429`.
- A query takes at least 3.4 s per item, plus 65 s for each `429`.
- Another app or device on the same IP can still trigger `429`; the waits absorb it.
- Cancelling the query also cancels the pacing and retry waits.
