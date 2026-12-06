# GrowFit Google Play Billing — Phase 3 mobile checkout

Android-only checkout for GrowFit personal plans using `expo-iap@6.7.2` and the Phase 2 ASP.NET Core verification APIs.

## Runtime requirement

**Do not use Expo Go.** `expo-iap` needs the native `ExpoIap` module, which only exists in a custom development/release build.

```powershell
cd mobile
npm run android
```

That runs `expo run:android`, compiles the `android/` project (including the `expo-iap` config plugin), installs GrowFit on the device/emulator, and starts Metro against that binary.

If you already have a development build installed, start Metro with:

```powershell
npx expo start --dev-client
```

Then open the **GrowFit** app (not Expo Go).

Symptoms of Expo Go: `Cannot find native module 'ExpoIap'` and Expo Notifications warnings about Expo Go limits.

## Flow

1. User selects an eligible personal plan.
2. App confirms billing is connected and the Google Play product/offer is available.
3. App calls `POST /api/v1/mobile/billing/google-play/intent`.
4. App launches Google Play with `requestPurchase` (`in-app` or `subs` + matched `offerToken`).
5. `purchaseUpdatedListener` (single app-level listener) receives the purchase.
6. App calls `POST /api/v1/mobile/billing/google-play/verify` with the stored `purchaseIntentId`.
7. Backend verifies with Google, activates entitlement, and enqueues Hangfire acknowledge/consume.
8. App refreshes personal plans / features and shows success only after backend confirmation.

## Acknowledgement strategy

**Backend owns acknowledge/consume** via Hangfire after successful verification.

The mobile app does **not** call Expo IAP `finishTransaction` on Android. That API maps to `acknowledgePurchaseAndroid` / `consumePurchaseAndroid` and would race the Hangfire job.

Pending purchases are verified, kept in local workflow state, and never acknowledged by the client.

## Restore

`POST /api/v1/mobile/billing/google-play/restore` reconciles a device purchase token with the authenticated member:

- Existing purchase for the same member → return current entitlement status (no new intent). Re-queues acknowledgement when still pending/failed.
- Token owned by another member → `billing.token_claimed`.
- Unknown token → **probe Google Play first** (configured package name; product id from Google’s response, not the client). Check purchase state and `obfuscatedExternalAccountId`. Create a **restore intent** bound to the token hash (may fulfill inactive-but-fulfillable plans). Then run the normal verify path.
- `SUBSCRIPTION_STATE_CANCELED` retains access until verified `expiryTime` (same as Active / In Grace). Pending, on-hold, paused, expired, and pending-purchase-canceled do not grant access.
- Checkout attaches `obfuscatedAccountId` = user id (`Guid` “N” format). Verify rejects account mismatches when Google returns a bound account id.
- Unknown historical tokens **without** a Google obfuscated account id are rejected (`billing.restore_ownership_unproven`) instead of auto-assigning ownership. Existing same-member purchase records remain restorable.

## Resume reconciliation

On app foreground (authenticated):

1. Ensure billing is connected.
2. Query Google Play available purchases.
3. Match open local workflows / restore orphans.
4. Verify through the backend.
5. Refresh entitlements only after successful verification.

## Acknowledgement (Hangfire)

- Consumables → `consume`; non-consumables / subscriptions → `acknowledge`.
- Pending verification states are never acknowledged.
- Already-finalized Google purchases are treated as success.
- Failures keep `AcknowledgementState=Pending` through retries (`AutomaticRetry`, 8 attempts). Only the final attempt marks `Failed`.
- UI treats `AcknowledgementPending` as access granted but not fully processed.

## Manual Google Play testing checklist

Use an internal/closed testing track and license tester accounts. Do **not** use Expo Go.

1. Successful one-time purchase
2. Successful monthly subscription
3. Successful yearly subscription
4. Pending purchase (slow test card) → pending UI, no entitlement
5. Cancelled checkout → return to catalogue without payment failure
6. Force-stop during Google Play sheet → reopen and reconcile
7. Kill app after payment before verify completes → reopen, reconcile, entitlement activates
8. Disable network after payment → retryable workflow + Restore purchases
9. Existing subscription detected on another device / reinstall → Restore
10. Cancel auto-renewal in Play subscription center → access remains until backend expiry
11. Duplicate purchase callbacks → idempotent verify
12. Account switch mid-checkout → other member cannot claim the token

## Remaining Play Console setup

- Activate one-time products and subscription base plans used by Growventur plan mappings
- Link license tester Google accounts
- Publish an internal testing build that includes Billing Library 9.x / expo-iap native code
- Confirm package name `com.growventur.growfit` matches Play Console and service-account access

Live Google Play purchases are **not** claimed as verified by automated CI in this phase.
