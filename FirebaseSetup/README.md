# Firebase setup

## Database layout

| Path | Written by | Holds |
| --- | --- | --- |
| `users/{uid}` | `PlayerProfile.cs` | Coins, seeds waiting to be planted, free shop seeds, fertiliser, pots owned, plants killed, fully grown counts, personal bests, biggest harvest (leaderboard), daily streak, when the Archive was completed (`archiveCompletedAtUnixMs`, 0 = not yet) |
| `gardens/{uid}` | `GardenManager.cs` (through `PlayerProfile.UploadGarden`) | The plants currently in pots, so a garden follows the player to another phone |
| `admins/{uid}` | You, by hand in the console | `true` for the team's accounts. In the game: unlimited coins, seeds and fertiliser, all pots and the Speed Up button. Plants and Archive pages still unlock the normal way, so the whole game can be demoed. On the website: can read every player (leaderboards and statistics) |

Times are saved as milliseconds since 1970 (`...UnixMs`). JavaScript reads them with `new Date(value)`.

## Publishing the rules

1. In the Firebase console, open **Realtime Database**, then the **Rules** tab.
2. Paste the contents of `database.rules.json` and press **Publish**.
3. Add admin accounts as described below.

## Adding admin accounts

1. Sign up in the game with the account first, so it exists.
2. In the Firebase console, open **Authentication** > **Users** and copy the account's **User UID**.
3. Open **Realtime Database** > **Data**. Hover over the top of the tree, press **+**, and add `admins` if it is not there yet.
4. Under `admins`, add a child with the UID as the key and `true` as the value (pick the boolean type, not the text "true").
5. Sign out and back in to the game. The game checks for admin access when signing in.

To remove an admin, delete their entry under `admins`.

The rules:

- Let each player read and write only their own `users/{uid}` and `gardens/{uid}`.
- Let each player read only their own `admins/{uid}` entry, so the game can tell if they are an admin. Admins can read the whole `admins` list, so the website can leave admins out of leaderboards. Nobody can write to `admins` from the game or website: only the console can.
- Reject a save where coins go up by more than `totalCoinsEarned` went up. Coins cannot appear from nowhere.
- Reject a save that lowers `totalCoinsEarned`, `plantsKilled`, `pots` or any `fullyGrown` count, or saves negative coins, seeds or fertiliser. Coins are capped at 9999 (the in-game wallet limit).
- Light limits against editing a save by hand: `pots` and each plant's `seeds` must be whole numbers from 0 to 5 (a player only holds as many seeds as empty pots), `fertiliser` from 0 to 99, and an unlocked seed cannot be locked again. This is a school proof of concept, so the rules stop casual cheating, not a determined player.
- Reject a save dated in the future. This stops clock cheating on the server side too.
- Index `users` by `totalCoinsEarned`, `plantsKilled`, `lastSavedAtUnixMs` and `biggestHarvest/sizeMultiplier`, so the website can sort leaderboards quickly.

## Sample data

`DDA_Asg1_Planterra_Database.json` is the sample export the brief asks for. It has two example players, their gardens and an admin placeholder.

**Warning:** in the console, **Import JSON** replaces *everything* in the database. Use it only on an empty or test database. Export your real data first.

## Biggest harvest leaderboard

Harvests sell for coins automatically, so nothing waits in an inventory. Each player's single biggest harvest is kept at `users/{uid}/biggestHarvest`. "Biggest" is the largest `sizeMultiplier` (about 0.7 to 1.4). That makes the ranking fair between plants: ranking by `weightGrams` would always put bananas on top. A `sizeMultiplier` of `0` means the player has not harvested yet.

The website, signed in as an admin, can read the top 10 like this (Firebase JavaScript SDK):

```js
// Admin accounts (the team's own, used for testing) have unlimited items, so leave them out.
const admins = (await get(ref(db, "admins"))).val() || {};

// Ask for a few extra in case some of the top players are admins.
const snapshot = await get(query(ref(db, "users"), orderByChild("biggestHarvest/sizeMultiplier"), limitToLast(10 + Object.keys(admins).length)));

const top = [];
snapshot.forEach(child => {
  const harvest = child.val().biggestHarvest;
  if (!admins[child.key] && harvest && harvest.sizeMultiplier > 0)
    top.push({ uid: child.key, ...harvest });
});
top.reverse(); // limitToLast gives the smallest first, so put the biggest first.
top.length = Math.min(top.length, 10);
```

The same `admins` check applies to any other leaderboard, such as most coins earned.
