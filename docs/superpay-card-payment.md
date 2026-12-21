# Card payment with SuperPay (replaces PayPal)

PayPal is removed. Payment method **1 is now `Card`**: the customer pays on SuperPay's hosted checkout
(card + 3-D Secure). Old PayPal orders keep method 1 and show as card. The refund entity/table
(`RefundablePaypalAmount` / its table) keeps its old name; only labels changed.

## Settings (admin → Payment methods → SuperPay)
Stored in `VO_AppSetting` (`SuperPay.MerchantCode`, `.ApiKey`, `.SecureHashKey`, `.BaseUrl`, `.PaymentMode`).
Values come from the SuperPay merchant portal → Developers tab. The app offers Card only when merchant
code, API key and Secure Hash Key are all set. Migration `20261221180000_PaymentMethodPayPalToCard` (data
only) renames the method-1 row and pre-fills the test merchant code `Yalla_Scoot_TST`.

## Flow
1. `POST api/customer/CustomerOrder` with `paymentMethodId = 1` (+ optional `language`: ar/en) → the order
   is created as before, `OrderPayment` stays **Pending**, and the response carries `paymentUrl` and
   `paymentReturnUrl` (`payPalApproveLink` repeats `paymentUrl` for store builds ≤ 7).
2. `paymentUrl` = `https://merchant.super-pay.com/sp/pay/{base64url(JSON)}` ("URL integration"). JSON:
   merchant {code, apiKey}, order {merchantOrderId, amount, currency EGP}, signature, redirectionURL,
   callbackConfig, merchantLanguage, defaultPaymentMode.
   - `merchantOrderId` = `{OrderCode}_{unix seconds}` (unique per attempt, as SuperPay requires).
   - `signature` = HMAC-SHA256(SecureHashKey, merchantOrderId + amount with 2 decimals + "EGP"), hex.
3. SuperPay calls the whitelisted webhook `https://yallascoot.com/api/payments/webhook` (POST or GET):
   `callbackConfig` sends it as the success, failure and refund callback URL with `?result=success|failure|refund`,
   and the same URL goes in the portal's Integration Hub → Callbacks Configuration
   (`PaymentsController` → `HandleSuperPayWebhookCommand`; query-string fields are read too, and `result` is
   only used when SuperPay sends no status). A payment is marked **Paid** only when the body's
   signature verifies with the Secure Hash Key; then the cancellation debt, treasury record and company
   ledger are posted once (`CardPaymentCompletion`). A failure marks the payment Failed (customer can retry).
   Paid after a cancel → refund record for the admin. The last webhook body + outcome is shown on the admin page.
4. SuperPay sends the customer to `GET /api/payments/superpay/return?orderId=…`; the app's webview closes
   there and polls `GET api/customer/CustomerOrder/{id}/PaymentStatus`.
5. Retry / pay later: `POST api/customer/CustomerOrder/{id}/CardPayment?language=ar` → a new `paymentUrl`.
   The app shows "Pay now" on an unpaid card order.

## Open (needs the SuperPay portal / support)
- **Webhook body and signature format are not in the portal either** (Integration Hub only documents the
  request and its signature, 2026-12-21). `SuperPayWebhookPayload` reads common field names
  (merchantOrderId, status, amount, transactionId/paymentgwOrderId, signature) from JSON or form bodies and
  accepts a signature over the raw body or over merchantOrderId+amount+currency(+status). Confirm against the
  portal's Developers tab and adjust `IsSignedBy` / field names if needed.
- Callbacks must be switched on in the portal: Integration Hub → Callbacks Configuration → channel WEBSITE →
  Success, Failure and Refund callbacks enabled, each with the webhook URL (SuperPay's note).
- Refunds are done by hand in the SuperPay portal; the admin then marks the order refunded.
