# iOS release additions — backend and admin

Three additions for the iOS release: payment methods controlled from the admin panel, customer sign-in
with Google and Apple, and a panic button. Errors keep the usual shape (HTTP 400):

```json
{ "statusCode": 400, "errorMessage": "This payment method is not available right now. Please choose another one.", "additioanlData": "" }
```

## Payment methods

The names and the on/off switch of each `PaymentMethod` (Cash=0, PayPal=1) now come from
`VO_PaymentMethodSetting` instead of being hard-coded in the apps.

### Customer

`GET /api/customer/PaymentMethods` (anonymous) — enabled methods only, in the admin's order. `method` is
the value to send as `PaymentMethodId` when creating the order.

```json
[
  { "method": 0, "nameEn": "Cash", "nameAr": "نقداً" },
  { "method": 1, "nameEn": "E-wallet (PayPal)", "nameAr": "محفظة إلكترونية (PayPal)" }
]
```

`POST /api/customer/CustomerOrder` (create order) now refuses a method the admin switched off:
"This payment method is not available right now. Please choose another one." The existing rule
"Payment method not allowed. Cash payment is blocked for this customer." is unchanged and checked first.
Orders created from the admin panel are not checked (they are cash and may use any method).
`CompletePayPalPayment` is not checked either: it finishes an order that was already accepted.

### Admin (`Admin.PaymentMethods.View` / `.Edit`)

| Method | Path | Body | Returns |
|---|---|---|---|
| GET | `/api/admin/AdminPaymentMethod` | — | all methods, enabled or not |
| PUT | `/api/admin/AdminPaymentMethod/{method}` | `{ nameEn, nameAr, isEnabled, sortOrder }` | the saved method |

```json
{
  "method": 1, "code": "PayPal", "nameEn": "E-wallet (PayPal)", "nameAr": "محفظة إلكترونية (PayPal)",
  "isEnabled": true, "sortOrder": 2, "updatedAt": "2026-11-27T10:15:00", "updatedBy": "admin"
}
```

Both names are required (max 200), `sortOrder` ≥ 0. Switching off the last enabled method is refused:
"At least one payment method must stay enabled".

Admin page: **System → Payment methods** (`/main/payment-methods`): editable English and Arabic names,
order, an on/off switch and a Save button per row.

## Sign in with Google and Apple (customers only)

Uses ASP.NET Identity external logins (`VO_UserLogin`: `LoginProvider` = `Google` / `Apple`,
`ProviderKey` = the token's `sub`). The ID token is always checked on the server:

- **Google**: `GoogleJsonWebSignature.ValidateAsync` with audience = `ExternalAuth:Google:ClientIds`. Until
  the client IDs are filled in, Google sign-in answers "Google sign-in is not configured".
- **Apple**: signature against Apple's keys (`https://appleid.apple.com/auth/keys`, cached 12 h and
  reloaded when a new `kid` shows up), issuer `https://appleid.apple.com`, audience in
  `ExternalAuth:Apple:ClientIds` (default `["com.yallascoot.app"]`), expiry (5 min clock skew).

An existing account is matched only by the provider account itself or by an email the provider
vouches for (Google `email_verified`, the Apple token's email). The `email` / `fullName` the app sends are
never used to match an account; they only prefill the profile.

### `POST /api/auth/external-login` (anonymous)

```json
{ "provider": "Apple", "idToken": "eyJraWQiOi...", "fullName": "Sara Ali", "email": "sara@example.com" }
```

`provider` is `"Google"` or `"Apple"` (any case). `fullName` and `email` are optional; Apple sends them
only on the first sign-in, so the app passes them on.

1. The Google / Apple account is already linked → signed in.
2. Otherwise, a customer with the email the provider verified → the account is linked and signed in.
3. Otherwise → `requiresProfile: true`, no token.

Signed in (the normal customer login payload plus the three new fields):

```json
{
  "token": "eyJhbGciOi...", "refreshToken": "q8V...", "userId": 812, "userName": "201001234567",
  "roles": ["Customer"], "role": 1, "customerId": 455, "merchantId": null, "deliveryId": null,
  "employeeId": null, "personalImage": null, "cityId": 3, "cityName": "Hurghada",
  "subRoleId": null, "subRoleName": null, "subRoleNameAr": null, "isOwner": false, "permissions": [],
  "requiresProfile": false, "email": null, "fullName": null
}
```

New customer (token fields are empty; show the profile form prefilled with `email` / `fullName`):

```json
{
  "token": "", "refreshToken": "", "userId": 0, "userName": "", "roles": [], "role": 0,
  "customerId": null, "merchantId": null, "deliveryId": null, "employeeId": null,
  "personalImage": null, "cityId": null, "cityName": null, "subRoleId": null, "subRoleName": null,
  "subRoleNameAr": null, "isOwner": false, "permissions": [],
  "requiresProfile": true, "email": "sara@example.com", "fullName": "Sara Ali"
}
```

Refusals are the same as the password login: "User account is not active", "Customer profile not found"
(deleted), "Customer account is blocked. Please contact support.", "Not Verified" (deactivated by the
admin). Others: "Invalid Google token", "Invalid Apple token", "Provider must be 'Google' or 'Apple'",
"This email is used by another account. Please sign in with your mobile number and password." (the
verified email belongs to an admin / merchant / rider account, which is never linked).

### `POST /api/auth/external-register` (anonymous)

```json
{
  "provider": "Google", "idToken": "eyJhbGciOi...", "fullName": "Sara Ali",
  "mobileNumber": "+20 100 123 4567", "cityId": 3, "zoneId": 12,
  "email": "sara@example.com", "gender": "Female"
}
```

The token is checked again. The customer is created like `POST /api/auth/Register` creates a customer:
mobile number normalized to digits without "+" (`201001234567`) and unique, active city, zone in the
city's group, active immediately — but without a password, as an Individual, and with the Google / Apple
account linked. Returns the signed-in payload above (`requiresProfile: false`).

- `email`: the token's email wins; the body's email is used only when the token has none. One of them is
  required (Identity needs a unique email per user); Apple's private relay address is fine.
- `gender`: optional, `"Male"` / `"Female"`; stored as `"Unspecified"` when not sent.
- Already registered (same Google / Apple account, e.g. a retried call) → just signed in.
- Errors: "User with this mobile number already exists", "Customer with this mobile number already
  exists", "User with this email already exists", "Email is required", "Invalid or inactive city",
  "Zone must belong to the selected city group", "Full name is required".

These customers have no password: the password login answers "Invalid user name or password" for them.

### Account deletion

`DELETE /api/customer/Customer/DeleteAccount` now also removes the customer's Google / Apple links, so the
same Google / Apple account can sign up again as a new customer. The admin's hard delete of a customer
(`DeleteCustomerCommand`) removes them too.

## Panic button

### Customer (signed in)

`GET /api/customer/Panic/Settings`

```json
{ "emergencyPhone": "+20 122 000 0000" }
```

`emergencyPhone` is `""` until the admin sets it.

`POST /api/customer/Panic`

```json
{ "latitude": 27.2579, "longitude": 33.8116, "orderId": 1042 }
```

All fields are optional; latitude and longitude go together. `orderId` must be one of the customer's
orders ("Order not found" otherwise). Without it, the customer's current open order is used (the one
furthest along: has the vehicle > on the way > rider assigned > confirmed > ...), or none.

```json
{ "id": 17, "emergencyPhone": "+20 122 000 0000" }
```

The alert is saved and every admin gets a notification (stored in `VO_AdminNotification` and pushed live
on the admin SignalR hub as `NewAdminNotification`) with `notificationType: 10` (PanicAlert):

```
Title:   Panic alert
Message: Sara Ali (201001234567) pressed the panic button at 2026-11-27 14:05. Order #ORD-20261127-7KQ2ZD. Location: https://maps.google.com/?q=27.2579,33.8116
```

Blocked customers can still raise an alert.

### Admin (`Admin.PanicAlerts.View` / `.Edit`)

| Method | Path | Body | Returns |
|---|---|---|---|
| GET | `/api/admin/AdminPanicAlert?pageNumber=1&pageSize=20&status=` | — | paged alerts, open first, newest first; `status` 0 = Open, 1 = Resolved |
| GET | `/api/admin/AdminPanicAlert/OpenCount` | — | `int` |
| POST | `/api/admin/AdminPanicAlert/{id}/Resolve` | `{ "note": "Called the customer, all fine" }` | `true` |
| GET | `/api/admin/AdminPanicAlert/Settings` | — | `{ "emergencyPhone": "..." }` |
| PUT | `/api/admin/AdminPanicAlert/Settings` | `{ "emergencyPhone": "+20 122 000 0000" }` | `{ "emergencyPhone": "..." }` |

```json
{
  "items": [{
    "panicAlertId": 17, "customerId": 455, "customerName": "Sara Ali", "customerPhone": "201001234567",
    "orderId": 1042, "orderCode": "ORD-20261127-7KQ2ZD", "latitude": 27.2579, "longitude": 33.8116,
    "mapUrl": "https://maps.google.com/?q=27.2579,33.8116", "createdAt": "2026-11-27T14:05:12",
    "status": 0, "resolvedAt": null, "resolvedBy": null, "note": null
  }],
  "totalCount": 1, "pageNumber": 1, "pageSize": 20, "totalPages": 1, "hasPreviousPage": false, "hasNextPage": false
}
```

Resolving twice answers "This alert is already resolved". The note is optional (max 1000). The emergency
phone may hold digits, spaces, "+" and "-" (max 50); empty clears it.

Admin page: **System → Panic alerts** (`/main/panic-alerts`, «بلاغات الطوارئ»): the emergency phone at the
top, Open / Resolved filter, customer name and phone, order link, time, "Show on map" link, and Resolve
with a note. The menu item shows the number of open alerts (refreshed on every live panic notification
and every minute); clicking a panic notification in the header opens this page.

## New tables (migration `20261126220309_IosReleaseAdditions`)

| Table | Columns | Seed |
|---|---|---|
| `VO_PaymentMethodSetting` | `PaymentMethodSettingId` PK, `Method` int (unique), `NameEn`, `NameAr` nvarchar(200), `IsEnabled` bit, `SortOrder` int, `UpdatedAt` datetime2, `UpdatedBy` nvarchar(256) | Cash "Cash" / «نقداً» order 1, PayPal "E-wallet (PayPal)" / «محفظة إلكترونية (PayPal)» order 2, both enabled |
| `VO_AppSetting` | `Key` nvarchar(100) PK, `Value` nvarchar(2000), `UpdatedAt`, `UpdatedBy` | `EmergencyPhone` = `''` |
| `VO_PanicAlert` | `PanicAlertId` PK, `CustomerId` FK (cascade), `OrderId` FK nullable (set null), `Latitude` / `Longitude` float null, `CreatedAt`, `Status` int (0 Open, 1 Resolved), `ResolvedAt`, `ResolvedBy` nvarchar(256), `Note` nvarchar(1000) | — |

The migration only creates these three tables, their indexes and the seed rows (each seed guarded by
`IF NOT EXISTS`). Google / Apple links use the existing `VO_UserLogin` table.

New permissions (synced into `VO_Permission` by the startup seeder; the full-access Admin role has them
automatically, other admin roles get them from the Roles page): `Admin.PaymentMethods.View`,
`Admin.PaymentMethods.Edit`, `Admin.PanicAlerts.View`, `Admin.PanicAlerts.Edit`.

## Configuration

```json
"ExternalAuth": {
  "Google": { "ClientIds": [] },
  "Apple":  { "ClientIds": [ "com.yallascoot.app" ] }
}
```

- `ExternalAuth:Google:ClientIds` — every OAuth client ID the apps use (iOS, Android, web). Empty means
  Google sign-in is refused.
- `ExternalAuth:Apple:ClientIds` — the iOS bundle id, plus the Services ID if Apple sign-in is ever used
  from the web or Android.

The server needs outbound HTTPS to `appleid.apple.com` and `www.googleapis.com` (key downloads).

## Deploy notes

1. Back up the database.
2. Deploy the API: `Domain.dll`, `Application.dll`, `Infrastructure.dll`, `Volt.Server.dll`,
   `Volt.Server.deps.json` (Google.Apis.Auth is now a direct reference; same version 1.67.0 that
   FirebaseAdmin already shipped), and the admin build in `wwwroot`.
3. Add the `ExternalAuth` section to the server's `appsettings.json` (merge it; do not overwrite the file,
   it holds the connection string and the other secrets) and fill in the Google client IDs.
4. The migration runs on startup (`Database.Migrate()` in `Program.cs`). To run it by hand instead:
   `dotnet ef database update --project Infrastructure --startup-project Volt.Server`.
5. Check: `GET /api/customer/PaymentMethods` lists Cash and PayPal; the admin menu shows Payment methods
   and Panic alerts; set the emergency phone.
