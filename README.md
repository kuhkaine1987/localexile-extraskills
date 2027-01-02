# Extra Skills

A modular dual-side [LocalExile](https://github.com/LocalExile/LocalExile) + [LocalExile-ClientExtender (LECE)](https://github.com/LocalExile/LocalExile-ClientExtender) mod that adds custom transfigured skill gems, each with its own adjustable settings group in **Waypoint** and the in-game **Pause Menu → Mods** screen.

## Included Skills

### Spectral Shield Throw of Ricochet (`/sstricochet [level] [quality]`)
- Throws a single primary spectral shield (supports stock Spectral Shield Throw MTX variants `0`–`4`).
- Cannot pierce and cannot return from supports, gear, or passives.
- Additional projectiles from supports and modifiers convert 1:1 into extra **chains** and **terrain bounces**.
- 60% of regular Spectral Shield Throw damage and shield scaling (levels 1–40).
- Configurable settings (under **Spectral Shield Throw of Ricochet**):
  - **Base Chains** (`0`–`20`, default `3`)
  - **Base Terrain Bounces** (`0`–`20`, default `3`)
  - **Terrain Bounces per 20% Quality** (`0`–`20`, default `2`; scales linearly with gem quality, rounded down)
  - **Arcane Might** (`0%`–`300%`, step `10`, default `150%`; matches Kinetic Blast)

### Spectral Shield Throw of Volley (`/sstvolley [level] [quality]`)
- Throws multiple primary spectral shields (supports stock Spectral Shield Throw MTX variants `0`–`4`).
- No secondary shards; shields bounce off terrain and can **pierce**, **fork**, **chain**, and **return**.
- **Shotgunning enabled** (`ProjectileHitScope.Projectile`): multiple shields from the same throw can hit the same enemy.
- 60% of regular Spectral Shield Throw damage and shield scaling (levels 1–40).
- Configurable settings (under **Spectral Shield Throw of Volley**):
  - **Base Additional Projectiles** (`0`–`20`, default `2`)
  - **Base Chains** (`0`–`20`, default `3`)
  - **Base Terrain Bounces** (`0`–`20`, default `3`)
  - **Terrain Bounces per 20% Quality** (`0`–`20`, default `2`; scales linearly with gem quality, rounded down)
  - **Arcane Might** (`0%`–`300%`, step `10`, default `150%`; matches Kinetic Blast)

### Frost Lash (`/frostlash [level] [quality]`)
- Cold/Freeze variant of **Cobra Lash** with 100% Cobra Lash damage/level scaling (levels 1–40) and remaining-chain damage bonus.
- Converts **60% of Physical Damage to Cold Damage** (instead of Chaos) and has **40% base chance to Freeze** (instead of Poison).
- Usable with **any Melee Weapon** (matching Frost Blades).
- Uses **Frost Blades** projectile visuals and shares **Frost Blades MTX** (`Stygian Frost Blades Effect`) natively as a Frost Blades gem variant.
- Configurable settings (under **Frost Lash**):
  - **Bonus Chains** (`0`–`20`, default `0`; added on top of gem level's 3/5/7 chains)
  - **Chains per 20% Quality** (`0`–`20`, default `2`; scales linearly with gem quality, rounded down)
  - **Chance to Freeze** (`0%`–`100%`, default `40%`)
  - **Arcane Might** (`0%`–`300%`, step `10`, default `150%`; matches Kinetic Blast)

### Spectral Throw of Rebounding (`/strebounding [level] [quality]`)
- Server-driven **Spectral Throw** variant (100% Spectral Throw damage and level scaling, levels 1–40, usable with **any Melee Weapon**).
- Projectiles behave identically to **Spectral Shield Throw of Volley**: throws multiple primary projectiles (speed `1500`) that bounce off terrain, can **pierce**, **fork**, **chain**, **split**, and **return**, with **shotgunning enabled** (`ProjectileHitScope.Projectile`).
- Uses **Seraph Spectral Throw** as its default (no-MTX) projectile visual and supports stock Spectral Throw MTX variants (`1` Golden, `2` Ebony Old, `3` Seraph, `9` Reaper, `12` Triple Blade, `15` Demonic).
- Configurable settings (under **Spectral Throw of Rebounding**):
  - **Base Additional Projectiles** (`0`–`20`, default `2`)
  - **Base Chains** (`0`–`20`, default `3`)
  - **Base Terrain Bounces** (`0`–`20`, default `3`)
  - **Terrain Bounces per 20% Quality** (`0`–`20`, default `2`; scales linearly with gem quality, rounded down)
  - **Arcane Might** (`0%`–`300%`, step `10`, default `150%`; matches Kinetic Blast)

### Kinetic Blades (`/kineticblades [level] [quality]`)
- Standalone **Intelligence** skill gem usable with **1H Swords, Thrusting 1H Swords, 2H Swords, Daggers, and Rune Daggers**, with custom gem item and active skill bar icons.
- Looks and behaves like **Kinetic Blast of Clustering** (same projectile visuals, staggered `cluster_burst/mini.ao` explosions, base radii `19`/`28`, and `10%`–`15%` of Maximum Mana as Added Physical Damage across levels 1–20, up to `18%` at level 40).
- Unlike Kinetic Blast of Clustering, **additional projectiles** from supports/modifiers fire additional main projectiles (each triggering its own explosion cluster), and **Split is allowed**.
- Configurable settings (under **Kinetic Blades**):
  - **Base Explosions** (`1`–`20`, default `3`)
  - **Explosions per 20% Quality** (`0`–`10`, default `1`; scales linearly with gem quality, rounded down)
  - **Arcane Might** (`0%`–`300%`, step `10`, default `150%`; matches Kinetic Blast)

### Lightning Strike of Kinetic (`/lskinetic [level] [quality]`)
- Transfigured **Lightning Strike** variant (100% Lightning Strike damage and level scaling, levels 1–40, **50% Physical → Lightning**, `-50%` final projectile hit/ailment damage, usable with **any Melee Weapon**).
- Retains Lightning Strike's **melee strike**, sky lightning visuals, **Multistrike** & **Additional Strike Targets** support, and stock Lightning Strike MTX (`0`–`5`), while its projectiles behave and look visually like **Kinetic Bolt** (`ZigZagWandProjectile` + `ZigZagSecondaryWandProjectile`, zig-zag turns `5` at lvl 1 / `8` at lvl 20 / `11` at lvl 40, Fork modifiers convert to zig-zags).
- Configurable settings (under **Lightning Strike of Kinetic**):
  - **Bonus Projectiles** (`0`–`20`, default `0`; added on top of base `3` projectiles)
  - **Bonus Zig-Zags** (`0`–`20`, default `0`; added on top of gem level's `5/8/11` turns and Fork conversions)
  - **Projectiles per 20% Quality** (`0`–`10`, default `1`; scales linearly with gem quality, rounded down)
  - **Arcane Might** (`0%`–`300%`, step `10`, default `150%`; matches Kinetic Blast)

### Leap Slam of Freedom (`/leapslamfreedom [level] [quality]`)
- Transfigured **Leap Slam** variant (100% Leap Slam damage and level scaling, levels 1–40, stun on full life, knockback, displacement, stock MTX).
- Usable with **any weapon or while unarmed** (no weapon class restrictions).
- Preserves the exact native Leap Slam jump arc (`ActionType 13`) with live toggleable range between native `60` cells (standard) and `30` cells (short Groundbreaking range).
- Configurable settings (under **Leap Slam of Freedom**):
  - **Jump Range** (`30` or `60` cells, step `30`, default `60`)
  - **Base Area Radius** (`10`–`35`, default `15`)
  - **Arcane Might** (`0%`–`300%`, step `10`, default `150%`; matches Kinetic Blast)

Both Spectral Shield Throw skills and Spectral Throw of Rebounding automatically detect native `RefreshRangeOnTerrainBounce` / `ResetHitsOnTerrainBounce` support on `ProjectileProfile` (merged in PR #2818), and fall back cleanly on older stock builds.

> **Note:** Adjusting settings updates **combat behavior** and the **character sheet / skill bar** live and syncs between Waypoint (`data/mods/extra-skills.json`) and the in-game **Pause Menu → Mods** screen. The **gem item hover tooltip** displays static client `.datc64` default values.

## Upgrading from `spectral-shield-throw-ricochet`

Both mods define the `SpectralShieldThrowRicochet` skill rows. **Uninstall `spectral-shield-throw-ricochet` first** before installing `extra-skills`, then restart Gateway so the merged cache and server match.

## Commands

- `/extraskills` — Show current settings for all included skills.
- `/extraskills reset` — Reset all Extra Skills settings back to their defaults.
- `/sstricochet [level 1-40] [quality 0-23]` — Grant a Spectral Shield Throw of Ricochet gem.
- `/sstvolley [level 1-40] [quality 0-23]` — Grant a Spectral Shield Throw of Volley gem.
- `/frostlash [level 1-40] [quality 0-23]` — Grant a Frost Lash gem.
- `/strebounding [level 1-40] [quality 0-23]` — Grant a Spectral Throw of Rebounding gem.
- `/kineticblades [level 1-40] [quality 0-23]` — Grant a Kinetic Blades gem.
- `/lskinetic [level 1-40] [quality 0-23]` — Grant a Lightning Strike of Kinetic gem.
- `/leapslamfreedom [level 1-40] [quality 0-23]` — Grant a Leap Slam of Freedom gem.

## Adding New Skills

1. **Datpatch:** Add a builder function to `tools/generate_datpatch.py` and register it in `SKILL_BUILDERS`, then regenerate `mods/extra-skills/Client/patches/extra-skills.datpatch.json`.
2. **Settings:** Add a new `"type": "group"` section in `mods/extra-skills/settings.json` and matching fields in `mods/extra-skills/ExtraSkillsContract.cs`.
3. **Server:** Implement `IExtraSkill` in `mods/extra-skills/Server/Skills/<YourSkill>.cs` and register it in `ExtraSkillsMod._skills`.
4. **Client:** Include the new skill's dotted settings keys in `ExtraSkillsClientMod.cs` sync/diff logic.
5. **Manifest:** Add the new skill's `contentRegistries` entries to `mods/extra-skills/mod.json` and bump the version in both `mod.json` and `mods.json`.
