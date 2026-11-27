# Porting notes: 3.11 → 4.0.0 (SPT 4.1)

Status of every 3.11 feature after the C# rewrite, verified against SPT 4.1.6 (server `731d7a2`, EFT 0.16.9.40743). The 3.11 source is the `SPT310` branch (`c240d1e`, "WIP 3.11").

Smoke test on 2026-11-26 with the author's install (about 26 other mods): 62 features applied, 1 applied with a warning, 0 failed, 1 disabled by config (`Flea.DisablePlayerSales`). The running server served the expected recipes, grids, stacks and globals, and of the 100 cheapest flea offers in the barter-items category, 90 asked for items (the cash ones were the cheapest items, as in 3.11). Not tested yet: a raid, a craft, a trade, an insurance return and Fence's assort. The web editor was tested in headless Edge on 2026-11-27: editing settings, a craft change, a data list and a price; review, save (with comments kept in config.jsonc), discard, and drafts surviving navigation and page reloads. The 4.1 sanity pass of the same day (decisions 3, 14, 15 and 18 to 22, and the flea price fix) ran on the server: 64 features applied, 1 with a warning (6), 0 failed, and the served flea prices match (22). The Progression and Miscellaneous pass of the same day (decisions 23 to 27, including the backpack fix) also ran on the server: 62 features applied, 0 warnings, 0 failures, with Crafting disabled in the user's config. The startup report grouped the moved features correctly, and served items/globals confirmed the changes; see the sanity-check section below.

Legend: **ported** = same behaviour as 3.11; **ported, new mechanism** = same intent, different 4.1 API; **decide** = needs a design decision from you; **dropped** = not carried over.

## Open decisions

These are the items that could not be ported cleanly. The port picked the option in bold so that the mod runs, and each one is yours to confirm or change.

1. **Skill experience buffs disabled by default (user decision, 2026-11-27).** The implementation and optional setting remain, but both the shipped config and the C# default have `Miscellaneous.SkillExpBuffs: false`. This leaves Vitality, Sniper, Surgery, WeaponTreatment and MagDrills action values untouched by Softcore. If explicitly enabled, the port still applies the documented MagDrills ×10 that the old TypeScript `Object.values(MagDrills).forEach(x => x * 10)` failed to write.
2. **Bot ammo stack fix: gameplay verification deferred.** 3.11 divided `secureContainerAmmoStackCount` once per ammo item, which drove it to 0 or 1 in practice. The port divides once: the vanilla 20 becomes **2** with the ×10 ammo stacks. The user has not confirmed the resulting loadouts. A separate pass must monitor server-generated bot inventories and ammunition with `acidphantasm-progressivebotsystem` enabled; the current option and division remain unchanged until then.
3. **Gym with severe muscle pain.** Resolved, nothing to decide. The client gives `exp × (1 − GymEffectivity)` per workout (`WorkoutBehaviour.cs:336` in the 0.16.9 decompile), so `GymEffectivity` is the share lost: vanilla 1 for severe pain (no training), 0.5 for mild pain. The 3.11 value **0.75** is the "25% efficiency" its comment promised. The setting's description now says so.
4. **"sellingOnFlea".** The 3.11 comment said false meant "no selling on flea". Its code did nothing when false and set the sell chance to 0 when true. The port keeps the code's behaviour under an honest name, `Flea.DisablePlayerSales` (default **false**, i.e. player offers sell as in vanilla). In 3.11 most items could not be listed anyway, because of the pacifist blacklist.
5. **Disabling the flea.** In 3.11, `disableFleaMarketCompletely` returned early and skipped every economy option, including the price rebalance and the barter economy. Now `Flea.Disabled` skips only the Flea section, and **Economy (handbook prices) still applies**.
6. **eTG-change recipe.** The 4.1 vanilla recipe no longer uses CALOK-B, so `Need CALOK-B: 2` has nothing to apply to. The output count of 2 still applies. This is the one warning in the startup report.
7. **Recipes that now have two variants.** These four craft changes are pinned to the first recipe in 4.1's `production.json`, which is what 3.11's first-match lookup would pick. The other recipe id is in each entry's `Note` in `data/crafts.jsonc`.
   - Emergency water ration (Water collector, not Kitchen)
   - 0.6L water bottle (Water collector, not Kitchen)
   - Hawk gunpowder (the matches recipe)
   - Printed circuit board (the gas analyzer recipe)
8. **Vanilla recipe drift.** Many recipes changed between 3.11 and 4.1 vanilla (for example, 23x75 Zvezda moved to Workbench level 3 with 7 rounds). Changes that replace all requirements override the new vanilla recipe. Relative ones (`AllCounts`, `Need`, `Count`) now apply to the new vanilla values. `/softcore/crafts` shows vanilla, the change and the running server side by side for this review.
9. **Secure container recipe times.** As in 3.11, container recipes are added before the hideout speed-up, so `Hideout.CraftSpeed` divides them: Alpha 56 s, Beta 108 s, Epsilon 350 s, Gamma 612 s. The other new recipes keep their written times, for example CALOK-B 48 s. That asymmetry was in 3.11 too.
10. **Unfinished recipes.** P22, PNB, SJ9 and SJ12 were defined in 3.11 but never registered, and all four produce 3-(b-TG), apparently copy-paste work in progress. They are in `data/recipes.jsonc` with `Disabled: true`.
11. **Cultist circle container progression: checked, no further edit needed.** 3.11 redirected a waist-pouch-to-Kappa direct reward to require Kappa instead. SPT 4.1.6 has no waist-pouch direct reward, so that rewrite has nothing to do. The completed Hideout audit found only two secure-container output swaps among all 43 direct rewards: Unheard Gamma to normal Gamma, and Kappa to desecrated Kappa, neither creating a container from cheaper non-container inputs. Native random/task reward validation also rejects the secure-container base class. No new progression bypass was found in those paths; actual rituals have not been played.
12. **Collector start conditions.** In 4.1, Collector has 136 quest prerequisites. All of them are replaced by a single level ≥ `Progression.CollectorStartLevel` (10). The added Gamma hand-over condition now has an empty `parentId`; 3.11 used `5448bf274bdc2dfc2f8b456a`, a base class id, which looked like a copy-paste.
13. **Fence MedicalSupplies workaround.** 3.11 kept MedicalSupplies out of `itemTypeLimits` and `preventDuplicateOffersOfCategory` because it broke Fence. The port keeps the workaround, untested on 4.1.
14. **BSG flea blacklist.** 3.11 used a hardcoded snapshot from 3.10.2 (353 items) to blacklist Fence items and to warn about "BSG blacklist unlocker" mods. The port reads the list at every start from SPT's vanilla `SPT_Data/database/templates/items.json` (`Core/BsgFleaBlacklist.cs`, about 0.1 s): 719 items in 4.1, every 3.10.2 entry still among them. Items added by mods count if they aren't sellable when Softcore loads. The startup report shows it as General → "BSG flea blacklist", and it warns again when another mod already unlocked vanilla-banned items, or when SPT's `enableBsgList` is off (SPT then unlocks everything at 200000, before Softcore, so other mods' unlocks can't be told apart and only that warning is shown). One behaviour change from 3.11: barter requests now skip BSG-banned items even when a mod unlocked them, unless a Softcore allow-list opened them; 3.11 only warned. Fence uses the same list.
15. **Stale list contents.** Checked against 4.1 on 2026-11-27:
    - Quest keys: rebuilt from Better Keys NG 1.8.0 (the installed version, the same data as its GitLab main), using every key that its `db/*.json` gives a quest. Added: Military checkpoint (Trust Regain), Health Resort universal utility room (Wet Job - Part 5), Knossos LLC facility (Hidden Layer, Offensive Reconnaissance), Pinewood hotel room 206 (Debtor) and Corpse room (Keepers Word, Labyrinth).
    - Not added: the 11 keys 3.11 had commented out "for balancing", plus the second Machinery key id (`KEY_MACHINERY_TECH`), which is kept out like the first. Also not added: the key to the closed premises of the Health Resort (a quest item) and Mysterious room marked (already in `MarkedKeys`).
    - Kept although Better Keys lists no quest for them: Kiba Arms inner grate and outer door, Object #21WS, Rogue USEC barrack, Water treatment plant storage room and Missam forklift. Remove them if they were only ever there as quest keys.
    - Better Keys has no entry at all for 41 of 4.1's 241 keys, mostly safes and car keys plus the Labyrinth key, so a quest key among them would be missed. It also counts the Rusted bloody key as a marked key; Softcore's `MarkedKeys` doesn't.
    - Handbook categories: none added or removed since 3.11.4, and no item moved between an allowed and a blocked category. 24 items are new in allowed categories. 22 of them are BSG flea-banned and stay off the flea: dogtag variants, posters, figurines and the BattlePass crates. The other two, Labrys research notes and the Thumb drive with military data, are now offered.
    - The examine exceptions: see (25).
    - The 29 individual flea allow-list entries are checked in the Hideout and flea-list sanity section below. The scav-case reward blacklist still needs its separate audit.
16. **Numbers in descriptions.** These numbers were originally computed for 3.x. In 4.1 the euro is worth 134 roubles, and the vanilla handbook price of a Physical Bitcoin is 1,444,322 (Softcore sets 100,000). The trader payout percentages and Fence comparison are now checked in the Traders and Insurance sanity section below; the skill-independent payout rises by five percentage points per loyalty level, not five percent. The bitcoin farm examples are now checked against the 4.1.6 server formula in the Hideout sanity section below, and the shared help text gives current times and the native storage cap.
17. **Overlap with your other mods.** Not checked: `acidphantasm-itemlimitsbegone` (raid item limits), `DrakiaXYZ-GildedKeyStorage` (key and case slots), `LootNormalizer`, `LacyPvETweaks` (recipes and quest tweaks, off in your config) and `SkillDistribution`.
18. **Secure container variants.** 4.1 has three secure containers 3.11 didn't size:
    - The Unheard Gamma (`SECURE_CONTAINER_GAMMA_TUE`), which the cultist circle swaps for a normal Gamma.
    - The desecrated Kappa (`SECURE_CONTAINER_KAPPA_DESECRATED`), which the cultist circle makes from a Kappa. Without a size, the swap would turn a Softcore 5x5 Kappa into a 3x4 one.
    - Theta, a reward of the two "PVE ZONE" quests (Decisions Decisions, Between Two Fires). It has two grids, 4x2 and 1x2.

    The port gives the Unheard Gamma and the desecrated Kappa the **same sizes as Gamma and Kappa** (`Grids.SecureContainers`). **Theta stays vanilla by the user's decision of 2026-11-27**; `Grids` only sets an item's first grid. The other container sources are as in 3.11: Peacekeeper sells Alpha ($7,566, $7,386 in 3.11, one per restock) and Beta (the same barter as in 3.11) at LL2, and Softcore takes out only Beta; The Punisher - Part 6 gives Epsilon and Collector gives Kappa. No vanilla craft, achievement or prestige reward gives a secure container. SPT's gift code KAPPA4U gives a Kappa to whoever types it.
19. **Crafting skill from craft time.** `Hideout.HideoutSkillExpMultiplier` divides SPT's `hoursForSkillCrafting` (28800 s of crafting per Crafting skill point, which also feeds Intellect). Its old name said Hideout Management, but that skill gets a fixed `SkillPointsPerCraft` per finished craft (`HideoutController.cs:879-951`); the setting is now labelled "Crafting skill exp". With crafts 100 times faster and the threshold divided by only **10**, a craft gives a tenth of its vanilla time-based Crafting experience, as in 3.11.
20. **Flea prices outside the handbook rule.** Two SPT config lists still bend it:
    - `itemPriceOverrideRouble` sets fixed prices at startup. SPT's flea price generation (see 22) was meant to replace them for every item with a handbook price, but it adds to them instead. Softcore therefore drops the four entries for items with a handbook price, so the generation prices them. Only the Large Christmas gift, which has no handbook price, keeps its fixed 200,000.
    - `itemPriceMultiplier` scales single offers: the 5.45x39 BP ammo pack (30 pcs) ×5 and the T-7 thermal goggles ×1.2. Both are outside the pacifist categories.

    `Flea.PriceMultiplier` scales only the default price range, not packs (0.5% of offers in 4.1, 6% in 3.11) or presets, as in 3.11. **All left as they are.**
21. **Barter request classes in 4.1.** The class filter blocks every class node that isn't listed, so new classes are blocked until you add them. Two classes under listed ones are blocked: Stimulant (21 items, also blocked in 3.11) and the new DialogItem (4 disks, all quest items or flea-banned). **Nothing added.**
22. **Flea price level: SPT's defaults, your decision of 2026-11-27.** `Economy.FleaPricesFromHandbook` now uses SPT's own flea price generation, which has been on by default since SPT 4.0.0, instead of turning it off and copying handbook prices. SPT 3.x priced the flea from `prices.json`, a dump of the live market. 4.1 still ships that file (2,613 prices, a median of 2.36 × handbook), and the generation is meant to replace it at startup (priority 900000).

    **SPT 4.1.6 bug, worked around.** The generation writes with `DictionaryExtensions.AddOrUpdate`, which adds to an existing value (`dict[key] += value`) instead of replacing it. So in plain SPT every item in `prices.json` costs its live-dump price plus handbook × 1.5. Observed on the running server: Dorm room 114 was served at 390,042, which is 2 × 163,446 (the dump price, doubled by the quest key multiplier) + 21,050 × 3. Only the 1,463 items missing from the dump came out at a clean 1.5. Softcore now removes the price-table entries of every item with a handbook price (2,621 with your mods) before the generation runs. The Flea section's price changes do the same for their items. Not reported upstream yet.

    `FleaBaseMultiplier` and `CraftIngredientMarkup` are empty (= SPT's values) and `NeverBelowTraderPrice` is on, as in SPT. Compared with 3.11's handbook × 1, flea base prices are now:
    - handbook × 1.5 for most items;
    - × 2.3 for craft ingredients, the items hideout recipes use (239 in vanilla 4.1);
    - × 2.5 for keycards (× 3.3 if crafts use them) and × 1.8 for the Dorm room 314 marked key;
    - at least what the best trader pays, with Softcore's better sell prices.

    Offers then cost `Flea.PriceMultiplier` (1.3) on top, about 1.95 × handbook for most items.

    What follows from it:
    - Barter requests are matched by flea price, so most trades stay item-for-item fair. Craft ingredients and keycards count for more as requests, so offers ask for fewer of them.
    - The allow-list and key multipliers (×2) now apply to SPT's price: handbook × 3 for most allow-listed items and quest keys. The Abandoned factory marked key is in both key lists and gets both multipliers.
    - `BarterRequestPrices` are absolute and were set for handbook × 1. The microcontroller board and the Far-forward GPS amplifier are craft ingredients, so they come out about 5% above their listed price. At level 1.5 the textbooks, the Lega medal and the bitcoin sit a third below ordinary items, relative to 3.11, so offers ask for more of them. **Left as they are for now** (your decision of 2026-11-27). The alternative is to read each rule as a price at level 1 and multiply it by `FleaBaseMultiplier`, which keeps the 3.11 relations at any level. That is one line in `FleaModule.SetFleaPrice`, plus a few more to subtract the craft markup.
    - The case key (Skier's contraband case key) is served at 2,471,824. Three settings stack on it: its `prices.jsonc` handbook price of 650,480 (32,524 × 20), the allow-list × 2, and the craft markup: 650,480 × (1.5 × 2 + 0.8). In 3.11 it was 1,300,960. **Not changed.**
    - Items that other mods add get handbook-based prices too, because the generation runs last. Since the load-order move (see "Load order (2026-11-27)"), Softcore clears the flea prices that mods loading before 699999 write (WTT, ItemPropertyBackport), so the SPT bug no longer sums them. A mod that writes a flea price later than that is still summed.

    Checked on the running server, 2026-11-27: 3,762 items at handbook × 1.5 and 239 at × 2.3. Quest keys are at × 3 and keycards on the quest list at × 5. The rule prices are exact (bitcoin 100,000, Lega medal 900,000, current converter 4,924,000), except the microcontroller board at 1,560,000 and the GPS amplifier at 2,222,000 because of the craft markup. Two Christmas gifts are at × 1.5 of a lower handbook price that something other than Softcore sets at runtime (5,000 and 20,000 instead of 25,000 and 50,000).

23. **Backpack restrictions in 4.1.** 3.11 recognized restricted containers by the ammunition case in their first grid's exclusion list. 4.1 excludes the ammunition case nowhere, so the 3.11 rule matches no container and `Miscellaneous.RemoveBackpackRestrictions` would do nothing. The port now takes any case (an item of class SimpleContainer: medicine case, item case, money case, ...) in an exclusion list as the marker. In 4.1 that matches 43 of the 45 backpacks and nothing else. The two left alone are the LBT-2670 med pack, which takes only meds and excludes nothing, and the NICE COMM 3 BVS frame, which excludes all backpacks and cases by class. The port clears the exclusion lists of every grid, not only the first one; 10 of the 43 backpacks have more than one grid. As in 3.11, the cleared lists include secure containers, so backpacks take those too. **Cleared completely, as in 3.11.** Alternative: keep secure containers excluded. The 4.1 client also limits backpack nesting to `ItemsCommonSettings.MaxBackpackInserting` (7, new in 4.1; `ItemManipulator.cs:1412`).
24. **Features vanilla 4.1 already has.**
    - Signal pistol: both pockets with special slots (`POCKETS_1X4_SPECIAL` and the Unheard `POCKETS_1X4_TUE`) already take the ZiD SP-81 and its flares in 4.1, so `Miscellaneous.SignalPistolInSpecialSlots` changes nothing. Special slot items are kept on death (`lostondeath.json` → `specialSlotItems: false`), as the description says. **Removed at the user's request on 2026-11-27**, including the setting and unused signal-pistol data list; the vanilla slot permission remains.
    - Reshala's golden TT: 4.1 already gives it to him about 93% of the time (holster weights 15,325 of 16,546; 81% in 3.11). **The guaranteed-TT feature and setting were removed at the user's request on 2026-11-27.** Reshala now keeps the vanilla pool unless another mod changes it.
    - The small cases (dogtag case, injector case, key tool, keycard holder, both wallets) are still not allowed in vanilla special slots, so that feature still matters.
25. **Unexamined items in 4.1.** 3,831 of 4,553 items are examined by default. `Miscellaneous.UnexaminedItems` reverts all of them except the exception classes (built-in inserts, magazines, cylinder magazines, armor plates) and the 6 listed items. This also affects the new Flyer and DialogItem classes (39 posters and 4 disks), the RShG-2 and its rocket, and existing special items such as the compass, multitool, Mark of the Unknown and planting kit. Missing entries in the 3.11 BaseClasses enum do not by themselves prove a class is new; all four special items already exist in its ItemTpl enum. It also includes items nobody examines by hand: all 6 pocket items, 7 of the 9 stashes and 5 of the 12 secure containers. Unknown: whether unexamined pockets, stashes or secure containers show any problem in game; 3.11 could not be compared, because its items.json is in Git LFS. **Exceptions unchanged.** Alternative: add `POCKETS`, `STASH` and `MOB_CONTAINER` to `ExaminedExceptions.Classes`.
26. **Progression data in 4.1.** Compared with SPT 3.11.4:
    - Editions: 9, as in 3.11, two profile templates each. `ProgressiveStash` and `ProgressiveSecureContainers` cover every stash and secure container they start with, including the Tournament edition's tournament container and SPT Developer's desecrated Kappa.
    - Stash area: unchanged. Levels 2 to 4 cost 2.5M ₽, 8.5M ₽ and 200k € plus items, and need LL3 and LL4 traders; Softcore makes that 250k ₽, 850k ₽ and 20k €, and LL2 and LL3.
    - Quest tweaks: Crisis, the four Drip-Out quests, Circulate and Colleagues - Part 3 have the same values and condition ids as in 3.11. Collector has the same 136 quest prerequisites and 39 hand-overs.
    - Prestige (4 levels, up from 2 in 3.11) needs Collector, level 55, skills, hideout levels, 20M roubles and a quest named New Beginning. A prestige wipes the profile, and the new one comes from the profile templates Softcore edited, so it starts again with a waist pouch and stash level 1 (inferred from `PrestigeController.ObtainPrestige` and `CreateProfileService`, not tested). The New Beginning quests are not in SPT 4.1.6's `quests.json`, so whether prestige can be reached at all is unknown. **Nothing changed.**
27. **Items added after Softcore.** The server smoke test confirmed that every vanilla item has the configured 0.2 s examine time and no discard limit, and every vanilla item still examined by default belongs to the configured exceptions. The live database also contains 218 mod-only items with discard limits, 945 mod-only items with another examine time, and three WTT-ContentBackport backpacks with exclusion lists. These were not covered by Softcore's early item pass. **Resolved by the user-approved refactor below, and the load order is now traced** (see "Load order (2026-11-27)"): WTT adds its items at `Preload + 2`, after Softcore's old `Preload + 1`, and its deferred slots, filters and calibers at `PostLoad`. Economy remains early, while the idempotent Miscellaneous item/global edits run at `OnLoadOrder.PostLoad + 100`. Discard limits now use the native global switch, covering later item templates without modifying their `DiscardLimit` values. Mods with an even later priority can still override the results.

28. **Restriction overlap and refactor (applied, user decision of 2026-11-27).** The [GitHub source](https://github.com/acidphantasm/itemlimitsbegone-csharp/blob/master/ItemLimitsBegone.cs) was fetched after web reads were authorized; its three restriction changes match the installed DLL, and its load priority is `OnLoadOrder.PostLoad + 10`. The installed `acidphantasm-itemlimitsbegone.dll` was also inspected locally: **observed**, SHA-256 `3ec11f0cf242490727399c318c1f0958cf8f6b094b804c9017e1dedabc84b8b5`, `ItemLimitsBegone.ItemLimitsBegone.EditGlobals`, RVA `0x206C`. It sets `RagFair.ItemRestrictions[].MaxFlea` and `MaxFleaStacked` to 2,147,483,647, sets `RestrictionsInRaid[].MaxInRaid` and `MaxInLobby` to the same value, and sets `ItemsCommonSettings.MaxBackpackInserting` to 42. These are all the changes in that method; it does not change `DiscardLimitsEnabled`, item `DiscardLimit` values or backpack grid filters. The GitHub comparison establishes the same mutations, not byte-for-byte build identity.
    - Overlap: Softcore's `RemoveRaidItemLimits` empties `RestrictionsInRaid` instead of raising its caps. The installed mod also removes practical caps for those entries, but adds flea-listing quantity and backpack-nesting changes that Softcore does not make. Neither of those is the same restriction as whether a backpack accepts a medicine case.
    - Discard switch: **observed** in the SPT-remapped EFT 0.16.9.40743 `Assembly-CSharp.dll` (SHA-256 `ee25cee1259777b38ed8b3e7841fdc2db3c98540b1469fa539b1ff183476e436`), `EFT.ItemFactory.GetDiscardLimits` at RVA `0x476EAC` returns an empty dictionary when `DiscardLimitsEnabled` is false; `EFT.InventoryLogic.Item..ctor` at RVA `0x554C14` does not apply a template's nonnegative discard limit when that switch is false. **Inferred:** switching it off covers later mod-added templates as well, unlike the early per-item loop. This controls anti-RMT discard restrictions, not which equipment is lost on death or raid item quantity caps.
    - Applied: the three existing restriction options remain separate. `RemoveDiscardLimit` sets `globals.Configuration.DiscardLimitsEnabled = false`; when disabled it does not force the switch back on. `RemoveRaidItemLimits` still sets `RestrictionsInRaid = []`. Case-filter edits, container sizes, SICC/special-slot filters, examination and currency stacks run in the late pass; ammo/skill multipliers and bot-ammo division run only in the early pass. Flea-listing quantity limits and backpack nesting were not added to Softcore or changed by this refactor.
29. **Other mods that Softcore now overrides (load-order move, 2026-11-27).** Since the main pass moved to 699999, three installed mods that used to overwrite Softcore now run before it, and Softcore's settings win. Details in "Load order (2026-11-27)".
    - HideoutBackport (`com.zezinho.hideoutbackport`, `Preload + 1`, sorted after Softcore by GUID) copies absolute production times from its `data/production.json`. Before the move, 199 of 218 vanilla recipes were served at vanilla time although the report said "Craft speed applied". Now every recipe is sped up, starting from HideoutBackport's times.
    - ItemPropertyBackport (`Preload + 4`) writes newer-EFT values into 307 items, e.g. M855 `StackMaxSize: 80`. Before, 152 of 208 vanilla ammo types had its stack size instead of Softcore's ×10. Now ×10 applies to its value: M855 stacks to **800**, not 600. Its `db/prices.json` also overwrote Softcore's ammo-box handbook prices with 1000 and its flea prices were summed by the SPT bug (Vulkan-5 at 479,874.5 = 260,138 + 146,491 × 1.5). Now they come out at handbook × 1.5. Its flea ban of VOG-25 no longer beats Softcore's allow-list.
    - archangelwtf-contentbackportprestiges (`Preload + 3`) clears Collector's start conditions and adds 12 of its own (loyalty 4 with six traders, Fence standing 3, four quests). Before the move this replaced Softcore's "start at level 10" (**inferred** from the code and priorities; the served quest was not captured). Now Softcore replaces those 12 with level ≥ `Progression.CollectorStartLevel`. If the backport's requirements should win, `Progression.CollectorRedone: false` does that, but it also drops Softcore's extra Collector hand-over.

## Confirmed balance boundaries (2026-11-27)

- Player skill action buffs are disabled by default; their implementation and opt-in switch remain. This does not disable Hideout's separate time-based Crafting experience compensation or change another mod's skill settings.
- Bot-ammo division is not gameplay-validated. Its dedicated future test must use `acidphantasm-progressivebotsystem` with server/loadout monitoring; no bot generation or server monitoring is part of the Hideout/flea-list audit.
- Theta keeps its vanilla two-grid size. The new key case also remains unchanged; no size, SICC or special-slot permission was added for it.
- The inherited insurance attachment-threshold bug stays as is. Existing flea absolute-price exceptions, multipliers and craft-ingredient markups also stay as is; checking an allow-list does not authorize repricing it.
- “Examination exceptions unchanged” means leaving `data/items.jsonc` → `ExaminedExceptions` as written: built-in inserts, magazines, cylinder magazines, armor plates and six BEAR/USEC dogtag templates are not made unexamined. It was a suggestion to consider additionally exempting pocket, stash and secure-container templates, not a change already applied. No new exception is added in this pass.

## 4.1 settings Softcore doesn't use yet

Keys that are new since SPT 3.11.4 or could carry further features. Entries already used by Softcore are marked as such; the rest are left alone.

- `ragfair.json`:
  - `dynamic.generateBaseFleaPrices`: now used by `Economy.FleaPricesFromHandbook`; see (22). The per-item and per-class multipliers (`itemTplMultiplierOverride`, `itemTypeMultiplierOverride`) aren't Softcore settings yet.
  - `offerListingTaxMultiplier` (-1 = vanilla): scales the fee for listing your own items.
  - `dynamic.offerItemCount`: now per class; ammo boxes have their own 0 to 3.
  - `dynamic.pack.chancePercent`: pack offers, down from 6% to 0.5%.
- `hideout.json`:
  - `overrideCraftTimeSeconds` and `overrideBuildTimeSeconds` (-1 = off): caps on every craft and construction time, applied at 200000, before Softcore's speed-ups since the load-order move.
  - `craftingExpAmount` (12.5, versus old `expCraftAmount: 10`): unscaled Crafting experience for alternating between two recipes in the same area, left at the native 4.1 value. `craftingExpForHoursOfCrafting` (3.75) exists too, but 4.1.6 never reads it.
  - `hideoutCraftsToAdd`: SPT's own way to add a recipe by copying an existing one. SPT applies it at 200000, before Softcore since the load-order move: the copies get Softcore's craft speed from the speed-up sweep, and they appear among the recipes `/softcore/crafts` lists as vanilla.
  - `hideoutLootCrateCraftIdsToUnlockInHideout` (new): three recipe ids. `PostDbLoadService.UnlockHideoutLootCrateCrafts` clears their `Locked` flags at 200000 (before Softcore since the load-order move; Softcore doesn't touch `Locked`); these open the Epic supply crate, the box and the contraband case. It does not add their ingredients to the flea or alter reward pools. Left at SPT's defaults.
  - `runIntervalValues` (60 seconds in raid, 10 out of raid) supplies the runtime `runIntervalSeconds`; raid start/end rewrites that interval. The existing `updateProfileHideoutWhenActiveWithinMinutes` (90) limits periodic processing to recently active profiles. No extra update-rate setting was added.
  - `cultistCircle`: `craftTimeOverride`, `rewardPriceMultiplierMinMax` (0.7 to 1.4), `maxRewardItemCount`, `bonusChanceMultiplier`, `rewardItemBlacklist`, `directRewardStackSize`, `currencyRewards`, `highValueThresholdRub` and `hideoutCraftSacrificeThresholdRub`. Softcore only changes the craft times. 4.1 has 43 direct rewards, up from 23 in 3.11. `rewardPriceMultiplerMinMax` and `craftTimeThreshholds` were renamed to `rewardPriceMultiplierMinMax` and `craftTimeThresholds`; they are not newly invented controls. A nonnegative `craftTimeOverride` overrides normal/bonus ritual durations, but direct swaps return their own time before that check.
- `globals.json`:
  - `DiscardLimitsEnabled` (true): when false, the client ignores every item's discard limit (`ItemFactory.cs:366`, `Item.cs:584`). It is now used by `Miscellaneous.RemoveDiscardLimit`, replacing its per-item -1 loop.
  - `ItemsCommonSettings.MaxBackpackInserting` (7, new): how deep the client lets backpacks nest; see (23).
  - `RestrictionsInRaid`: 215 entries, 18 more than in 3.11 (the Labrys keycard and research notes, the RShG-2, the new key case, ...). `Miscellaneous.RemoveRaidItemLimits` empties the list.
- `lostondeath.json`: `wipeOnRaidStart` (new). `specialSlotItems` (false) keeps special slot items on death, and `equipment.SecuredContainer` does the same for the secure container.
- Items new in 4.1 that Softcore's lists don't name: the key case (3x2, an 11x7 grid for keys, the key tool, the keychain and keycard holders), sold by Therapist and Ref and a quest reward. It could go into `SiccExtraItems` or `Grids.HideoutContainers`.
- `insurance.json`: no replacement is needed for the removed `blacklistedEquipment` and `slotIdsToAlwaysRemove` config lists in Softcore, which never edited either. `InsuranceService.ItemCannotBeLostOnDeath` now explicitly excludes special-slot items and secure-container contents from returns. No new insurance config key was added between the two compared versions.
- `trader.json`: the misspelled `traderPriceMultipler` was renamed to `traderPriceMultiplier` (default 1), not removed without replacement. Its non-default implementation adds the scaled price to the original, so 2 produces roughly 3× prices; this defect also exists in 3.11.4. Softcore leaves it at 1. `moddedTraders.clothingService` was removed. There is one additional update-time entry for Storyteller, one Fence blacklist addition (RShG-2), and a new co-op gift limit of one Magpul PMAG D-60 60-round magazine.
- Existing native controls Softcore does not expose:
  - `insurance.returnTimeOverrideSeconds` (0): a positive override takes precedence over both traders' return ranges and skips edition, Mark of the Unheard and profile return-time bonuses. `storageTimeOverrideSeconds: 0` means the trader's own storage time, not zero-day expiry; Softcore already uses its positive 30-day override.
  - `insurance.simulateItemsBeingTaken` (true): false disables simulated item and attachment theft for all insurance providers; it does not enable returns on maps whose insurance is disabled. `minAttachmentRoublePriceToBeTaken` (15,000) has the unit mismatch documented below; it should not be exposed as a reliable rouble threshold without fixing that upstream path.
  - `trader.fence.partialRefreshTimeSeconds` (240), `partialRefreshChangePercent` (15), `regenerateAssortsOnRefresh` (false), and `itemCategoryRoublePriceLimit`: stock cadence, regenerating on each assort request, and per-direct-parent price caps. These existed in 3.11 too. Softcore's allow-list does not override these caps, the server item/reward blacklists, or seasonal filtering.
  - `trader.updateTime`, `updateTimeDefault` (3600), `tradersResetFromServerStart` (true), and `purchasesAreFoundInRaid` (false): restock cadence and trader-purchase FIR status. Enabling FIR purchases would weaken Softcore's loot/craft-only flea-barter loop; nothing changed.
- Removed in 4.1 and not used by Softcore: `hideout.json` → `expCraftAmount` and `cultistCircle.bonusAmountMultiplier`.
- Unchanged since 3.11.4: in `globals.json`, the RagFair block, the muscle pain effects, the Hideout Management skill settings and the skill values `SkillExpBuffs` multiplies; `hideout/settings.json` (GPU boost rate 0.041225, fuel flow rate 0.00132); and `bot.json` → `secureContainerAmmoStackCount` (20, which `BotAmmoStackFix` turns into 2).

## Progression and Miscellaneous sanity check (2026-11-27)

- Configuration: `Items` and `Player` are merged into `Miscellaneous`, with one shared `Enabled`; the four stash settings belong to `Progression`, not `Hideout`. The web catalog, startup-report module names, data-editor help, JSONC comments and README use the same layout. A focused test passed 46 assertions covering section/field membership, the merged switch, stash independence from `Hideout.Enabled`, and lossless config serialization with generated comments. The user's `Crafting.Enabled: false` was preserved.
- Container sizes, vanilla to Softcore: medicine case 7x7 to 10x10; Holodilnick 8x8 to 10x10; magazine case 7x7 to 10x7; item case 8x8 to 10x10; weapon case 5x10 to 6x15; key tool 4x4 to 5x5; T H I C C weapon case 6x15 to 14x15. All seven configured targets exist; no size was rebalanced in this pass. The new key case stays at its vanilla 11x7.
- SICC: the documents case adds the Info and Map classes and the keycard holder to its filter; Softcore also adds the key tool. Vanilla's existing SICC-only valuables and dogtag entries are preserved.
- Skills: all seven action values match SPT 3.11.4. Softcore sets Vitality damage 0.005 to 0.05; Sniper shot 0.2 to 2; Surgery 3 to 30; WeaponTreatment repair 3 to 300; MagDrills load/unload/check 0.02/0.01/0.05 to 0.2/0.1/0.5. The MagDrills difference from the old mod's actual behaviour remains documented in decision (1); these values were checked with the switch enabled before the user disabled it by default. The bot spare-ammo count remains 20 divided by 10, giving 2; no bots were generated in this smoke test.
- Ammo: 207 direct Ammo items get the stack multiplier. The new Rocket subclass's single RShG-2 rocket is not a direct child, so its stack stays 1. This pass did not broaden the multiplier to rockets. Roubles and GP coins already stack to Softcore's configured 1M and 100 in vanilla 4.1; dollars and euros increase from 50k to 100k.
- Served data: 43 backpacks had their case-exclusion lists cleared, including every grid of multi-grid backpacks. Stash and secure-container grids, small cases in special slots, ammo/money stacks, skill values and the empty `RestrictionsInRaid` list matched the config. All vanilla items passed the examine/discard checks; later mod additions are covered by decision (27). The report confirmed 18 edited starting profile templates. No trader routes or new profile creation were used.
- Limits: the 3.11 items.json comparison remains incomplete because its download returned a Git LFS pointer; the accessible item enums, profiles, quests, hideout data, bot data and configs supplied the other comparisons. Gameplay, actual bot ammunition, a prestige reset and interactive web edits after this regrouping were not tested. The test server is stopped.

## Traders and Insurance sanity check (2026-11-27)

### Scope and version comparison

The check used SPT 4.1.6's checked-out source and asset data, the original Softcore `SPT310` source, cached SPT 3.11.4 configs, and tagged [3.11.4 trader data](https://github.com/sp-tarkov/server/tree/3.11.4/project/assets/database/traders) and [insurance source](https://github.com/sp-tarkov/server/blob/3.11.4/project/src/controllers/InsuranceController.ts). No real trader routes, player profiles, purchases or insurance claims were used. This pass changes descriptions and documentation only; every gameplay value and module's load order is unchanged.

- The seven edited traders' vanilla sell coefficients, loyalty thresholds, insurance data and insurance price coefficients match 3.11.4. Ragman now also buys the Flyer class; Softcore's set-based category additions preserve it. The seven traders have additional explicitly prohibited items in 4.1, which Softcore also preserves.
- All 11 case/LEDX rules still match exactly one vanilla offer each. Requirements, dogtag levels/sides and counts match 3.11.4 except the vanilla item-case euro price, which changed from 15,079.36 to 15,192.74; Softcore still sets 7,256 euros.
- There are no newly added `insurance.json` keys. The return chances (85/95), scheduler interval (600 seconds), attachment-theft threshold (15,000 roubles), full-attachment bypass (10%) and simulation switch (true) have the same defaults. The globals Insurance block also matches 3.11.4.
- Storyteller (`6864e812f9fe664cb8b8e152`) is an additional vanilla trader, absent from the `Traders` constants and Softcore's original nine-trader list. Its assort is empty and it buys nothing. It is deliberately left untouched, like BTR, Lightkeeper and custom traders. Ref remains included in the purchase-limit multiplier but excluded from the seven-trader payout rebalance, as in the old mod.

### Sell prices, buy categories and cash-case balance

A trader's ordinary full-value payout modifier is `1 - buy_price_coef / 100`; these are percentages of handbook value before condition and currency rounding, not guaranteed proceeds for damaged equipment. **Observed** in EFT 0.16.9.40743's SPT-remapped `Assembly-CSharp.dll` (SHA-256 `ee25cee1259777b38ed8b3e7841fdc2db3c98540b1469fa539b1ff183476e436`), `EFT.Profile.TraderInfo.get_SellToTraderPriceModifier`, RVA `0x241D16`; the server's lowest-loyalty price estimate uses the same coefficient in `TraderHelper.GetHighestSellToTraderPrice`.

| Trader | Vanilla payout, LL1–4 | Softcore payout, LL1 / LL2 / LL3 / LL4 |
|---|---|---|
| Peacekeeper | 45% | 58% / 63% / 68% / 73% |
| Skier | 49% | 59% / 64% / 69% / 74% |
| Prapor | 50% | 60% / 65% / 70% / 75% |
| Mechanic | 56% | 61% / 66% / 71% / 76% |
| Jaeger | 60% | 62% / 67% / 72% / 77% |
| Ragman | 62% | 63% / 68% / 73% / 78% |
| Therapist | 63% | 64% / 69% / 74% / 79% |

The setting now correctly says five **percentage points** per loyalty level. Therapist loses only the broad BarterItem purchase category and gains MedicalSupplies and HouseholdGoods; vanilla Meds, FoodDrink, Map, Key and SimpleContainer buying remains. Ragman gains Jewelry and Skier gains Info without losing their other categories. No category was added for the new dialog disks, nor was Flyer added to pacifist Fence.

The three reduced cash prices remain slightly above Therapist's LL4 buyback at these unmodified handbook values:

| Case | Handbook value | Softcore purchase price | LL4 Therapist buyback before rounding | Purchase minus buyback |
|---|---|---|---|---|
| Item case | 1,229,994 ₽ | 7,256 € = 972,304 ₽ | 971,695.26 ₽ | 608.74 ₽ |
| Lucky Scav Junk box | 1,215,269 ₽ | 961,138 ₽ | 960,062.51 ₽ | 1,075.49 ₽ |
| Medicine case | 366,106 ₽ | 290,610 ₽ | 289,223.74 ₽ | 1,386.26 ₽ |

**No default buy/resell profit in these three checks.** Their margins are narrow: another mod's price changes or another payout buff can reverse them. Handbook prices, payout coefficients and case prices should therefore be reviewed together. These are data calculations, not completed in-game trades; nothing was rebalanced.

### Exact barter results

As in the TypeScript mod, `IfRequires` selects the barter and the operation changes **every requirement in its first scheme**, not only the named ingredient. Current vanilla offers have one scheme each. All dogtag level and faction constraints remain intact.

- Peacekeeper THICC item case: 20 blue folders + 30 tapes + 30 flash drives becomes **5 + 7 + 7**, LL4.
- Skier weapon case: 10 moonshine + 10 vodka + 5 Slickers becomes **4 + 4 + 4**, LL4. The Slickers requirement increases; this is old-mod behavior, not new 4.1 drift.
- Therapist item case, LL3: **7,256 euros**, or **8 ophthalmoscopes + 8 piles of meds**, or **20 level-15+ dogtags of either faction**.
- Therapist Junk box: **961,138 roubles** at LL1, or **15 level-15+ dogtags of either faction** at LL2.
- Therapist medicine case: **290,610 roubles**, LL3.
- Therapist LEDX: **2 level-39+ dogtags of either faction + 14 level-10+ USEC dogtags**, LL3. Both current counts divide evenly by ten, so the port's integer rounding changes no requirement in this offer.
- Therapist THICC item case, LL4: **5 each of defibrillator, LEDX, ibuprofen and toothpaste**, or **10 each of moonshine, vodka and whiskey**.

### Fence, Skier and limits

- Fence targets 30 normal item offers and 60 additional discount offers, instead of vanilla 120/45; both weapon and equipment presets are disabled. The 17 allowed classes are unchanged. Softcore sets the regular item price multiplier to 1 instead of 1.3, and the discount multiplier to 0.82 instead of 0.8. At reputation 6+, discount stock therefore costs about 82% of handbook before condition/rounding, close to Therapist's LL4 79% buyback but not below it. Discount stock is additional, not a global discount on the normal stock (`FenceService.GetFenceAssorts`).
- The allow-list does not promise every allowed item will appear. Existing per-parent price caps still apply, for example MedicalSupplies 15,000, Info/Jewelry 40,000, Electronics 71,000, and Stimulant 70,000 roubles. Global item/reward blacklists and seasonal filtering also remain. The MedicalSupplies exclusion from the type-limit and duplicate-stack dictionaries is retained; full randomized Fence generation with and without that old workaround was not tested, so its removal is not justified by this audit.
- Skier converts 368 vanilla cash offers and 37 quest reward entries at the handbook rate of 134 roubles/euro. The euro purchase itself stays priced in roubles. Sales thresholds become **0 / 5,970 / 11,940 / 19,403 euros**; player level and reputation requirements do not change. Currency barter prices retain two decimals and quest currency stacks round up. `PaymentService.PayMoney` counts purchases in the trader's currency. Existing-profile `salesSum` still needs the README conversion; this pass does not migrate it.
- Purchase limits double on 2,851 vanilla assort entries, including Ref. Stock quantities and restock times are not changed. The native EoD/Unheard limit adjustment applies afterward as `floor(limit × 1.2)` (`TraderHelper.GetAccountTypeAdjustedTraderPurchaseLimit`): a limit of 5 becomes 10, then 12 for those editions; a limit of 1 becomes 2, then remains 2. Offers added after Softcore's early pass remain outside this multiplier. Moving the whole trader module late would miss Fence generation and other startup consumers, so no load-order change was made then. The later move to 699999 (see "Load order (2026-11-27)") stays before Fence generation and brings 583 offers that other mods add to vanilla traders under the multiplier.
- **Native price-multiplier defect, not patched:** `TraderController.AdjustTraderItemPrices` uses `count += round(count × multiplier, 2)`, not assignment. The caller skips the method at its default of 1; non-default 2 yields 3× cash prices, not 2×. A real-method offline test reproduces this. The same addition is present in SPT 3.11.4, so this is not a new C# regression and does not affect Softcore's unchanged default. Do not expose it as a conventional price multiplier without handling this discrepancy.

### Insurance semantics and remaining decisions

- Prapor: vanilla **85%** return chance, **24–36 hours**, **16/17/18/19%** handbook cost by loyalty, **4 days** storage. Softcore: **80%**, **0–0 hours**, **25%** at every loyalty level, **30 days** storage.
- Therapist: vanilla **95%**, **10–20 hours**, **20/21/22/23%** handbook cost, **6 days** storage. Softcore: **60%**, **0–0 hours**, **5%** at every loyalty level, **30 days** storage. Prapor is more reliable than Softcore Therapist, not more reliable than vanilla Prapor.
- Return chance is a simulated-theft roll per ordinary item, not a success percentage for an entire package. Parent deletion can remove its children. Native 4.1's integer division quantizes this roll to whole percentages; fractional configured chances effectively round upward. Softcore's integer 80/60 values are unaffected (`InsuranceController.RollForDelete`).
- Cost is `ceil(handbook value × cost percent / 100)` per insured item (`InsuranceService.GetRoublePriceToInsureItemWithTrader`). It is not based on flea prices or the weapon's present condition. Economy handbook edits therefore affect insurance cost. The separate attachments each have their own insurance price.
- Both zero-hour bounds make new claims due immediately. Delivery still waits for the next insurance update, normally the next 10-second check rather than vanilla's 600-second check. Existing claims keep their already-recorded schedule and storage duration. A positive native `returnTimeOverrideSeconds` takes precedence; otherwise edition, Mark of the Unheard and profile return-time bonuses multiply the duration, and multiplying zero still gives zero (`InsuranceService.GetInsuranceReturnTimestamp`).
- `StorageDays: 0` writes the native zero override, which restores each trader's own storage duration; it does not expire mail immediately or mean unlimited storage. The option help now states this.
- `AttachmentsKeptPercent: 50` is a per-surviving-parent **bypass** of all attachment-theft rolls, not an exact 50% final retention rate. Rolls that proceed can also keep every attachment. **Upstream defect reproduced:** `WeightAttachmentsByPrice` normalizes prices using `WeightedRandomHelper.ReduceWeightValues` before `GetAttachmentCountToRemove` compares them with the 15,000-rouble threshold. One attachment priced at 100,000 becomes weight 1; two priced at 30,000/60,000 become 1/2. Both examples remove zero attachments even with bypass set to 0. The same normalization/threshold mismatch exists in SPT 3.11.4. **Keep this upstream bug unchanged (user decision, 2026-11-27).** A future correction would need to keep raw prices for threshold checks and normalized weights only for selection; lowering the threshold is not a price-correct fix. This can make actual returns more generous than the setting suggests.
- The shared interval, storage and attachment settings still apply when both per-trader switches are off; those switches gate only the corresponding trader's return chance/time/cost. The TypeScript attachment write was inside its per-trader method, whereas the port intentionally exposes it as an independent shared option. Default behavior matches, but this edge configuration differs. No new coupling was added during this audit.
- Labs and Labyrinth both have `Insurance: false` in their location data; the native return controller clears those claims. Neither a 100% return chance nor disabling simulated theft enables insurance on those maps. Softcore changes neither map flag.

### Verification and limits

The focused offline C# suite passed **6,456 assertions** against the actual Softcore modules and SPT runtime assemblies: all six trader and three insurance features applied without warnings; all 11 barter matches, changed counts and preserved dogtag metadata; every converted Skier offer/reward; the full purchase-limit pass; preserved new buy categories and prohibited-item lists; untouched excluded traders; disabled features and section gates; immediate scheduling and native storage fallback; and both upstream defect reproductions. The **44 config/catalog checks** also passed with synchronized JSONC comments and unchanged values, including the user's disabled Crafting section.

This pass did not start or deploy to the real server, call trader routes, save profiles, generate a randomized Fence assort, or perform a trade, raid or insurance return. Other mods' later trader/insurance edits remain a compatibility boundary. No gameplay fix or additional setting was added for the upstream issues; no commit was made.

## Hideout and individual flea-list sanity check (2026-11-27)

### Scope and changes

This pass compares the current Hideout module with the original TypeScript changers, SPT 3.11.4 configs/handbook/hideout data and SPT 4.1.6 source/data. It follows the native consumers in `HideoutHelper`, `CircleOfCultistService`, `PostDbLoadService`, `RagfairServerHelper` and `RagfairOfferGenerator`. No server, bot, real profile, trader route, live offer generation or game session was used. The only changed gameplay default is the explicitly requested `Miscellaneous.SkillExpBuffs: false`; Hideout values, flea list membership and price exceptions are unchanged.

### Hideout targets, timing and native settings

- All ten Hideout features target fields that SPT 4.1.6 still consumes. The base bitcoin, moonshine and purified-water recipes have the same production times, inputs, output counts and storage limits as 3.11.4. The five `hideout/settings.json` values also match, including GPU coefficient 0.041225 and generator fuel flow 0.0013194444444444445 resources/second.
- SPT has 220 production recipe records versus 204 in the compared 3.11.4 file. `CraftSpeed` reaches all 217 records other than the three products with their own speed setting, plus the four Progression container recipes inserted earlier. It does not multiply the separately added Crafting recipes a second time. Recipe ingredients, tools, quantities, unlock conditions and native collection limits remain untouched by Hideout.
- A nominal speed divisor is not a guaranteed final client duration. `HideoutHelper.GetAdjustedCraftTimeWithSkills` applies skill reductions and a five-second floor. Thirteen vanilla records would be below five seconds after the default /100, including two-second gas-mask filters and one-second contraband box/case openings; the native floor still applies. Developer profiles have their own special time path and are not a balance reference.
- `overrideCraftTimeSeconds` and `overrideBuildTimeSeconds` are later upper caps, not multipliers or unconditional replacements. `PostDbLoadService` applied `min(Softcore time, override)` after the early module; since the load-order move it applies the cap at 200000 and Softcore divides the capped time. A low positive craft cap can also change bitcoin/water/moonshine balance. Both overrides remain -1 in native defaults.
- The new `hideoutLootCrateCraftIdsToUnlockInHideout` list unlocks three existing opening recipes (at 200000, before Softcore since the load-order move): Epic supply crate, box and contraband case. Native defaults are retained. Cultist `rewardPriceMultiplerMinMax`/`craftTimeThreshholds` became `rewardPriceMultiplierMinMax`/`craftTimeThresholds`; Softcore uses the correct names. Removed `expCraftAmount` became `craftingExpAmount`; the additional `craftingExpForHoursOfCrafting` field has no reader in 4.1.6. No speculative config option was added.

### Bitcoin farm and fuel economics

The non-developer server formula is `recipe productionTime / (1 + (GPU count - 1) × gpuBoostRate)` (`HideoutHelper.UpdateBitcoinFarm`). Softcore divides 145,000 seconds by two and sets the GPU coefficient to 0.5. These are ideal, continuously powered calculations before update-tick rounding and storage pauses:

| Installed GPUs | Vanilla time per coin | Softcore time per coin | Softcore coins / 24 h | Gross sale / 24 h at Therapist LL4 |
|---|---|---|---|---|
| 1 | 40h 16m 40s | 20h 8m 20s | 1.19 | 94,146 ₽ |
| 10 | 29h 22m 40s | 3h 39m 42s | 6.55 | 517,804 ₽ |
| 25 | 20h 14m 46s | 1h 32m 57s | 15.49 | 1,223,901 ₽ |
| 50 | 13h 20m 13s | 47m 23s | 30.39 | 2,400,728 ₽ |

- Sale estimates use the existing 100,000 ₽ handbook bitcoin and Softcore Therapist LL4's 79% payout, not 100,000 ₽ cash per coin. They exclude GPU acquisition, construction, fuel and manual collection. The formula and assumptions are documented, not measured in-game income.
- Coin capacity remains three, or five with the native elite Hideout Management bonus. At 50 GPUs, three slots fill in about 2h 22m; leaving the farm uncollected stops production instead of banking a full day's theoretical output. GPU capacity remains native 10/25/50 across farm levels. Shared setting help now states the storage pause and current time examples.
- At /10 fuel lifetime, a full 100-resource metal tank lasts **2h 6m 19s** and a 60-resource expeditionary tank **1h 15m 47s**, before bonuses, instead of roughly 21h 3m and 12h 38m. At vanilla handbook costs of 48,000/50,000 ₽, those resources cost 22,800/39,583 ₽ per powered hour; those handbook values are not guaranteed purchase prices.
- Jaeger's unchanged LL2 metal-tank cash price is 166,824 ₽, equivalent to **79,241 ₽ per powered hour**, or about 1.90M ₽ per continuous day before bonuses. On that deliberately simple full-fuel allocation, even the 25-GPU farm's LL4 gross revenue does not pay the generator by itself; the 50-GPU farm does. Fuel also powers other hideout work, flea barters can cost something else, and consumed tanks remain useful craft inputs. This is a balance warning, not a recommendation to reprice fuel or bitcoin.
- `UpdateFuel` combines profile FuelConsumption bonuses with Hideout Management reduction, clamps negative final consumption to zero and drains tanks sequentially rather than every installed tank at once. Solar Power's -50% and a hypothetical 25% management reduction combine additively to 75% reduction, not two sequential multipliers; other native profile bonuses still matter. Softcore changes neither those bonus values nor air-filter drain.
- Fuel consumption feeds native Hideout Management resource counters, so faster drain also affects experience opportunity. This is separate from the now-disabled player action-skill buffs and from `HideoutSkillExpMultiplier`, which continues to affect time-based Crafting experience only. The current alternating-recipe award is native `craftingExpAmount: 12.5` before global/profile multipliers, versus 10 in the old `expCraftAmount` config; Softcore does not reset that native value or the fixed two-point Hideout Management award per completed craft.

### Moonshine, purified water and resources

- Moonshine stays one bottle from two sugar packs and one purified-water canister. Its unchanged 11,000-second base becomes **1,100 seconds / 18m 20s** before skill bonuses. Faster production does not reduce those whole-item ingredients.
- Purified water stays one canister, one collection slot, Water Collector level 3 and a listed 66-resource filter requirement. Its unchanged 19,500-second base becomes **1,950 seconds / 32m 30s** before skills.
- **Important resource effect, left unchanged:** `HideoutHelper.UpdateWaterFilters` drains at the native 0.00333 resources per elapsed production second before skill reductions; it does not deduct the listed 66 at every completion. A /10 production time therefore computes to about **6.4935 resources per canister**, or **15.4 theoretical canisters per full filter**, versus 64.935 resources / 1.54 canisters at native time. The offline test exercises the real drain-rate and elapsed-time methods and a synthetic filter update. Tick rounding, completion/collection behavior and profile bonuses can affect actual yields; no in-game filter was consumed.
- Water-filter lifetime while actively processing is not itself divided by ten, and filters stop being drained for finished production. The generator still drains while powered and can feed multiple areas at once. `FuelConsumptionMultiplier` changes neither water nor air-filter rates. The existing TypeScript changer also only divided the recipe time; no new resource-balancing correction was introduced.

### Cultist Circle rewards and progression

- Native ritual timing becomes **72 minutes** for the lower ordinary reward tier, **84 minutes** for the higher ordinary tiers, and **36 minutes** for hideout/task bonus rewards. Direct swaps fall into **7 seconds** (two new story-item swaps), **36 seconds** (Unheard Gamma conversion), **6m 36s** (37 swaps) and **1h 6m 36s** (three swaps). Durations are rounded up as in the original mod.
- A nonnegative native `craftTimeOverride` wins for normal/bonus rituals. It does **not** replace direct-swap times: `GetCircleCraftingInfo` returns those first. Offline real-method checks cover both paths. The /100 ordinary recipe pass does not apply an extra division to this separate ritual config.
- The 43 current direct records are not simply the 23 old records plus 20 new ones: seven old input/output pairs changed or disappeared and only 16 exact ordered pairs remain. In particular, the waist-pouch-to-Kappa path is gone; native Kappa now converts to desecrated Kappa. Figurine swaps and several alternative single-reward records also changed. Nothing in the current direct table produces Alpha, Beta, Epsilon, Theta or a new Kappa from cheap non-container materials.
- Both secure-container outputs require an existing corresponding container: Unheard Gamma to Gamma and Kappa to desecrated Kappa. Both are nonrepeatable. The native random pool, task-need pool and hideout-need pool also use `ItemHelper.IsValidItem`, whose default invalid base classes include `MOB_CONTAINER`; all current secure containers fail that validation. This closes the specific progression concern in decision (11), without adding a redundant Softcore blacklist.
- New reward opportunities still affect balance: Labrys research notes can become a Labrys access keycard once; Augmentin can become xTG-12 once; the cat hologram returns itself plus a Labs access card once. Six direct records are repeatable, including Relaxation key to moonshine, sunglasses to an Axel figurine, soap to awl and Zarya to two light bulbs. The current bitcoin-to-two-GreenBat-plus-two-Tetriz swap is nonrepeatable. No reward, repeatability flag, probability or sacrifice-price exception changed.
- Random reward budgets use handbook prices through `ItemHelper.GetItemPrice`, with flea fallback only when no positive handbook price exists. The unchanged random multiplier is 0.7–1.4, scaled by profile Hideout Management; the 25% bonus roll tests the resulting reward budget against 400,000 ₽, not simply the raw sacrificed value. Existing handbook edits therefore matter here; user-requested flea-price exceptions do not directly reprice ordinary handbook-backed sacrifices.

### Individual flea allow-list

All **29 entries** resolve to unique current item ids and positive handbook prices, match the original mod's 29 ids exactly and have unchanged vanilla handbook prices compared with 3.11.4. Every entry is outside the ordinary pacifist handbook categories, is not a true quest-item template, is not BSG-flea-banned in 4.1.6 and passes native `RagfairServerHelper.IsItemValidRagfairItem` after the module. They are genuine exceptions, not stale ids or redundant category entries.

The table distinguishes dedicated recipe/barter uses from inherited preferences. Generic quest filters that mention almost every item, equipment prohibitions and reward-only references are not proof that an item is a required quest input.

| Allow-listed item | Current role or caution |
|---|---|
| GP-7 gas mask | Gas-mask air-filter craft input; gas-mask quest equipment. |
| Security vest | Legacy quest-equipment exception; no dedicated current craft/barter requirement found. |
| LolKek 3F Transfer backpack | Pilgrim craft input; existing Softcore handbook fix remains. |
| Dorm room 308 key | Thermite craft input, independent of the separate quest-key list. |
| Anti-fragmentation glasses | Ragman UNTAR helmet barter input; existing handbook fix remains. |
| Lower half-mask | Ragman PACA barter input; buying one does not satisfy a FIR hand-over. |
| Pompon hat | Prapor shovel, Skier Press armor and Jaeger RB-PP barters. |
| Ushanka | Setup equipment / Dressed to Kill relevance and RB-PP barter. |
| Pestily plague mask | Peacekeeper Five-seveN barter; Collector still needs the mask FIR. |
| Neoprene mask | Legacy preference; no dedicated current craft/barter requirement found. |
| GP-5 gas mask | Gas-mask quest-equipment alternative; no dedicated current craft/barter input. |
| Round-frame sunglasses | Gratitude equipment; existing handbook fix remains. |
| PSh-97 DJETA | Legacy cheap-equipment preference; no dedicated current craft/barter input. |
| Bars A-2607 95Kh18 knife | Paracord craft and Peacekeeper MP5 barter. |
| Bars A-2607 Damascus knife | Peacekeeper P226/UMP barters. |
| Leather cap | Skier Thunder Beast Ultra 5 suppressor barter. |
| Duffle bag | Paracord craft input. |
| Walker's XCEL 500BT headset | Explicit headset preference, not a craft ingredient. |
| Walker's Razor headset | Explicit headset preference, not a craft ingredient. |
| Peltor ComTac IV headset | Explicit headset preference, not a craft ingredient. |
| Makarov PM (t) pistol | Jaeger signal-pistol barter; actual weapon exception to pacifist listings. |
| SP-8 Survival Machete | Jaeger Voodoo Hawk barter. |
| VOG-25 round | Khattabka grenade craft input; actual usable ammunition exception. |
| Simple wallet | Two are needed for Softcore's Alpha recipe; remains useful with Crafting disabled because Progression owns that recipe. |
| ER FULCRUM BAYONET | Peacekeeper MP5/UMP barters. |
| RayBench Hipster Reserve glasses | Gratitude / appearance-equipment exception. |
| Tac-Kek FAST MT replica | 6B47 helmet craft input. |
| Case key | Native contraband-case opening input; existing ×20 handbook fix, flea multiplier and request blacklist remain untouched. |
| Mk47 409mm barrel | Usable weapon part; no current vanilla or Softcore craft/barter input found. Original reason for this specific exception remains unknown. |

- No item was removed just because its original rationale is unclear, and no new equipment was admitted. The only newly used vanilla whole-item craft input outside the ordinary categories and all three current exception/key lists is the RPK-16 for the new AK-50 craft. It remains unavailable from dynamic pacifist listings; opening a machine gun would be a design choice, not a missing-id port fix.
- **Buying and being requested are separate.** Under current defaults, none of these 29 is eligible as a generated barter request: 28 are stopped by class filters, while the case key is explicitly blacklisted as a request. Allow-listing does not override `Barter.ItemTypeBlacklist`. The seven existing positive `BarterRequestPrices` rules remain separate; notably bitcoin is allowed by its existing explicit rule. The contradictory old setting description saying bitcoin could never be requested has been corrected, without changing its price or rule.
- Native flea purchases have `dynamic.purchasesAreFoundInRaid: false`, independently of `FoundInRaidOnlyBarters`, which controls what the player pays. Buying a mask or hat therefore does not turn it into a FIR quest hand-over. Equipment-use quests and crafting/barter ingredients have different requirements.
- Existing prices are preserved: the list writes an ordinary per-item multiplier of 3 (native base 1.5 × allow-list 2), then native craft-ingredient markup can add 0.8. The Alpha wallet is such an ingredient even when the Crafting section is off. The previously documented case-key stacking and all positive/zero request-price exceptions stay unchanged by the user's decision. Item/global bans, seasonal filters and a later mod's edits can still prevent an otherwise allowed listing.

### Verification and remaining limits

The focused offline C# harness passed **835 assertions** covering every affected production record and construction stage, preservation of requirements/quantities/locks/limits, disabled and neutral Hideout options, native fuel/filter updates, Cultist direct/normal/override timing, all secure containers' random-reward exclusion, all 29 native flea validators and listing/request separation. It also verifies the new skill-buff default leaves every action-skill value untouched and that explicitly enabling it still runs the retained implementation. The **44 config/catalog checks**, **6,456 Trader/Insurance checks** and **12,228 late-item checks** all passed again after the description updates (**19,563 assertions/checks total**). The non-deploy build completed with **zero warnings and zero errors**; generated JSONC comments match the shared setting descriptions.

No gameplay result is claimed from these calculations. Still deferred: actual hideout collection/resource yields, randomized rewards/Fence generation, a monitored Progressive Bot System ammunition/loadout pass, other-mod compatibility, and the separate Crafting and ScavCase audits. Theta, the key case, examination exceptions, bot-ammo division, attachment-threshold behavior and flea-price exception values are unchanged.

## Feature by feature

Old config keys are given as `section.key` from `config/config.json5`, new ones as `Section.Key` from `config.jsonc`.

### Secure containers (`secureContainersOptions` → `Progression`)

- `progressiveContainers`, start with a waist pouch, in all 18 profile templates: ported (`ProgressiveSecureContainers`).
- Beta removed from Peacekeeper (sold out instead of deleted): ported.
- Cultist circle waist pouch → Kappa: decide (11).
- Alpha, Beta, Epsilon and Gamma recipes: ported to `data/recipes.jsonc`, group `containers`; see (9).
- `collectorQuestRedone`: ported (`CollectorRedone`, with a new `CollectorStartLevel`); see (12). The Russian text of the new condition is set through a locale transformer, which is the 4.1 lazy-locale API.
- `biggerContainers`: ported to `data/items.jsonc` → `Grids.SecureContainers` (`BiggerSecureContainers`), plus the 4.1 Gamma and Kappa variants; see (18).

### Hideout (`hideoutOptions` → `Hideout`, `Progression`, `Miscellaneous`, `ScavCase`)

- `stashOptions.progressiveStash`: ported (`Progression.ProgressiveStash`; all four stash options moved to `Progression`), including the StashSize bonus fix for Unheard profiles.
- `stashOptions.biggerStash`: ported (`Progression.BiggerStash`, sizes in `Grids.Stashes`). The code set 50/100/150/200/250 rows, while the comment said 50/100/150/200; the extra 250 is the Unheard stash.
- `stashOptions.lessCurrencyForConstruction`: ported (`Progression.StashCurrencyDivisor` 10). In 4.1 this divides the money requirements of levels 2 to 4 (2.5M, 8.5M, 200k).
- `stashOptions.easierLoyalty`: ported (`Progression.StashLoyaltyReduction` 1). The 4.1 requirements are LL3 and LL4, so none drops to 0.
- `hideoutContainers.biggerHideoutContainers`: ported (`Miscellaneous.BiggerHideoutContainers`, sizes in `Grids.HideoutContainers`). The weapon case is 6x15 as the code had it; the comment said 6x10.
- `hideoutContainers.siccCaseBuff`: ported (`Miscellaneous.SiccCaseBuff`, extras in `SiccExtraItems`).
- `fasterBitcoinFarming`: ported (`BitcoinSpeed`, `GpuBoostRate`). `setBitcoinPriceTo100k` became `Economy.BitcoinPrice`.
- `fasterCraftingTime`: ported (`CraftSpeed`, `MoonshineSpeed`, `PurifiedWaterSpeed`, `CultistCircleSpeed`). The nested master toggle is gone; each speed is independent.
- `fasterCraftingTime.hideoutSkillExpFix`: ported, new mechanism. `HoursForSkillCrafting` is an int in 4.1: 28800 becomes 2880. It drives the Crafting skill, not Hideout Management; see (19).
- Cultist circle: ported, new mechanism. In 4.1 the key is `CraftTimeThresholds`, with one "h".
- `fasterHideoutConstruction`: ported (`ConstructionSpeed`).
- `fuelConsumption`: ported (`FuelConsumptionMultiplier`).
- `scavCaseOptions.betterRewards`: ported (`ScavCase.BetterRewards`, rules in `data/scavcase.jsonc`). Its hidden side effect, rewriting the handbook prices of ammo boxes, is now a separate feature, `Economy.AmmoBoxPricesFromContents`. That feature runs first, because the 4.1 handbook price cache can't be refreshed (3.11 called `hydrateLookup`).
- `scavCaseOptions.rebalance`: ported. The 5 launches replace 4.1's 5 vanilla launches by id.
- `scavCaseOptions.fasterScavcase`: ported (`ScavCase.Speed`).
- `allowGymTrainingWithMusclePain`: ported; see (3).

### Economy (`economyOptions` → `Economy`, `Flea`)

- `disableFleaMarketCompletely`: ported as `Flea.Disabled`; see (5).
- `priceRebalance`: ported, new mechanism (`Economy.FleaPricesFromHandbook`), now SPT's own flea price generation at SPT's default level; see (22). New settings `FleaBaseMultiplier`, `CraftIngredientMarkup` and `NeverBelowTraderPrice` tune it.
- `priceRebalance.itemFixes`: ported to `data/prices.jsonc`. Each entry's `Note` gives the 4.1 vanilla handbook price. A missing item now skips that entry only; 3.11 aborted the whole list.
- `pacifistFleaMarket`: ported (`PacifistListings`, `data/flea.jsonc` → `ListingCategories`).
- `pacifistFleaMarket.whitelist`, `questKeys`, `markedKeys`: ported (`AllowListedItems`, `QuestKeys`, `MarkedKeys` and their price multipliers); see (15).
- `barterEconomy`: ported, new mechanism (`BarterOnly`, `data/flea.jsonc` → `BarterRequestClasses` and `BarterRequestPrices`).
  - 3.11 blocked quest items and flea-banned items from being requested by setting their flea price to 0; 4.1 has `Barter.ItemTplBlacklist` for that.
  - The blocked classes are now computed from the database (every class node not in the allow-list). 3.11 used a hardcoded list, which in 4.1 misses RocketLauncher, Rocket, DialogItem and others.
  - `requestWhitelist` is `BarterRequestPrices`: price 0 means never requested, any other price allows the item at that flea price.
  - BSG's flea blacklist comes from SPT's vanilla items.json; see (14).
  - Flea price changes (the allow-list multipliers and `BarterRequestPrices`) go in as per-item multipliers of the handbook price (`GenerateBaseFleaPrices.ItemTplMultiplierOverride`). A direct write to the price table would be overwritten when SPT regenerates the prices after Softcore.
- `barterEconomy.unbanBitcoinsForBarters` existed in the TS types but not in the config, and nothing read it: dropped.
- `otherFleaMarketChanges.fleaMarketOpenAtLevel`, `fleaPricesIncreased`, `fleaPristineItems`, `onlyFoundInRaidItemsAllowedForBarters`: ported (`OpenAtLevel`, `PriceMultiplier`, `PristineOnly`, `FoundInRaidOnlyBarters`).
- `otherFleaMarketChanges.sellingOnFlea`: decide (4).
- `offerItemCount`: ported, new mechanism. It is a per-class dictionary in 4.1, and the port sets `default`.

### Traders (`traderChanges` → `Traders`)

- `betterSalesToTraders`: ported to `data/traders.jsonc` → `SellPrices`.
- `alternativeCategories`: ported to `BuyCategories`.
- `pacifistFence`: ported (`PacifistFence`, `FenceOfferCount`, `FenceAllowedClasses`, `FenceExtraBlacklist`); see (13) and (14).
- `reasonablyPricedCases`: ported to `Barters`. The LEDX dogtag barter is divided by 10 and now rounded; 3.11 left it fractional.
- `skierUsesEuros`: ported. In 4.1, with your mods, it converted 368 barters and 37 quest rewards at 134 roubles per euro. Existing profiles need the `salesSum` fix in the README.
- `biggerLimits`: ported (`BuyLimitMultiplier`), vanilla traders only, as in 3.11.

### Crafting (`craftingChanges` → `Crafting`)

- `craftingRebalance`: ported to `data/crafts.jsonc`, 47 entries pinned by recipe id; see (6), (7) and (8). Two TS entries were already commented out in 3.11 (5.7x28 SS190, .366 APM) and are not ported.
- `additionalCraftingRecipes`: ported to `data/recipes.jsonc`, 12 recipes, plus 4 disabled ones; see (10).

### Insurance (`insuranceChanges` → `Insurance`)

- Prapor and Therapist return chance, return time and cost: ported.
- The values 3.11 had hardcoded are now settings: run interval 10 s (`RunIntervalSeconds`), storage 30 days (`StorageDays`) and 50% attachments kept (`AttachmentsKeptPercent`).

### Other tweaks (`otherTweaks` → `Miscellaneous`, `Progression`)

- `skillExpBuffs`: ported (`Miscellaneous.SkillExpBuffs`); see (1).
- `signalPistolInSpecialSlots`: dropped at the user's request; already vanilla in 4.1, see (24).
- `smallContainersInSpecialSlots`: ported. The pockets and small cases are in `data/items.jsonc`; both vanilla pocket types with special slots are listed.
- `unexaminedItemsAreBack`: ported (`Miscellaneous.UnexaminedItems`, exceptions in `ExaminedExceptions`); see (25).
- `fasterExamineTime`: ported (`Miscellaneous.ExamineTime` 0.2).
- `removeBackpackRestrictions`: ported, new mechanism; see (23).
- `removeDiscardLimit`: ported, new mechanism; disables the native global switch rather than editing every item, see (28).
- `removeRaidItemLimits`, `biggerCurrencyStacks`: ported (stack sizes in `data/items.jsonc`), applied in the late pass.
- `reshalaAlwaysHasGoldenTT`: dropped at the user's request; vanilla already gives roughly a 93% chance, see (24).
- `biggerAmmoStacks`: split into `Miscellaneous.AmmoStackMultiplier` and `Miscellaneous.BotAmmoStackFix`; see (2).
- `questChanges`: ported (`Progression.QuestTweaks`). In 4.1: Crisis level 48 → 30, Drip-Out 50 items → 10 and 100 kills → 20 (both factions, both parts), Circulate 250 sales → 50, and Colleagues 3's Labs keycards no longer need to be found in raid.

### General

- `general.enabled`: ported.
- `general.debug`, which did nothing in 3.11: now logs every applied feature.
- The per-feature "failed gracefully, send bug report" try/catch blocks are replaced by the feature runner, which logs one warning per failure and shows it on `/softcore/report` and on the settings page of its section.

## Requested removals (2026-11-27)

The signal-pistol and guaranteed golden-TT features are removed from code, config and the generated editor; the obsolete signal-pistol data field is removed too. This supersedes their presence in the earlier 62-feature smoke test above. Restriction behavior was not changed in the removal-only pass; the subsequent approved refactor below changes its implementation and load timing.

## Restriction refactor (2026-11-27)

- Early (`Preload + 1`, since moved to 699999, see "Load order (2026-11-27)"): Economy and the other balance modules keep their load order. Miscellaneous runs only the non-idempotent ammo/skill multipliers and bot-ammo division.
- Late (`PostLoad + 100`, `SoftcoreLateLoad`): the nine absolute Miscellaneous item/global features run once after ordinary PostLoad content mods. The pass appends results to the same Miscellaneous report group and emits the single combined startup summary. General and section switches still gate it. Mods that deliberately load later than this priority remain an override boundary.
- Focused verification: 12,228 assertions passed against vanilla data plus 1,799 items inserted after the early pass. The tests cover disabled options leaving data unchanged, the native discard switch, unchanged per-item discard values, coverage of previously missed WTT backpack filters and examine times, identical state after repeating the late pass, and no repeated ammo/skill/bot multipliers. The 44 config/catalog checks also pass.
- Live smoke test: 60 features applied, 0 warnings, 0 failures with Crafting still disabled. There was one final summary and no duplicate Miscellaneous feature rows. The served globals have `DiscardLimitsEnabled: false` and an empty `RestrictionsInRaid`; all current item examine settings match the configured exceptions/time, all three previously missed WTT backpacks have their case-exclusion lists cleared, and configured grids and vanilla ammo/skill multipliers are unchanged. The 678 served item templates that still have nonnegative discard limits are harmless with global enforcement disabled; they were deliberately not rewritten. No trader routes or gameplay were used. The owned test server was stopped afterward.

## Code-review corrections (2026-11-27)

All 15 findings from the Softcore-only review were addressed without changing shipped gameplay values or the user's retained balance decisions. This is a correctness pass, not the separate Crafting or ScavCase balance audit.

- Configuration safety: missing first-run settings still generate defaults. An existing malformed/unreadable file, a null root, a null section or a null nested options/range object now produces a warning and a valid disabled configuration; no modules run and the source file is not overwritten. The vanilla recipe snapshot is captured even when the master switch is off, so the craft editor remains usable.
- Recipe safety: outputs, ingredients and tools must have loaded item templates, and quest prerequisites must resolve to loaded quests. Requirement lists are all-or-nothing. Invalid replacement/additional requirements or swaps reject the whole craft change before mutation; invalid new recipes and scav launches are not installed. If no scav launch is valid, vanilla launches remain.
- Requirement editing: conversion retains all native fields, including functional/encoded/found-in-raid flags, edition restrictions and resource requirements. An optional `Native` record preserves metadata and unfamiliar requirement types; resource costs have an explicit editable representation. Form data and committed requirements are copied instead of sharing mutable objects. Note-only craft changes are retained.
- File safety: serialization and configuration validation happen before any file is touched. A complete same-directory temporary file is written and flushed, then atomically replaces the destination and its `.bak`. A failed serialization or replacement leaves both previous versions intact. These guarantees cover Softcore's own editor/file writer, not SPT's separate raw `/configs` writer.
- Shared editor consistency: synchronous mutations and save snapshots use the same lock across circuits. The saved baseline comes from the exact snapshot written, not from a later copy of the live draft. Selected craft forms track the selected change's contents, refresh on external changes and reject a stale edit with a retry message instead of overwriting another tab.
- Module corrections: nonpositive/non-finite barter divisors and non-finite/negative resulting counts are rejected before assignment; a fixed `SetCount` continues to take precedence. The native crafting-XP interval is clamped to at least one second. Positive fractional purchase-limit midpoints round away from zero, matching TypeScript's `Math.round` behavior. Vanilla craft changes now run before Hideout speeds, including explicit `Time`; newly added non-container recipes still run afterward and retain written times. Early ScavCase filtering reads current handbook entries directly instead of hydrating SPT's shared handbook cache before later mods finish their edits.
- Durable regression command, from the workspace root: `dotnet run --project mods/Softcore/tests/Softcore.Regression -p:SptDeploy=false`. The harness covers all 15 findings, all 220 vanilla recipe requirement round-trips, real startup dispatch under Crafting/Hideout/feature gates, failed serialization/replacement, real craft page handlers, concurrent saves and a deterministic edit-arriving-during-save boundary.
- Verification: 353 new regression assertions, 835 Hideout/Flea assertions, 6,456 Trader/Insurance assertions, 44 config/catalog checks and 12,228 late-item assertions passed, for 19,916 total. Debug and Release non-deploy builds passed with zero warnings/errors. Release staging stayed under the mod's local `bin/package`; no deployment, server start, profile access, trader routes, game launch, commit or push occurred in this pass.

## Load order (2026-11-27)

`SoftcoreMod` moved from `OnLoadOrder.Preload + 1` (100001) to `OnLoadOrder.TraderCallbacks - 1` (699999), user decision of 2026-11-27. `SoftcoreLateLoad` stays at `PostLoad + 100`.

- How SPT orders mods (SPT 4.1.6 source, `ref/server-csharp` at `731d7a2`): every `IOnLoad` of SPT and of all mods is in one list sorted only by `TypePriority` (`DependencyInjectionHandler.InjectAll`). Ties keep registration order: SPT's assemblies first, then mods by `ModGuid`, ordinal ignore case (`ModLoader.cs:143`). `ModDependencies` is only validated and doesn't change the order. Classes below 200000 run in `RunPreSptLoadCallbacks`, the rest in `SPTStartupHostedService.StartAsync`, before the HTTP server reports ready.
- Why 699999 is the ceiling: `TraderCallbacks` (700000) runs `TraderController.Load`, which generates Fence's base and live assorts; that is the first handbook price lookup of the startup, after which `HandbookHelper` never rebuilds its cache. Between Softcore's old slot and that point, SPT core only runs `GameCallbacks` (200000, `PostDbLoadService`), `HandbookCallbacks` (500000, an empty `Load`) and `SaveCallbacks` (600000: marks `CustomItemService` closed, snapshots item ids, loads and validates profiles). The 400000 entries are routers, not `IOnLoad`.
- `PostDbLoadService` steps that now run before Softcore: `itemPriceOverrideRouble` goes into the price table, which Softcore's "Flea prices from handbook" clears anyway for items with a handbook price; the craft and build time caps (-1 = off); the eight `hideoutCraftsToAdd` copies, which get the craft speed from the sweep; the loot-crate recipe unlock; `SetAllDbItemsAsSellableOnFlea` when `enableBsgList` is off (it is on in the install); the item base-class cache (Softcore adds no items). Profile validation at 600000 only removes items, traders, clothing and builds that no longer exist; Softcore removes none. The individual `IProfileMigration`s were not reviewed.
- Price reads: a search of the decompiled installed server mods (ilspycmd, 2026-11-27) found load-time handbook or flea price reads in none of the mods that load before 700000. PrestigePerks reads prices only on prestige and APBS only in bot generation.
- WTT, from source: `WTTServerCommonLib` at `Preload`, `WTTContentBackport` (items, assorts, quests, bot loadouts) at `Preload + 2`, `BaseGameItemEdits` at `Preload + 3` (WTT-Backport `117d034`), `WTTServerCommonLibPostSptLoad` (deferred slots, secure-container filters, calibers) at `PostLoad` (WTT-CommonLib `cc29579`). The installed DLLs have the same priorities; WTT-Armory's `WTTArmory` is at `Preload + 2`.
- Content that still loads after the main pass: everything at 700000 and later, which only the late pass reaches. Nothing of the installed mods sits between 600001 (ImNotFestive's event quests) and 699999.
- Overridden mods, **observed** in the decompiled installed DLLs: HideoutBackport (SHA-256 `9328b48fb752d74eaee3dd416e30249f96a9c15252de0915bc368a48823ee2f6`), `HideoutBackportService`, copies `ProductionTime` from its data when `CraftTimes` is on; ItemPropertyBackport (SHA-256 `068eedf4e94ab36d51d25862d9ec31ab0919f5049e0fb6011efd9a250ca12406`) applies `db/items.json` and `db/prices.json`; ContentBackportPrestigesServer (SHA-256 `0b713c177e38855fad0aded869f7f5bd0387838a82bc31a360ca0bebb1295e07`), `HandleNewCollectorRequirements`, clears and refills Collector's `AvailableForStart`. Effects in decision 29.

Smoke test on 2026-11-27, same build and config before and after the move (with the four pending, unrelated edits in `SoftcoreConfig.cs`, `ProgressionModule.cs`, `config.jsonc` and `data/flea.jsonc`), comparing served `/client/items`, `/client/items/prices`, `/client/handbook/templates`, `/client/hideout/production/recipes`, `/client/globals`, the assorts of the eight vanilla non-Fence traders, Scorpion and VisitAPI's five traders (read-only route, cloned trader), and `/softcore/report`:

- Report: 56 features applied, 0 failed in both runs; the move adds 1 warning: 142 BSG-banned vanilla items are already sellable when Softcore runs. ItemPropertyBackport unlocks them; they are served unsellable in both runs. BSG blacklist 719 + 2 → 719 + 522 mod items; ammo boxes priced from contents 213 → 229; live-dump prices cleared 2,621 → 4,119; pacifist blacklist 3,891 → 5,405 items; barter requests 208 → 388 blocked items; Skier euros 368 → 516 barters; buy limits 2,857 → 3,446 offers; Collector replaced 136 → 12 start conditions; craft speed 223 → 244 recipes.
- Items: 1,130 mod items became unsellable on the flea (pacifist listings now reach them, e.g. WTT-Armory ammo), 31 mod ammo types and 152 vanilla ammo types now have ×10 stacks on the value they are given before Softcore (see 29), VOG-25 sellable again. `Slots`/`Grids` differ only in ids that other mods generate at each start. Globals unchanged.
- Prices: 1,592 flea base prices changed, 1,451 of mod items (WTT's own prices no longer summed, e.g. Aimpoint CS 71,000 → 39,000) and 141 vanilla items, all in ItemPropertyBackport's `prices.json`. 145 handbook prices changed, all ammo boxes now priced from contents instead of a written 1000.
- Recipes: 249 in both runs; 240 production times changed; 0 of 218 vanilla recipes left at vanilla time, against 199 before.
- Traders: only offers other mods add to vanilla traders changed: 583 got the buy-limit multiplier (`BuyRestrictionMax`), 146 Skier offers are in euros. No vanilla offer changed; Scorpion is unchanged (not one of the listed traders); VisitAPI's traders return empty assorts for the test profile in both runs.
- Not checked: hideout area construction times (no capture route), scav case recipe times (HideoutBackport also copies those), the served Collector quest, a raid, a craft and a trade. Offline regressions: 353 assertions passed. The owned test servers were stopped afterward.
