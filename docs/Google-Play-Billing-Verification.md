# GrowFit Google Play billing verification (Phase 2)

Server-side purchase verification for `com.growventur.growfit`. Mobile checkout is implemented in Phase 3 — see `docs/Google-Play-Billing-Mobile-Checkout.md`.

## Endpoints

### Create purchase intent

`POST /api/v1/mobile/billing/google-play/intent`

```json
{ "planId": "GUID" }
```

Requires an authenticated personal member. The plan must be Active, published to GrowFit, and mapped to a Google Play product. Returns `purchaseIntentId`, product id, purchase type, and expiry.

Mobile must obtain an intent **before** launching Google Play checkout.

### Verify purchase

`POST /api/v1/mobile/billing/google-play/verify`

```json
{
  "purchaseIntentId": "GUID",
  "productId": "growfit_pro",
  "purchaseToken": "GOOGLE_PURCHASE_TOKEN"
}
```

Verification binds the Google token to the server-created intent: same member, same product, unclaimed intent, and a plan that was eligible when the intent was created. Inactive plans can still fulfill a genuine purchase for such an intent. New intents cannot be created against inactive plans.

### Restore / reconcile purchase

`POST /api/v1/mobile/billing/google-play/restore`

```json
{
  "productId": "growfit_pro",
  "purchaseToken": "GOOGLE_PURCHASE_TOKEN"
}
```

Returns the same payload shape as verify. Google Play is authoritative for product id, purchase state, and obfuscated account binding (package name comes from server config). Reuses an existing member purchase when present. Otherwise creates a **restore** intent bound to the token hash — fulfillable inactive plans are allowed for historical restore, while new checkout intents still require an active published plan. Verify rejects restore intents whose bound token hash does not match.

## Configuration

```json
"DataProtection": {
  "KeysPath": "<shared-persistent-path>",
  "CertificatePath": "<optional-pfx-path>",
  "CertificatePassword": "",
  "CertificateThumbprint": ""
},
"GooglePlay": {
  "PackageName": "com.growventur.growfit",
  "ServiceAccountCredentialPath": "<secure-path-to-service-account.json>",
  "VerificationEnabled": false,
  "AcknowledgementEnabled": false,
  "TokenHashKey": "<base64-hmac-key>",
  "TokenHashKeyVersion": 1,
  "TokenHashKeys": [
    { "Version": 1, "Key": "<base64-hmac-key>" }
  ],
  "PurchaseIntentLifetimeMinutes": 60,
  "PurchaseIntentPendingExtensionHours": 168,
  "PurchaseIntentCreatedGraceHours": 72
}
```

## Data Protection durability

- Application name is always `LifeFitAI`.
- Key ring is persisted to `DataProtection:KeysPath`, or `/var/lifefit/dataprotection` in production, or `.dataprotection-keys` under the content root in development.
- Multiple instances must share the same keys path.
- Prefer encrypting the key ring with `CertificatePath` / `CertificateThumbprint`.
- On Windows development, DPAPI protects keys when no certificate is configured.
- Do not delete existing key files. Restrict directory ACLs to the API service identity.

## HMAC rotation

- New hashes use the highest configured `TokenHashKeys` version (or `TokenHashKey` + `TokenHashKeyVersion`).
- Lookup tries every configured version so historical rows remain searchable.
- `PurchaseTokenHashVersion` records which key created the hash.
- Do not rewrite existing hashes without an explicit reindex migration.

## Purchase completion timestamp

For verified one-time `PURCHASED` results, GrowFit requires Google `purchaseCompletionTime`.

- Present → `PurchaseTimestampSource = GoogleCompletionTime`; validity uses that timestamp + `ValidityDays`.
- Missing → reconciliation failure (`billing.reconciliation_failed`); verification time is **not** used as a silent purchase time.

## Pending payments

When Google reports pending, the intent moves to `PendingPayment` and its expiry is extended (`PurchaseIntentPendingExtensionHours`). Later verification reuses the pending purchase row and completes fulfillment when Google reports purchased.

## Migrations

| Changeset | Purpose |
| --- | --- |
| LF-0102 | Purchase / transaction tables |
| LF-0103 | `IsConsumable`, encrypted token width |
| LF-0104 | Purchase intents, hash version, timestamp source |

## Error codes

| Code | Meaning |
| --- | --- |
| `billing.plan_ineligible` | Plan not eligible for a new intent |
| `billing.intent_missing` | Unknown intent |
| `billing.intent_forbidden` | Intent belongs to another member |
| `billing.intent_expired` | Intent no longer usable |
| `billing.intent_claimed` | Intent already fulfilled |
| `billing.intent_product_mismatch` | Request product ≠ intent product |
| `billing.purchase_pending` | Google pending; intent kept open |
| `billing.reconciliation_failed` | State/expiry/completion time unsafe |
| `billing.token_claimed` | Token owned by another member |
