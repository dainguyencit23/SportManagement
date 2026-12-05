# SportManagement

## Database changes

The project is database-first (no EF migrations). Run the scripts in `Database/` on your copy of
`SportCenterManagement`, in date order. Each script can be run more than once.

```powershell
sqlcmd -S "(localdb)\MSSQLLocalDB" -d SportCenterManagement -E -i Database/2026-12-05_center_services.sql
```

| Script | Change |
|---|---|
| `2026-12-05_center_services.sql` | Add-on services belong to one sport center (`Services.SportCenterId`, names unique per center) and are offered on chosen fields of that center (`FieldServices`). Old global services are copied into every center and linked to all its fields; the originals become Inactive and stay for old bookings. |
| `2026-12-06_admin_units_schema.sql` | Read-only reference tables `Provinces` (34) and `Wards` (wards, communes, special zones) with the official administrative codes (2-tier structure since 2025-07-01). |
| `2026-12-06_admin_units_seed.sql` | Fills `Provinces` and `Wards` from the open dataset thanglequoc/vietnamese-provinces-database (MIT, decree 388/NQ-UBTVQH16). Run after the schema script; codes removed in a newer dataset are not deleted. |
| `2026-12-06_center_ward.sql` | `SportCenters.WardCode` (FK to `Wards`, nullable for old centers). Owners pick province then ward; the API takes only `wardCode` and derives the province. Smart Booking Recovery uses it: it searches ring by ring (same center, then other centers of the same ward, then the rest of the province) and stops once 5 options are found; inside a ring fields are ranked by score (location 40 / 25 / 10 + price 30 + quality 30). A booking with add-on services, or a center without a ward, only searches its own center. |
| `2026-12-06_center_wards_demo.sql` | Demo data only: gives the seeded centers a ward (two in Phường Thủ Dầu Một, EIU in Phường Bình Dương) and trims the old city suffix from their street address. |
