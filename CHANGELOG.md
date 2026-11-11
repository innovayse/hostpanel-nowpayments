# Changelog

All notable changes to this plugin are documented here. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and the plugin follows
[Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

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
