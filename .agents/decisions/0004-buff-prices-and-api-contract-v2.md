# 0004 Buff prices and API contract v2

## Status

Accepted. Supersedes [0003](0003-csfloat-public-price-list.md) in what it says about
its third market, zero prices and case-insensitive name lookup.

## Context

The API moved to contract v2: the only markets are Steam, CSFloat and Buff, the
third market of 0003 is removed from the API and the client, a missing price or
total is `null` and never `0`, and a registro is created with all its prices in
one transaction. The official Buff163 API answers
`Login Required` to every request, and `buff.market` is a different market with
far fewer listings. Steam has distinct items whose names differ only by case
(`Sticker | NiKo | Paris 2023` and `Sticker | niko | Paris 2023`).

## Decision

- Read Buff from the public, unofficial CSGO Trader copy of Buff163,
  `https://prices.csgotrader.app/latest/buff163.json`, once per Registros query.
  It refreshes every 3 hours. Use `starting_at.price` in USD and convert it with
  the `eur` rate of the CSFloat `exchange-rates` request, which is fetched once
  per query and shared by CSFloat and Buff: `Math.Round(price * eur, 2)`.
- Use a keyed `buff` client configured like `csfloat` (automatic decompression,
  30 s per request including the body, no credentials and no extra headers)
  instead of reusing `csfloat`, so each third party keeps its own named client.
- Buff makes at most one retry, 5 s later, after a network error, timeout or
  `5xx`. A `4xx`, invalid JSON or a missing rate is not retried. CSFloat keeps
  no retry.
- Buff163, the CSFloat price list and its exchange rates are limited to 32 MiB after decompression and 200,000 retained price entries per feed. Exceeding either limit discards the feed and logs a JSON failure.
- CSFloat and Buff share one name index built after the rate is known: entries
  whose price is missing, non-positive or outside the EUR range once converted
  are dropped, keys are trimmed only at the ends, the first valid exact key wins,
  lookups match the exact ordinal name first and fall back to a case-insensitive
  match only when exactly one valid key matches. Internal spaces are kept.
- Any price outside 0.01 to 99,999,999.99 EUR, and Steam's missing price, is
  sent as `null`. Missing prices and totals are shown as `—` without `€`.
- A query sends at most 250 positions in one `POST /Registros` and shows the
  totals of the returned registro; the client no longer computes totals.
- The item catalog is downloaded once per session and filtered off the UI thread.

## Consequences

- Buff depends on an unofficial source. If its download, JSON or the exchange
  rate fails, Buff prices are `null`, an error is logged and the query continues
  with Steam and CSFloat. There is no fixed fallback rate.
- Buff prices can be 3 to 4 hours old.
- These clients only work with an API that implements contract v2.
