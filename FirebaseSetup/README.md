# Firebase setup

## Database layout

| Path | Written by | Holds |
| --- | --- | --- |
| `users/{uid}` | `PlayerProfile.cs` | Coins, seeds, fertiliser, harvests, plants killed, fully grown counts, personal bests, daily streak |
| `gardens/{uid}` | `GardenManager.cs` (through `PlayerProfile.UploadGarden`) | The plants currently in pots, so a garden follows the player to another phone |
| `admins/{uid}` | You, by hand in the console | `true` for accounts the website may use to read every player (leaderboards and statistics) |

Times are saved as milliseconds since 1970 (`...UnixMs`). JavaScript reads them with `new Date(value)`.

## Publishing the rules

1. In the Firebase console, open **Realtime Database**, then the **Rules** tab.
2. Paste the contents of `database.rules.json` and press **Publish**.
3. To let the website read every player, add your own account's UID under `admins` with the value `true`.

The rules:

- Let each player read and write only their own `users/{uid}` and `gardens/{uid}`.
- Reject a save where coins go up by more than `totalCoinsEarned` went up. Coins cannot appear from nowhere.
- Reject a save that lowers `totalCoinsEarned`, `plantsKilled` or any `fullyGrown` count, or saves negative coins, seeds or fertiliser.
- Reject a save dated in the future. This stops clock cheating on the server side too.
- Index `users` by `totalCoinsEarned`, `plantsKilled` and `lastSavedAtUnixMs`, so the website can sort leaderboards quickly.

## Sample data

`DDA_Asg1_Planterra_Database.json` is the sample export the brief asks for. It has two example players, their gardens and an admin placeholder.

**Warning:** in the console, **Import JSON** replaces *everything* in the database. Use it only on an empty or test database. Export your real data first.
