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
| Arcane Might | `150%` | `0–300%` | Spell Damage inc/red applying to Attack Damage (matches Kinetic Blast; `0%` disables). |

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
| Arcane Might | `150%` | `0–300%` | Spell Damage inc/red applying to Attack Damage (matches Kinetic Blast; `0%` disables). |

### Frost Lash
- Cold/Freeze variant of Cobra Lash (100% Cobra Lash damage/level scaling, levels 1–40, remaining-chain damage bonus).
- Converts 60% of Physical Damage to Cold Damage and has a base chance to Freeze.
- Usable with any Melee Weapon; uses Frost Blades projectile visuals and shares Frost Blades MTX (`Stygian Frost Blades Effect`).

#### Settings
| Setting | Default | Range | Description |
|---|---:|---|---|
| Bonus Chains | `0` | `0–20` | Extra chains added on top of gem level's chains (3/5/7). |
| Chains per 20% Quality | `2` | `0–20` | Bonus chains per 20% gem quality (linear, rounded down). |
| Chance to Freeze | `40%` | `0–100%` | Base chance to Freeze on hit before modifiers. |
| Arcane Might | `150%` | `0–300%` | Spell Damage inc/red applying to Attack Damage (matches Kinetic Blast; `0%` disables). |

### Spectral Throw of Rebounding
- Server-driven Spectral Throw variant (100% Spectral Throw damage/level scaling, levels 1–40, usable with any Melee Weapon).
- Projectiles behave identically to **Spectral Shield Throw of Volley**: fires multiple primary projectiles (speed `1500`) that bounce off terrain, can pierce, fork, chain, split, and return, and have shotgunning enabled.
- Uses Seraph Spectral Throw as its default (no-MTX) projectile visual and supports stock Spectral Throw MTX variants (`1` Golden, `2` Ebony Old, `3` Seraph, `9` Reaper, `12` Triple Blade, `15` Demonic).

#### Settings
| Setting | Default | Range | Description |
|---|---:|---|---|
| Base Additional Projectiles | `2` | `0–20` | Base additional primary projectiles before supports and modifiers. |
| Base Chains | `3` | `0–20` | Base chains per projectile before modifiers. |
| Base Terrain Bounces | `3` | `0–20` | Base wall/terrain bounces before quality and modifiers. |
| Terrain Bounces per 20% Quality | `2` | `0–20` | Bonus bounces per 20% gem quality (linear, rounded down). |
| Arcane Might | `150%` | `0–300%` | Spell Damage inc/red applying to Attack Damage (matches Kinetic Blast; `0%` disables). |

### Kinetic Blades
- Standalone Intelligence skill gem usable with 1H Swords, Thrusting 1H Swords, 2H Swords, Daggers, and Rune Daggers (includes custom gem and skill bar icons).
- Visually and mechanically matches Kinetic Blast of Clustering (staggered `cluster_burst/mini.ao` explosions, base radii `19`/`28`, `10%–15%` Maximum Mana as Added Physical Damage across levels 1–20).
- Additional projectile modifiers/supports fire extra main projectiles (no proj-to-explosions lock), and **Split is allowed**.

#### Settings
| Setting | Default | Range | Description |
|---|---:|---|---|
| Base Explosions | `3` | `1–20` | Base secondary explosions per impact before quality and modifiers. |
| Explosions per 20% Quality | `1` | `0–10` | Bonus secondary explosions per 20% gem quality (linear, rounded down). |
| Arcane Might | `150%` | `0–300%` | Spell Damage inc/red applying to Attack Damage (matches Kinetic Blast; `0%` disables). |

### Lightning Strike of Kinetic
- Transfigured Lightning Strike variant (100% Lightning Strike damage/level scaling, levels 1–40, 50% Physical→Lightning, `-50%` final projectile hit/ailment damage, usable with any Melee Weapon).
- Keeps Lightning Strike's melee strike, sky lightning visuals, Multistrike & Additional Strike Targets support, and stock Lightning Strike MTX (`0–5`), while its projectiles behave and look visually like **Kinetic Bolt** (zig-zag turns `5–11` by level, Fork mods convert to extra zig-zags, secondary projectiles fired on turn).

#### Settings
| Setting | Default | Range | Description |
|---|---:|---|---|
| Bonus Projectiles | `0` | `0–20` | Extra projectiles added on top of Lightning Strike's base `3` projectiles. |
| Bonus Zig-Zags | `0` | `0–20` | Extra Kinetic Bolt turns added on top of gem level (`5/8/11`) and Fork conversions. |
| Projectiles per 20% Quality | `1` | `0–10` | Bonus projectiles per 20% gem quality (linear, rounded down). |
| Arcane Might | `150%` | `0–300%` | Spell Damage inc/red applying to Attack Damage (matches Kinetic Blast; `0%` disables). |

### Leap Slam of Freedom
- Transfigured Leap Slam variant (100% Leap Slam damage/level scaling, levels 1–40, stun on full life, knockback, displacement, stock MTX).
- Usable with **any weapon or unarmed** (`WeaponRestriction_ItemClassesKeys: []`).
- Uses native Leap Slam jump arc with live toggleable jump range (`60` cells standard / `30` cells short Groundbreaking range), adjustable base radius, and Arcane Might.

#### Settings
| Setting | Default | Range | Description |
|---|---:|---|---|
| Jump Range | `60 cells` | `30 / 60 cells` | Native Leap Slam jump distance (`60` standard or `30` short). |
| Base Area Radius | `15` | `10–35` | Base landing impact radius before AoE modifiers (`15` standard, `25` Groundbreaking). |
| Arcane Might | `150%` | `0–300%` | Spell Damage inc/red applying to Attack Damage (matches Kinetic Blast; `0%` disables). |

Changes apply **live** to combat and the character sheet/skill bar and persist in `data/mods/extra-skills.json`. Gem item hover tooltips always show static client `.datc64` default text.

## Commands
- `/extraskills` — View current settings for all skills in this pack.
- `/extraskills reset` — Reset all settings to defaults.
- `/sstricochet [level 1-40] [quality 0-23]` — Grant a Spectral Shield Throw of Ricochet gem.
- `/sstvolley [level 1-40] [quality 0-23]` — Grant a Spectral Shield Throw of Volley gem.
- `/frostlash [level 1-40] [quality 0-23]` — Grant a Frost Lash gem.
- `/strebounding [level 1-40] [quality 0-23]` — Grant a Spectral Throw of Rebounding gem.
- `/kineticblades [level 1-40] [quality 0-23]` — Grant a Kinetic Blades gem.
- `/lskinetic [level 1-40] [quality 0-23]` — Grant a Lightning Strike of Kinetic gem.
- `/leapslamfreedom [level 1-40] [quality 0-23]` — Grant a Leap Slam of Freedom gem.

## Important Note
If you previously installed the standalone **`spectral-shield-throw-ricochet`** mod, uninstall it first before installing **Extra Skills** (both mods define the same skill gem rows).

## Compatibility
- Pure managed IL-only dual-side mod (`rawAccess: false`).
- Supports both stock LocalExile `main` and builds with native terrain-bounce range refresh & hit reset (auto-detected at runtime).
- PoE builds: `3.29.3c`, `3.29.3d`.
- LECE SDK: `>=1.9.0 <2.0.0`.
