# MSG91 SMS setup (Growventur / LifeFit AI)

SMS is disabled by default. Email continues to work unchanged. MSG91 credentials stay on the API host only.

## Architecture

- Application uses `ISmsService` / `ITransactionalSmsPublisher` (provider-agnostic).
- Infrastructure sends via MSG91 Flow API: `POST {BaseUrl}/api/v5/flow`.
- Transactional SMS is queued on the existing outbox (`Sms.Send`), same pattern as email.
- OTP is **backend-owned**: code is generated and hashed in LifeFit AI, then delivered with an approved Flow template. MSG91 VerifyOTP is not used.
- Platform MSG91 account and sender identity are shared; tenants never see the AuthKey.
- Super Admin configures MSG91 on **Email and Delivery → SMS**. Settings persist in `app.SmsProviderConfigurations` with AuthKey encrypted via Data Protection (same pattern as SMTP). Environment variables remain a bootstrap fallback until a DB row exists.

## Environment variables

```env
Sms__Enabled=true
Sms__Provider=MSG91
Sms__DefaultCountryCode=91
Sms__AllowedCountryCodes=91
Sms__RequestTimeoutSeconds=15
Sms__MaxDeliveryAttempts=5
Sms__RetryBaseDelaySeconds=30

Sms__Msg91__Enabled=true
Sms__Msg91__BaseUrl=https://control.msg91.com
Sms__Msg91__AuthKey=YOUR_SECRET_AUTH_KEY
Sms__Msg91__SenderId=YOUR_APPROVED_SENDER_ID
Sms__Msg91__DltEntityId=YOUR_DLT_ENTITY_ID
Sms__Msg91__UseFlowApi=true
Sms__Msg91__WebhookAuthToken=OPTIONAL_SHARED_SECRET

Sms__Msg91__Templates__Otp=FLOW_TEMPLATE_ID
Sms__Msg91__Templates__PasswordReset=FLOW_TEMPLATE_ID
Sms__Msg91__Templates__MembershipActivated=FLOW_TEMPLATE_ID
Sms__Msg91__Templates__PaymentConfirmation=FLOW_TEMPLATE_ID
Sms__Msg91__Templates__MembershipExpiry=FLOW_TEMPLATE_ID
Sms__Msg91__Templates__AppointmentReminder=FLOW_TEMPLATE_ID
Sms__Msg91__Templates__Test=FLOW_TEMPLATE_ID
```

Restart the API after changing these values.

## Manual MSG91 / DLT steps

1. Create or open your MSG91 account and copy the AuthKey (server-side only).
2. Complete India DLT registration for your Principal Entity ID.
3. Register and approve a Sender ID / header.
4. Create DLT content templates for OTP, password reset, membership activated, payment confirmation, membership expiry (and appointment reminder if you use bookings).
5. In MSG91, create Flow / template IDs mapped to those DLT templates. Variable names in the backend default to `VAR1`… plus readable aliases (`MemberName`, `OTP`, etc.) — align Flow variables with what you register.
6. Paste Flow template IDs into the environment variables above.
7. Optional: configure MSG91 delivery reports to `POST /api/v1/sms/webhooks/msg91` and set `Sms__Msg91__WebhookAuthToken` to a shared secret sent as `Authorization` or `X-Msg91-Webhook-Token`.
8. Set `Sms__Enabled=true` and `Sms__Msg91__Enabled=true`.
9. As SuperAdmin, call `POST /api/v1/sms/configuration/test-sms` with a real Indian mobile number.
10. Confirm the message in MSG91 logs and `GET /api/v1/sms/delivery-logs`.

## Notification coverage

| Event | Email | SMS |
| --- | --- | --- |
| Password reset | Existing outbox email | Also queued when the user has a phone |
| Phone OTP / verification | N/A | Sync send via Flow template (`POST /sms/phone/otp/send`) |
| Membership activated | Unchanged (none previously) | Queued after membership create |
| Payment confirmation | Unchanged (none previously) | Queued when initial membership payment is recorded |
| Membership expiry | In-app / push via existing job | Queued alongside expiry notification |
| Appointment reminder | N/A | Template slot only — no booking feature wired yet |

## Security notes

- Never put AuthKey in mobile/web clients or source control.
- OTP values and full phone numbers are not written to routine logs (phones are masked).
- OTP send is rate-limited (5 challenges / 15 minutes per user).
- Marketing SMS is out of scope for this phase.
