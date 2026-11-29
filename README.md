# Softcore: Proper Singleplayer Experience for SPT

Fun, Fair and Rewarding flea market, economy, crafting, and hideout vital **overhaul** mod for definitive single-player RPG experience and progression. Variety of SP-focused and anti-MMO quality of life tweaks included.



The mission of this overhaul mod is to make SPT *feel* like a proper single-player survival-RPG game with as little changes as possible, removing MMO annoyances and cheap flea market abuses, while saving overall tone and vibe, offering fun, thought out, fair and balanced progression and economy experience.

If you are too used to buying all your loadouts, items and keys on (fake)flea market, while totally ignoring trader and quest progression, abusing (fake)flea sales to generate free millions, and bored to death with cheap availability of items in stock SPT, this mod radically changes that aspect of the game. All items, even the cheapest, are valuable now.

In a way, it makes the game *easier*. In other ways - **harder**.

> Actually the name is a joke, it's *not-so-softcore* at all.

But most important of all, it offers fresh, engaging and fun singleplayer Tushonka experience. Enjoy the Softcore!

*New profile highly recommended.*

## Softcore 4.0.0 · Built for SPT 4.1.6 · Server mod only

- **Pacifist, barter-only flea** from level 5: meds, food, barter goods and info items, paid for with found-in-raid loot.
- **Traders pay better** with every loyalty level, case barters are cheaper and Skier trades in euros.
- **Start from scratch**: stash level 1 and a waist pouch, secure containers crafted up to Gamma, Collector from level 10.
- **Faster hideout** with rebalanced and nine new crafts: builds and crafts 100×, moonshine, water and the Cultist Circle 10×.
- **Scav Case Rework**: alcohol runs from Pevko to Intel, each aimed at its own reward tiers.
- **Cheap, fast insurance** with lower return odds.
- **Raids twice as long**, co-op extracts paid with a bitcoin, 10-second car extracts.
- **Quality of life**: bigger cases and secure containers, 10× ammo stacks, no discard limits, 0.2-second examines.
- **Browser configurator** for every setting and balance file.

## Installation

1. Close the game and stop the SPT server. Back up `SPT_Runtime/user/profiles/` if you're keeping an existing save.
2. Extract the release ZIP into your SPT folder, next to `EscapeFromTarkov.exe`. You should end up with `SPT_Runtime/user/mods/ODT-Softcore/`. If you're replacing an older Softcore install, back up its settings and use the files from this release as your starting point.
3. Start the server. Open the **[Softcore configurator in your browser](https://127.0.0.1:6969/softcore)** to pick your settings before you launch the game. Save any changes and ***restart the server*** first.

**A new profile is recommended.** The level 1 stash and waist pouch are starting gear rules. They won't take away the stash upgrades or secure container you already have. You can still use the other features on an existing save.

## Features:

### Flea market and economy

The flea opens at **level 5**. It's a **Pacifist flea**: mostly meds, barter goods, food and info items, with a few exceptions for crafting and barter ingredients, quest gear, headsets and keys. Random-spawn quest keys and marked keys have their own lists, now including the Corpse room and Rusted bloody keys as marked keys. BSG's bans still apply to generated listings unless Softcore explicitly opens the item. Trader offers are separate.

Pay with stuff you've found in raid or crafted. The flea asks for random items around the same value, with enough wiggle room for some frankly ridiculous trades. Check it again after a few raids. You might already have what the next seller wants.

Softcore uses SPT 4.1's handbook-based price generation and fixes the old market snapshot getting added on top of those prices. Most items start at **1.5× handbook value**, with craft ingredients and some keys worth extra. Generated offers come in pristine condition and ordinary offers cost a bit extra, so there's still a reason to loot or make things yourself. Ammo boxes are priced for the rounds inside, and a Physical Bitcoin has a handbook value of **₽100,000**.

**Cash listings percent** is the core of the barter-only economy and starts at **0%**. SPT can still fall back to cash if it can't find a suitable barter. Try 5–15% if you want to ease the pain somewhat. **No selling on flea** is on in the shipped settings: you can still post listings, but nobody buys them. Don't turn it off blindly: the trader changes below are the balanced way out. **Disable the flea market** locks it at **level 99** without removing trader offers or handbook price changes.

### Stash, secure containers and Collector

**Progressive stash** and **Progressive secure containers** start you at **stash level 1 with a waist pouch**, whatever edition you picked. The stash sizes go up to **50 / 100 / 150 / 200 / 250 rows** across the supported stash sizes. Upgrade cash costs are divided by 10, and upgrades ask for one less trader loyalty level where applicable. You still need the parts.

Work your way up through **Alpha → Beta → Epsilon → Gamma** with hideout crafts. They're expensive on purpose. Peacekeeper's Beta is off the shelf, and the container crafts work even with the optional Crafting section turned off.

Bigger secure containers are a separate switch: waist pouch **4×2**, Alpha **3×3**, Beta **4×3**, Epsilon **5×3**, Gamma **5×4**, Kappa **5×5**. The Unheard Gamma and desecrated Kappa get the same space as their regular versions. Theta keeps its vanilla layout.

**Collector opens at level 10** without the long list of prerequisite quests. You still need the usual hand-ins, plus two extra endgame items. I'm leaving those a surprise.

### Hideout and crafting

Build and craft **100× faster**. Moonshine, purified water and the Cultist Circle run **10× faster** instead. The generator drinks fuel **10× faster**, too. A full metal tank lasts about two hours before bonuses, so check the gauge before you walk away. Softcore adjusts time-based Crafting XP for the shorter timers and lets you use the gym with severe muscle pain at 25% efficiency. Turn on **Make all fixed rewards repeatable** (off by default) to get every one-time Cultist Circle reward again and again.

The Bitcoin Farm gets a **2× base speed-up** and a much bigger boost from each extra GPU. On stock SPT 4.1.6, that's about **20 hours per coin with one GPU** or **47 minutes with 50**. With HideoutBackport's longer base time, it's about **42 hours** or **1 hour 38 minutes**. Empty the farm when it fills up. The usual three-coin cap still applies.

**Crafting is on in the shipped settings.** It rebalances costs and yields on dozens of recipes. An eTG-change craft makes two, the SOST craft gives you 150 rounds, and yes, toilet paper needed a nerf. The nine added crafts are Ophthalmoscope, CALOK-B, Adrenaline, 3-(b-TG), OLOLO, L1, Trimadol, Meldonin and Obdolbos. There you go. Your own little underground lab.

Running HideoutBackport? Softcore uses the backported recipes it finds, then applies its edits. It leaves the water bottle, emergency ration, Surv12 and UHF RFID reader recipes alone, and no longer adds its own copies of Zagustin, AHF1-M or Perfotoran. Crafts another mod adds later in startup, such as HideoutBackport's crafts for content-backport items, miss the speed-up and Softcore's edits unless **Include crafts added by other mods later** is on in Crafting (on in the shipped settings). The craft editor lists them either way. Finish any older Softcore crafts before replacing the mod: removed recipes already in progress may no longer be collectable.

### Scav Case

**On in the shipped settings.** Runs are **10× faster**. **Better Rewards [SPT Fix]** cuts out cheap attachments you can already buy, along with boss, quest and broken items. **Scav Case Rework** swaps the three cash runs for beer, vodka and whiskey, so the runs climb Pevko → Vodka → Whiskey → Moonshine → Intel, and gives every run its own mix of reward tiers. To keep the original runs and just clean up the rewards, turn off **Scav Case Rework** and set **Scav Case speed** to 1.

| Send the Scavs out with | Common | Rare | Superrare |
|---|---:|---:|---:|
| Pevko | 3 | 0 | 0 |
| Vodka | 3–4 | 0–1 | 0 |
| Whiskey | 4–5 | 1–2 | 0 |
| Moonshine | 1–3 | 0–3 | 0–2 |
| Intelligence folder | 3 | 3–5 | 1 |

Common goes up to **₽20,000** in handbook value, rare runs from **₽20,001 to ₽60,000**, and superrare from **₽60,001 to ₽1.2 million**. Send beer for a quick haul, whiskey for a couple of shots at the rare pool, or moonshine if you fancy a gamble. Intel gives you a guaranteed superrare roll. I'd sooner bring the booze home from a raid or make it in the hideout than pay flea prices for it.

### Traders and insurance

**Higher trader payouts**: each loyalty level adds **5 percentage points** to the handbook payout for the traders Softcore rebalances, so you really don't need to sell on the flea. With **Alternative buying categories**, Therapist gets pickier about barter junk and takes medical supplies and household goods. Try Ragman with valuables or Skier with info items. Fence stocks pacifist goods and drops the weapon and gear presets. At **6 Scav karma**, Fence's discount stock costs close to what a max-loyalty Therapist would pay you for it.

Case deals are cheaper. Peacekeeper's THICC item case, for example, asks for **5 "Blue Folders" materials, 7 secure tapes and 7 secure flash drives** instead of 20, 30 and 30. Therapist's LEDX dogtag barter takes fewer tags. Purchase limits per restock double for the supported vanilla traders, including Ref. Restocks themselves are unchanged.

**Skier uses euros by default.** Rouble-priced offers and rouble quest rewards switch to euros. You can still buy euros from Skier with roubles. Turn **Skier uses euros** off and restart to bring back rouble prices. Softcore converts your saved sales total in either direction, once per switch, so it counts correctly towards loyalty. Your wallet and reputation stay put.

| Insurance | Cost (% of handbook value) | Return chance per item |
|---|---:|---:|
| Prapor | 25% | 80% |
| Therapist | 5% | 60% |

I save Prapor for the kit I want back. Therapist is cheap enough for the throwaway quest loadout. New returns are due as soon as the raid ends and delivered on the next check, normally within **10 seconds**, unless you've set a server return-time override. The mail waits **30 days**, and by default half of surviving items skip the attachment-theft roll. **Labs and Labyrinth still have no insurance.**

### Raids

- Raids last **twice as long**: Factory 40 minutes, Customs 80, Streets 100. A map mod's own raid time is doubled too, so FumsCustoms' 35-minute Customs runs 70. The Reserve and Lighthouse trains come at the same point of the longer raid, and SPT still drops scavs in late by its usual share.
- **Co-op extracts take a bitcoin instead of a friendly scav.** Hand over **1 Physical bitcoin** like the money at a car extract and the countdown starts. It pays for what a PMC still gets for using one, as in SPT: Fence standing and his gift. With bad Fence standing (level −3 and below) the price doubles, and a single bitcoin can't pay it unless Charisma brings it back down. Set another price per map, in money or any item, in the raid data.
- **Car extracts leave after 10 seconds** instead of 60. Co-op and all other extracts keep their timers unless you set one; secret and scav extracts count as other extracts.
- **Softcore doesn't reschedule stock bot waves, boss spawns or airdrops.** Spawn mods can use the longer raid time to build their own schedules.

**Using Bot Placement System (BPS)?** Softcore sets raid lengths before BPS 2.1.0 builds its spawn schedules, so its Scav respawn window follows the longer raid from the first run. In BPS's settings, consider scaling `scavConfig.waves.nonWaveSpawnBotsLimitPerPlayer` by your raid multiplier: if you started at **20**, try **40** for **2×** raids. This raises the per-raid respawn budget, not the number of Scavs allowed alive at once. Leave `stopSpawns` alone to keep the same quiet period before raid end. If you want fresh PMCs later in the raid, optionally enable `pmcConfig.waves.enable` and increase `secondsBetweenWaves` if the waves feel too frequent. Save and restart the server and game. Softcore does not change BPS's settings for you.

### The little stuff

- Bigger medicine, food, magazine, item and weapon cases. The key tool gets **5×5**. SICC takes what the Docs case takes, plus its usual extras and the key tool.
- Dogtag and injector cases, key tools, keycard holders and wallets fit in special slots. Backpacks that used to refuse cases can carry them. Remember that medicine case in 314 you couldn't pick up?
- **10× ammo stacks**. Euros and dollars stack to **100,000**; roubles (1 million) and GP coins (100) keep their stock stacks. The bot ammo fix cuts the number of oversized spare ammo stacks bots carry.
- Raid item quantity caps and anti-RMT discard limits are separate switches. Both are removed by default, including discard limits on mod-added items. Backpack nesting and flea listing limits are unchanged.
- **0.2-second examines**, and **Make items unknown until examined** brings item examination back for most gear. Items you've already examined stay known. Optional XP boosts for Vitality, Sniper Rifles, Surgery, Magazine Drills and Weapon Maintenance are off by default.
- **Crisis** starts at level 30. **Drip-Out** asks for 10 hand-ins or 20 kills, depending on the part. **Circulate** asks for 50 sales. The keycards for **Colleagues – Part 3** no longer have to be found in raid.

## Change what you like

Open [Softcore on the SPT server's web page](https://127.0.0.1:6969/softcore) while the server is running. Use your server's admin login if prompted. The configurator explains each setting and what to watch out for. Every section has its own switch. You can keep the stash and trader changes, for example, and leave the flea alone by turning off **Flea** and its matching price changes in **Economy**.

Search for a setting by name, filter for settings you've changed from the defaults, or open **Balance data** to edit prices, lists and recipes. Item pickers use in-game names, so you don't have to look up an ID for every can of beans. The craft editor shows the recipe Softcore started with, your edits and what the server is running. With a backport installed, that starting recipe may already be different from stock SPT. The cultist recipe editor does the same for the Cultist Circle's direct rewards, the fixed rewards for sacrificing exactly the right items: change, remove or add them, and see which one-time rewards your profiles have already received.

Click **Review & save** at the top to review, save or discard your edits. You can move between pages without losing your draft. **Restart the server and the game after saving.** If something didn't take, check the [startup report](https://127.0.0.1:6969/softcore/report) before changing the numbers again. It shows what ran and what got skipped or failed.

Prefer a text editor? Use `config.jsonc` and `data/` in `SPT_Runtime/user/mods/ODT-Softcore/`. `config.jsonc` has comments for each setting and every section has an `Enabled` switch. If that file is invalid, Softcore leaves it alone and tells you what's wrong in the server log.

<details>
<summary>Editing the balance files by hand</summary>

| File in `data/` | What's in it |
|---|---|
| `prices.jsonc` | Handbook price overrides |
| `flea.jsonc` | Listing categories, key and item exceptions, barter request rules (`Price: 0` keeps an item out of requests) |
| `traders.jsonc` | Sell prices, buy categories, Fence lists and barter costs |
| `crafts.jsonc` | Changes to existing crafts |
| `recipes.jsonc` | Added crafts, including secure containers |
| `cultist.jsonc` | Changed, removed or added Cultist Circle direct rewards |
| `scavcase.jsonc` | Launch costs, reward tiers and filters |
| `items.jsonc` | Sizes, stacks, special slots, SICC extras and examine exceptions |
| `raid.jsonc` | What co-op extracts cost, per map |

Use SPT's item, class and trader names (such as `MEDKIT_IFAK_INDIVIDUAL_FIRST_AID_KIT`, `BARTER_ITEM` and `THERAPIST`), or a 24-character item ID for modded items. Areas use names like `Workbench` and `MedStation`. Use `Note` for any comments you want the balance editor to keep.

A craft change matches the `Recipe` ID and checks its `Product`. Edits run in this order: `Requirements` (replace the whole list), `Need`, `Swap`, `AllCounts`, `Add`, then output `Count`, `Time` in seconds and `AreaLevel`. Requirements can use an `Item` and `Count`, a `Tool`, a `Resource` and `Count` (resource points), an `Area` and `Level`, or a `Quest` ID. Keep any `Native` fields on existing requirements so SPT's extra rules are preserved.

Times in `crafts.jsonc` are before the Hideout speed-up. For `recipes.jsonc`, use group `containers` for **Progressive secure containers**. Those recipes get the Hideout speed-up, while other added recipes keep the time you write. Use `Disabled: true` to keep a recipe in the file without adding it to the game.

A `cultist.jsonc` entry with `Original` changes the direct reward with that `Sacrifice` and `Reward`. Set a new `Sacrifice`, `Reward`, `Time` in seconds or `Repeatable`, or `Remove: true`, and leave out what stays the same. An entry without `Original` adds a recipe and needs `Sacrifice`, `Reward` and `Time`; it's one-time unless `Repeatable` is true or **Make all fixed rewards repeatable** is on. List an item twice to need or give two. The sacrifice has to match exactly: everything in the circle counts, including what's in or on a sacrificed item, and a stack counts as one item. Times are before the Cultist Circle speed-up.

A `raid.jsonc` payment has a `Map` (a location id such as `bigmap`, `woods`, `rezervbase` or `sandbox_high`, or `default` for every map without its own entry), an `Item` and a `Count`. The game takes the payment from a single stack, so the count has to fit into one: up to 1 million roubles with Softcore's money stacks, but only 1 of a non-stackable item. Like car prices, the count goes up with bad Fence standing (×1.25 to ×4) and down with good standing (×0.95 to ×0.5), so a single non-stackable item can't be paid once Fence's modifier reaches ×2.

</details>

For exact balance numbers, backport quirks and what changed from 3.11, see [PORTING.md](PORTING.md).
