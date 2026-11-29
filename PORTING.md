# Porting notes: 3.11 → 4.0.0 (SPT 4.1)

Status of every 3.11 feature after the C# rewrite, verified against SPT 4.1.6 (server `731d7a2`, EFT 0.16.9.40743). The 3.11 source is the `SPT310` branch (`c240d1e`, "WIP 3.11").

Smoke test on 2026-11-26 with the author's install (about 26 other mods): 62 features applied, 1 applied with a warning, 0 failed, 1 disabled by config (`Flea.DisablePlayerSales`). The running server served the expected recipes, grids, stacks and globals, and of the 100 cheapest flea offers in the barter-items category, 90 asked for items (the cash ones were the cheapest items, as in 3.11). Not tested yet: a raid, a craft, a trade, an insurance return and Fence's assort. The web editor was tested in headless Edge on 2026-11-27: editing settings, a craft change, a data list and a price; review, save (with comments kept in config.jsonc), discard, and drafts surviving navigation and page reloads. The 4.1 sanity pass of the same day (decisions 3, 14, 15 and 18 to 22, and the flea price fix) ran on the server: 64 features applied, 1 with a warning (6), 0 failed, and the served flea prices match (22). The Progression and Miscellaneous pass of the same day (decisions 23 to 27, including the backpack fix) also ran on the server: 62 features applied, 0 warnings, 0 failures, with Crafting disabled in the user's config. The startup report grouped the moved features correctly, and served items/globals confirmed the changes; see the sanity-check section below. The Scav case pass of the same day (decisions 30 to 32) ran the real modules offline on vanilla data and read the running server's items and handbook. Its follow-up, by the user's decision, added `Flea.BsgBlacklistHardening` and the prestige armbands and WTT dogtags to the scav case blacklist. The Crafting pass of the same day (decisions 6 to 8 revised, 33 to 36 added) ran the real `CraftingModule` offline on the recipes the running server serves and on vanilla 4.1.6 recipes.

Legend: **ported** = same behaviour as 3.11; **ported, new mechanism** = same intent, different 4.1 API; **decide** = needs a design decision from you; **dropped** = not carried over.

## Open decisions

These are the items that could not be ported cleanly. The port picked the option in bold so that the mod runs, and each one is yours to confirm or change.

1. **Skill experience buffs disabled by default (user decision, 2026-11-27).** The implementation and optional setting remain, but both the shipped config and the C# default have `Miscellaneous.SkillExpBuffs: false`. This leaves Vitality, Sniper, Surgery, WeaponTreatment and MagDrills action values untouched by Softcore. If explicitly enabled, the port still applies the documented MagDrills ×10 that the old TypeScript `Object.values(MagDrills).forEach(x => x * 10)` failed to write.
2. **Bot ammo stack fix: gameplay verification deferred.** 3.11 divided `secureContainerAmmoStackCount` once per ammo item, which drove it to 0 or 1 in practice. The port divides once: the vanilla 20 becomes **2** with the ×10 ammo stacks. The user has not confirmed the resulting loadouts. A separate pass must monitor server-generated bot inventories and ammunition with `acidphantasm-progressivebotsystem` enabled; the current option and division remain unchanged until then.
3. **Gym with severe muscle pain.** Resolved, nothing to decide. The client gives `exp × (1 − GymEffectivity)` per workout (`WorkoutBehaviour.cs:336` in the 0.16.9 decompile), so `GymEffectivity` is the share lost: vanilla 1 for severe pain (no training), 0.5 for mild pain. The 3.11 value **0.75** is the "25% efficiency" its comment promised. The setting's description now says so.
4. **"sellingOnFlea".** The 3.11 comment said false meant "no selling on flea". Its code did nothing when false and set the sell chance to 0 when true. The port keeps the code's behaviour under an honest name, `Flea.DisablePlayerSales` (default **false**, i.e. player offers sell as in vanilla). In 3.11 most items could not be listed anyway, because of the pacifist blacklist.
5. **Disabling the flea.** In 3.11, `disableFleaMarketCompletely` returned early and skipped every economy option, including the price rebalance and the barter economy. Now `Flea.Disabled` skips only the Flea section, and **Economy (handbook prices) still applies**.
6. **eTG-change recipe. Resolved (user decision of 2026-11-27).** The recipe has had no CALOK-B since at least SPT 3.11.4, so 3.11's `Need CALOK-B: 2` found nothing; 3.11 still applied the output count of 2, because it set the count first. The port skips a change as a whole when one of its operations fails, so until now eTG-change stayed at 1. The `Need` is removed; the count of 2 applies again.
7. **Products with two recipes. Resolved (user decisions of 2026-11-27).** The port had pinned four changes to the first matching recipe in 4.1's `production.json`. The Crafting sanity check below compared them with what 3.11 actually changed on SPT 3.11.4 data:
   - Emergency water ration and 0.6L water bottle: 3.11 changed the Kitchen recipes. The port pinned new 4.1 Water collector recipes instead, which made 16 bottles from 1 bottle (a self-feeding loop, every 12 s) and 3 rations from 1 Grand juice. **Both changes are dropped**; every water recipe stays at its vanilla or live value.
   - Hawk gunpowder: 3.11.4's first match was the OFZ recipe, which has no matches, so 3.11's matches → thermite swap did nothing. The port pinned the matches recipe, where it would have taken effect for the first time. **The entry is removed**, as 3.11 effectively had it.
   - Printed circuit board: the gas analyzer recipe, the same one 3.11 changed. Unchanged.
8. **Recipe drift. Corrected and partly resolved (2026-11-27).** None of the pinned recipes changed between SPT 3.11.4 and 4.1.6; in all 204 recipes the two versions share, only three lock flags and one empty quest requirement differ (the Zvezda example previously given here was already in 3.11.4). The drift comes from HideoutBackport, which replaces 24 of the pinned recipes with their live 1.2 versions before Softcore runs. Relative operations (`AllCounts`, `Need`, `Count`) then apply to live values. The user's fixes and the remaining cases are in the Crafting sanity section below. `/softcore/crafts` calls the recipe before Softcore "vanilla"; in an install with HideoutBackport that is live 1.2's recipe, not SPT's.
9. **Secure container recipe times.** As in 3.11, container recipes are added before the hideout speed-up, so `Hideout.CraftSpeed` divides them: Alpha 56 s, Beta 108 s, Epsilon 350 s, Gamma 612 s. The other new recipes keep their written times, for example CALOK-B 48 s. That asymmetry was in 3.11 too.
10. **Unfinished recipes.** P22, PNB, SJ9 and SJ12 were defined in 3.11 but never registered, and all four produce 3-(b-TG), apparently copy-paste work in progress. They are in `data/recipes.jsonc` with `Disabled: true`. Live 1.2 (HideoutBackport) now has its own PNB recipe.
11. **Cultist circle container progression: checked, no further edit needed.** 3.11 redirected a waist-pouch-to-Kappa direct reward to require Kappa instead. SPT 4.1.6 has no waist-pouch direct reward, so that rewrite has nothing to do. The completed Hideout audit found only two secure-container output swaps among all 43 direct rewards: Unheard Gamma to normal Gamma, and Kappa to desecrated Kappa, neither creating a container from cheaper non-container inputs. Native random/task reward validation also rejects the secure-container base class. No new progression bypass was found in those paths; actual rituals have not been played.
12. **Collector start conditions.** In 4.1, Collector has 136 quest prerequisites. All of them are replaced by a single level ≥ `Progression.CollectorStartLevel` (10). The added Gamma hand-over condition now has an empty `parentId`; 3.11 used `5448bf274bdc2dfc2f8b456a`, a base class id, which looked like a copy-paste.
13. **Fence MedicalSupplies workaround.** 3.11 kept MedicalSupplies out of `itemTypeLimits` and `preventDuplicateOffersOfCategory` because it broke Fence. The port keeps the workaround, untested on 4.1.
14. **BSG flea blacklist.** 3.11 used a hardcoded snapshot from 3.10.2 (353 items) to blacklist Fence items and to warn about "BSG blacklist unlocker" mods. The port reads the list at every start from SPT's vanilla `SPT_Data/database/templates/items.json` (`Core/BsgFleaBlacklist.cs`, about 0.1 s): 719 items in 4.1, every 3.10.2 entry still among them. Items added by mods count if they aren't sellable when Softcore loads. The startup report shows it as General → "BSG flea blacklist", and it warns again when another mod already unlocked vanilla-banned items, or when SPT's `enableBsgList` is off (SPT then unlocks everything at 200000, before Softcore, so other mods' unlocks can't be told apart and only that warning is shown). One behaviour change from 3.11: barter requests now skip BSG-banned items even when a mod unlocked them, unless a Softcore allow-list opened them; 3.11 only warned. Fence uses the same list.
15. **Stale list contents.** Checked against 4.1 on 2026-11-27:
    - Quest keys: rebuilt from Better Keys NG 1.8.0 (the installed version, the same data as its GitLab main), using every key that its `db/*.json` gives a quest. Added: Military checkpoint (Trust Regain), Health Resort universal utility room (Wet Job - Part 5), Knossos LLC facility (Hidden Layer, Offensive Reconnaissance) and Pinewood hotel room 206 (Debtor). The Corpse room key (Keeper's Word, Labyrinth) was added here first and moved to `MarkedKeys` by the user's decision of 2026-11-27: it is a marked key. Its handbook price is set to 666,666 (vanilla 6,666) in `data/prices.jsonc`, the user's decision of the same day. Offline on vanilla data that gives a flea multiplier of 3 (SPT's 1.5 × the marked key 2), so a flea base of 1,999,998 and offers of about 2.6M, between the RB marked keys (750,000) and Dorm room 314 (5.4M). The handbook price also sets what traders pay (Therapist and Prapor buy keys: about 527,000 at Therapist LL4), insurance cost and its cultist circle sacrifice value; SPT's loot data spawns about one per Labyrinth raid (six spots of about 17% each). The key stays out of the scav case, because SPT 4.1.6 puts it on its own reward blacklist, like the Rusted bloody key.
    - Not added: the 11 keys 3.11 had commented out "for balancing", plus the second Machinery key id (`KEY_MACHINERY_TECH`), which is kept out like the first. Also not added: the key to the closed premises of the Health Resort (a quest item) and Mysterious room marked (already in `MarkedKeys`).
    - Kept although Better Keys lists no quest for them: Kiba Arms inner grate and outer door, Object #21WS, Rogue USEC barrack, Water treatment plant storage room and Missam forklift. Remove them if they were only ever there as quest keys.
    - Better Keys has no entry at all for 41 of 4.1's 241 keys, mostly safes and car keys plus the Labyrinth key, so a quest key among them would be missed. It also counts the Rusted bloody key as a marked key. Since the user's decision of 2026-11-27, `MarkedKeys` has it too, with the same 666,666 handbook price as the Corpse room key (vanilla 6,666; flea base 1,999,998). It was on no flea list before, so it wasn't offered at all. It is a single-use Streets key for The Door, Building Foundations and Key Partner that spawns on Streets and on many bots. Softcore's own scav case list and SPT's reward blacklist both keep it out of the scav case.
    - Handbook categories: none added or removed since 3.11.4, and no item moved between an allowed and a blocked category. 24 items are new in allowed categories. 22 of them are BSG flea-banned and stay off the flea: dogtag variants, posters, figurines and the BattlePass crates. The other two, Labrys research notes and the Thumb drive with military data, are now offered.
    - The examine exceptions: see (25).
    - The 29 individual flea allow-list entries are checked in the Hideout and flea-list sanity section below. The scav-case reward blacklist is checked in the Scav case sanity section below.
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
    - HideoutBackport (`com.zezinho.hideoutbackport`, `Preload + 1`, sorted after Softcore by GUID) copies absolute production times from its `data/production.json`. Before the move, 199 of 218 vanilla recipes were served at vanilla time although the report said "Craft speed applied". Now every recipe is sped up, starting from HideoutBackport's times. It replaces ingredients and outputs too, so Softcore's craft changes apply to live 1.2 recipes; see the Crafting sanity section.
    - ItemPropertyBackport (`Preload + 4`) writes newer-EFT values into 307 items, e.g. M855 `StackMaxSize: 80`. Before, 152 of 208 vanilla ammo types had its stack size instead of Softcore's ×10. Now ×10 applies to its value: M855 stacks to **800**, not 600. Its `db/prices.json` also overwrote Softcore's ammo-box handbook prices with 1000 and its flea prices were summed by the SPT bug (Vulkan-5 at 479,874.5 = 260,138 + 146,491 × 1.5). Now they come out at handbook × 1.5. Its flea ban of VOG-25 no longer beats Softcore's allow-list.
    - archangelwtf-contentbackportprestiges (`Preload + 3`) clears Collector's start conditions and adds 12 of its own (loyalty 4 with six traders, Fence standing 3, four quests). Before the move this replaced Softcore's "start at level 10" (**inferred** from the code and priorities; the served quest was not captured). Now Softcore replaces those 12 with level ≥ `Progression.CollectorStartLevel`. If the backport's requirements should win, `Progression.CollectorRedone: false` does that, but it also drops Softcore's extra Collector hand-over.
30. **Scav case reward pool in 4.1.** The 3.11 rules (keep what no trader sells, or what costs 10,000 ₽ or more) also let in content that is new since 3.11: 38 posters (16 rare, 22 superrare), the prestige armbands, the Labyrinth items (four keys, the Labrys access keycard and research notes) and five new figurines. In the modded install, 43 of the 44 WTT dogtags that WTT-ContentBackport means to blacklist were in the common pool as well (**inferred**, see "Mods and load order" in the Scav case section). **User decision of 2026-11-27:** all five prestige armbands and those 43 WTT-ContentBackport dogtags are now in `RewardItemBlacklist` (the dogtags by hex id, which resolves without a warning when WTT isn't installed); the posters stay in the pool. The Knossos LLC facility key, the Labrys access keycard and the Labrys research notes stay in the pool (user decisions of 2026-11-27). Nothing in this decision is open any more.
31. **Scav case inputs at the 4.1 flea price level.** Pevko, vodka, moonshine and the intelligence folder are craft ingredients, so decision 22 puts their flea base at handbook × 2.3 (whiskey × 1.5), with offers × 1.3 on top. A flea-bought Pevko (about 39,600 ₽) now brings back about 0.77 of its price in handbook value per launch; in 3.11 (handbook × 1.3, 17,216 ₽) it brought back about 1.8. Launches still pay with crafted or looted alcohol. **Unchanged.** Details in "Value per launch".
32. **BSG-banned items inside the pacifist categories.** Softcore keeps BSG-banned items out of barter requests and Fence with fixed lists that later mods don't touch, and the flea listings outside the pacifist categories are protected by `Dynamic.Blacklist.Custom`. The 64 vanilla BSG-banned items inside the allowed categories (bitcoin, Lega medal, both textbooks, current converter, GPS amplifier, microcontroller board, posters, new figurines, ...) and 96 such mod items were kept off the flea only by their `CanSellOnRagfair` flag, as in 3.11, so a mod that set that flag before the flea generated its offers, at any priority, listed them. **Resolved by the user's decision of 2026-11-27:** the separate option `Flea.BsgBlacklistHardening` (default on) puts the BSG list, minus the items Softcore's allow-lists open, on `Dynamic.Blacklist.Custom` right after the allow-lists. SPT then never lists those items and resets their flag when its ragfair validation meets them (`RagfairServerHelper.cs:58-63`). Off restores the 3.11 behaviour. In the current install it changes nothing that is served: no mod unlocks such an item there.
33. **Bitcoin farm with HideoutBackport. Resolved (user decision of 2026-11-27): `Hideout.BitcoinSpeed` stays 2.** Live 1.2's bitcoin recipe takes 300,000 seconds, SPT 4.1.6's 145,000. HideoutBackport copies the live time, so the farm in the author's install makes coins at half the rate the bitcoin table assumed (served 150,000 s per coin at 1 GPU). The setting's help text and the bitcoin table in the Hideout section now give both bases.
34. **Craft changes on live 1.2 recipes.** The user's decisions of 2026-11-27 for the recipes HideoutBackport replaced:
    - SOST: `Count: 150` added. Softcore replaces the inputs with 150 HP + Eagle, but live cut the output from 150 to 90; 150 restores 3.11's one-for-one upgrade. **Removed again** in the user's crafts edit of 2026-11-29 (d856418), so SPT's recipe applies: 150 rounds on SPT 4.1.6, 90 with HideoutBackport. The user confirmed this on 2026-11-29 and the README no longer mentions SOST.
    - Water filter: `Need` 2 → **8** gas-mask filters. Live makes 4 water filters from 10 gas-mask filters, so 2 gave 0.5 per water filter instead of 3.11's 2. 8 keeps 3.11's ratio on live data. **On SPT 4.1.6 data without HideoutBackport** (1 water filter from 4) this raises the cost to 8, twice vanilla's.
    - FLIR RS-32: the SAS → Vulcan swap is removed. Live has no SAS drive in this recipe, so the swap failed and the whole change was skipped. `AllCounts: 1` applies again.
    - Surv12: **removed**. Live already replaced the Surv12 input with one CMS kit (and two splints with one aluminium splint), so "two CMS kits instead of a Surv12" found no Surv12 and was skipped with a warning.
    - UHF RFID reader: **removed**. Softcore's replacement re-added the Snatch quest requirement that live removed; live's recipe, open to everyone, now applies (SPT 4.1.6's without HideoutBackport).
    - VPX module: `AllCounts: 2` raised live's one RAM stick to two while lowering the phones from three to two. **Removed** in the user's crafts edit of 2026-11-29 (d856418), together with the Grizzly change, so SPT's recipes apply.
35. **Recipes added after the main pass miss the speed-ups and craft changes.** HideoutBackport adds its new crafts whose items exist only later at 999999, and CratesInAirdrop adds its contraband box → 4 ammo box craft at 1000001. In the author's install that is the Nut can (1 hour, from a can of Majaica) and the contraband box (10 s). **Option added on the user's request (2026-11-29): `Crafting.LateRecipes` ("Include crafts added by other mods later").** The shipped config turns it on; the C# fallback for a missing key is off. With it on, the late pass (`SoftcoreLateLoad`, PostLoad + 100) takes the recipes that are in the running server but neither in the main pass's snapshot nor Softcore's own `recipes.jsonc` ids. It applies their `crafts.jsonc` changes, then the four Hideout recipe speeds by product, as the main pass does (craft speed rounded up, bitcoin rounded to nearest; only with Hideout on). The main pass then leaves changes for recipes it can't find to the late pass, which warns about those that never appeared. The craft editor lists these recipes with a "later" chip whether the option is on or off; its base card shows them as their mod added them. With `CraftSpeed` 100, the Nut can's stored time becomes 36 s and the contraband box craft's 1 s (the five-second floor caveats of the Hideout section apply). Not covered: mods that load after PostLoad + 100, and mods that replace an existing recipe's values after the main pass instead of adding one.
36. **New recipes that live 1.2 has too. Resolved (user decision of 2026-11-27): Softcore's three are removed.** HideoutBackport adds live recipes for three of Softcore's new products under other ids, so both existed side by side. Output per craft, and output value as a multiple of the input value at handbook prices: Zagustin (live 1 at 0.62 ×, Softcore 3 at 1.08 ×), AHF1-M (live 2 at 1.65 ×, Softcore 1 at 1.16 ×) and Perfotoran (live 1 at 1.70 ×, Softcore 2 at 0.98 ×). Without HideoutBackport these three products have no recipe at all. A craft of a removed recipe that is still running in a profile can no longer be collected.

37. **Flea hardening uses only BSG's own bans (review finding 2, user-approved fix).** `Flea.BsgBlacklistHardening` adds only the vanilla `items.json` bans, minus Softcore's allow-lists, to the custom blacklist. It no longer turns a mod-added item's temporary unsellable flag into a permanent ban. If the vanilla file is missing, hardening is skipped; the existing barter and Fence filters still use the loaded flags. Those filters otherwise retain the combined vanilla and mod-item snapshot. When SPT's `enableBsgList` is off, SPT may erase the original unsellable flags before Softcore runs, so `data/flea.jsonc` explicitly excludes all 43 WTT-ContentBackport dogtags from generated barter requests (12 existing rules, 31 added). The dogtag rules work independently of hardening and do not blacklist listings themselves. The pacifist listing filter and trader offers are unchanged.
38. **Skier's sales total follows the currency setting.** Softcore reconciles the saved PMC ledger after SPT loads profiles and Softcore sets Skier's running currency. Its save-load hook also covers new and wiped profiles. SPT saves the currency marker with the total; conversion uses the handbook euro rate without rounding the total. Loyalty is rechecked against the running thresholds; the existing whole-euro thresholds can differ very slightly from the unrounded rouble equivalents. Wallets, standing, other traders and Scav data are unchanged. Unmarked totals are treated as RUB; the README covers older saves already denominated in EUR. Turning off the Traders section or Softcore itself also restores RUB totals when Skier returns to RUB.
39. **Raid section defaults (new section on the user's request, 2026-11-29).** The values come from the request: raid time **×2**, trains follow, **paid co-op extracts**, car extracts **10 s**; co-op and other extract timers stay vanilla (null). The co-op price is **1,000 dollars on every map** (`data/raid.jsonc`, `default`, `MONEY_DOLLARS`), a later user decision of 2026-11-29. It replaced 1 Physical bitcoin, the user's earlier choice that day to balance Fence's gift and standing (40). The first draft's 5,000 ₽ was the vanilla car price. The installed `config.jsonc` has no `Raid` section, so these C# defaults apply there at the next server start, and the deploy copies the new `data/raid.jsonc` because the install has none. Details in "Raid section" below.
40. **Paid co-op extracts keep SPT's co-op rewards.** SPT recognizes a co-op extract by its name in `inraid.json` → `coopExtracts`, not by its requirement (`LocationLifecycleService.cs:493`, **observed**). A PMC who extracts through a paid one still gets Fence standing, 0.25 divided by how often they used that extract, at least 0.01 (`LocationLifecycleService.cs:614`), and Fence's gift of 2 to 5 random items (`trader.json` → `fence.coopExtractGift`). **Resolved (user decision of 2026-11-29): both lists and the gift stay, and the default price pays for them** (first 1 Physical bitcoin, 1,000 dollars since the later decision in 39). A non-stackable payment such as the bitcoin can't be paid once the scaled price reaches 2: from Fence level −3 (×2) down, unless Charisma's discount brings it back under 2 (`Profile.cs:953`, **observed**). Dollars stack to 50,000 (100,000 with Bigger currency stacks), so the 1,000-dollar default stays payable even at Fence's ×4. Customs' `Custom_scav_pmc` is in neither list in SPT 4.1.6, so it never gave either.
41. **What the raid time multiplier doesn't stretch.** Bot waves (`Waves` → `time_min`/`time_max`), boss and PMC spawn times (`BossLocationSpawn` → `Time`), airdrop windows (`AirdropParameters`), the BTR's spawn period, Labyrinth's timer extract (it opens at its `StartTime`, not the train window) and SPT's survive-time requirement (`SurvivedSecondsRequirement`, 420 s) keep their values. In a doubled raid, waves and spawns therefore happen in the first half unless a spawn mod schedules them (**inferred**). Open: stretch any of them, or leave them to spawn mods.
42. **Load order of the Raid section.** `SoftcoreRaidTimeLoad` at `PostLoad + 69000` (1069000) stretches raid lengths after FumsCustoms replaces Customs (`PostLoad + 101`) and before Bot Placement System builds its schedules (`PostLoad + 69420`). `SoftcoreRaidLoad` at `PostLoad + 200000` (1200000) updates trains and extracts, after EnableLabyrinth (1090000) and before MapVariants (1500000), then writes the startup summary. Train scaling uses the rounded ratio from the earlier pass and leaves the map's trains alone with a warning if its raid length changed in between. Satellite and Tushonkapedia (1001000) load earlier and might show vanilla extract data if they cache it (**unknown**). See "Raid section" for mod versions and evidence.
43. **All fixed Cultist Circle rewards repeatable (user decision of 2026-11-29).** The shipped config turns `Hideout.CultistAllRepeatable` on; the C# fallback for a missing key stays off. An existing install keeps its own `config.jsonc`, so the change reaches it only if the setting is turned on there.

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
- `scavcase.json`: identical in 3.11.4 and 4.1.6, no new keys. Softcore sets only `rewardItemValueRangeRub`, `rewardItemParentBlacklist` and `rewardItemBlacklist`; the money and ammo rewards (`moneyRewards`, `ammoRewards`) and the three switches stay native. `ammoRewardBlacklist` is read by neither version. New server behaviour without a setting: each launch gives Charisma and Hideout Management points; see the Scav case section.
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
- Skier converts 368 vanilla cash offers and 37 quest reward entries at the handbook rate of 134 roubles/euro. The euro purchase itself stays priced in roubles. Sales thresholds become **0 / 5,970 / 11,940 / 19,403 euros**; player level and reputation requirements do not change. Currency barter prices retain two decimals and quest currency stacks round up. `PaymentService.PayMoney` counts purchases in the trader's currency. The reversible profile conversion is described in decision 38.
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

- All ten Hideout features target fields that SPT 4.1.6 still consumes. The base bitcoin, moonshine and purified-water recipes have the same production times, inputs, output counts and storage limits as 3.11.4 in SPT's data; HideoutBackport's live 1.2 bitcoin recipe takes twice as long (decision 33). The five `hideout/settings.json` values also match, including GPU coefficient 0.041225 and generator fuel flow 0.0013194444444444445 resources/second.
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

With HideoutBackport, the live 1.2 base time is 300,000 seconds (decision 33), and the same settings give:

| Installed GPUs | Live 1.2 time per coin | Softcore time per coin | Softcore coins / 24 h | Gross sale / 24 h at Therapist LL4 |
|---|---|---|---|---|
| 1 | 83h 20m | 41h 40m | 0.58 | 45,504 ₽ |
| 10 | 60h 46m 54s | 7h 34m 33s | 3.17 | 250,272 ₽ |
| 25 | 41h 53m 19s | 3h 12m 18s | 7.49 | 591,552 ₽ |
| 50 | 27h 35m 37s | 1h 38m 2s | 14.69 | 1,160,352 ₽ |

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

No gameplay result is claimed from these calculations. Still deferred: actual hideout collection/resource yields, randomized rewards/Fence generation, a monitored Progressive Bot System ammunition/loadout pass, other-mod compatibility, and the separate Crafting audit (since done: see the Scav case and Crafting sanity sections). Theta, the key case, examination exceptions, bot-ammo division, attachment-threshold behavior and flea-price exception values are unchanged.

## Scav case sanity check (2026-11-27)

### Scope

This pass compares `ScavCaseModule` and `data/scavcase.jsonc` with the 3.11 `ScavCaseOptionsChanger`, with SPT 3.11.4 (`ScavCaseRewardGenerator.ts`, `HideoutController.ts`, `configs/scavcase.json`, `configs/item.json`, trader assorts) and with SPT 4.1.6 source and data. A scratch harness ran the real Economy and ScavCase modules on vanilla 4.1.6 data with ScavCase switched on (it is off in the user's config). It then rebuilt the pools the way `ScavCaseRewardGenerator.CacheDbItems`, `GetFilteredItemsByPrice` and `GetRandomAmmo` filter them. A Python copy of the same logic matched the harness exactly (2,172 items removed; 954, 601 and 291 items per tier). It was then run on the running server's served `/client/items` and `/client/handbook/templates`. Trader assorts there came from vanilla data plus the mods' assort files, not from the live trader tables, so the modded counts are estimates. No trader route, profile, launch or game session was used, and no code, data or config changed.

### What SPT changed

- `configs/scavcase.json` is identical in 3.11.4 and 4.1.6: tiers, money and ammo rewards, parent blacklist and switches. There are no new keys.
- The five vanilla launches in `production.json` have the same ids, inputs, times and reward counts.
- `ScavCaseRewardGenerator` is a direct port of the TypeScript. It has the same filters, caches its pool at the first launch after a server start, and sorts items into tiers by handbook price (`RagfairPriceService.GetStaticPriceForItem` → `HandbookHelper.GetTemplatePrice`), not by flea price. The 4.1 flea price level (22) therefore moves nothing between tiers.
- New in 4.1.6: every launch gives 1 Charisma and 1 Hideout Management point, scaled by `SkillProgressRate` 0.4 (`HideoutController.ScavCaseProductionStart`, `HideoutController.cs:695-697`). 3.11.4's `scavCaseProductionStart` gives none. With Softcore's /10 times, a Pevko launch every 4.2 minutes adds 0.4 to each skill, about 5.7 points an hour from skill level 9 up; lower levels gain several times more (`ProfileHelper.AdjustSkillExpForLowLevels`). Left as is.
- `configs/item.json`, whose lists the reward filter reads: `blacklist` gains 8 (Key 01 to 04, BBQ-S43 gas torch, VOG-30 shrapnel, map piece, thumb drive with military data), `rewardItemBlacklist` gains 13 (among them the Rusted bloody key, the four EOD and Unheard dogtags, the PMC Origins figurine and the Chained Labrys), `bossItems` gains 2. Nothing was removed.
- Launch time is still the recipe time minus the Crafting skill reduction, times Fence's `ScavCaseTimeModifier` (0.5 at standing 6, up to 9 at −7), or 40 seconds for developer accounts.

### Softcore's data in 4.1

- Every name in `scavcase.jsonc` resolves and the harness run had no warnings. The 53 reward blacklist ids and the 46 always-kept classes are exactly 3.11's. The six parent classes are SPT's seven minus Essential mod, as in 3.11.
- 38 of the 53 explicit blacklist entries are excluded anyway now: by SPT's 4.1 `rewardItemBlacklist` (armbands, Unheard items, story items, special dogtags, contraband boxes), by having no handbook price (the Arena crates), by the random-loot-container class (the opened case and box) or by SPT's seasonal list (the ornaments). They are harmless and stay. The 15 that still do something: the encrypted and decrypted flash drives, the microcontroller board, the advanced current converter, both textbooks, the backup hideout and Primorsky skybridge keys, Shatun's, Grumpy's, Voron's and Leon's hideout keys, the ARENA armband, the tripwire kit and the special yellow RSP-30 cartridge.
- 3.11's config comment promised other counts than its code: Pevko 2 to 3 commons, moonshine 2 to 3 / 0 to 3 / 1 to 2, intel 2 to 3 / 3 to 5 / 0 to 1. The data has Pevko 3 / 0 / 0, moonshine 1 to 3 / 0 to 3 / 0 to 2 and intel 3 / 3 to 5 / 1, and the port keeps the data. The C# setting text gives no counts.

### Reward pool on vanilla 4.1.6 data

| Tier | Vanilla range (₽) | Vanilla items / mean | Softcore range (₽) | Softcore items / mean | Mean in 3.11's comment |
|---|---|---|---|---|---|
| Common | 100–10,000 | 1,688 / 3,394 | 1–20,000 | 954 / 9,811 | 7,941 |
| Rare | 1,001–100,000 | 2,307 / 18,496 | 20,001–60,000 | 601 / 34,435 | 36,415 |
| Superrare | 10,001–1,200,000 | 1,121 / 62,755 | 60,001–1,200,000 | 291 / 156,582 | 157,978 |

Means are handbook prices after Softcore's handbook edits. The tiers still land where 3.11's comment put them.

- Items new since 3.11 (ids missing from the 3.11 ItemTpl enum): 70, 25 and 42 per tier, plus 38 posters of the new Flyer class (30,000 to 100,000 ₽; 2.7% of the rare and 7.6% of the superrare pool). Notable in superrare: Labrys research notes (750,000), the key case (496,000; Therapist and Ref sell it), the Knossos LLC facility, observation room, torture room and Labyrinth keys (123,304 each), the Labrys access keycard, the Prestige 3 and 4 armbands (100,000), five new figurines (75,000) and the AK-50 parts. Common gets many cosmetic variants no trader sells (moustaches, sunglasses, training masks, balaclava and helmet colours). See decision 30.
- BSG flea-banned items in the pool: 194, 84 and 87 per tier. The scav case never used the BSG list, in 3.11 neither.
- Secure containers stay out through the MOB_CONTAINER parent class. Other cases drop as in 3.11: 16 superrare, including the weapon case, SICC, key tool, money case and medicine case. The item case and the THICC cases cost more than 1,200,000 ₽ and fall outside every tier.
- Ammo rewards (10% per pick, native settings): the stack is a random number between 10 and `StackMaxSize`, so the ×10 ammo stacks give about ten times vanilla's rounds, as in 3.11. The ×10 also lifts seven single-stack rounds to the minimum stack of 10: a superrare ammo pick can be exactly 10 VOG-25 (33,750 ₽ each), 10 M433 HEDP or 10 flares (red: 30,000 ₽ each), about 0.9% per superrare pick. ItemPropertyBackport's stack sizes get the ×10 as well, e.g. up to 800 M855.
- Money: 5% per pick, at most one per tier, 2,000 to 200,000 roubles; native and unchanged.

### Value per launch

A simulation of `PickRandomRewards`, 40,000 runs per launch, adding up the handbook value of what comes out. Weapons and armour count at their own handbook price, without the parts of the default preset they come with, so those launches are worth somewhat more.

| Launch | Time (/10) | Input handbook (₽) | Mean reward (₽) | Median (₽) | Input flea base at the 4.1 level (₽) |
|---|---|---|---|---|---|
| Pevko | 4.2 min | 13,243 | 30,506 | 29,654 | 30,459 |
| Vodka | 12.8 min | 25,000 | 53,072 | 50,110 | 57,500 |
| Whiskey | 13.5 min | 50,000 | 98,322 | 95,048 | 75,000 |
| Moonshine | 28 min | 200,000 | 229,630 | 169,080 | 460,000 |
| Intelligence folder | 32 min | 588,000 | 328,053 | 271,368 | 1,352,400 |

Vanilla 4.1 for comparison, with vanilla tiers, pool and handbook: 2,500 ₽ → 15,516; 15,000 ₽ → 41,910; 95,000 ₽ → 131,175; moonshine → 269,911; intelligence folder (handbook 69,000) → 211,989.

- No trader sells the alcohol, in 4.1.6 or 3.11.4; the intelligence folder is a Peacekeeper LL3 barter. The inputs come from raids, from crafts (moonshine from 2 sugar and purified water, 10 vodka from a moonshine and 5 water bottles, 10 Pevko per craft, 3 whiskey from 2 vodka and other ingredients) and from the flea.
- Change against 3.11, from decision 22: a flea offer (base × 1.3) for Pevko, vodka, moonshine or the intelligence folder now costs more than the handbook value its launch returns; whiskey (97,500 against 98,322) about breaks even (decision 31). Crafted or looted alcohol still returns 2.0 to 2.3 times its handbook value for Pevko, vodka and whiskey.
- The intelligence folder launch returns about 56% of the folder's own handbook price, because Softcore's handbook fix sets the folder to 588,000. 3.11 had the same fix.
- Charisma elite's scav case discount only lowers currency requirements (**observed**: `EFT.Hideout.ScavCaseProducer.UpdateScavCaseDiscount`, RVA 0x4EBD4C, SPT-remapped Assembly-CSharp.dll of EFT 0.16.9.40743, SHA-256 `ee25cee1259777b38ed8b3e7841fdc2db3c98540b1469fa539b1ff183476e436`, sets `CountModifier` only when `CurrencyUtil.IsCurrencyId`). With alcohol-only launches the elite bonus does nothing, as in 3.11.

### Mods and load order

- Since the move to 699999, Better rewards also sees the items that content mods add at `Preload + 2` to `+ 4`. Estimated pool with the user's mods: common 1,539 items (629 from mods), rare 812 (211), superrare 502 (209); WTT-Armory 522 and WTT-ContentBackport 509 of them, a few from CSGas and the Manimal maps. At `Preload + 1` the filter saw no mod items: the common tier then had about 2,076 items, 1,122 from mods, mostly cheap WTT attachments that traders sell and that Better rewards now removes. Rare and superrare are the same before and after, because only the buyable-and-cheap rule depends on the mod items, and it stops at `MinPriceForBuyable` (10,000 ₽).
- Items added after 699999 skip Better rewards but still go through SPT's filters at the first launch. `CustomItemService` closes at 600000. Whether an installed mod writes items directly into the templates after 699999 was not checked (unknown).
- WTT dogtags: WTT-ContentBackport adds 44 dogtag ids (43 of its own and the vanilla "dogtagt") to `ItemConfig.Blacklist` at 100002 (**observed**: `WTTContentBackport.Helpers.BackportJunkDisabler.AddItemsToRewardItemBlacklist`, RVA 0x2F5C, WTT-ContentBackport.dll SHA-256 `ff3ea2bb3e9651213381601cd5744629958678311e8cebd802bb062f52eeae8b`). SPT 4.1.6's `ItemFilterService` copies that list once, when it is constructed (`ItemFilterService.cs:13`). `ItemHelper` needs it, and WTT's own `WTTCustomItemServiceExtended` needs `ItemHelper` when WTT's main class loads at 100000 (**observed**: its constructor, RVA 0x60AC, WTT-ServerCommonLib.dll SHA-256 `5ef4ca27d442fcd15d7ff70128346ad6e23053115b973e6b07dbe30fbb5a8e20`). **Inferred**: the copy is taken before WTT adds the dogtags, so neither Better rewards nor SPT's generator skips them. 43 of them land in the common pool at 900 to 1,200 ₽. A drop was not observed. They are now in `RewardItemBlacklist` (decision 30). The same goes for anything else a mod adds to `ItemConfig.Blacklist` during startup. `RewardItemBlacklist` is read live, so PrestigePerks' prestige coin, added at 100010, stays out (**observed**: `PrestigePerks.Items.PrestigeCoinLoot.OnLoadAsync`, RVA 0x13460, PrestigePerks.dll SHA-256 `0e51c64ac3aa63f9867c16ca22957b605a311a8232ddf2760a005fa657f78b71`).
- HideoutBackport copies scav case times in its early pass at 100001 (**observed**: `HideoutBackport.Services.HideoutBackportService.ApplyCrafts`, RVA 0x31FC, SHA-256 `9328b48fb752d74eaee3dd416e30249f96a9c15252de0915bc368a48823ee2f6`), before Softcore. Its five times equal vanilla's, so nothing changes; the running server serves vanilla times with ScavCase off. Its late pass at 999999 only adds pending crafts, no scav case launches. Those crafts come after Softcore's craft speed-up (**inferred**, not checked).
- PrestigePerks' artisan perk patches `HideoutController.GetScavCaseTime` with a postfix (**observed**: `PrestigePerks.Patches.ScavCaseTimePatch.Postfix`, RVA 0x11068), so its reduction multiplies on top of Softcore's /10 and Fence's modifier, with a 5-second minimum (`PerkArtisan.CraftTime`).
- CraftQueue queues scav case launches and applies the Charisma discount to currency only. WTT's `WTTHideoutControllerExtended` adds only its own recipe handling, nothing for the scav case.

### BSG flea blacklist after the load-order move

- The vanilla part comes from SPT_Data's `items.json` on disk at every start: 719 items, the same at any load order and with any mod. All 353 entries of 3.11's hardcoded 3.10.2 list are among them.
- Mod items count when they are unsellable at 699999: 2 at `Preload + 1`, 522 now.
- Softcore now notices every unlock done before 699999 (ItemPropertyBackport's 142 at 100004). At `Preload + 1` it saw only mods up to its own slot.
- Where Softcore uses the list, no later mod can undo it: barter requests (`Barter.ItemTplBlacklist`, filled once) and Fence (`fence.Blacklist`).
- Flea listings use the pacifist categories, not the BSG list, as in 3.11. Items outside the categories are on `Dynamic.Blacklist.Custom` whatever their flag, and SPT even resets the flag: `RagfairServerHelper.IsItemValidRagfairItem` sets `CanSellOnRagfair = false` for custom-blacklisted items (`RagfairServerHelper.cs:58-63`). That is why ItemPropertyBackport's 142 unlocks (ammo boxes, helmets, rifles) are served unsellable. On the running server only 3 BSG-banned vanilla items are served sellable, all Softcore's own key allow-lists: the backup hideout key, the Knossos LLC facility key and the corpse room key.
- BSG-banned items inside the pacifist categories relied on their flag alone; `Flea.BsgBlacklistHardening` now covers them (decision 32).
- The scav case doesn't use the list, in 3.11 neither.

### Verification and limits

The harness (Release, `SptDeploy=false`) and the simulations are offline calculations on vanilla 4.1.6 data; the modded figures use served data and assort files. After the user's blacklist additions the harness removes 2,174 items on vanilla data (the Prestige 3 and 4 armbands were the only additions in the vanilla pool; superrare 291 → 289), and the modded estimate drops to 1,496 common and 500 superrare items. The regression suite gained 13 assertions for `Flea.BsgBlacklistHardening` (366 in total, all passing): with the option on, every BSG-banned item the allow-lists don't open is blacklisted, including bitcoin inside the pacifist categories, and stays blacklisted when a later mod unlocks it; allow-listed keys such as the Knossos LLC facility key stay listed; with the option off, nothing changes. The 44 config/catalog checks pass with the new setting's generated comment, and the Release build has 0 warnings. Not tested: a launch on a server, an actual WTT dogtag drop, PrestigePerks' perk, and two parallel launches with elite Crafting (`ScavCaseProducer` raises its limit with `EliteExtraProductions`). ScavCase stays disabled in the user's config. Nothing was committed.

## Crafting sanity check (2026-11-27)

### Scope

This pass checks the crafting engine first: SPT 4.1.6's production code against 3.11.4's TypeScript (`HideoutController`, `HideoutHelper`, `ProfileHelper`), the EFT 0.16.9 client's recipe handling, every installed mod that touches recipes, and Softcore's own `CraftingModule`. It then checks every craft change and new recipe against SPT 3.11.4, SPT 4.1.6 and the recipes the author's running server serves. A scratch harness ran the real `CraftingModule`, the Progression container recipes and the `Hideout.CraftSpeed` division on two bases. One was SPT 4.1.6's `production.json`. The other was the served recipes (Crafting is off in the user's config), with their times restored to the pre-speed-up values and without the two recipes that mods add after Softcore. Values below compare the handbook value of the consumed items with the handbook value of the output, using the served handbook (Softcore's price fixes included). Only safe routes were read (`/client/hideout/production/recipes`, `/client/items`, `/client/handbook/templates`, `/client/items/prices`, `/client/globals`, `/client/hideout/settings`, `/client/locale/en`). No trader route, profile, craft or game session was used.

### Engine: SPT server

- Starting, progressing, finishing, cancelling and deleting a craft work as in 3.11.4:
  - The tools are kept in the production and returned on collection.
  - The result is found in raid.
  - Stackable outputs are split into valid stacks, and non-stackable ones are given `count` times.
  - `GetAdjustedCraftTimeWithSkills` subtracts 0.75% per Crafting level (`ProductionTimeReductionPerLevel`), with a five-second floor.
  - Fuel-dependent areas still run at `generatorSpeedWithoutFuel` (7%) without power, and `needFuelForAllProductionTime` crafts stop.
- Crafting experience is scaled now. 3.11.4 added the alternating-recipe bonus (`expCraftAmount` 10) and the time-based point unscaled. 4.1.6 calls `AddSkillPointsToPlayer(..., useSkillProgressRateMultiplier: true)`, so the bonus (`craftingExpAmount` 12.5) and the point per `hoursForSkillCrafting` are multiplied by `SkillProgressRate` (0.4) and by the low-level adjustment (`HideoutController.cs:868-963`, `ProfileHelper.cs:539-590`). Intellect still gets `0.5 × round(points / 15)`, unscaled. Softcore's ratio in decision 19 is unaffected.
- The recipe and requirement schema has the same keys in 3.11.4, 4.1.6 and live 1.2's data: 12 recipe keys, and Item, Tool, Area, Resource, QuestComplete and GameVersion requirements. There are no new `production.json` keys. The `hideout.json` changes are the ones already listed under "4.1 settings Softcore doesn't use yet".

### Engine: client

- **Observed** in EFT 0.16.9.40743's SPT-remapped `Assembly-CSharp.dll` (SHA-256 `ee25cee1259777b38ed8b3e7841fdc2db3c98540b1469fa539b1ff183476e436`):
  - `EFT.Hideout.ProducingItemController.CalculateProductionTime` (RVA `0x1E46A1`) returns recipe time × the producer's reduction coefficient.
  - `EFT.Hideout.ItemsProducerBase.get_ReductionCoefficient` (RVA `0x1E3FD4`) is 1 − the skill reduction.

  There is no five-second floor there, and `TakeProduction` on the server does not check the progress. **Inferred:** the time a player waits is the recipe time minus the Crafting reduction, even below five seconds. With `CraftSpeed` 100, 23 recipes are at five seconds or less.
- **Observed:** `EFT.Hideout.BaseHideoutScheme.CheckItemDuplicates` (RVA `0x4EBAE0`) logs an error for a recipe that lists the same item twice. `Swap` and `Add` could create one; Softcore's results have none, on either base.
- **Observed:** `EFT.Hideout.AreaData.SetProductionSchemes` (RVA `0x4EF34C`) shows a recipe at the area levels its Area requirement allows. It hides the recipe for other game editions (GameVersion) and sends `isCodeProduction` recipes to the decryption panel. Softcore's `AreaLevel` edits act through the Area requirement, as before.

### Engine: installed mods

- **HideoutBackport** (SHA-256 `9328b48fb752d74eaee3dd416e30249f96a9c15252de0915bc368a48823ee2f6`). **Observed:**
  - `HideoutBackportService.ApplyCrafts` (RVA `0x31FC`, priority 100001) replaces every recipe that its live 1.2 data contains with the live version: ingredients, tools, outputs and times. Quest gates stay, unless live opened the craft to everyone (Virtex, VOG-17, UHF RFID reader). It also adds live's new crafts and removes two retired ones (a fuel and a weapon repair kit recipe).
  - `AddPendingCraftsAsync` (RVA `0x3B7C`) adds, at 999999, the new crafts whose items load later.
  - `AmmoBoxCraftPatch.Postfix` (RVA `0x4038`) fills crafted ammo boxes with their rounds.

  In the author's install, all 218 remaining vanilla recipes have a live version (24 of those Softcore pins differ from 4.1.6), 13 new crafts arrive early and 1 late, and 22 are skipped for missing quests or items. Live's bitcoin recipe takes 300,000 s (decision 33). Live's expeditionary fuel tank costs 2 Zibbo and 2 Crickent lighters plus a water bottle, where 4.1.6 asks for 10 of each lighter.
- **Recipes from other mods.** These all come before Softcore and get the speed-up:
  - SkillsExtended adds a lockpick and a PDA recipe at 100000 (**observed**: `SkillsExtended.Core.DatabaseImporter.AddCraftsToDatabase`, RVA `0x12E54`, SHA-256 `41a1263faee3fa62603e0c884f3ed480782d61b133e84799c52587d3ccbd460c`).
  - Scorpion adds two quest-locked Intelligence center recipes at 300000 (**observed**: `Scorpion.AddCustomTraderHelper.AddTraderProductions`, RVA `0x2310`, SHA-256 `6b71e0b412bc818fc5ef68ebdce5b7e51ca482fbcebb6d135ee9b4a55fc5d88b`).
  - SPT's `hideoutCraftsToAdd` adds eight crate recipes at 200000.

  CratesInAirdrop adds a contraband box → 4 × 7N40 ammo box craft at 1000001, after Softcore (**observed**: `CratesInAirdrop.CratesInAirdrop.OnLoadAsync`, RVA `0x2260`, SHA-256 `4735193469914d00559e09d19d5b03e9fdacc16bd7b7d62ec716055de426ad66`); see decision 35.
- **Time and collection:**
  - PrestigePerks' artisan perk multiplies the server's craft time after the skill reduction, and leaves times of five seconds or less alone (**observed**: `PrestigePerks.Patches.CraftTimePatch.Postfix`, RVA `0x10FF0`, SHA-256 `0e51c64a…`). At Softcore's speed it therefore shortens few crafts.
  - CraftQueue (SHA-256 `487a0992785ddf90b5b5c906595841622dfe7fb8d9c548a003b72ea5508fe1df`) queues and collects crafts through SPT's `HideoutController` and reads the recipe table live, so it sees Softcore's recipes. Its profit column uses flea prices.
  - Tyfon.UIFixes puts tools back where they came from.
  - LacyPvETweaks' recipe options are all off in the user's config.

### Engine: Softcore

- `CraftChanges` runs in the main pass at 699999, before `Hideout.CraftSpeed`. Every recipe edit above has happened by then, except the two late additions. It finds each recipe by id and checks the product. An entry whose `Need`, `Swap` or `AreaLevel` target is missing is skipped as a whole, with a warning; 3.11 applied the operations before the failing one (decision 6).
- New recipes resolve on both bases: 9 added, 4 disabled, and 4 container recipes for Progression. Their written times are not divided (decision 9).

### Craft changes on both bases

| Entry | Status after this pass |
|---|---|
| Toilet paper, Clin, paracord, Majaica, M.U.L.E., SJ6, maps, military circuit board, spark plug, Piranha, BP, M855A1 (`Count`) | Apply on both. Live raised the Clin and Piranha outputs, lowered BP (120 → 60) and M855A1 (120 → 90), and changed the paracord, M.U.L.E. and maps inputs. Softcore's counts still raise the outputs (Piranha 120 → 150, BP 60 → 180, M855A1 90 → 180). |
| Corrugated hose, LEDX, gas analyzer, VOG-25 Khattabka, broken LCD, OFZ, RGD-5, Zarya (`AllCounts`) | Apply on both. Live lowered the gas analyzer inputs and the Khattabka output (8 → 5), moved RGD-5 and Zarya to Workbench 1 and dropped Zarya's smoke grenade. |
| AFAK, defibrillator, CMS, military flash drive, intelligence folder, Virtex, graphics card, PCB, Geiger counter, GreenBat, Zvezda, rechargeable battery, thermite, .45 AP, PSTM, AP-20 | Apply on both. Live made the graphics card much cheaper (733,170 → 298,032 ₽ of inputs), opened the Virtex to everyone, and changed the GreenBat, CMS and .45 AP recipes. Relative changes apply on top of live's recipe; full replacements (Geiger counter, GreenBat, Zvezda, .45 AP, AP-20) override it. |
| eTG-change | `Need` removed, `Count: 2` applies (decision 6). |
| Water filter | `Need` 8 (decision 34). |
| FLIR RS-32 | Swap removed, `AllCounts: 1` applies (decision 34). |
| SOST, VPX, Grizzly | Removed in the user's crafts edit of 2026-11-29 (d856418); SPT's recipes apply (decision 34). |
| Surv12, UHF RFID reader | Removed (decision 34). |
| Emergency water ration, 0.6L water, Hawk gunpowder | Removed (decision 7). |

### Balance checks

- Money loops: in the final recipe set, one craft turns trader cash into more than its cost in trader payout (at Softcore's best payout, 79% of handbook). It is vanilla's 2 M67 + 1 M18 → 2 Eagle gunpowder:
  - about 29,000 ₽ more per 59-second craft, with or without the Crafting section;
  - bounded by the traders' per-restock limits: Peacekeeper sells 10 M67 for cash, enough for five crafts.

  The water bottle loop was the only self-feeding loop Softcore added, and it is gone. Barter loops through traders or the flea were not modelled.
- Of the recipes HideoutBackport changed that Softcore doesn't touch, 36 changed their handbook value ratio by more than 35%. The biggest:
  - the expeditionary fuel tank (0.46 → 2.06), which matters with 10× fuel consumption;
  - Ripstop (0.92 → 2.76), Cordura (1.10 → 2.20) and weapon parts (1.32 → 2.41);
  - many ammo crafts, which now give fewer rounds (for example PP 180 → 120, BCP FMJ 120 → 60).

  **Not changed**; they are live's balance.

### Verification and limits

After the user's decisions, the harness (Release, `SptDeploy=false`) reported all 42 changes applied on both bases, and 9 new and 4 container recipes added, with no duplicate requirements. The regression suite passed 366 assertions and the config check 44. The served base is a reconstruction: its times come from HideoutBackport's or SPT's data, not from a capture taken before Softcore ran. Quest unlocks, trader availability and payouts are data calculations, not crafts in game.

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
- New, no 3.11 equivalent: `BsgBlacklistHardening` keeps BSG's flea-banned items off the flea even when another mod unlocks them; see (32).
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
- `skierUsesEuros`: ported. In 4.1, with your mods, it converted 368 barters and 37 quest rewards at 134 roubles per euro. Existing profiles follow the setting automatically (see decision 38 and the README caveat for older saves already in euros).
- `biggerLimits`: ported (`BuyLimitMultiplier`), vanilla traders only, as in 3.11.

### Crafting (`craftingChanges` → `Crafting`)

- `craftingRebalance`: ported to `data/crafts.jsonc`, pinned by recipe id; see (6), (7), (8) and (34). 47 entries at first; after the user's decisions of 2026-11-27 (both water changes, Hawk gunpowder, Surv12 and the UHF RFID reader dropped) 42 remain. Two TS entries were already commented out in 3.11 (5.7x28 SS190, .366 APM) and are not ported.
- `additionalCraftingRecipes`: ported to `data/recipes.jsonc`, 12 recipes, plus 4 disabled ones; see (10). Zagustin, AHF1-M and Perfotoran were removed by the user's decision of 2026-11-27 (36), so 9 remain.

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

## Raid section (2026-11-29)

New in 4.0.0 on the user's request: raid time multiplier, trains that follow it, co-op extracts paid like car extracts (money or an item, per map), and extraction timers for car, co-op and all other extracts. Not a 3.11 feature. Decisions 39 to 42 are the open points. The user ruled out SVM, whose enabled sections write many values straight from its preset whether or not they were changed (checked in its 2.2.3 source: Player 16 of 32 writes, Hideout 18 of 24, Fleamarket 15 of 51, Raids 4 of 41 are unconditional).

### Engine facts

Client: EFT 0.16.9.40743 decompile (`decomp/EFT-0.16.9.40743_SPT-4.1.6`). Server: SPT 4.1.6 source (`ref/server-csharp` at `731d7a2`) and `SPT_Data`.

- Raid time: the client takes `location.EscapeTimeLimit` as whole minutes (`LocationSettings.cs:287` is an `int`; `TarkovApplication.cs:2999`, `LocalGameSessionTime(int)` at 3021), **observed**. `EscapeTimeLimitPVE`, `EscapeTimeLimitCoop`, `ExitAccessTime` and `ExfiltrationTimePVE` are read nowhere in the client (search of the decompile), **observed**. So Softcore rounds the stretched time half away from zero to whole minutes (Labs 35 × 1.5 = 52.5 → 53) and keeps the twins in step for SPT and other mods. The map screen shows `AveragePlayTime` as "N MIN" (`LocationInfoPanel.cs:140`), so it is stretched too.
- Raid maps: the 13 maps that are not `Locked` and have a raid time under a day. Night Factory and Labyrinth have `Enabled: false` in the data but are played, so `Enabled` is not the filter. The hideout (99999 min) and the developer map (60000 min) are placeholders.
- Trains (`RaidTimeAdjustmentService.GetExitAdjustments`, **observed**): `MinTime` to `MaxTime` is the window, in seconds of raid time, in which the train starts arriving. It needs `locationConfig.scavRaidTimeSettings.settings.trainArrivalDelayObservedSeconds` (90) to pull in, waits `Count` seconds, then leaves with its `ExfiltrationTime` countdown. Vanilla: Reserve 1450–1700 s, waits 400 s, last departure 36.6 of 40 minutes; Lighthouse 1300–1420 s, waits 300 s, 30.3 of 40 minutes. Softcore multiplies `MinTime` and `MaxTime` (and their PVE twins) by the map's actual stretch, after rounding, and pulls `MaxTime` forward when the train could no longer leave in time (only for multipliers well below 1). At ×2: Reserve 2900–3400 s, Lighthouse 2600–2840 s. A train that can't leave at all (Reserve under about 8 minutes) is reported and left alone.
- Scav raids: SPT shortens them from the location table at `/singleplayer/settings/getRaidTime` and shifts the train by the same simulated late start, so both work on the stretched values. Served on the smoke-test server: Reserve 80 → 48 minutes for a scav, train 980–1480 s.
- Co-op requirement (`ScavCooperationRequirement.UpdateStatus`, **observed**): the countdown starts only while a Savage-side and a non-Savage player are both in the zone. In stock SPT the co-op exits are `ScavCooperation` with no price, so they are not paid. A PMC can only use one if a scav, in practice a passing AI scav, stands in the zone at the same time (**inferred**: the zone holds `Player` objects, which bots are too).
- Paying (`TransferItemRequirement`, `InteractionContextHelper.cs:1571-1574`, `Profile.GetExfiltrationPrice` at `Profile.cs:949`, **observed**): any item template works. The price is `max(1, (int)(Count × Fence's ExfiltrationPriceModifier × Mark of the Unknown discount × (1 − Charisma discount)))`, and the client pays with the first single stack holding at least that many, moving or splitting exactly that stack. Fence's `PaidExitCostModifier` runs from ×0.5 (level 6) to ×4 (level −7). So a payment's count must fit into one stack, and a non-stackable item can cost only 1 and can't be paid from Fence level −3 (×2). Softcore warns about entries whose count exceeds the item's `StackMaxSize` and uses the map's `default` entry instead.
- Converting a co-op extract: `PassageRequirement` `TransferItem`, `ExfiltrationType` `SharedTimer` (what the car extracts have, and what 8 of the 9 vanilla co-op extracts already have; Customs' is `Individual`), `Id` the item, `Count`/`CountPVE` the price, `PlayersCount` 0, `RequirementTip` `EXFIL_Item` ("Bring {0}", plus the count). The countdown is the co-op extract's own `ExfiltrationTime` unless `CoopExtractTime` is set. That a co-op exit's scene object runs the car-style shared timer correctly is **inferred** from SVM shipping the same conversion since 3.x; it was not tried in game.
- Car extracts: the 8 `TransferItem` exits (both Ground Zero variants have a `Sandbox_VExit`, which `carExtracts` lists once), 60 s and 5,000 ₽ in vanilla. Only their `ExfiltrationTime` changes; the price stays.
- Other extracts: every other exit in `exits` except trains, the `secretExits`, and the scav extracts of `allExtracts` (`Side` Scav), which SPT adds to a scav raid's exits (`LocationLifecycleService.AdjustExtracts`). Vanilla: 44 at 8 s, 20 at 10 s, a few between 3 and 30 s, secret extracts 15 s, scav extracts 8 s. The co-op and train entries of `allExtracts` are not used for raids and stay as they are.

### Mods and load order

Observed in the decompiled installed DLLs (ilspycmd with `-r`, 2026-11-29):

- FumsCustoms 1.0.7 (SHA-256 starts `6e097cad9d7fd405`), `CustomsExitsMod` at `PostLoad + 101`: with `use13Exits` and `use1xRaidSettings` (the user's config), it deep-copies the Customs base, replaces `exits`, `secretExits` and `allExtracts` with its 1.x data, sets the raid time to 35 minutes and puts the copy in the table. Its car extract costs 20,000 ₽ and gets the 0.16.9 name `Dorms V-Ex`; its co-op extract the name `Custom_scav_pmc`. Anything that edits Customs before it is lost. Its `SpawnModSync` (1400000) shares only spawns.
- acidphantasm-enablelabyrinth at 1090000: with `ChangePmcExfilTimers` (on in the user's `config.json`), Labyrinth's PMC extract becomes an `Individual` 15 s extract, available after 600 s.
- LennoxP90-MapVariants at 1500000 manages Customs, Interchange, Lighthouse and Labyrinth in the author's install. At raid start it can install the shipped map instead of a backport when a client asks. It then replays the values load-time mods changed on the backport, compared with its pristine reading, onto the shipped map, matching exits by name (**inferred** from `InstallKeyed`/`ReplayConfigIntoStock`). So Softcore's values should follow onto a shipped map for exits whose names match, and the raid time as the backport's stretched value (70 on Customs, not 80). Not tested.
- The Manimal Interchange and Lighthouse backports install at 100004, long before either raid pass.

Bot Placement System compatibility: [BPS 2.1.0](https://github.com/acidphantasm/botplacementsystem-csharp/tree/2.1.0) builds its initial schedules in `Server/Controllers/MapSpawns.cs` at `PostLoad + 69420`. It gets Scav `BotStop` from the current raid length minus `stopSpawns` (`VanillaAdjustments.AdjustNewWaveSettings`) and uses the length to generate PMC and extra Raider waves. BPS rebuilds the waves after the raid but does not recalculate `BotStop` there. Setting only raid length before BPS lets it start with the correct window and wave counts; Softcore doesn't touch BPS's config, wave intervals or spawn limits. The per-player non-wave spawn budget is still fixed per raid (`Client/Patches/NonWavesSpawnSystemPatch.cs` and `Client/Utils/Utility.cs`); the README gives users an optional adjustment.

### Editor fix

`SoftcoreFiles.Clone`, which copies drafts, now keeps explicit nulls. SPT's JSON options leave nulls out when writing, so the copy of a nullable setting set to "Vanilla" came back with the C# default instead. A setting whose default isn't null could not be saved as vanilla: the file got the default and the editor kept one unsaved change. That has been true of `Miscellaneous.ExamineTime` (0.2) since the editor was built; the new `Raid.CarExtractTime` (10) showed it.

### Verification and limits

- Offline regressions: 571 assertions passed. 56 are new: raid times of the stretched, placeholder and locked maps, rounding, trains at ×2, ×0.25 and ×0.1, every vanilla co-op and car extract, per-map, default and broken payments, the three timers, the raid pass under both switches, the map picker and saving "Vanilla".
- Smoke test on a scratch copy of `SPT_Runtime` (port 6970) with FumsCustoms, MapVariants, EnableLabyrinth, WTT-ContentBackport (DLL and `db` only, no bundles) and WTT-ServerCommonLib: 70 features applied, 0 with warnings, 0 failed. Served `/client/locations`:
  - Customs 35 → 70 minutes on FumsCustoms' base; every raid map doubled.
  - Trains as above.
  - All 9 co-op extracts paid with 5,000 ₽ on a shared timer (the default before decision 40 made it 1 bitcoin; the bitcoin default was checked offline only).
  - Car extracts 10 s, with FumsCustoms' Customs car still 20,000 ₽.
- Headless Edge on the same server: the Raid settings page, a number and a nullable timer edited, a Woods payment of 2 GP coins added with the map and item pickers, then review and save. Saving "Vanilla" on the car time wrote `null`. After a restart the server served the saved values: cars back to 60 s, co-op 6 s, Woods' Factory Gate 2 GP coins.
- Two-pass follow-up: 581 offline assertions passed, including priority ordering, the two switches, a 1× multiplier, and intervening map changes. A scratch server with BPS 2.1.0, FumsCustoms, EnableLabyrinth and MapVariants served Customs at 70 min with `BotStop` 3600 s and Reserve at 80 min with `BotStop` 4200 s, both keeping BPS's configured 600 s before raid end. Customs' car was 10 s and Reserve's train arrival window was 2900–3400 s. Softcore reported 70 features applied, 0 warnings and 0 failures. No raids were played.
- Not verified:
  - anything in game: a long raid, paying at a co-op extract, the countdown, a train in a stretched raid;
  - MapVariants switching to a shipped map;
  - the Manimal backports;
  - the author's full mod set.
