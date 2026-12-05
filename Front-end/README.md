# SportManagement – Front-end

React 18 + Vite + TypeScript + Tailwind CSS. The screens are built from the Google Stitch export
(design tokens in `tailwind.config.js` come from `sportmanagement_design_system.md`).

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

## Screens built (Stitch batch: Player – find and view fields)

| Route | Stitch screen | APIs |
|---|---|---|
| `/` | player_home_find_a_center | `GET /api/sport-centers`, `GET /api/fields?sportCenterId=`, favorites |
| `/centers/:id` | sport_center_detail | `GET /api/sport-centers/{id}`, `GET /api/sport-centers/{id}/availability`, `GET /api/reviews` |
| `/fields/:id` | field_detail | `GET /api/fields/{id}`, `GET /api/fields/{id}/availability` |
| `/centers/:id/reviews` | center_reviews | `GET /api/reviews`, `GET /api/reviews/summary/{id}` |
| `/favorites` | favorites | `GET/POST/DELETE /api/favorites` |

Temporary screens:
- `/sign-in` is a minimal sign-in so Favorites can be used. Replace it with the Stitch "Sign in" design (Prompt 1).
- My Bookings, Notifications, Account and "Continue booking" show a "coming soon" page until their designs are exported.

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
