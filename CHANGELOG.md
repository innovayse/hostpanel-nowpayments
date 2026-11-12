# Changelog

All notable changes to this plugin are documented here. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and the plugin follows
[Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

## [1.0.2] - 2026-11-12

A patch release; `minHostVersion` is unchanged.

### Fixed

- A settled payment is no longer written with a time to live of 30 days, which 1.0.1 introduced. The kept payment is
  what tells a late or replayed report of a settled payment from the first report of the order, and what the host's
  status read answers Paid from, so after it expired a replayed report was taken as the first and the status read said
  that nothing was reported. A payment is now kept for good, and the conditional first write is kept.

### Tests

- A settled payment has no time to live, and a late report of it, settled or older, is still answered from the kept
  payment after the longest time to live the host allows.

## [1.0.1] - 2026-11-12

### Changed

- Adopted `Hostpanel.Sdk` 3.7.0 (pinned to `[3.7.0]`).
- The HTTP client sends, reads and checks the final host through the SDK's `PluginHttp` instead of its own bounded body read, final host check and deadline. A refused or dropped connection, a deadline and a broken body are still a transport failure, an answer from another address is still a redirect failure and an answer over 256 KiB is still an unreadable answer. The log line of a failure now names the SDK fault. The tests add the SDK's redirect contract check.
- The payment ledger writes the first report of an order with one conditional write (`IPluginStoreAdvanced.SetIfAbsentAsync`) when the host supports it, so two simultaneous notifications cannot both be recorded as the first, and keeps a settled payment for 30 days. A host without that capability keeps the read and write path.
- The HTTP client reads an answer only after checking that it came from the NOWPayments host that was called, so the API key header never follows a redirect, and it reads at most 256 KiB of it. A call is cut off after 30 seconds on an injected clock, a body that breaks off is a transport failure, and a failure carries a typed kind and never an inner exception or a response body.
- A payment is declined as unknown only for a `404` with the `NOT_FOUND` code on the payment lookup. The raw status the host sees is the name of the status that was read.
- The `NOT_FOUND` code the payment lookup reads a `404` by is the vendor's generic not found shape. NOWPayments
  documents it for subscriptions and subscription plans and shows no `404` for `GET /v1/payment/{id}`, so reading it as
  an unknown payment is an assumption to confirm in the sandbox (see the README). A `404` of any other shape is treated
  as a refusal and raised.
- Two raw statuses are the plugin's own words and not NOWPayments statuses: `awaiting-notification` for an order no
  notification has arrived for, and `not-found` for a payment id NOWPayments does not know.
- The `.editorconfig` of the repository no longer carries the settings and notes copied from the host that this plugin
  has no use for.

## [1.0.0] - 2026-11-11

### Added

- First release: crypto payments through NOWPayments hosted invoices. A payment creates an invoice with `POST /v1/invoice` and sends the payer to the hosted invoice page, which is checked to be an `https` address on `nowpayments.io` before the host sees it.
- IPN callback on `/api/plugins/nowpayments/callback/webhook`: the `x-nowpayments-sig` signature (HMAC SHA-512 of the key-sorted JSON body, keyed with the IPN secret) is verified in constant time, and a notification without a valid signature is refused with `400`.
- Status mapping to the SDK: `finished` is paid, with the invoiced amount and currency the host compares with the invoice; `failed`, `expired` and `refunded` are declined; `waiting`, `confirming`, `confirmed`, `sending`, `partially_paid` and every unknown status are pending. A partially paid payment is never marked paid.
- Settings: `api_key`, `ipn_secret`, a `sandbox` switch (on by default) and `currency`, with labels in English, Russian and Armenian.
- Refunds are not implemented on purpose: a crypto refund is a manual payout, so the refund call refuses instead of pretending.
- Test Connection makes a real authenticated call (`IPluginStatus`, `GET /v1/merchant/coins`): a rejected key or an outage is not healthy, and a missing IPN secret is degraded.
- A payment id NOWPayments does not know (`404`) declines the order; rate limits, server errors and transport failures are raised so the host asks again.
- The IPN signature follows the scheme in NOWPayments' own Node, PHP and Python examples (keys sorted recursively, compact JSON, arrays kept), and a number outside the range of a double never throws out of verification.
- The invoice page must be on the invoice host of the current environment only. The raw status the host sees is NOWPayments' own word, and an amount that is not a whole number of minor units is never rounded.
- The plugin icon, the cover and the screenshots show the official NOWPayments wordmark instead of a drawn glyph.
- Built on `Hostpanel.Sdk` 3.5.0.
