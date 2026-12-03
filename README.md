# Hostpanel NOWPayments plugin

[Hostpanel](https://github.com/innovayse/hostpanel) |
[Documentation](https://hostpanel.innovayse.com/docs/) |
[Payment gateway guide](https://hostpanel.innovayse.com/docs/payments/gateways) |
[Discord](https://discord.gg/NfqTkyTgD)

A crypto payment gateway plugin for [Hostpanel](https://github.com/innovayse/hostpanel), owned and published by Innovayse.
Clients pay an invoice on NOWPayments' hosted invoice page in the coin of their choice; NOWPayments reports the payment to
the panel with a signed IPN notification, which the plugin verifies before it trusts anything in it. It is an external
plugin: a separate .NET class library that references only the published `Hostpanel.Sdk` package.

- Plugin id: `nowpayments`, type `Payment`, manifest version 2.
- SDK: `Hostpanel.Sdk` **3.19.0** from nuget.org, pinned in `Directory.Packages.props`.
- Target: `net8.0`.
- License: proprietary, all rights reserved by Innovayse (see `LICENSE`).

## What it does

| Host operation | NOWPayments API | Notes |
|---|---|---|
| Start a payment | `POST /v1/invoice` | Price in the configured fiat currency, the host's order number as `order_id`, the return address as success, cancel and partially paid address, and the panel's callback address as `ipn_callback_url`. The payer is redirected to the `invoice_url`; it must be an `https` address on exactly the invoice host of the current environment (`nowpayments.io` live, `sandbox.nowpayments.io` sandbox), or the payment is refused. The gateway order id is the order number. NOWPayments has no idempotency key for invoices, so a retried start creates another invoice for the same order; the payments of both report under the same order number. |
| Read the status | none for a settled order, `GET /v1/payment/{id}` for an open one | The status comes from the verified notifications kept in the plugin store. A payment that is not final yet (waiting, confirming, confirmed, sending, partially paid) is also asked about at NOWPayments by its payment id, so a later notification that never arrived does not strand it. A `404` that carries the `NOT_FOUND` code for that id is read as NOWPayments not knowing the payment (an assumption, see "Assumptions to verify in the sandbox"), and the order is declined; a `404` of any other shape is raised like any other refusal. A rate limit (`429`), a server error, a refused key and a transport failure are raised so the host asks again. An order that no notification has arrived for is pending: NOWPayments offers no lookup by order id or invoice id with the API key, so a lost first notification is recovered only by NOWPayments' recurrent notifications or by resending it from the dashboard. |
| Receive an IPN | none | See "IPN notifications" below. |
| Refund | not implemented | See "Refunds". |

Status mapping to the SDK:

| NOWPayments status | State |
|---|---|
| `finished` | **Paid**, with the payment id as transaction id and the invoiced amount and currency, which the host compares with the invoice. A finished payment whose amount or currency cannot be read, or whose amount is not a whole number of minor units (it is never rounded), stays pending. The raw status the host sees is the name of the status the plugin read (for example `PartiallyPaid`), and `Unknown` for a word it does not know. |
| `waiting`, `confirming`, `confirmed`, `sending` | Pending |
| `partially_paid` | Pending, **never paid**: the payer sent less than the price and only a person can settle that in the NOWPayments dashboard. The notification is logged as a warning that names the order and the payment, so the merchant gets a signal. |
| `refunded` after a `finished` payment | **Reversed**: the payment was paid and then taken back, so the host reverses it and reopens the invoice. The plugin keeps in the store that the payment had finished, because the refund report does not say so. |
| `failed` | Declined, with the reason `ProcessingError` |
| `expired`, `refunded` of a payment that never finished | Declined |
| anything else | Pending: an unknown status can never count as paid |

The raw status the host sees is the name of the status the plugin read, with two exceptions that are the plugin's own
words and not NOWPayments statuses: `awaiting-notification` for an order no notification has arrived for, and
`not-found` for a payment id NOWPayments does not know.

Minimum amount: with a fixed coin (`pay_currency`) the plugin asks `GET /v1/min-amount` before it creates the invoice and refuses an amount below the coin's smallest payment. Without a fixed coin the minimum depends on the coin the payer picks, so nothing is checked. If NOWPayments cannot answer, the invoice is created anyway.

Amounts: the host's minor units are converted into the decimal `price_amount`, and back, with `PluginMoney` of the SDK, which knows the ISO 4217 minor unit of each currency. The
payer pays in crypto, but the invoice, the paid amount the host checks and the numeric currency code are all in the fiat
currency.

## Test Connection

The plugin reports its own status, so the admin's Test Connection makes a real authenticated call
(`GET /v1/merchant/coins`) instead of a status query that needs no key. A rejected key or an outage is reported as
unavailable, a missing API key or an unreadable setting is unavailable without a call, and a working key without a saved
IPN secret is degraded. The message never carries a key or a vendor answer.

## Settings

Configured on the Integrations page after installing the plugin.

| Key | Type | Required | Meaning |
|---|---|---|---|
| `api_key` | secret | yes | API key of the NOWPayments account. Stored encrypted by the host and never logged. |
| `ipn_secret` | secret | yes | IPN secret key generated in the NOWPayments dashboard. Stored encrypted by the host and never logged. |
| `sandbox` | boolean, default `true` | no | On sends every call to the sandbox environment and moves no real coins. An empty value means sandbox; any value other than `true` or `false` is refused, so a typo cannot reach live coins. |
| `currency` | select (23 fiat currencies) | yes | The one fiat currency invoices are priced in. The host offers NOWPayments only for invoices in this currency. A currency this plugin does not offer makes it accept no currency, so the host does not offer it at all, and a payment is refused with a message that names the setting. |
| `fixed_rate` | boolean, default `false` | no | Sends `is_fixed_rate` with every invoice, so the amount of coins the payer owes is fixed when the invoice is created. Off sends nothing and leaves the choice to NOWPayments. A value other than `true` or `false` is refused. |
| `fee_paid_by_user` | boolean, default `false` | no | Sends `is_fee_paid_by_user`, so the network and conversion fees are added to what the payer owes and the merchant receives the full price. Off sends nothing. A value other than `true` or `false` is refused. |
| `accept_any_currency` | boolean, default `false` | no | On offers the gateway for an invoice in any of the 23 currencies and prices the NOWPayments invoice in the currency the host states (`PaymentInstruction.Currency`); off keeps the one `currency`. A value other than `true` offers the one currency only. Needs a host of 0.12.0 or later, which is the minimum host of this plugin. |
| `pay_currency` | text | no | Sends `pay_currency`, the one coin the payer may pay in, written as NOWPayments writes it (for example `btc` or `usdttrc20`; upper case is lowered). Empty lets the payer choose among the coins enabled in the account. A value that is not 2 to 20 letters or digits is refused; whether the coin is enabled is checked by NOWPayments when the invoice is created. |

Use sandbox keys while the switch is on and live keys with it off; NOWPayments issues separate accounts for each.

## IPN notifications

The plugin declares one callback route in `plugin.json` (`api.callbacks`, with the `endpoints` capability) and receives it
through `IPluginEndpoints`. Every invoice carries the callback address: the callback base the host states for the plugin
(`PaymentInstruction.CallbackBaseUrl`, an absolute `https` address) plus the route. A host that does not state it yet gets
an address built on the origin of the payer's return address (the panel API must then be served from the same origin as the
pages the payer returns to; a panel whose API lives on another origin cannot receive notifications). This fallback is
transitional and is removed once the host fills `CallbackBaseUrl` (host issue 1356):

```text
https://<your panel>/api/plugins/nowpayments/callback/webhook
```

In the NOWPayments dashboard generate an IPN secret key and paste it into the `ipn_secret` setting.

What the plugin does with a delivery:

- It rewrites the body into the text NOWPayments signs and computes the HMAC SHA-512 of that text with the IPN secret. The
  scheme is the one in NOWPayments' own Node, PHP and Python examples (the "Instant payment notifications (IPN)" section of
  its API documentation, https://documenter.getpostman.com/view/7907941/2s93JusNJt): the keys of every object are sorted at
  every depth and the JSON is written compactly, with numbers and strings written the way JavaScript's `JSON.stringify`
  writes them. Arrays stay arrays, as in the PHP and Python examples. The signature is compared in constant time, without
  regard to hex case, with the `x-nowpayments-sig` header (the header name is read without regard to case). A missing
  header, a body that is not JSON or holds a number outside the range of a double (such as `1e999`), and a mismatch are all
  refused with `400` as plain text, never with an exception. With no `ipn_secret` saved every delivery is answered `400`.
- A verified notification is kept in the plugin store under the order number. The newer report (by `updated_at`) wins, so a
  late notification never undoes a later one, and a finished payment is replaced only by a newer refund. A repeat of the
  same report changes nothing.
- A verified body the plugin cannot tie to an order (no numeric payment id, no usable order number, no update time) is
  answered `200` and dropped, so NOWPayments does not keep resending it.
- The SDK gives a callback no way to settle a payment, so the notification itself never decides a payment's state: the
  host's status poll reads what the verified notifications kept. A first or changed report also asks the host to read the
  order now (`IPluginHostPaymentApi.RequestOrderReadAsync`, by the order number), which only brings the read forward. A
  repeat, a full store and a bad signature ask for nothing, a host without the capability is not asked, and a failed
  request is logged without changing the answer.
- Each order keeps one small entry in the plugin store (the order number, the payment id, the status word, the amount and the
  time). The host's store holds at most 1000 keys and can expire a key, so every entry is written with the longest time to
  live the store allows, 30 days, and the key of an order frees its place after that. The entry answers the host's later
  polls and keeps a replayed older notification from reopening the payment while it lives. An order whose entry has expired
  reads as not reported, which the host never meets in practice because it has settled the order long before. The store
  therefore holds the orders of the last 30 days and not of the whole history. If it is full anyway, a genuine notification
  is answered `503` with the text `Try again later` and an error is logged, so NOWPayments sends it again, and by then an
  older entry has expired. A host without the expiring store keeps every entry for good and can fill up.

## Refunds

Crypto refunds are manual: the merchant sends the coins back from their wallet or the NOWPayments dashboard. The plugin does
not implement them. `RefundAsync` returns a task faulted with `NotSupportedException` and calls nothing, so the host can never record a refund
that did not happen. Refund the payer by hand, then record it in the panel.

The plugin does not implement `IPaymentCancelPlugin` either: NOWPayments has no call that cancels an invoice.

## Install

1. Download the signed ZIP of a release and check it against the `.sha256` file.
2. Add the public key of the release to the host: `PluginSigning__OperatorKeys__0__KeyId` and
   `PluginSigning__OperatorKeys__0__PublicKey` (the key id and public key are published with the release). A package signed
   with an unknown key is refused with `PLUGIN_SIGNATURE_KEY_UNKNOWN`.
3. In Hostpanel open Settings, Plugin Manager, Install Plugin and upload the ZIP. Restart from the banner.
4. Open Integrations, the NOWPayments card, enter the API key and the IPN secret, keep the sandbox switch on first, save and
   enable.

## Testing against the sandbox

Needs a NOWPayments sandbox account with an API key and an IPN secret. Keep `sandbox` on, create an invoice in the
configured currency, open the hosted page and pay it with the sandbox tools, return to the panel, and check that the invoice
is paid and the Gateway Transaction Log shows the payment id. Also pay less than the price and check that the invoice stays
unpaid.

## Development

```bash
dotnet restore Innovayse.Hostpanel.Plugins.NowPayments.sln
dotnet build Innovayse.Hostpanel.Plugins.NowPayments.sln -c Release
dotnet test Innovayse.Hostpanel.Plugins.NowPayments.sln -c Release
```

The tests run against a fake HTTP handler that answers canned NOWPayments JSON and a fake plugin store, so they need no
network and no credentials. They cover the request body and headers, the redirect, the status mapping, the signature check
against digests computed independently, JavaScript number and string formatting, the stored payments, configuration, the
layer rules, and that `plugin.json` reads as the SDK manifest, names the entry point and declares exactly the settings the
code reads.

Layout:

```
src/Innovayse.Hostpanel.Plugins.NowPayments/
  Domain/            currencies, status words, payment and invoice value types, enums
  Application/       NowPaymentsPaymentGateway (the entry point), status mapping, the payment ledger, Configuration/ (setting keys), Exceptions/, Interfaces/ (the ports: INowPaymentsApi and the IPN verifier and parser)
  Infrastructure/    NowPaymentsApiClient, request bodies, endpoints, Dtos/ (NOWPayments JSON), Configuration/, Webhooks/ (signature check and IPN parser)
  plugin.json        the manifest shipped in the package
  assets/icon.png    the plugin icon named by "icon" in plugin.json (the brand's official square app icon, PNG)
screenshots/         the cover and the screenshots the marketplace shows (WebP, at most 2 MiB each), shipped in the package
design/              the editable SVG source of every image (not packaged)
tests/Innovayse.Hostpanel.Plugins.NowPayments.Tests/   mirrors src/, plus Architecture/ and Support/
rules/               the house rules for this repository (start with rules/README.md)
.github/workflows/   ci.yml, release.yml
```

See `CONTRIBUTING.md` and `rules/`. In short: XML documentation on every type and member including private ones and tests,
braces on every block, one type per file, closed value sets are enums, and a secret is never logged or put in an exception
message.

## Signing and release

The package is signed with an Ed25519 key that belongs to Innovayse. The private key exists only as a secret of the
protected `release` environment of this repository; it is never in the repository, in a log or on a branch workflow. The
steps, the one-time setup and the marketplace configuration are the same as for every Innovayse Hostpanel plugin and are
written in `rules/plugin.md` and in the header of `.github/workflows/release.yml`. The plugin id `nowpayments` must exist
under the official publisher before the first upload.

## Assumptions to verify in the sandbox

The behaviour below follows NOWPayments' published API documentation and has been tested only against canned answers.
Confirm it with a sandbox account before going live:

- The IPN body carries `order_id`, `payment_id`, `payment_status`, `price_amount`, `price_currency` and `updated_at`, the
  order id echoing the one the invoice was created with.
- The signature is the HMAC SHA-512 of the key-sorted compact text described under "IPN notifications". Two details differ
  between NOWPayments' own examples: the Node example rebuilds an array as an object keyed by its indexes while the PHP and
  Python examples keep an array, and PHP and Python escape non-ASCII characters as `\uXXXX` by default while JavaScript
  writes them as they are. The plugin keeps arrays and writes non-ASCII as it is. **Release gate:** before the first
  release, capture a real IPN from the NOWPayments sandbox, with its `x-nowpayments-sig` header, and add it as a fixture
  test. No release is tagged until that fixture passes; if it does not, the text the sender signs differs in one of these two
  details and the plugin is changed to match it.
- `GET /v1/payment/{id}` answers with the same fields as an IPN body when called with the invoice's API key.
- `GET /v1/payment/{id}` answers `404` with `{"status":false,"statusCode":404,"code":"NOT_FOUND","message":"<text>"}`
  for a payment id NOWPayments does not know. NOWPayments' API documentation shows this body only for subscriptions and
  subscription plans and gives no `404` for the payment read, so the plugin takes it as the vendor's generic not found
  shape. A `404` of any other shape is treated as a refusal and raised, so a different answer from the sandbox leaves
  the host asking again and never declines a payment wrongly.
- The invoice response carries `invoice_url` on `nowpayments.io` (live) or `sandbox.nowpayments.io` (sandbox).
- `GET /v1/merchant/coins` answers `200` for a good API key and `401` or `403` for a bad one; the plugin's Test Connection
  depends on it.
- The notification address built from the return address is reachable by NOWPayments from the internet.
- `GET /v1/min-amount?currency_from=<coin>&currency_to=<coin>&fiat_equivalent=<fiat>` answers `fiat_equivalent` with the smallest payment of the coin in that fiat currency. The plugin reads only that field and ignores the answer when it cannot read it, so a different shape never blocks an invoice.
- A `refunded` report always follows the payer's money being returned, so a refund after `finished` is a reversal.
- `POST /v1/invoice` accepts `is_fixed_rate`, `is_fee_paid_by_user` and `pay_currency` as the vendor's API documentation lists them, and refuses a coin the merchant has not enabled with an error the plugin raises as a refusal.

## Brand assets

The NOWPayments name and logo belong to their owner. The plugin icon is the official square app icon of NOWPayments, as its website publishes it. The images in `screenshots/` and `design/` show the
official wordmark, unaltered in shape and colour and placed on a dark background with clear space around it, only to identify
the integration; this is not an endorsement. The wordmark comes from the official website, `https://nowpayments.io/images/logo/logo.svg`
(no separate brand kit page could be found).

## License

Proprietary, all rights reserved by Innovayse. See `LICENSE`.
