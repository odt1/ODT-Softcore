# Softcore: Proper Singleplayer Experience for SPT

Fun, Fair and Rewarding flea market, economy, crafting, and hideout vital **overhaul** mod for definitive single-player RPG experience and progression. Variety of SP-focused and anti-MMO quality of life tweaks included.

The mission of this overhaul mod is to make SPT *feel* like a proper single-player survival-RPG game with as few changes as possible, removing MMO annoyances and cheap flea market abuses, while saving overall tone and vibe, offering fun, thought out, fair and balanced progression and economy experience.

If you are too used to buying all your loadouts, items and keys on (fake)flea market, while totally ignoring trader and quest progression, abusing (fake)flea sales to generate free millions, and bored to death with cheap availability of items in stock SPT, this mod radically changes that aspect of the game. All items, even the cheapest, are valuable now.

In a way, it makes the game *easier*. In other ways - **harder**.

> Actually the name is a joke, it's not-so-softcore *at all*.

But most important of all, it offers fresh, engaging and fun singleplayer Tushonka experience. Enjoy the Softcore!

![Reviews](pics/reviews.jpg)


*New profile is highly recommended.*

While it's *very* opinionated out of the box (yet balanced with default settings interacting with each other), it remains *extremely* customizable with UI configurator, where everything can be tweaked or turned off to your liking.

---

## Softcore 4.0.0-beta.1 · Built for SPT 4.1.6 · Server mod only

> **Beta:** All systems seem nominal, but not thoroughly playtested.

**The short version:**
- **Pacifist, barter-only Flea**: Opens at level 5. No guns, armor, or ammo — only meds, food, barter goods, info items, and select keys/essentials, traded strictly for Found-in-Raid loot. Player selling is disabled. *Enjoy.*
- **Traders actually matter**: +5% better sell prices per Loyalty Level, shuffled buying categories, Skier trades in Euros, fairer case/LEDX barters, and 2× buy limits.
- **Zero-to-hero progression**: Start with Stash Level 1 and a Waist Pouch regardless of edition. Craft your way up to Gamma, upgrade your stash for 10× less cash, and unlock Collector at level 10 (with a couple of **[REDACTED]** surprises).
- **Anti-MMO Hideout**: 100× faster builds and crafts, 10× faster Moonshine/Water/Cultist Circle, GPUs that actually scale, and a generator that burns fuel 10× faster so you can't just leave it running forever.
- **Rebalanced & New Crafts**: Dozens of recipes tweaked for logic and fun, Cultist Circle fixed-rewards repeatable.
- **Scav Case Rework**: Cash runs swapped for lore-friendly booze (*Pevko → Vodka → Whiskey → Moonshine → Intel*), reward pools completely rescaled, 10× faster, junk filtered out, and every tier worth running.
- **Reworked Insurance**: Instant returns (10s check) and a 30-day claim window. **Therapist** is dirt cheap (5% cost, 60% return); **Prapor** is pricey but reliable (25% cost, 80% return).
- **Longer raids & solo co-op extracts** *(optional, off by default)*: Turn on 2× raid timers, 10-second car extracts, or solo co-op extracts for 1000 dollars.
- **Singleplayer QoL**: Bigger cases and secure containers, 10× ammo stacks, small cases in special slots, no anti-RMT drop/bring-in limits, and 0.2s examines.
- **[Built-in Browser Configurator](https://127.0.0.1:6969/softcore)**: Toggle, tweak, or completely disable **EVERYTHING** with a clean UI — no JSON hunting required.

---

## Installation

1. Close the game and stop the SPT server. Back up `SPT_Runtime/user/profiles/` if you're using an existing save.
2. Extract the release ZIP into your root SPT folder (next to `EscapeFromTushonka.exe`) so you end up with `SPT_Runtime/user/mods/ODT-Softcore/`.
3. Start the server, open the **[Softcore Configurator](https://127.0.0.1:6969/softcore)** in your browser to tweak anything you want, **save and restart the server**, then raid.

*Starting a fresh profile is strongly recommended. Level 1 stash and Waist Pouch rules only apply to new profiles — existing saves keep their current gear and stash upgrades while still getting everything else.*

---

## What's Inside

### Flea Market & Economy
The Flea unlocks at **level 5** and gets a complete personality transplant.
- **Pacifist listings**: Only meds, food, barter goods, and info items appear on the market — plus curated exceptions for craft/barter ingredients, quest gear, headsets, quest keys, and marked keys (including Corpse room and Rusted bloody keys). The base game's original bans still hold unless Softcore explicitly opens an item.
- **Barter-only, FiR-only**: Cash listings default to **0%** (SPT only falls back to cash when no suitable barter exists; bump this to 5–15% if you want a softer ride). Listings ask for random FiR or crafted items within a generous **±50%** value swing — check back after a few raids and you might stumble onto a ridiculous steal.
- **No selling on the Flea**: You can still list items, but nobody will buy them. Don't just flip this back off — the rebalanced traders are your new income stream. Want full hardcore? Flip **Disable the flea market** on to lock it at level 99 while keeping trader offers intact.
- **Clean handbook pricing**: Fixes old market snapshots stacking onto SPT's handbook pricing. Listings start pristine at **1.5× handbook value** (+0.8× markup on craft ingredients, 1.3× on generated listings, 2× on special/key lists) so looting and crafting still beat shopping. Ammo boxes are priced by the rounds inside, and Physical Bitcoins sit at a **₽100,000** handbook value.

### Progression: Stash, Secure Containers & Quests
- **Progressive Stash**: Every edition starts at **Stash Level 1**. Upgrades scale up to **50 / 100 / 150 / 200 / 250 rows**, cost **10× less cash**, and require **1 less trader Loyalty Level** (you still need the parts).
- **Progressive Secure Containers**: Start with a humble **Waist Pouch** and craft your way up through **Alpha → Beta → Epsilon → Gamma** in the Hideout. Peacekeeper no longer sells Beta, and these recipes work even if you disable the Crafting module.
- **Bigger Secure Containers** *(separate toggle)*: Waist Pouch **4×2**, Alpha **3×3**, Beta **4×3**, Epsilon **5×3**, Gamma **5×4**, Kappa **5×5** (Unheard Gamma and desecrated Kappa match; Theta stays vanilla).
- **Collector at Level 10**: Skip the massive quest chain. Hand in the usual streamer items plus two extra **[REDACTED]** endgame items.
- **De-annoyed Quests**: **Crisis** starts at level 30, **Drip-Out** drops to 10 hand-ins or 20 kills depending on the part, **Circulate** needs 50 sales, and **Colleagues – Part 3** accepts non-FiR keycards.

### Hideout & Crafting
Waiting 14 real-life hours for a virtual workbench in a singleplayer game is a crime.
- **100× faster builds & crafts** — a 100-minute craft takes 1 minute. **Moonshine, Purified Water, and the Cultist Circle** run **10× faster**.
- **10× fuel burn**: A full metal fuel tank lasts ~2 hours before bonuses. Remember to flick the generator off when you're done crafting!
- **Bitcoin Farm that scales**: **2× base speed** plus a massive **+50% speed boost per extra GPU** (vs stock ~4.12%). That's ~20 hours per coin with 1 GPU and ~47 minutes with 50 on stock SPT.
- **Skills & Cultist Circle**: Crafting XP scales **10×** to match shorter timers, severe muscle pain still lets you earn **25% Gym XP**, and all one-time fixed **Cultist Circle** rewards are repeatable.
- **Rebalanced & New Crafts**: Dozens of recipes tweaked for logic and fun (eTG-change crafts 2, and yes, toilet paper got nerfed), plus **9 new crafts**: Ophthalmoscope, CALOK-B, Adrenaline, 3-(b-TG), OLOLO, L1, Trimadol, Meldonin, and Obdolbos.
- *Mod compatibility*: Plays nicely with HideoutBackport (respects backported recipes before applying edits). **Include crafts added by other mods later** (on by default) speeds up late-loaded modded crafts too. Always collect in-progress crafts before updating Softcore or removing recipes!

### Scav Case Rework
**10× faster** runs, junk stripped out (**Better Rewards [SPT Fix]** removes cheap buyable attachments plus boss, quest, and broken items), and all cash tiers replaced with lore-friendly booze. Every tier has a clear purpose:

| Send the Scavs with | Common (≤₽20k) | Rare (₽20k–60k) | Superrare (₽60k–1.2M) | Vibe |
|---|---:|---:|---:|---|
| **Pevko** | 3 | 0 | 0 | Quick, cheap junk run |
| **Vodka** | 3–4 | 0–1 | 0 | Everyday roll with a shot at rare |
| **Whiskey** | 4–5 | 1–2 | 0 | Reliable rare hunter |
| **Moonshine** | 1–3 | 0–3 | 0–2 | High-variance gamble |
| **Intelligence** | 3 | 3–5 | 1 | Consistent big-ticket payout |

### Traders & Insurance
- **Loyalty pays**: Every Loyalty Level adds **+5%** to trader sell payouts.
- **Shuffled buying categories**: Therapist wants meds and household goods instead of random barter junk; bring valuables to Ragman and info items to Skier.
- **Skier uses Euros**: His rouble offers and quest rewards switch to Euros (you can still buy Euros from him with roubles). Switching it on or off converts your saved sales total cleanly on restart.
- **Better deals & Pacifist Fence**: Cheaper case barters (e.g. Peacekeeper's THICC case) and Therapist's LEDX dogtag trade, **2× buy limits** per restock (including Ref), and a **Pacifist Fence** stocking 30 curated supply offers instead of broken guns.
- **Reworked Insurance**: Instant returns (processed every **10 seconds**), **30-day** claim window, and a **50%** chance surviving gear skips attachment-theft rolls. Labs and Labyrinth remain uninsured.

| Trader | Cost (% of handbook) | Return Chance | Best For |
|---|---:|---:|---|
| **Therapist** | 5% | 60% | Dirt-cheap throwaway & quest kits |
| **Prapor** | 25% | 80% | Expensive loadouts you actually want back |

### Raids *(optional, off by default)*
Every raid setting ships **off**. Switch on the Raids section in the configurator and pick what you want; these are the recommended values.

- **2× Raid Length**: Take your time. Factory is 40 minutes, Customs 80, Streets 100 (applies to Scav raids and map mods too). Reserve and Lighthouse trains scale to match.
- **Solo Co-op Extracts**: No friendly Scav required — hand over **1000 dollars** and extract solo while still earning Fence rep and his gift. *(Watch your Fence karma: bad rep drives the price up! Customizable per map.)*
- **10-Second Car Extracts**: No more sweating behind a bumper for a full minute. Co-op and other extract timers are also configurable.

<details>
<summary>Note for Bot Placement System (BPS) & spawn mod users</summary>

Softcore doesn't reschedule stock bot waves, bosses, or airdrops, though spawn mods can read the doubled raid length. If you use **BPS 2.1.0**, Softcore sets raid times before BPS builds its schedules. For 2× raids, consider doubling `scavConfig.waves.nonWaveSpawnBotsLimitPerPlayer` (e.g. `20` → `40`) to raise the per-raid respawn budget without crowding the map, leave `stopSpawns` alone, and optionally enable `pmcConfig.waves.enable` (tweaking `secondsBetweenWaves`) for late-raid PMCs. Softcore does not edit BPS configs for you.

</details>

### Quality of Life & Inventory
- **Bigger storage cases** (med, food, mag, item, weapon cases) and a **5×5 Key Tool**.
- **Buffed SICC case**: Fits everything a Docs case takes, plus the Key Tool and its usual extras.
- **Special slots & backpacks**: Dogtag/injector cases, key tools, keycard holders, and wallets fit in special slots. Backpacks can carry cases again (backpack nesting limits stay intact).
- **10× ammo stacks** (with a bot ammo fix so AI aren't crushed by massive spare stacks) and **100,000** USD/EUR stacks (roubles stay 1M, GP coins 100).
- **No anti-RMT nonsense**: Raid drop limits and bring-in quantity caps are both removed by default (separate toggles, covers modded items too).
- **0.2s Examines**: Brings back examining unknown gear at a snappy 0.2 seconds (already examined items stay known).

---

## Customize Everything

While your SPT server is running, open **[https://127.0.0.1:6969/softcore](https://127.0.0.1:6969/softcore)** in your browser.
- Every section has its own master switch, plus a search across every setting and a modified-only filter.
- Open **Balance data** to edit prices, flea lists, trader barters, crafts, Cultist Circle recipes, Scav Case tiers, item sizes, and co-op extract fees using **in-game item names** (no hunting for 24-character Mongo IDs).
- Hit **Review & save**, then **restart the server and game**. Something not taking effect? Check the **[Startup Report](https://127.0.0.1:6969/softcore/report)** to see exactly what ran or got skipped.

Prefer a text editor? Everything lives in `SPT_Runtime/user/mods/ODT-Softcore/config.jsonc` and `data/*.jsonc`.

<details>
<summary>Manual balance file reference (`data/`)</summary>

| File in `data/` | Controls |
|---|---|
| `prices.jsonc` | Handbook price overrides |
| `flea.jsonc` | Listing categories, key/item exceptions, barter request rules (`Price: 0` excludes from requests) |
| `traders.jsonc` | Sell prices, buy categories, Fence lists, barter costs |
| `crafts.jsonc` | Edits to existing crafts (times are pre-speedup) |
| `recipes.jsonc` | Added crafts (times are pre-speedup; the `containers` group belongs to Progression and works with Crafting off; `Disabled: true` skips) |
| `cultist.jsonc` | Changed, removed, or added Cultist Circle fixed rewards (times are pre-speedup) |
| `scavcase.jsonc` | Launch costs, reward tiers, and filters |
| `items.jsonc` | Case sizes, stacks, special slots, SICC extras, examine exceptions |
| `raid.jsonc` | Co-op extract fees per map (`default` or location ID; paid from a single stack, affected by Fence karma) |

Use SPT item/class/trader names (e.g. `MEDKIT_IFAK_INDIVIDUAL_FIRST_AID_KIT`, `BARTER_ITEM`, `THERAPIST`) or 24-character IDs for modded items.

</details>

For exact balance numbers, backport quirks, and what changed from 3.11, see [PORTING.md](PORTING.md).
