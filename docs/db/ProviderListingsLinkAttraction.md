# Schema change for review: link Local Lens content to a catalogue place

**Status: prepared, NOT applied to any database (not even the local one).** Apply only after approval.

## Why
Trip Planning and the place catalogue use the `Attractions` table. Local Lens content (`ProviderListings`) has no relationship to a place, so a traveler looking at a place in Trip Planning cannot be shown the Local Lens content for that same place, and a provider cannot attach content to a place. (Images already exist: `ListingMedia` plus the provider upload endpoint.)

## The change (one nullable column, one foreign key, one index)
| Object | Change |
|---|---|
| `ProviderListings.AttractionId` | new `uniqueidentifier NULL` (a listing may still describe a service not tied to one place) |
| `FK_ProviderListings_Attractions_AttractionId` | to `Attractions(AttractionId)`, `ON DELETE NO ACTION` |
| `IX_ProviderListings_AttractionId_Status` | for "published content for this place" |

No existing row changes. Files: `Migrations/20261202170130_ProviderListingsLinkAttraction.cs` and the idempotent script `docs/db/20261202_ProviderListingsLinkAttraction.sql`.

## Checked
Throwaway LocalDB (dropped afterwards), starting at the previous migration: column, FK and index absent; after the script all three exist; re-run is a no-op; rollback with `dotnet ef database update 20261202163511_MessagesAllowTripShare` removes them.

## What it enables (built after approval, not in this PR)
1. Provider listing create/edit accepts an optional `attractionId` (must exist and be active; the provider can only change their own listings).
2. `GET /api/v1/local-lens/listings?attractionId=...` and the listing DTO gain `attractionId` and an image reference; travelers get a read endpoint for a published listing's first image (same storage and limits as provider uploads).
3. Flutter: the place detail in Trip Planning shows that place's published Local Lens content and image, and you can continue to select the place or return to the itinerary without losing the draft.
4. Admin: create/edit catalogue places (there are no Attractions write endpoints today) so a place created in the portal is the same place Trip Planning offers.
5. Angular: the existing listing form gets a place picker and an image preview/upload.

## Release identity
The four runtime guards and migration-count tests now expect this migration (10 to 11); `Administration.Tests` expects 96 foreign keys and 135 indexes (one more of each). Every guarded database needs the migration before the backend starts.

## Risks and rollback
Adding a nullable column and FK cannot fail on existing data. Rolling back drops the column and any place links stored in it.
