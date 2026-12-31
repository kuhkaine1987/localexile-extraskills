# Extra Skills

Adds custom transfigured skill gems to LocalExile with per-skill adjustable settings in both **Waypoint** and the in-game **Pause Menu → Mods** menu.

## Included Skills

### Spectral Shield Throw of Ricochet
- Throws a single primary shield that cannot pierce or return.
- Converts additional projectiles from supports and modifiers 1:1 into extra chains and terrain bounces.
- Supports stock Spectral Shield Throw MTX variants.
- Deals 60% of regular Spectral Shield Throw damage and shield scaling (levels 1–40).

#### Settings
| Setting | Default | Range | Description |
|---|---:|---|---|
| Base Chains | `3` | `0–20` | Base primary shield chains before modifiers. |
| Base Terrain Bounces | `3` | `0–20` | Base wall/terrain bounces before quality and modifiers. |
| Terrain Bounces per 20% Quality | `2` | `0–20` | Bonus bounces per 20% gem quality (linear, rounded down). |

### Spectral Shield Throw of Volley
- Throws multiple primary shields with no secondary shards.
- Shields bounce off terrain, can pierce, fork, chain, and return, and have shotgunning enabled (each shield can hit the same enemy).
- Supports stock Spectral Shield Throw MTX variants.
- Deals 60% of regular Spectral Shield Throw damage and shield scaling (levels 1–40).

#### Settings
| Setting | Default | Range | Description |
|---|---:|---|---|
| Base Additional Projectiles | `2` | `0–20` | Base additional primary shields before supports and modifiers. |
| Base Chains | `3` | `0–20` | Base chains per shield before modifiers. |
| Base Terrain Bounces | `3` | `0–20` | Base wall/terrain bounces before quality and modifiers. |
| Terrain Bounces per 20% Quality | `2` | `0–20` | Bonus bounces per 20% gem quality (linear, rounded down). |

Changes apply **live** to combat and the character sheet/skill bar and persist in `data/mods/extra-skills.json`. Gem item hover tooltips always show static client `.datc64` default text.

## Commands
- `/extraskills` — View current settings for all skills in this pack.
- `/extraskills reset` — Reset all settings to defaults.
- `/sstricochet [level 1-40] [quality 0-23]` — Grant a Spectral Shield Throw of Ricochet gem.
- `/sstvolley [level 1-40] [quality 0-23]` — Grant a Spectral Shield Throw of Volley gem.

## Important Note
If you previously installed the standalone **`spectral-shield-throw-ricochet`** mod, uninstall it first before installing **Extra Skills** (both mods define the same skill gem rows).

## Compatibility
- Pure managed IL-only dual-side mod (`rawAccess: false`).
- Supports both stock LocalExile `main` and builds with native terrain-bounce range refresh & hit reset (auto-detected at runtime).
- PoE builds: `3.29.3c`, `3.29.3d`.
- LECE SDK: `>=1.9.0 <2.0.0`.
