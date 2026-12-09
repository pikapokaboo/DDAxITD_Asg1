# Planterra

An AR mobile garden game made in Unity for the NP ITD x DDA Assignment 1.

Planterra promotes a real seed store. Players scan the image on a real seed packet to unlock that plant, then grow it in AR in their own room: plant the seed in a pot, water it, speed it up with fertiliser, and harvest it for coins. Each plant they fully grow opens its page in the **Archive**, which teaches them how to grow the real plant at home.

| | |
| --- | --- |
| **Team** | BackPain |
| **Members** | Reyner Chye (S10270880E), Chloe Gabriella Kwie (S10272750C) |
| **Platform** | Android / iOS (AR Foundation), tested in the Unity Editor with XR Simulation |
| **Unity** | Unity 6 (6000.3.13f1), AR Foundation 6.5, XR Interaction Toolkit 3.5 |
| **Backend** | Firebase Authentication + Realtime Database |
| **Website** | [pikapokaboo.github.io/DDAxITD_Website](https://pikapokaboo.github.io/DDAxITD_Website/) |
| **Website code** | [github.com/pikapokaboo/DDAxITD_Website](https://github.com/pikapokaboo/DDAxITD_Website) |
| **Demo video** | [Videos/DDA_Asg1_Planterra_Video.mp4](Videos/DDA_Asg1_Planterra_Video.mp4) |

---

## Goal of the game

**Complete the Archive: grow every plant (Chili, Banana and Cactus) to full size once.**

- The progress bar on the main menu and in the garden shows how far the player is, for example **Archive 1/3**.
- Each first full grow shows a **"New Archive page!"** pop-up.
- Growing the last plant shows **"Archive complete!"**, which tells the player they have finished. Its button takes them back to the **Main Menu**. The completion time is saved to Firebase (`archiveCompletedAtUnixMs`), and the main menu then shows **Archive complete!**
- Players can keep gardening afterwards to chase bigger harvests on the leaderboard.

---

## Game flow

```
 Login ──(new player)──► Sign Up
   │                        │
   └──────────┬─────────────┘
              ▼
          Main Menu ───────────► Website (Page button opens it)
   (coins, Archive progress,
    sign out, daily reward)
      │        │        │
      ▼        ▼        ▼
    Plant     Shop    Archive
  (AR garden) │       (plant pages,
      ▲       │        unlock by growing)
      └───────┘
   buying a seed opens the garden
   with the seed in front of the camera

 In the AR garden:
   scan seed packet ─► plant unlocks + free seed ─► drop seed into pot
        ─► water (needed to live) + fertiliser (optional, grows 2x faster)
        ─► stage 1 ─► stage 2 ─► fully grown ─► tap to harvest
        ─► random quality / size / yield, sold automatically for coins
        ─► first full grow of a plant opens its Archive page
        ─► all pages open ─► "Archive complete!" ─► back to Main Menu
```

### Wireframes

<img width="835" height="151" alt="image" src="https://github.com/user-attachments/assets/14d93780-0ef4-4989-88fc-271a159e9dbc" />


| Login / Sign Up | Main Menu | AR Garden | Shop | Archive |
| --- | --- | --- | --- | --- |
| <img width="182" height="406" alt="image" src="https://github.com/user-attachments/assets/aa16dbeb-38c9-451a-a491-849056b1dd9c" /> | <img width="182" height="409" alt="image" src="https://github.com/user-attachments/assets/44e2607a-fbf1-48f0-8e5f-2a11d2677805" /> |<img width="193" height="423" alt="image" src="https://github.com/user-attachments/assets/b8dbdd36-9e40-4429-aef4-e4063fd36f57" /> | <img width="190" height="425" alt="image" src="https://github.com/user-attachments/assets/0e0d4cbc-8b07-40bf-991d-d34b20b8f4fb" /> | <img width="191" height="425" alt="image" src="https://github.com/user-attachments/assets/7c445c59-0a22-4722-bfc8-88aef2221f72" /> |

---

## How to play

1. **Sign up or log in.** Each account keeps its own coins, plants and records in Firebase.
2. **Scan a seed packet** (Chili, Banana or Cactus image) in the garden. The plant unlocks and a card shows facts about the real plant. If an empty pot is ready, a free seed appears on the packet; otherwise the free seed waits in the shop.
3. **Place a pot** with the pot button, then drag the seed into it.
4. **Water** with the watering can before the plant dries out. A plant left without water dies.
5. **Fertilise** (optional, bought in the shop) to make the plant grow twice as fast for a while.
6. **Harvest** the fully grown plant. Quality, size and yield are random; the harvest is sold for coins straight away. Never letting the plant run dry gives a lucky second roll.
7. **Shop:** buy more seeds (only for unlocked plants, and only if a pot is free), fertiliser and extra pots (up to 5).
8. Grow every plant once to **complete the Archive**.

Plants keep growing while the app is closed, and the phone sends a reminder before a plant needs water.

### Seed packets to scan

Point the camera at one of these packets (on paper or on another screen) to unlock that plant. Each one is tracked at about 40 × 50 cm.

| Chili | Banana | Cactus |
| --- | --- | --- |
| <img src="Assets/Images/Chili_Seeds.png" width="200" alt="Chili seed packet" /> | <img src="Assets/Images/Banana_Seeds.png" width="200" alt="Banana seed packet" /> | <img src="Assets/Images/Cactus_Seeds.png" width="200" alt="Cactus seed packet" /> |

---

## Mechanics and stats (for min-maxers)

All the numbers behind the game, for players who want to optimise. One in-game day is **one real minute**. Values are set in `Assets/Resources/PlayerDataSettings.asset` and the plant assets in `Assets/Resources/Plants`.

### Plants

| | Chili | Banana | Cactus |
| --- | --- | --- | --- |
| Seed price | 20 | 40 | 80 |
| Time to fully grown | 2 h 11 min | 6 h | 12 h 10 min |
| Water lasts | 18 min | 28 min | 2 h |
| Waterings for a "never dry" grow | ~7 | ~12 | ~6 |
| Coins per item | 3 | 14 | 80 |
| Items per harvest | 8 to 16 | 5 to 8 | 2 to 3 |
| Average sale (never dry) | ~73 | ~185 | ~407 |
| **Profit per hour, per pot** | **~24** | **~24** | **~27** |
| Best possible harvest (Golden, max size) | 672 | 1,568 | 3,360 |

Once the water runs out, a plant has **30 minutes** to be watered before it dies. Watering early wastes nothing: it simply refills the tank.

### Harvest roll (the gacha)

Every harvest rolls three things: **quality**, **size** and **number of items**.

`coins = coins per item × items × size × quality multiplier`

| Quality | Chance | With "never dry" bonus | Multiplier |
| --- | --- | --- | --- |
| Common | 60% | 36% | ×1 |
| Good | 25% | 36% | ×1.5 |
| Great | 10% | 18% | ×2.5 |
| Perfect | 4% | 8% | ×5 |
| Golden | 1% | 2% | ×10 |
| _Average multiplier_ | _×1.53_ | _×1.94_ | |

- **"Never dry" bonus:** if the plant never ran out of water from seed to harvest, quality is rolled **twice and the better result is kept**. That is worth about **+27% coins** on average.
- **Pity counter:** after 7 harvests in a row below Great, the **8th is guaranteed at least Great**. Any Great or better resets the counter.
- **Size:** from ×0.7 to ×1.4, worked out as the average of two random rolls. Sizes near ×1.05 are common and the extremes are rare.

### Fertiliser

Costs **15**. While active, the plant grows **twice as fast**. It does not drain extra water.

| | Chili | Banana | Cactus |
| --- | --- | --- | --- |
| One dose lasts | 32 min | 56 min | 1 h 30 min |
| Growth time saved per dose | 32 min | 56 min | 1 h 30 min |
| Doses to stay fertilised the whole grow | 2 | 3 | 4 |
| Grow time, always fertilised | ~1 h 7 min | ~3 h 12 min | ~6 h 10 min |
| **Profit per hour, always fertilised** | **~21** (worse) | **~31** | **~43** |

### Pots, rewards and limits

| | |
| --- | --- |
| Pots | Start with 1, max 5. The next pot costs 150 × pots owned: **150, 300, 450, 600** (1,500 in total). |
| Seeds | You can only hold as many seeds as you have empty pots. |
| Daily reward | **20 coins + 5 per day in a row**, up to 50 coins at a 7-day streak. Resets at midnight (UTC+8). Missing a day restarts the streak. |
| Wallet | Holds up to **9,999 coins**. Coins earned past that are lost. |
| Starting account | 100 coins, 1 fertiliser, 1 pot |

### Leaderboards

- **Biggest harvest:** ranked by **size only** (max ×1.4). Every plant has the same chance, and quality does not matter.
- **Personal best (per plant):** your most valuable harvest of that plant, saved in Firebase (`users/{uid}/personalBests`) for the website.

### Min-max tips

- **Never let a plant run dry.** The double quality roll is the biggest free boost in the game (+27%).
- **Fertilise Cactus and Banana, not Chili.** On Chili the fertiliser costs more than the time it saves; on Cactus it raises profit per hour by about 60%.
- **Cactus is the best idle plant.** It has the highest profit per hour and only needs water every 2 hours, so it suits checking in a few times a day.
- **Chili is the leaderboard plant.** Size is random for every plant, so the most harvests per hour means the most chances at a ×1.4. Chili gives the most rolls for the cheapest seed.
- **Buy pots early.** At about 24 coins per hour per pot, the 2nd pot pays for itself in about 6 hours and the 5th in about a day.
- **Keep the streak.** A 7-day streak is worth 50 coins a day, about two hours of one Chili pot.
- **Spend before 9,999.** A Golden Cactus can be worth over 3,000 coins, so a nearly full wallet can waste most of a jackpot.

---

## Feature checklist

### Must-haves

| Requirement | Where it is in Planterra |
| --- | --- |
| Works in the Unity Editor | Runs with XR Simulation. Start Play from the **Login** scene. |
| Clear start | Login → Main Menu |
| Clear end | "Archive complete!" pop-up with a **Main Menu** button (`RewardPopups.cs`); the main menu then shows "Archive complete!" |
| Image tracking | Seed packet images unlock plants (`ImageTracker.cs`) |
| Image-tracked objects interactable through UI | Scanning shows a plant card (pop-up with real growing facts and a **Let's grow!** button) and spawns a seed on the packet that is dragged into a pot |
| Objective, progress indicator, feedback | Archive goal, **Archive x/3** progress bar (`ArchiveProgressBar.cs`), pop-ups, toasts, sounds |
| Non-primitive, textured models | Pots, plants (3 stages + dead versions each), watering can, fertiliser, seed packet |
| Firebase Realtime Database | `users/`, `gardens/`, `admins/` (see below) |
| Firebase Auth | Sign up, log in, sign out, all linked to the database |
| Database JSON export | `FirebaseSetup/DDA_Asg1_Planterra_Database.json` |

### Additional features

| Feature | Details |
| --- | --- |
| Plane detection | Pots and seeds rest on detected floors (`ARFloorFinder.cs`) |
| AR objects interacting | Seed → pot, watering can → plant, fertiliser → plant |
| Audio | Pouring, level up, pop, cha-ching (coins), ding (purchase), blip (every button) |
| Feedback | Harvest, daily reward and Archive pop-ups; toasts for short messages; growth timers above plants |
| Mobile screen handling | All screens scale from a 384×856 design to any phone size; portrait only |
| Database rules and indexes | `FirebaseSetup/database.rules.json`: players can only write their own data, every field is validated, values that should only grow cannot go down, indexes for leaderboards |
| Handling auth issues | Every Firebase Auth error is turned into a plain message (`FirebaseLoginUI.cs`) |
| User-friendly errors | Shop pop-ups explain why something cannot be bought (not enough coins, no free pot, locked, full); a **Wallet full!** toast past 9,999 coins; locked Archive cards say how to unlock them; failed saves retry every 30 seconds |
| Database / auth fallback | The garden is also saved on the phone; the newer of the phone and cloud copy is used |
| Web + Unity + Firebase | The website (in its own repository, linked at the top) reads the same Firebase Realtime Database as the game |
| Archive screen | Locked cards show a hint; unlocked cards open a full page on growing the real plant (`ArchiveCard.cs`, `ArchiveInfoPage.cs`, `PlantArchive.cs`) |
| Soft-lock rescue | A player with no coins, no seeds and no living plants gets a free seed in the shop and an **"A helping hand"** pop-up (`SoftLockRescue.cs`) |
| Pots stay on the floor | A moved pot always drops back onto the detected floor (`GrabObject.cs`) |
| Plants grow offline | Growth is worked out from the saved time when the app reopens, with reminder notifications (`GardenManager.cs`, `PlantNotifications.cs`) |
| Admin accounts | Team accounts listed under `admins/` get unlimited items (plants and Archive pages still unlock normally, so the ending can be shown) and a **Speed Up** button that jumps a plant to its next event (needs water, grows, ready, dies) for demos |

---

## Firebase

| Path | Holds |
| --- | --- |
| `users/{uid}` | Coins, seeds, fertiliser, pots, unlocked plants, plants grown and killed, personal bests, biggest harvest, daily streak, Archive completion time |
| `gardens/{uid}` | The plants currently in pots, so a garden follows the player to another phone |
| `admins/{uid}` | `true` for team accounts |

Rules, admin setup, sample data and the leaderboard query are explained in [FirebaseSetup/README.md](FirebaseSetup/README.md). Login screen setup is in [FIREBASE_LOGIN_SETUP.md](FIREBASE_LOGIN_SETUP.md).

---

## Running the project

1. Open the project in Unity 6000.3.13f1 and add the Firebase config files (`google-services.json` / `GoogleService-Info.plist`).
2. Open **Assets/Scenes/Login.unity** and press Play. The Editor uses XR Simulation, so seed packets can be scanned in the simulated room.
3. To build: switch to Android or iOS, keep the scene order in Build Settings (Login, Signup, MainMenu, GameScene, Shop, Archive) and build.

**Demo tip:** sign in with an admin account. Admins have unlimited coins and items, but still unlock plants by scanning packets and Archive pages by growing, so the whole game can be shown. Each tap of **Speed Up** in the garden jumps to the next thing that happens to a plant: it needs water, grows a stage, is ready to harvest, or dies. For example, tap once and the plant needs water; tap again without watering and it dies. Water it between taps to grow it all the way, then harvest every plant once to show the Archive being completed.

---

## Known issues and limitations

- Only one copy of each seed packet is tracked at a time. Scanning two Chili packets at once shows one.
- Mainly tested in the Unity Editor with XR Simulation.
- Personal bests are saved to Firebase but are not shown inside the game; the Archive pages are fixed info pages.
- Coins earned past the 9,999 wallet cap are lost (a **Wallet full!** toast warns the player).
---

## Credits

### Assets

Full links are in [Assets/Credits.txt](Assets/Credits.txt).

- **Sound effects:** myinstants.com and pixabay.com (level up, cha-ching, watering, fertiliser, ding, pop, blip)
- **Seed packet photos:** Chili (behance.net), Banana (thegardener.co.za), Cactus (veranda.com)
- **3D plants and pots:** *Free Low Poly Plants & Pots* (Unity Asset Store)
- **AR set-up:** Unity's AR Mobile template (XR Interaction Toolkit AR Starter Assets)

### Use of generative AI

The game concept, gameplay design, economy goals, wireframes, UI design and art choices are the team's own. We used **Claude (Anthropic)** as a coding assistant to help write the scripts, and the team reviewed, tested and adjusted what it produced.

<details>
<summary>Scripts written or changed with AI help (<code>Assets/Scripts</code>)</summary>

`AdminSpeedUpButton`, `ARFloorFinder`, `ArchiveCard`, `ArchiveInfoPage`, `ArchiveProgressBar`, `ARSessionRestarter`, `BasePotSeedPlanter`, `ButtonSounds`, `CareSupply`, `DisableTemplateObjectSpawner`, `FirebaseLoginUI`, `GameClock`, `GamePopup`, `GameShop`, `GameSounds`, `GameToast`, `GardenManager`, `GardenPots`, `GrabObject`, `HarvestRoller`, `ImageTracker`, `PlantArchive`, `PlantGrowth`, `PlantLibrary`, `PlantNotifications`, `PlantSeed`, `PlantSpecies`, `PlantSpeciesData`, `PlantState`, `PlayerDataSettings`, `PlayerProfile`, `PlayerProfileData`, `PlayerStatLabel`, `PointerInput`, `RewardPopups`, `SceneLoader`, `SeedDeliverySpawner`, `ShopBuyButton`, `ShopPopup`, `SignOutButton`, `SoftLockRescue`, `SpawnObject`.

AI help was also used for the Firebase rules, the sample database JSON, the set-up guides, connecting the UI to the scenes, the plant facts in `Assets/Resources/Plants` (checked by the team) and drafting this README.

</details>
