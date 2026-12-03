# Changelog

All notable changes to this plugin are documented here. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and the plugin follows
[Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

## [1.4.0] - 2026-12-03

A minor release. The SDK moves from 3.11.0 to 3.19.0 and `minHostVersion` is now 0.12.0, the first host release that ships it. `plugin.json` now names `sdkPackageVersion` 3.19.0.

### Added

- A payment that was paid and then refunded at NOWPayments is now reported as `Reversed` (`GatewayPaymentState.Reversed`, SDK 3.19.0), so the host takes the recorded payment back and reopens the invoice. The notification that carries the refund already asks the host to read the order. A refund of a payment that never finished is still only declined, because the host recorded nothing. The plugin store entry of an order keeps a seventh field for this; entries written by earlier versions are still read.
- The setting `accept_any_currency` (off by default). On, the plugin accepts an invoice in any currency it offers and prices the NOWPayments invoice in the currency the host states (`PaymentInstruction.Currency`, SDK 3.19.0). Off keeps the one currency of the `currency` setting. A host that states no currency is charged in the `currency` setting as before.
- With a fixed coin (`pay_currency`) the plugin asks `GET /v1/min-amount` before it creates the invoice and refuses an amount below the coin's smallest payment, with a message that names the coin and the minimum. The lookup is advisory: when NOWPayments cannot answer it the invoice is created anyway.
- A failed payment is declined with `PaymentFailureReason.ProcessingError` (SDK 3.19.0), so the host can show the client a message.

### Changed

- The plugin is built on `Hostpanel.Sdk` 3.19.0, and the README, the manifest and the release tests follow.

### Not done, with the reason

Recorded in the amendment of issue 11: invoice lifetime (the invoice call has no such field), recovery of a lost first notification through the payment list (needs a JWT from the account e-mail and password), payouts as refunds (need the payer's wallet, a JWT, two-factor verification and an allowed address, none of which the host passes), subscriptions (the SDK has no recurring contract) and the sandbox `case` parameter (it belongs to the payment call, not to the invoice call).

## [1.3.2] - 2026-11-25

### Fixed

- The minimum host version is 0.10.0, the first Hostpanel that ships Hostpanel.Sdk 3.11.0, so the marketplace accepts the package.

## [1.3.1] - 2026-11-25

### Changed

- The listing icon is now the brand's official square app icon instead of a wide wordmark, so it stays readable at small sizes and on dark backgrounds.

## [1.3.0] - 2026-11-21

A minor release. `minHostVersion` stays 0.8.0 and the SDK stays at 3.11.0. A host that does not fill the new values yet keeps the behaviour of 1.2.0.

### Changed

- The notification address sent as `ipn_callback_url` is now the callback base the host states in `PaymentInstruction.CallbackBaseUrl` plus the route of the webhook, so the plugin no longer guesses the panel address. A base that is not an absolute `https` address without user info, query or fragment is refused before NOWPayments is called. A host that states no base keeps the old behaviour: the address is built on the origin of the payer's return address. That fallback is transitional and is removed once the host fills `CallbackBaseUrl` (host issue 1356).

### Added

- A notification that is verified and kept now asks the host to read the order straight away (`IPluginHostPaymentApi.RequestOrderReadAsync`, with the gateway order id the notification carries), so the invoice is settled without waiting for the next scheduled read. The request is only a hint: the host decides the state through the status read, the plugin never marks anything paid. A repeated notification, one that cannot be kept because the store is full and one with a bad signature ask for nothing. A host without the capability is not asked, and a request that fails is logged as a warning without changing the answer to NOWPayments.

## [1.2.0] - 2026-11-21

A minor release. The SDK moves from 3.7.0 to 3.11.0, and `minHostVersion` is now 0.8.0, the first host release that ships `Hostpanel.Sdk` 3.11.0, because the plugin now calls `PluginMoney`, and because with its own legacy refund override removed the type fails to load on an older host, where that member is abstract.

### Changed

- The plugin is built on `Hostpanel.Sdk` 3.11.0.
- The price of an invoice is written and read with `PluginMoney` of the SDK. The plugin's own minor unit digits per currency and its power of ten arithmetic are removed, so the digits of a currency now come from the SDK. The currency list stays, because it is the list offered in the manifest, and it keeps the numeric code the host sends.
- The old `RefundAsync(string, long, CancellationToken)` override is removed. The refusal, with its explanation that a crypto refund is a manual payout, now sits on `RefundAsync(RefundInstruction, CancellationToken)`, the overload the host calls, and still comes back as a faulted task.

## [1.1.0] - 2026-11-20

A minor release; `minHostVersion` is unchanged and the SDK stays at 3.7.0.

### Fixed

- The payment store no longer fills up. Each order used one permanent key and the host's store holds 1000 keys, so after
  1000 orders a new key threw `PluginStoreQuotaException`, nothing handled it, the notification failed and the order
  stayed at `awaiting-notification`. A payment is now kept for 30 days, the longest time the host's store allows, so the
  keys of finished orders free their place. This reverses 1.0.2, which kept a settled payment for good; a replayed
  report of an order older than 30 days is now taken as a first report, and the host has settled such an order long
  before. A store that is full anyway is handled: the notification is answered `503`, so NOWPayments sends it again, and
  an error is logged without the secret or the body.
- `CurrencyCode` no longer throws for a currency setting the plugin cannot price in. It answers no code and
  `AcceptsCurrency` refuses every currency, so the host can still list the gateway. Starting a payment still refuses with
  a message that names the setting.
- `RefundAsync(string, long, CancellationToken)` returns a faulted task instead of throwing from the call, like the
  other payment plugins.
- The README no longer says the plugin store has no listing or expiry; it has both, and the ledger now uses the expiry.

### Added

- Three optional settings that shape every invoice: `fixed_rate` (`is_fixed_rate`), `fee_paid_by_user`
  (`is_fee_paid_by_user`) and `pay_currency`, the one coin the payer may pay in. A setting left empty or off sends
  nothing, so existing installs behave as before. A value that cannot be read is refused before any call.
- A partly paid payment is logged as a warning that names the order and the payment, because it stays unpaid until the
  merchant settles it in the NOWPayments dashboard.

### Tests

- The ledger keeps every payment with a time to live, frees its place after it, and reports a full store without
  throwing; the notification answers `503` on a full store and keeps the repeat when there is room.
- The invoice settings, the currency answers for an unusable setting and the faulted refund task.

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
