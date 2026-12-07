# 0003 CSFloat public price list

## Status

Accepted. Superseded by [0004](0004-buff-prices-and-api-contract-v2.md) in what it says
about GamerPay, zero prices and case-insensitive name lookup.

## Context

The 2026-12-06 verification found that `GET /api/v1/listings/price-list` and
`GET /api/v1/meta/exchange-rates` are public. Searching `GET /api/v1/listings`
by `market_hash_name` without an API key returned HTTP 403 with
`You need to be logged in to search listings` and requires a request per item.

## Decision

- Fetch the price list and exchange rates directly from CSFloat once per
  Registros query. Convert USD cents to EUR using `data.eur` and round each
  price to two decimal places before calculating the total.
- Use a keyed `csfloat` client with automatic decompression and a 30 s timeout
  per request, including the body. The client sends no credentials.
- Rejected alternatives include API-key access to `listings`, keeping a backend
  proxy, using the paid APIs `cs2.sh`, `steamdataapi` and `cspriceapi`, and
  issuing `history/<name>/sales` or `/graph` requests per item under a quota of
  500 requests.

## Consequences

- Prices come from Cloudflare's cache and can be about 60 minutes old.
- Failures yield an empty CSFloat result and an error log. Registros continues
  with Steam and GamerPay. There is no fixed fallback rate or automatic retry.
- Cancelling Registros cancels the CSFloat downloads.
