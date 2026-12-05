# SportManagement – Front-end

React 18 + Vite + TypeScript + Tailwind CSS. The screens are built from the Google Stitch export
(design tokens in `tailwind.config.js` come from `sportmanagement_design_system.md`).

### Design system (Stitch redesign)

- Colors: pitch green `#0D5C3A`, background `#F3F1EA`, ink `#15181D`, lime `#D6FF3D` (one main CTA per screen,
  unread badges, active sidebar bar) and clay `#D9531E` (Recovery required, Maintenance, warnings).
- Fonts: Barlow Condensed (uppercase titles, prices, times), Be Vietnam Pro (body), JetBrains Mono (codes).
- 6px corners, 1px borders, no shadows.
- Status chips (`StatusChips.tsx`) are an 8px dot with dark text; only Pending and Recovery required are filled.
- Shared pieces: `PitchBand` (Home header), scoreboard slot grid (field detail), `Ticket` with tear line and QR
  stub (booking created, payment result, booking detail), scoreboard stat strip and dark sidebar (Owner/Admin).

## Run

1. Start the API with the `http` launch profile (http://localhost:5235), for example:

   ```powershell
   dotnet run --project SportManagement --launch-profile http
   ```

2. Start the front-end:

   ```powershell
   cd Front-end
   npm install
   npm run dev
   ```

3. Open http://localhost:5173.

The backend has no CORS policy yet, so the Vite dev server proxies `/api` and `/hubs` to the API.
Set `VITE_API_TARGET` to use another API address.

## Screens built

### Stitch batch: Player – find and view fields

| Route | Stitch screen | APIs |
|---|---|---|
| `/` | player_home_find_a_center | `GET /api/sport-centers`, `GET /api/fields?sportCenterId=`, favorites |
| `/centers/:id` | sport_center_detail | `GET /api/sport-centers/{id}`, `GET /api/sport-centers/{id}/availability`, `GET /api/reviews` |
| `/fields/:id` | field_detail | `GET /api/fields/{id}`, `GET /api/fields/{id}/availability` |
| `/centers/:id/reviews` | center_reviews | `GET /api/reviews`, `GET /api/reviews/summary/{id}` |
| `/favorites` | favorites | `GET/POST/DELETE /api/favorites` |

### Stitch batch: Auth and account (Prompt 1)

| Route | Stitch screen | APIs |
|---|---|---|
| `/sign-up` | sign_up | `POST /api/auth/register`, `GET /api/users/email-available`, `GET /api/users/phone-available`, then `POST /api/auth/login` for Players |
| `/awaiting-approval` | awaiting_approval_owner | none (details kept from Sign up / Sign in in `sessionStorage`) |
| `/forgot-password` | forgot_password | `POST /api/auth/forgot-password`, `POST /api/auth/verify-passcode`, `POST /api/auth/reset-password` |
| `/account` | my_profile | `GET /api/users/me`, `PUT /api/users/me` |
| `/account/change-password` | change_password | `POST /api/auth/change-password` |
| `/notifications` + bell dropdown in the top bar | notifications | `GET /api/notifications`, `GET /api/notifications/unread-count`, `POST /api/notifications/{id}/read`, `POST /api/notifications/read-all` |
| `/sign-in` | (no Stitch design yet; uses the sign_up layout) | `POST /api/auth/login`; Sign out calls `POST /api/auth/logout` |

Behaviour notes:
- A Player is signed in right after Sign up. An Owner is sent to Awaiting approval, and so is a Pending
  owner who tries to sign in (the API answers 401 "Your account is awaiting admin approval.").
- Password rules match the backend `PasswordPolicy`: 8–128 characters with a letter and a digit.
- The reset code countdown is 10 minutes, the same as `AuthService.ResetCodeMinutes`.
- Opening a notification marks it as read. It does not navigate yet, because the booking and recovery
  screens are not built.

### Stitch batch: Booking and payment (Prompt 3)

| Route | Stitch screen | APIs |
|---|---|---|
| `/fields/:id` → Continue booking | (field_detail) | `POST /api/hold-slots` |
| `/booking/hold/:holdId` | hold_slots_add_services | `GET /api/hold-slots/mine`, `GET /api/services`, `GET /api/time-slots`, `POST /api/bookings`, `DELETE /api/hold-slots/{id}` |
| `/holds` | my_holds | `GET /api/hold-slots/mine`, `DELETE /api/hold-slots/{id}` |
| `/bookings/:id/created` | booking_created_awaiting_payment | `GET /api/bookings/{id}` |
| `/bookings/:id/pay` | payment | `POST /api/payments` (then a full-page redirect to `paymentUrl`) |
| `/payment/result` | payment_result | `GET /api/payments/vnpay/return?vnp_…`, `GET /api/payments/{id}` |

Behaviour notes:
- Add-on quantities are sent as repeated ids in `serviceIds` (2× water = the water id twice), which is how
  `BookingService` counts units. The total on the hold screen is an estimate; the server total is shown after
  Confirm booking.
- The booking reference `#SM-XXXXXXXX` is the first 8 characters of the booking id (the API has no short code).
- The Stitch design shows a 15-minute payment deadline. The backend keeps an unpaid booking Pending until its
  first slot starts (each VNPay link is valid 15 minutes), so the screen shows "Pay before <first slot start>".
- "My active holds" is linked from the Account screen.

#### Running the VNPay mock with the front-end

The mock gateway (`PaymentGateway:Provider = Mock`, Development only) redirects to the URLs in
`appsettings.json`, which point to `https://localhost:7005`. To pay from the front-end, start the API with:

```powershell
dotnet run --project SportManagement --launch-profile http -- --PaymentGateway:PayUrl=http://localhost:5173/mock-vnpay/pay --PaymentGateway:ReturnUrl=http://localhost:5173/payment/result --PaymentGateway:IpnUrl=http://localhost:5235/api/payments/vnpay/ipn --PaymentGateway:MerchantApiUrl=http://localhost:5235/mock-vnpay/merchant-api
```

The Vite dev server proxies `/mock-vnpay` to the API, so the mock page and its form work on port 5173.
The mock page follows the Stitch "VNPay sandbox" design: a ticket with the order, a countdown to the 15-minute
link expiry (GMT+7), a success button and failure outcomes (24 cancelled, 51 insufficient funds, 11 timeout).

### Stitch batch: Bookings management (Prompt 4)

| Route | Stitch screen | APIs |
|---|---|---|
| `/bookings` | my_bookings | `GET /api/bookings/mine` (all pages), `GET /api/bookings/{id}` for the cards on screen |
| `/bookings/:id` | booking_detail | `GET /api/bookings/{id}`, `GET /api/refunds/by-booking/{id}` |
| `/bookings/:id/edit` | edit_booking_pending | `GET /api/fields?sportCenterId=`, `GET /api/fields/{id}/availability`, `PUT /api/bookings/{id}` |
| `/bookings/:id/cancel` | cancel_booking | `GET /api/bookings/{id}/cancellation-eligibility`, `POST /api/bookings/{id}/cancel` |
| `/bookings/:id/review` | write_a_review | `GET /api/reviews?sportCenterId=` (to find the review of this booking), `POST/PUT/DELETE /api/reviews` |
| `/refunds` | refund_history | `GET /api/refunds/mine` |
| `/transactions` | transaction_history | `GET /api/payments/history` |

Behaviour notes:
- Tabs: Upcoming = Confirmed + Recovery required, Pending, Completed = Completed + No-show,
  Cancelled = Cancelled + Expired. The API has no status filter, so all bookings are loaded and filtered here.
- Booking detail actions: Pending → Pay now, Edit, Cancel; Confirmed → Cancel; Completed → Write a review.
- The check-in code is shown as text only. The Stitch design has a QR code, but there is no QR library yet.
- The Recovery required banner links to the recovery offer (found through the recovery notification).
- The refund policy lines on the cancel screen copy `RefundPolicy:PlayerCancellationTiers`; the refund amount itself
  comes from the eligibility API.
- When any call returns 401 (expired access token), the app signs the user out instead of showing errors.

All Player tabs are now built.

### Stitch batch: Booking recovery (Prompt 5)

| Route | Stitch screen | APIs |
|---|---|---|
| `/recoveries/:id` | replacement_options_recovery | `GET /api/recoveries/{id}/options?maxPrice&preferredSportCenterId&maxResults`, notifications (see below) |
| `/recoveries/:id/options/:optionId` | confirm_replacement_option (confirm / success / unavailable) | `POST /api/recoveries/{id}/accept` |
| `/recoveries/:id/reject` | reject_recovery_options | `POST /api/recoveries/{id}/reject` |
| (any of the above) | recovery_offer_closed | shown when the API answers "The recovery offer has expired or is no longer available." or 404 |

Behaviour notes:
- Opening a notification now goes to its recovery offer (when it has `recoveryId`) or its booking (`bookingId`).
- The options response has no booking id and no owner reason, so the screens take both from the player's
  recovery notification (the newest 250 notifications are searched).
- `accept` answers 200 with `isSuccess: false` when the option's slots were just taken; that shows the
  "no longer available" state.
- "Please choose before" is the recovery `ExpiresAt` (the first slot start, server local time).
- "Same center" sends the original field's center as `preferredSportCenterId`; options never cost more than the
  original field price, so cheaper options show the refunded difference.

### Stitch batch: Owner Portal (Prompt 6)

Owner screens live under `/owner` with their own sidebar layout (drawer on small screens). Signing in as an owner
goes to `/owner`; players see "Owners only".

| Route | Stitch screen | APIs |
|---|---|---|
| `/owner` | owner_overview | `GET /api/sport-centers/mine`, `GET /api/fields/mine`, `GET /api/bookings/owner`, `GET /api/refunds/pending`, notifications |
| `/owner/centers` | owner_my_centers | `GET /api/sport-centers/mine` |
| `/owner/centers/:id` | owner_center_detail | `GET /api/sport-centers/mine/{id}`, image add/remove, `DELETE /api/sport-centers/{id}`, `GET /api/fields/mine`, center services (`GET /api/services/mine`, `POST` / `PUT` / `DELETE /api/services`, activate, deactivate) |
| `/owner/centers/new`, `/owner/centers/:id/edit` | owner_create_edit_center | `POST` / `PUT /api/sport-centers` |
| `/owner/fields?center=` | owner_field_management | `GET /api/fields/mine`, `POST` / `PUT` / `DELETE /api/fields`, reactivate |
| `/owner/fields/:id/close` | owner_close_field | `POST /api/fields/{id}/close` |
| `/owner/fields/:id/services` | (new) services a field offers (tick only) | `GET /api/services/mine`, `PUT /api/fields/{id}/services` |
| `/owner/bookings?center&field&date&status&booking` | owner_booking_management | `GET /api/bookings/owner`, confirm, reject, check-in, complete, no-show, owner-cancel, `POST /api/recoveries` |
| `/owner/check-in` | owner_quick_check_in | `GET /api/bookings/owner/by-code/{code}`, check-in |
| `/owner/refunds?tab=failed` | owner_pending_refunds | `GET /api/refunds/pending`, `GET /api/refunds/failed`, approve, reject, retry |
| `/owner/reviews?center=` | owner_center_reviews | `GET /api/reviews` (owner filter), rating summary |
| `/owner/notifications`, `/owner/account` | (reused player screens) | notifications open `/owner/bookings?booking=` |

New read-only backend endpoints (Owner role) added for this batch:
- `GET /api/bookings/owner`: paged bookings of the owner's centers, filtered by center, field, date and status,
  with player name/phone, field/center names and slots (no check-in code).
- `GET /api/bookings/owner/by-code/{code}`: finds a booking by check-in code (spaces and case ignored).
- `GET /api/refunds/failed`: failed refunds of the owner's centers; refund rows now include `status` and `gatewayResponseCode`.

Behaviour notes:
- Check-in only verifies the code; nothing is stored, so a booking can be "checked in" again.
- Closing a field creates recoveries, but the bookings stay `Confirmed`; `RecoveryRequired` is not used.
- Deleting a field or center is a soft delete to `Inactive` and is blocked while upcoming confirmed bookings exist;
  the blocked field delete offers "Close field instead".
- Field types are limited to the sports in `lib/sports.ts` (Football, Badminton, Tennis, Pickleball).
- Approve and Retry call the gateway at once; if it refuses, the refund is `Failed` and the page says so.
- The mock VNPay keeps transactions in memory, so after an API restart refunds of older payments fail with code 91.

### Stitch batch: Admin Console

Admin screens live under `/admin` and reuse the Owner sidebar layout (`AdminLayout` in `OwnerLayout.tsx`).
Signing in as an admin goes to `/admin`; the player avatar menu shows "Admin Console" for admins.

| Route | Stitch screen | APIs |
|---|---|---|
| `/admin?role&status&q` | admin_user_management | `GET /api/users`, `PUT /api/users/{id}/status` (approve / reject owners) |
| `/admin/users/:id` | admin_user_detail | `GET /api/users/{id}`, `PUT /api/users/{id}/status` with reason, `DELETE /api/users/{id}`, centers by `ownerId` |
| `/admin/centers?center=` | admin_sport_centers | `GET /api/sport-centers/admin` (all statuses), owner names from `GET /api/users/{id}` |
| `/admin/centers/:id/suspend` | admin_suspend_center | `GET /api/sport-centers/admin/{id}`, `POST .../suspend` (returns cancelled count), `POST .../reactivate`, `GET /api/bookings/admin` for the impact |
| `/admin/services` | admin_service_catalog (read-only) | `GET /api/services/admin` |
| `/admin/bookings?status&date` | admin_all_bookings | `GET /api/bookings/admin` |
| `/admin/reviews` | admin_review_moderation | `GET /api/reviews` (no center = all), `DELETE /api/reviews/{id}` |
| `/admin/notifications`, `/admin/account` | (reused screens) | notifications open `/admin/bookings` |

Backend changes for this batch:
- `GET /api/bookings/admin` (Admin role): the same paged rows and filters as `GET /api/bookings/owner`, across all centers.
- Sport center responses include `ownerId`.

Notes:
- The suspend API has no reason field, so the screen does not ask for one.
- Services are managed by owners (see "Center services" below); the Admin catalog only lists them.

### Center services (field ↔ service)

- Each service belongs to one sport center; two centers each have their own "Nước suối" with its own id and price.
- A service is offered on many fields of its center and a field offers many services (`FieldServices`).
- Owners manage services on the center screen (My Centers → Manage → Services): add, edit, activate/deactivate and
  delete, and tick the fields that offer each service. Editing a service changes it on every field that offers it;
  prices already in bookings keep their snapshot.
- A field screen (Field Management → field name or "Services") only ticks which of the center's services that field
  offers, and links back to the center screen to add or edit services.
- Players booking a field only see that field's Active services (`GET /api/fields/{id}/services`). The API rejects
  other services when a booking is created, and when a Pending booking moves to a field that does not offer them.
- Deleting a service already used in bookings deactivates it instead.
- Schema change: run `Database/2026-12-05_center_services.sql` (see the root README).

### Center location (province → ward)

- The center form asks for Province / City, then Ward / Commune (only that province's wards, from
  `GET /api/provinces` and `GET /api/provinces/{code}/wards`), then the street address. Changing the province clears the ward.
- The API receives only `wardCode` and derives the province, so ward and province always match. Responses carry
  `wardName`, `provinceName` and `fullAddress` ("street, ward, province"), which the center screens show.
- Smart Booking Recovery searches ring by ring: same center, then the same ward, then the same province, and stops once
  it has 5 options; a booking with add-on services stays in its center. Options are listed in that ring order and show
  the center's full address.
- Schema change: run the three `Database/2026-12-06_admin_units_*` / `center_ward` scripts (see the root README).

## Project structure

```
src/
  api/          fetch client (JWT, ProblemDetails errors), endpoint functions, response types
  auth/         AuthContext (access token in localStorage)
  components/   PlayerLayout (top bar + bottom tabs), ContextHeader, cards, pagination, states
  lib/          formatting (300,000 ₫, dd/MM/yyyy, 18:00 – 19:00), sports, useFavorites
  pages/        one file per screen
```

## Notes for the backend

- `GET /api/sport-centers` returns no price and no sport types, so the Home screen loads each center's
  fields to show "From … / slot" and to filter by sport (one extra request per center on the page).
  Adding `minPricePerSlot` and `fieldTypes` to the list response would remove these requests.
- The sport filter works on the current page only, because the center search API filters by keyword only.
- Add a CORS policy before the front-end is deployed separately from the API.
- `GET /api/notifications` has no unread filter, so the Unread tab filters the pages already loaded.
- The access token is not refreshed automatically yet; after it expires the user signs in again.
- Hold and booking responses carry only `fieldId` and slot ids, so the booking screens make extra calls for the
  field, center and time-slot names. Adding them to `HoldSlotResponseDto` / `BookingDetailDto` would remove these calls.
- There is no price-preview API, so the hold screen estimates the total from `pricePerSlot` and service prices.
- `GET /api/bookings/mine` returns no slots, field or center names, so My Bookings loads each visible booking's
  detail. A list DTO with these fields (and a status filter) would remove those calls.
- Recovery: `RecoveryOptionResponseDto` could include `bookingId`, the reason/description and the original booking
  summary, and a `GET /api/recoveries/by-booking/{bookingId}` would remove the notification lookups.
- There is no "my review for this booking" API; the review screen searches the center's reviews by booking id.
- `Bookings.CancelledAt` uses `DateTime.Now`, while other timestamps (notifications included) are UTC sent without a `Z`.
- `HoldSlotResponseDto.ExpiresAt` is UTC but is returned without a `Z` when read from the database; the front-end
  treats a missing zone as UTC. Returning `DateTimeKind.Utc` values would make this explicit.
- `GET /api/bookings/{id}` returns `checkInCode` to owners too; the owner list endpoint leaves it out.
- Check-in stores no `CheckedInAt`; storing it would let the screens show who has arrived.
