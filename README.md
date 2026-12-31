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
- Automatically detects native `RefreshRangeOnTerrainBounce` / `ResetHitsOnTerrainBounce` support on `ProjectileProfile` when running on a server with that feature (e.g. PR #2818), and falls back cleanly on unmodified stock `main`.

> **Note:** Adjusting settings updates **combat behavior** and the **character sheet / skill bar** live and syncs between Waypoint (`data/mods/extra-skills.json`) and the in-game **Pause Menu → Mods** screen. The **gem item hover tooltip** displays static client `.datc64` default values.

## Upgrading from `spectral-shield-throw-ricochet`

Both mods define the `SpectralShieldThrowRicochet` skill rows. **Uninstall `spectral-shield-throw-ricochet` first** before installing `extra-skills`, then restart Gateway so the merged cache and server match.

## Commands

- `/extraskills` — Show current settings for all included skills.
- `/extraskills reset` — Reset all Extra Skills settings back to their defaults.
- `/sstricochet [level 1-40] [quality 0-23]` — Grant a Spectral Shield Throw of Ricochet gem.

## Adding New Skills

1. **Datpatch:** Add a builder function to `tools/generate_datpatch.py` and register it in `SKILL_BUILDERS`, then regenerate `mods/extra-skills/Client/patches/extra-skills.datpatch.json`.
2. **Settings:** Add a new `"type": "group"` section in `mods/extra-skills/settings.json` and matching fields in `mods/extra-skills/ExtraSkillsContract.cs`.
3. **Server:** Implement `IExtraSkill` in `mods/extra-skills/Server/Skills/<YourSkill>.cs` and register it in `ExtraSkillsMod._skills`.
4. **Client:** Include the new skill's dotted settings keys in `ExtraSkillsClientMod.cs` sync/diff logic.
5. **Manifest:** Add the new skill's `contentRegistries` entries to `mods/extra-skills/mod.json` and bump the version in both `mod.json` and `mods.json`.
