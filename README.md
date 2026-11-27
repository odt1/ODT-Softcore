# Softcore

A "survival RPG" rebalance for Single Player Tarkov, focused on economy and crafting, with a sprinkle of extra features.

Version 4.0.0 is a from-scratch C# port for SPT 4.1 of the 3.11 TypeScript mod (branches `SPT310` and older). Its balance still comes from 3.11 and has not been played on 4.1 yet: [PORTING.md](PORTING.md) lists what ported cleanly and which decisions are still open. A new profile is highly recommended.

## Features

Flea market and economy:

- Flea base prices come from the handbook (trader) prices through SPT's own flea price generation, at SPT's level by default (handbook × 1.5, more for craft ingredients and keycards, never below what traders pay); SPT 3.x's "live" price snapshot is gone, and everything else is balanced around this.
- "Pacifist" flea market and Fence: meds, barter items, food and info items. The flea also has explicit craft/barter, quest-equipment, headset and key exceptions. BSG's flea-banned items stay off it even when another mod unlocks them.
- Barter-only economy: offers ask for found-in-raid or crafted items of similar value, with a wide random variance, so even an AA battery or a Crickent lighter is worth looting.
- The flea opens at level 5; offers are pristine; prices sit a bit above value.

Hideout and crafting:

- 100x faster construction and crafts, 10x faster moonshine, purified water and cultist circle, and a much stronger bitcoin farm. Fuel consumption is 10x to compensate.
- Progressive stash and secure containers: new profiles start with a level 1 stash and a waist pouch, and work up to Gamma through expensive but fair container crafts. The Collector quest is reworked so it no longer requires every other quest.
- A rebalance of about 40 vanilla recipes and nine new ones (Ophthalmoscope, CALOK-B, Adrenaline, 3-(b-TG), OLOLO, L1, Trimadol, Meldonin, and Obdolbos for your own underground lab).
- Scav case: alcohol-only launches with targetable value tiers and a reward pool cleaned of junk.

Traders, insurance and the rest:

- Traders pay more, with more per loyalty level; Therapist, Ragman and Skier buy different categories; hideout cases cost a fair price; Skier deals in euros.
- Insurance: Prapor is expensive with an 80% per-item return chance, Therapist is cheap with 60%; both schedule returns immediately, delivered on the next 10-second check. Returned items wait 30 days. Labs and Labyrinth still have no insurance.
- Bigger secure containers, stash and hideout containers, a SICC case that is a real upgrade over the documents case, and small cases in special slots.
- Unexamined items are back with a 0.2 s examine time, no backpack restrictions, no discard limit, no raid item limits, 10x ammo stacks, bigger money stacks.
- Easier Crisis, Drip-Out, Circulate and Colleagues 3. Optional Vitality, Sniper, Surgery, MagDrills and WeaponTreatment experience buffs remain available but are disabled by default.

## Install

Extract the release zip next to `EscapeFromTarkov.exe`; it contains `SPT_Runtime/user/mods/ODT-Softcore/`. Softcore is a server mod only.

Existing profiles:

- The progressive stash and secure containers only apply to profiles created after installing.
- With `Traders.SkierUsesEuros`, Skier's loyalty thresholds are in euros. On an existing profile, open `SPT_Runtime/user/profiles/<id>.json`, find `TradersInfo` → `58330581ace78e27b8b10cee` and divide `salesSum` by the euro price (134 roubles in SPT 4.1.6). Otherwise Skier jumps to a high loyalty level.

## Configuration

`config.jsonc` holds the settings, one section per game system: `General`, `Economy`, `Flea`, `Traders`, `Insurance`, `Hideout`, `Crafting`, `ScavCase`, `Progression`, `Miscellaneous`. Every section has its own `Enabled`. Multipliers and speeds use 1 for vanilla, and values that may be `null` use `null` for vanilla. Each option is described by a comment in the file; the descriptions come from the code, so the web editor shows the same text and writes the comments back when it saves. A missing `config.jsonc` is recreated with the defaults at the next server start. An existing unreadable or invalid config disables Softcore instead of applying defaults; the file is left untouched and the server log explains the problem. Sections and nested option objects must not be `null`.

The stash settings now belong to `Progression`, so they follow `Progression.Enabled` independently of `Hideout.Enabled`. Item and player/bot settings share `Miscellaneous.Enabled`. Older C# config copies need their four stash keys moved from `Hideout` to `Progression` and their `Items`/`Player` settings combined under `Miscellaneous`; there is no automatic migration for those pre-release layouts.

The balance data lives in `data/`:

| File | Used by | Contents |
|---|---|---|
| `prices.jsonc` | `Economy.HandbookPriceFixes` | Absolute handbook prices for single items |
| `flea.jsonc` | `Flea` | Handbook categories that may be listed, allow-lists, key lists, the classes barters may ask for, per-item barter rules |
| `traders.jsonc` | `Traders` | Sell price coefficients, buy categories, Fence classes, barter cost edits |
| `crafts.jsonc` | `Crafting.CraftChanges` | Changes to vanilla recipes |
| `recipes.jsonc` | `Crafting.NewRecipes`, `Progression.ProgressiveSecureContainers` | Recipes Softcore adds |
| `scavcase.jsonc` | `ScavCase` | Value tiers, launches, reward pool filters |
| `items.jsonc` | `Miscellaneous`, `Progression.BiggerStash`, `Progression.BiggerSecureContainers` | Grid sizes, stack sizes, special slot items, SICC extras, examine exceptions |

Items, base classes and traders are written as the names of SPT's `ItemTpl`, `BaseClasses` and `Traders` constants (for example `MEDKIT_IFAK_INDIVIDUAL_FIRST_AID_KIT`, `BARTER_ITEM`, `THERAPIST`), or as 24-character hex ids for items added by other mods. Hideout areas are `HideoutAreas` names (`Workbench`, `MedStation`, ...). A name that doesn't resolve is skipped with a warning in the server log and in the startup report (`/softcore/report`). `Note` fields are free text and replace comments, which the web editor can't keep.

A requirement is one of `{ "Item": ..., "Count": n }`, `{ "Tool": ... }`, `{ "Resource": ..., "Count": n }`, `{ "Area": ..., "Level": n }` or `{ "Quest": "<quest id>" }`. Resource requirements consume resource points rather than whole items. The craft editor retains native validation flags, edition restrictions and unfamiliar requirement types in an optional `Native` record; keep it when editing an existing requirement. Unknown output templates or invalid ingredients, tools and prerequisites reject the entire recipe or craft change, never just its cost or gate.

A craft change names the vanilla recipe by `Recipe` id and repeats its `Product` as a safety check (a mismatch skips the entry). Its operations run in this order: `Requirements` (replace all), `Need` (set the count of a vanilla requirement item), `Swap` (replace a vanilla requirement item by another), `AllCounts` (set every item count), `Add` (extra requirements), then `Count` (output), `Time` (seconds) and `AreaLevel`. Times are before the `Hideout` speed-ups, which apply on top.

A new recipe carries a `Group`. Recipes of group `containers` belong to `Progression.ProgressiveSecureContainers` and are added before the hideout speed-up, so `Hideout.CraftSpeed` divides their time (as in 3.11). All other recipes belong to `Crafting.NewRecipes` and keep their time as written. `Disabled: true` keeps an entry in the file without adding it.

Barter edits (`traders.jsonc` → `Barters`) match every offer of `Trader` selling `Item` whose barter contains `IfRequires`, and set every requirement count of that barter to `SetCount`, or to `round(count / DivideBy) + Add`.

Sell prices (`traders.jsonc` → `SellPrices`): per loyalty level, `buy_price_coef = BaseCoefficient + TraderBonus[trader] - StepPerLevel × (level - 1)`; a lower coefficient means the trader pays more.

### Web editor

The SPT server's web UI (`https://127.0.0.1:6969/`, administrator login) gets a Softcore editor at `/softcore`:

- Settings, one page per section. Every setting has its description and a control that fits it: a switch, a number with its unit and limits, a "Vanilla/Change" switch for values that can stay vanilla, a from/to pair. Unsaved edits and values that differ from the Softcore default are marked, with buttons to undo the edit or go back to the default. Settings that have no effect with the current values (their section, or the setting they depend on, is off) are greyed out with the reason. A search box finds settings across all sections, and a filter shows only the ones that differ from the default. Each section also shows what its features did at the last server start.
- Balance data: craft changes (every vanilla recipe next to its change and what the running server has), new recipes, and an editor for every other data file, with item, base class, trader and handbook category pickers by English name, reference lists as chips, and entries as rows or panels.
- The startup report (`/softcore/report`), feature by feature, with warnings and data problems.

Edits are drafts kept by the server across pages, tabs and page reloads, until saved or discarded. The top bar counts them; its button lists every change (old and new value) and saves or discards them all. Saving writes and flushes a complete temporary file before atomically replacing the active file, keeping its previous version as `.bak`, and refuses a file that changed on disk after the editor loaded it (use the reload button first). Shared edits and saves are synchronized; edits arriving during a save remain dirty unless included in its snapshot. Selected craft forms refresh when another tab changes the same recipe; a stale edit is rejected with a retry message rather than overwriting the other tab. `config.jsonc` is written with its comments; data files keep their first line, and their `Note` fields replace other comments.

Softcore applies its changes during server startup (an early balance pass and a late item pass), not when settings are saved, so saved edits apply after a server restart; the game loads its data at launch, so restart it too. A chip in the top bar says when the saved files differ from what the server is running. All files are also listed in SPT's built-in config editor (`/configs`) as "Softcore: ...", as a raw JSON fallback; saving there drops the comments.

## Development

The mod is built inside the SPT mod workspace (`C:\Projects\SPT`, checked out at `mods/Softcore`): it imports the workspace's root `Directory.Build.props` and `build/*.targets`, which provide the SPT references, deploy and packaging. It doesn't build on its own.

- `just build Softcore` builds Debug and deploys to `SPT_Runtime/user/mods/ODT-Softcore`; `just package Softcore` makes the release zip in `dist/`.
- Debug builds put a `softcore.devpath` file next to the dll pointing at this `Server/` folder. Softcore then reads and writes `config.jsonc` and `data/` here, not in the install, so web edits land in the repository and a deploy can't overwrite them. Release builds don't contain the file.
- The 3.11 TypeScript source is on the `SPT310` branch; the workspace keeps a read-only checkout at `ref/ODT-Softcore-SPT310`.
- From the workspace root, `dotnet run --project mods/Softcore/tests/Softcore.Regression -p:SptDeploy=false` runs the offline correctness regressions. It uses upstream reference data and matching installed SPT assemblies read-only, writes only to a unique scratch directory and build outputs, and does not deploy, start the server or access profiles.

Code layout:

- `SoftcoreMod.cs` is the entry point (`OnLoadOrder.TraderCallbacks - 1`, 699999). That is the last slot before SPT generates Fence's assort, which is the first handbook price lookup of the startup, so Softcore sees SPT's `PostDbLoadService` (200000) and every content mod that loads earlier, such as WTT (`Preload + 2`/`+ 3`) and VisitAPI (300000). The load order is in PORTING.md, "Load order (2026-11-27)". It loads the files and runs the modules in a fixed order. Economy runs first, because SPT builds its handbook price cache on the first price lookup and never rebuilds it. Progression and vanilla craft changes run before Hideout; new non-container recipes run after it (see recipe groups above). `SoftcoreLateLoad.cs` runs the idempotent Miscellaneous item/global edits at `OnLoadOrder.PostLoad + 100` and then writes the combined startup summary. That pass covers content that mods add after the main pass, such as WTT's deferred slots, secure-container filters and calibers at `PostLoad`; deliberately later mods can still override it. Ammo, skill and bot-ammo multipliers stay in the early pass and are not repeated.
- `Modules/` has one class per game system. Each feature is one `run.Feature(name, enabled, () => ...)` call; the runner skips disabled features, catches exceptions, collects warnings and builds the startup report shown on `/softcore/report` and on each section's settings page.
- `Core/` holds the config and data models, file access, name resolution (`Refs`) and small database helpers (`Db`). The `[Section]`, `[Setting]` and `[Ref]` attributes on the models are the only description of a setting or data field: the web editor builds its forms from them by reflection, and `ConfigWriter` turns them into the comments of `config.jsonc`. A new setting is a property with a `[Setting]` in its options class, plus the code in its module that uses it.
- `Web/` holds the layout and pages; `Web/Editing` the reflection catalog of settings, the draft session (saved, draft and running version of every file) and change summaries; `Web/Components` the setting row, the generic data editors and the pickers; `SoftcoreConfigProvider` the `/configs` registration.
