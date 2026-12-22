# Property Zones

Property owners can divide their property into zones, choose what roommates and visitors can do in each one, and charge roommates rent for them. The tool is in House Mode, in the place of the original game's unused Bills button.

## Using zones

- **Owners** create zones, drag over the property to add or remove tiles, assign roommates, and set the rent and permissions. A tile can only be in one zone, and zones cover every floor.
- **Roommates** see the same window, but can only look at zones, agree to pay rent, and leave.

Each zone has two sets of permissions: one for its assigned roommates, and one for everyone else (other roommates and visitors).

| Permission | Allows |
|---|---|
| Go Here | Sending your sim to these tiles. Sims can always walk through on their way to somewhere else. |
| Use objects | Interacting with objects on these tiles. |
| Place objects | Buying, placing, moving, upgrading and sending back objects. |
| Build | Changing walls, floors and terrain. |

Zones only restrict. They never allow something that the sim's role on the property doesn't: a visitor can't build in a zone where everyone can build, and a roommate still needs build permission from the owner. Property owners and admins are never restricted, and roommates can always take back objects that they own. Zones can't be used on community lots.

## Rent

Rent is a number of simoleons per day or per week, per roommate. A zone with no rent is free to use for its assigned roommates.

- Nothing is charged until the roommate agrees to the rent. They are asked when they visit the property.
- Rent is paid in advance, from the roommate to the property owner. It is recorded in `fso_transactions` with type `73`.
- When the paid time ends, the server takes the next payment, even if neither sim is on the property. This only happens while the property is open. Time that the property was closed for is never charged for afterwards.
- If the roommate can't pay, their rent is overdue. They have the same permissions as everyone else in the zone until the server can take a payment, which it tries again every minute.
- If the owner raises the rent or changes how often it is paid, the roommate keeps the time that they already paid for, but has to agree again before their next payment. Lower rent doesn't need a new agreement.
- Rent isn't refunded if the roommate leaves, is removed from the zone, or if the zone is deleted. A roommate who comes back to the same zone can use the time that was left.

## Running a server

Zones need a new database table, `fso_zone_rent`. Run `db-init` when you update the server. It remembers what was paid for, so that a roommate isn't charged twice if the server closes before the property is saved. The database pruning task removes old rows.

The client and server must be updated together, as zones change the property save format (version 39) and the commands sent between them. Properties saved by older versions load normally, but once saved by this version they can't be loaded by an older one. Back up your database and lot saves before updating.

## Code

| File | Purpose |
|---|---|
| `tso.simantics/Model/TSOPlatform/VMTSOZones.cs` | Zones, their saved state, and the checks used by other commands |
| `tso.simantics/NetPlay/Model/Commands/VMNetZone*.cs` | Commands to edit and rent zones |
| `tso.simantics/Engine/TSOGlobalLink/VMZoneRentCollector.cs` | Decides when rent is due |
| `FSO.Server/Servers/Lot/Domain/LotServerGlobalLink.cs` | Takes payments (`ChargeZoneRent`) |
| `tso.client/UI/Panels/Zones` | The zone window, painting tool, tile overlay and rent messages |
