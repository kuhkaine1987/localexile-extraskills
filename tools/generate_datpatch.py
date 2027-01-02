from __future__ import annotations

import json
import os
import sqlite3
import struct
from typing import Any, Callable

MOD_ID = "extra-skills"
DEFAULT_DB_PATH = r"H:\LocalExileClone\LocalExile\data\client.db"
REPO_ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT_PATH = os.path.join(
    REPO_ROOT,
    "mods",
    MOD_ID,
    "Client",
    "patches",
    f"{MOD_ID}.datpatch.json",
)


def murmur2(data: bytes, seed: int) -> int:
    m = 0x5BD1E995
    r = 24
    mask = 0xFFFFFFFF
    h = (seed ^ len(data)) & mask
    i = 0
    while i + 4 <= len(data):
        k = struct.unpack_from("<I", data, i)[0]
        k = (k * m) & mask
        k ^= k >> r
        k = (k * m) & mask
        h = (h * m) & mask
        h ^= k
        i += 4
    rem = len(data) - i
    if rem == 3:
        h ^= data[i + 2] << 16
    if rem >= 2:
        h ^= data[i + 1] << 8
    if rem >= 1:
        h ^= data[i]
        h = (h * m) & mask
    h ^= h >> 13
    h = (h * m) & mask
    h ^= h >> 15
    return h


def build_spectral_shield_throw_ricochet(conn: sqlite3.Connection) -> dict[str, Any]:
    stock_hash = murmur2(b"SpectralShieldThrow", 0xC58F1A7B)
    assert stock_hash == 2786997127, f"murmur2 mismatch: {stock_hash}"
    new_hash = murmur2(b"SpectralShieldThrowRicochet", 0xC58F1A7B)
    print(f"[SST of Ricochet] Verified Murmur2 seed 0xC58F1A7B: stock={stock_hash} new={new_hash}")

    gepl_rows = conn.execute(
        "SELECT _row, Level FROM GrantedEffectsPerLevel WHERE GrantedEffect=6274 ORDER BY Level"
    ).fetchall()
    gesspl_rows = conn.execute(
        "SELECT _row, GemLevel FROM GrantedEffectStatSetsPerLevel WHERE StatSet=6282 ORDER BY GemLevel"
    ).fetchall()
    assert [r[1] for r in gepl_rows] == list(range(1, 41)), "GEPL levels mismatch"
    assert [r[1] for r in gesspl_rows] == list(range(1, 41)), "GESSPL levels mismatch"

    sg = conn.execute(
        "SELECT BaseItemTypesKey, GemVariants FROM SkillGems WHERE _row=208"
    ).fetchone()
    assert sg[0] == 1645 and sg[1] == "[366,367,368]", f"SkillGems 208 unexpected: {sg}"

    stat_check = dict(
        conn.execute("SELECT _row, Id FROM Stats WHERE _row IN (501, 7799, 11813, 14506, 21631)").fetchall()
    )
    assert stat_check == {
        501: "base_is_projectile",
        7799: "cannot_pierce",
        11813: "active_skill_additive_spell_damage_modifiers_apply_to_attack_damage_at_%_value",
        14506: "primary_projectile_chains_+",
        21631: "skill_projectiles_cannot_return",
    }, f"Unexpected stat rows: {stat_check}"

    proj_check = dict(
        conn.execute(
            "SELECT _row, Id FROM Projectiles WHERE _row IN (250, 253, 255, 337, 629)"
        ).fetchall()
    )
    assert proj_check == {
        250: "Metadata/Projectiles/ShieldThrow",
        253: "Metadata/Projectiles/BloodwingShieldThrow",
        255: "Metadata/Projectiles/ShieldThrowStygian",
        337: "Metadata/Projectiles/DawnShieldThrow",
        629: "Metadata/Projectiles/ShieldThrowBetrayalGrenn",
    }, f"Unexpected Projectiles rows: {proj_check}"
    assert conn.execute(
        "SELECT Id, Variant FROM ProjectilesArtVariations WHERE _row=0"
    ).fetchone() == ("default_ranged", 0)

    return {
        "allocateDeadStat": [
            {
                "key": "terrain_bounces",
                "semantics": 3,
                "isScalable": True,
                "description": {
                    "variants": [
                        {"condition": "1", "text": "Projectiles Bounce off Terrain 1 time"},
                        {"condition": "2|#", "text": "Projectiles Bounce off Terrain {0} times"},
                    ]
                },
            },
            {
                "key": "ricochet_extra_projectiles_to_chains_bounces",
                "semantics": 4,
                "isScalable": False,
                "description": {
                    "template": "Modifiers to Number of Projectiles instead apply to Chains and Terrain Bounces"
                },
            },
        ],
        "tables": {
            "ActiveSkills": {
                "append": [
                    {
                        "key": "spectral_shield_throw_ricochet",
                        "cloneFromId": "spectral_shield_throw",
                        "fields": {
                            "Id": "spectral_shield_throw_ricochet",
                            "DisplayedName": "Spectral Shield Throw of Ricochet",
                            "Description": (
                                "Throws a spectral copy of your shield as a single projectile which cannot pierce "
                                "or return and deals off-hand damage augmented by the defences of the shield. "
                                "Projectiles bounce off terrain rather than shattering into shards, and modifiers "
                                "to number of projectiles instead add chains and terrain bounces."
                            ),
                            "ActionType": 604,
                            "ActiveSkillTypes": [0, 40, 2, 56, 59, 27, 123],
                            "WeaponRestriction_ItemClassesKeys": [26],
                            "TransfigureBase": 983,
                        },
                    }
                ]
            },
            "GrantedEffectStatSets": {
                "append": [
                    {
                        "key": "SpectralShieldThrowRicochet",
                        "cloneFromId": "SpectralShieldThrow",
                        "fields": {
                            "Id": "SpectralShieldThrowRicochet",
                            "ImplicitStats": [501, 7799, 21631],
                            "ConstantStats": [
                                14506,
                                "$ref:Stats:terrain_bounces",
                                "$ref:Stats:ricochet_extra_projectiles_to_chains_bounces",
                                11813,
                            ],
                            "ConstantStatsValues": [3, 3, 1, 150],
                        },
                    }
                ]
            },
            "GrantedEffects": {
                "append": [
                    {
                        "key": "SpectralShieldThrowRicochet",
                        "cloneFromId": "SpectralShieldThrow",
                        "fields": {
                            "Id": "SpectralShieldThrowRicochet",
                            "HASH32": new_hash,
                            "ActiveSkill": "$ref:ActiveSkills:spectral_shield_throw_ricochet",
                            "StatSet1": "$ref:GrantedEffectStatSets:SpectralShieldThrowRicochet",
                        },
                    }
                ]
            },
            "GrantedEffectQualityStats": {
                "append": [
                    {
                        "key": "SpectralShieldThrowRicochet",
                        "cloneFromRow": 481,
                        "fields": {
                            "GrantedEffectsKey": "$ref:GrantedEffects:SpectralShieldThrowRicochet",
                            "StatsKeys": ["$ref:Stats:terrain_bounces"],
                            "StatsValuesPermille": [100],
                        },
                    }
                ]
            },
            "GrantedEffectsPerLevel": {
                "append": [
                    {
                        "key": f"SpectralShieldThrowRicochet.{lvl}",
                        "cloneFromRow": row,
                        "fields": {
                            "GrantedEffect": "$ref:GrantedEffects:SpectralShieldThrowRicochet",
                        },
                    }
                    for row, lvl in gepl_rows
                ]
            },
            "GrantedEffectStatSetsPerLevel": {
                "append": [
                    {
                        "key": f"SpectralShieldThrowRicochet.{lvl}",
                        "cloneFromRow": row,
                        "fields": {
                            "StatSet": "$ref:GrantedEffectStatSets:SpectralShieldThrowRicochet",
                            "GrantedEffects": ["$ref:GrantedEffects:SpectralShieldThrowRicochet"],
                            "BaseMultiplier": -4000,
                            "DamageEffectiveness": -4000,
                        },
                    }
                    for row, lvl in gesspl_rows
                ]
            },
            "GemEffects": {
                "append": [
                    {
                        "key": "SpectralShieldThrowRicochet",
                        "cloneFromId": "SpectralShieldThrow",
                        "fields": {
                            "Id": "SpectralShieldThrowRicochet",
                            "Name": "Spectral Shield Throw of Ricochet",
                            "GrantedEffect": "$ref:GrantedEffects:SpectralShieldThrowRicochet",
                            "GemTags": [10, 25, 13, 5, 33],
                            "ItemColor": 5,
                        },
                    }
                ]
            },
            "SkillGems": {
                "modify": [
                    {
                        "rowIndex": 208,
                        "arrayOps": {
                            "GemVariants": {
                                "appendItems": ["$ref:GemEffects:SpectralShieldThrowRicochet"]
                            }
                        },
                    }
                ]
            },
            "Projectiles": {
                "append": [
                    {
                        "key": "Metadata/Projectiles/SpectralShieldThrowRicochet",
                        "cloneFromRow": 250,
                        "fields": {
                            "Id": "Metadata/Projectiles/SpectralShieldThrowRicochet",
                        },
                    }
                ]
            },
            "ProjectilesArtVariations": {
                "append": [
                    {
                        "key": "spectral_shield_throw_ricochet.0",
                        "cloneFromRow": 0,
                        "fields": {
                            "Id": "spectral_shield_throw_ricochet",
                            "Variant": 0,
                            "Projectiles": [250],
                            "__col3": 0,
                            "Stat": None,
                        },
                    },
                    {
                        "key": "spectral_shield_throw_ricochet.1",
                        "cloneFromRow": 0,
                        "fields": {
                            "Id": "spectral_shield_throw_ricochet",
                            "Variant": 1,
                            "Projectiles": [253],
                            "__col3": 0,
                            "Stat": None,
                        },
                    },
                    {
                        "key": "spectral_shield_throw_ricochet.2",
                        "cloneFromRow": 0,
                        "fields": {
                            "Id": "spectral_shield_throw_ricochet",
                            "Variant": 2,
                            "Projectiles": [337],
                            "__col3": 0,
                            "Stat": None,
                        },
                    },
                    {
                        "key": "spectral_shield_throw_ricochet.3",
                        "cloneFromRow": 0,
                        "fields": {
                            "Id": "spectral_shield_throw_ricochet",
                            "Variant": 3,
                            "Projectiles": [255],
                            "__col3": 0,
                            "Stat": None,
                        },
                    },
                    {
                        "key": "spectral_shield_throw_ricochet.4",
                        "cloneFromRow": 0,
                        "fields": {
                            "Id": "spectral_shield_throw_ricochet",
                            "Variant": 4,
                            "Projectiles": [629],
                            "__col3": 0,
                            "Stat": None,
                        },
                    },
                ]
            },
        },
        "statFilterOverrides": [
            {
                "skillId": "spectral_shield_throw_ricochet",
                "parent": "Metadata/StatDescriptions/skill_stat_descriptions.txt",
                "descriptions": [
                    {
                        "identifier": "terrain_bounces",
                        "stats": ["$ref:Stats:terrain_bounces"],
                        "description": {
                            "variants": [
                                {"condition": "1", "text": "Projectiles Bounce off Terrain 1 time"},
                                {"condition": "2|#", "text": "Projectiles Bounce off Terrain {0} times"},
                            ]
                        },
                    },
                    {
                        "identifier": "ricochet_extra_projectiles_to_chains_bounces",
                        "stats": ["$ref:Stats:ricochet_extra_projectiles_to_chains_bounces"],
                        "description": {
                            "template": "Modifiers to Number of Projectiles instead apply to Chains and Terrain Bounces"
                        },
                    },
                ],
                "filters": [
                    "$weapon_damage",
                    "$supports_all",
                    "$supports_attack",
                    "$supports_damage",
                    "$supports_projectile",
                    "attack_speed_incr",
                    "primary_projectile_chain_num",
                    "active_skill_proj_speed_final",
                ],
            }
        ],
    }


def build_spectral_shield_throw_volley(conn: sqlite3.Connection) -> dict[str, Any]:
    stock_hash = murmur2(b"SpectralShieldThrow", 0xC58F1A7B)
    assert stock_hash == 2786997127, f"murmur2 mismatch: {stock_hash}"
    new_hash = murmur2(b"SpectralShieldThrowVolley", 0xC58F1A7B)
    print(f"[SST of Volley] Verified Murmur2 seed 0xC58F1A7B: stock={stock_hash} new={new_hash}")

    gepl_rows = conn.execute(
        "SELECT _row, Level FROM GrantedEffectsPerLevel WHERE GrantedEffect=6274 ORDER BY Level"
    ).fetchall()
    gesspl_rows = conn.execute(
        "SELECT _row, GemLevel FROM GrantedEffectStatSetsPerLevel WHERE StatSet=6282 ORDER BY GemLevel"
    ).fetchall()
    assert [r[1] for r in gepl_rows] == list(range(1, 41)), "GEPL levels mismatch"
    assert [r[1] for r in gesspl_rows] == list(range(1, 41)), "GESSPL levels mismatch"

    sg = conn.execute(
        "SELECT BaseItemTypesKey, GemVariants FROM SkillGems WHERE _row=208"
    ).fetchone()
    assert sg[0] == 1645 and sg[1] == "[366,367,368]", f"SkillGems 208 unexpected: {sg}"

    stat_check = dict(
        conn.execute("SELECT _row, Id FROM Stats WHERE _row IN (175, 501, 2858, 11813, 14506)").fetchall()
    )
    assert stat_check == {
        175: "number_of_additional_projectiles",
        501: "base_is_projectile",
        2858: "projectiles_can_shotgun",
        11813: "active_skill_additive_spell_damage_modifiers_apply_to_attack_damage_at_%_value",
        14506: "primary_projectile_chains_+",
    }, f"Unexpected stat rows: {stat_check}"

    proj_check = dict(
        conn.execute(
            "SELECT _row, Id FROM Projectiles WHERE _row IN (250, 253, 255, 337, 629)"
        ).fetchall()
    )
    assert proj_check == {
        250: "Metadata/Projectiles/ShieldThrow",
        253: "Metadata/Projectiles/BloodwingShieldThrow",
        255: "Metadata/Projectiles/ShieldThrowStygian",
        337: "Metadata/Projectiles/DawnShieldThrow",
        629: "Metadata/Projectiles/ShieldThrowBetrayalGrenn",
    }, f"Unexpected Projectiles rows: {proj_check}"

    return {
        "allocateDeadStat": [
            {
                "key": "terrain_bounces",
                "semantics": 3,
                "isScalable": True,
                "description": {
                    "variants": [
                        {"condition": "1", "text": "Projectiles Bounce off Terrain 1 time"},
                        {"condition": "2|#", "text": "Projectiles Bounce off Terrain {0} times"},
                    ]
                },
            },
        ],
        "tables": {
            "ActiveSkills": {
                "append": [
                    {
                        "key": "spectral_shield_throw_volley",
                        "cloneFromId": "spectral_shield_throw",
                        "fields": {
                            "Id": "spectral_shield_throw_volley",
                            "DisplayedName": "Spectral Shield Throw of Volley",
                            "Description": (
                                "Throws multiple spectral copies of your shield which can pierce, fork, chain, "
                                "and return, dealing off-hand damage augmented by the defences of the shield. "
                                "Projectiles bounce off terrain rather than shattering into shards, and "
                                "multiple shields can hit the same enemy."
                            ),
                            "ActionType": 604,
                            "ActiveSkillTypes": [0, 40, 2, 56, 27],
                            "WeaponRestriction_ItemClassesKeys": [26],
                            "TransfigureBase": 983,
                        },
                    }
                ]
            },
            "GrantedEffectStatSets": {
                "append": [
                    {
                        "key": "SpectralShieldThrowVolley",
                        "cloneFromId": "SpectralShieldThrow",
                        "fields": {
                            "Id": "SpectralShieldThrowVolley",
                            "ImplicitStats": [501, 2858],
                            "ConstantStats": [
                                175,
                                14506,
                                "$ref:Stats:terrain_bounces",
                                11813,
                            ],
                            "ConstantStatsValues": [2, 3, 3, 150],
                        },
                    }
                ]
            },
            "GrantedEffects": {
                "append": [
                    {
                        "key": "SpectralShieldThrowVolley",
                        "cloneFromId": "SpectralShieldThrow",
                        "fields": {
                            "Id": "SpectralShieldThrowVolley",
                            "HASH32": new_hash,
                            "ActiveSkill": "$ref:ActiveSkills:spectral_shield_throw_volley",
                            "StatSet1": "$ref:GrantedEffectStatSets:SpectralShieldThrowVolley",
                        },
                    }
                ]
            },
            "GrantedEffectQualityStats": {
                "append": [
                    {
                        "key": "SpectralShieldThrowVolley",
                        "cloneFromRow": 481,
                        "fields": {
                            "GrantedEffectsKey": "$ref:GrantedEffects:SpectralShieldThrowVolley",
                            "StatsKeys": ["$ref:Stats:terrain_bounces"],
                            "StatsValuesPermille": [100],
                        },
                    }
                ]
            },
            "GrantedEffectsPerLevel": {
                "append": [
                    {
                        "key": f"SpectralShieldThrowVolley.{lvl}",
                        "cloneFromRow": row,
                        "fields": {
                            "GrantedEffect": "$ref:GrantedEffects:SpectralShieldThrowVolley",
                        },
                    }
                    for row, lvl in gepl_rows
                ]
            },
            "GrantedEffectStatSetsPerLevel": {
                "append": [
                    {
                        "key": f"SpectralShieldThrowVolley.{lvl}",
                        "cloneFromRow": row,
                        "fields": {
                            "StatSet": "$ref:GrantedEffectStatSets:SpectralShieldThrowVolley",
                            "GrantedEffects": ["$ref:GrantedEffects:SpectralShieldThrowVolley"],
                            "BaseMultiplier": -4000,
                            "DamageEffectiveness": -4000,
                        },
                    }
                    for row, lvl in gesspl_rows
                ]
            },
            "GemEffects": {
                "append": [
                    {
                        "key": "SpectralShieldThrowVolley",
                        "cloneFromId": "SpectralShieldThrow",
                        "fields": {
                            "Id": "SpectralShieldThrowVolley",
                            "Name": "Spectral Shield Throw of Volley",
                            "GrantedEffect": "$ref:GrantedEffects:SpectralShieldThrowVolley",
                            "GemTags": [10, 25, 13, 5, 33],
                            "ItemColor": 5,
                        },
                    }
                ]
            },
            "SkillGems": {
                "modify": [
                    {
                        "rowIndex": 208,
                        "arrayOps": {
                            "GemVariants": {
                                "appendItems": ["$ref:GemEffects:SpectralShieldThrowVolley"]
                            }
                        },
                    }
                ]
            },
            "Projectiles": {
                "append": [
                    {
                        "key": "Metadata/Projectiles/SpectralShieldThrowVolley",
                        "cloneFromRow": 250,
                        "fields": {
                            "Id": "Metadata/Projectiles/SpectralShieldThrowVolley",
                        },
                    }
                ]
            },
            "ProjectilesArtVariations": {
                "append": [
                    {
                        "key": "spectral_shield_throw_volley.0",
                        "cloneFromRow": 0,
                        "fields": {
                            "Id": "spectral_shield_throw_volley",
                            "Variant": 0,
                            "Projectiles": [250],
                            "__col3": 0,
                            "Stat": None,
                        },
                    },
                    {
                        "key": "spectral_shield_throw_volley.1",
                        "cloneFromRow": 0,
                        "fields": {
                            "Id": "spectral_shield_throw_volley",
                            "Variant": 1,
                            "Projectiles": [253],
                            "__col3": 0,
                            "Stat": None,
                        },
                    },
                    {
                        "key": "spectral_shield_throw_volley.2",
                        "cloneFromRow": 0,
                        "fields": {
                            "Id": "spectral_shield_throw_volley",
                            "Variant": 2,
                            "Projectiles": [337],
                            "__col3": 0,
                            "Stat": None,
                        },
                    },
                    {
                        "key": "spectral_shield_throw_volley.3",
                        "cloneFromRow": 0,
                        "fields": {
                            "Id": "spectral_shield_throw_volley",
                            "Variant": 3,
                            "Projectiles": [255],
                            "__col3": 0,
                            "Stat": None,
                        },
                    },
                    {
                        "key": "spectral_shield_throw_volley.4",
                        "cloneFromRow": 0,
                        "fields": {
                            "Id": "spectral_shield_throw_volley",
                            "Variant": 4,
                            "Projectiles": [629],
                            "__col3": 0,
                            "Stat": None,
                        },
                    },
                ]
            },
        },
        "statFilterOverrides": [
            {
                "skillId": "spectral_shield_throw_volley",
                "parent": "Metadata/StatDescriptions/skill_stat_descriptions.txt",
                "descriptions": [
                    {
                        "identifier": "terrain_bounces",
                        "stats": ["$ref:Stats:terrain_bounces"],
                        "description": {
                            "variants": [
                                {"condition": "1", "text": "Projectiles Bounce off Terrain 1 time"},
                                {"condition": "2|#", "text": "Projectiles Bounce off Terrain {0} times"},
                            ]
                        },
                    },
                ],
                "filters": [
                    "$weapon_damage",
                    "$supports_all",
                    "$supports_attack",
                    "$supports_damage",
                    "$supports_projectile",
                    "attack_speed_incr",
                    "additional_projectiles_num",
                    "primary_projectile_chain_num",
                    "active_skill_proj_speed_final",
                ],
            }
        ],
    }


def build_frost_lash(conn: sqlite3.Connection) -> dict[str, Any]:
    stock_hash = murmur2(b"CobraLash", 0xC58F1A7B)
    assert stock_hash == 1344380300, f"CobraLash murmur2 mismatch: {stock_hash}"
    new_hash = murmur2(b"FrostLash", 0xC58F1A7B)
    print(f"[Frost Lash] Verified Murmur2 seed 0xC58F1A7B: stock={stock_hash} new={new_hash}")

    gepl_rows = conn.execute(
        "SELECT _row, Level FROM GrantedEffectsPerLevel WHERE GrantedEffect=10792 ORDER BY Level"
    ).fetchall()
    gesspl_rows = conn.execute(
        "SELECT _row, GemLevel FROM GrantedEffectStatSetsPerLevel WHERE StatSet=10753 ORDER BY GemLevel"
    ).fetchall()
    assert [r[1] for r in gepl_rows] == list(range(1, 41)), "CobraLash GEPL levels mismatch"
    assert [r[1] for r in gesspl_rows] == list(range(1, 41)), "CobraLash GESSPL levels mismatch"

    sg = conn.execute(
        "SELECT BaseItemTypesKey, GemVariants FROM SkillGems WHERE _row=282"
    ).fetchone()
    assert sg == (1925, "[495,496,497]"), f"SkillGems 282 unexpected: {sg}"

    stat_check = dict(
        conn.execute(
            "SELECT _row, Id FROM Stats WHERE _row IN (174, 457, 501, 1106, 3267, 6949, 9756, 11813, 19809)"
        ).fetchall()
    )
    assert stat_check == {
        174: "number_of_chains",
        457: "base_chance_to_freeze_%",
        501: "base_is_projectile",
        1106: "skill_physical_damage_%_to_convert_to_cold",
        3267: "projectile_speed_variation_+%",
        6949: "projectile_angle_variance",
        9756: "console_skill_dont_chase",
        11813: "active_skill_additive_spell_damage_modifiers_apply_to_attack_damage_at_%_value",
        19809: "cobra_lash_hit_and_ailment_damage_+%_final_for_each_remaining_chain",
    }, f"Unexpected stat rows: {stat_check}"

    proj_check = dict(
        conn.execute("SELECT _row, Id FROM Projectiles WHERE _row IN (148, 867)").fetchall()
    )
    assert proj_check == {
        148: "Metadata/Projectiles/FrostBladesProjectileStygian",
        867: "Metadata/Projectiles/IceStrikeProjectileNew",
    }, f"Unexpected Projectiles rows: {proj_check}"

    sav_check = conn.execute("SELECT _row, Id FROM SkillArtVariations WHERE _row=176").fetchone()
    assert sav_check == (176, "cobra_lash"), f"Unexpected SkillArtVariations[176]: {sav_check}"
    pav_check = conn.execute("SELECT _row, Id FROM ProjectilesArtVariations WHERE _row=231").fetchone()
    assert pav_check == (231, "cobra_lash_projectile_default"), f"Unexpected ProjectilesArtVariations[231]: {pav_check}"
    mep_check = conn.execute("SELECT _row, Id, EPKFile FROM MiscEffectPacks WHERE _row=39").fetchone()
    assert mep_check == (39, "CobraLashCrit", "Metadata/Effects/Spells/cobra_lash/enemy_crit_hit.epk"), f"Unexpected MiscEffectPacks[39]: {mep_check}"
    mepav_check = conn.execute("SELECT _row, Id, EffectPack, __col2 FROM MiscEffectPacksArtVariations WHERE _row=204").fetchone()
    assert mepav_check == (204, "cobra_lash_crit", "[39]", 0), f"Unexpected MiscEffectPacksArtVariations[204]: {mepav_check}"

    return {
        "allocateDeadStat": [],
        "tables": {
            "ActiveSkills": {
                "append": [
                    {
                        "key": "frost_lash",
                        "cloneFromId": "cobra_lash",
                        "fields": {
                            "Id": "frost_lash",
                            "DisplayedName": "Frost Lash",
                            "Description": (
                                "Fires a freezing blade projectile based on your weapon that will chain "
                                "between enemies. Converts 60% of Physical Damage to Cold Damage and has a "
                                "chance to Freeze. Requires a Melee Weapon."
                            ),
                            "ActionType": 51,
                            "ActiveSkillTypes": [0, 40, 2, 56, 6, 31, 29],
                            "WeaponRestriction_ItemClassesKeys": [
                                6, 7, 9, 10, 11, 12, 32, 14, 15, 16, 17, 57, 56
                            ],
                            "TransfigureBase": 624,
                        },
                    }
                ]
            },
            "GrantedEffectStatSets": {
                "append": [
                    {
                        "key": "FrostLash",
                        "cloneFromId": "CobraLash",
                        "fields": {
                            "Id": "FrostLash",
                            "ImplicitStats": [501, 9756],
                            "ConstantStats": [1106, 3267, 6949, 457, 19809, 11813],
                            "ConstantStatsValues": [60, 15, 8, 40, 8, 150],
                        },
                    }
                ]
            },
            "GrantedEffects": {
                "append": [
                    {
                        "key": "FrostLash",
                        "cloneFromId": "CobraLash",
                        "fields": {
                            "Id": "FrostLash",
                            "HASH32": new_hash,
                            "ActiveSkill": "$ref:ActiveSkills:frost_lash",
                            "StatSet1": "$ref:GrantedEffectStatSets:FrostLash",
                        },
                    }
                ]
            },
            "GrantedEffectQualityStats": {
                "append": [
                    {
                        "key": "FrostLash",
                        "cloneFromRow": 659,
                        "fields": {
                            "GrantedEffectsKey": "$ref:GrantedEffects:FrostLash",
                            "StatsKeys": [174],
                            "StatsValuesPermille": [100],
                        },
                    }
                ]
            },
            "GrantedEffectsPerLevel": {
                "append": [
                    {
                        "key": f"FrostLash.{lvl}",
                        "cloneFromRow": row,
                        "fields": {
                            "GrantedEffect": "$ref:GrantedEffects:FrostLash",
                        },
                    }
                    for row, lvl in gepl_rows
                ]
            },
            "GrantedEffectStatSetsPerLevel": {
                "append": [
                    {
                        "key": f"FrostLash.{lvl}",
                        "cloneFromRow": row,
                        "fields": {
                            "StatSet": "$ref:GrantedEffectStatSets:FrostLash",
                            "GrantedEffects": ["$ref:GrantedEffects:FrostLash"],
                        },
                    }
                    for row, lvl in gesspl_rows
                ]
            },
            "GemEffects": {
                "append": [
                    {
                        "key": "FrostLash",
                        "cloneFromId": "CobraLash",
                        "fields": {
                            "Id": "FrostLash",
                            "Name": "Frost Lash",
                            "GrantedEffect": "$ref:GrantedEffects:FrostLash",
                            "GemTags": [10, 25, 13, 5, 1],
                            "ItemColor": 5,
                        },
                    }
                ]
            },
            "SkillGems": {
                "modify": [
                    {
                        "rowIndex": 282,
                        "arrayOps": {
                            "GemVariants": {
                                "appendItems": ["$ref:GemEffects:FrostLash"]
                            }
                        },
                    }
                ]
            },
            "Projectiles": {
                "append": [
                    {
                        "key": "Metadata/Projectiles/FrostLash",
                        "cloneFromRow": 867,
                        "fields": {
                            "Id": "Metadata/Projectiles/FrostLash",
                        },
                    }
                ]
            },
            "ProjectilesArtVariations": {
                "append": [
                    {
                        "key": "frost_lash_projectile.0",
                        "cloneFromRow": 231,
                        "fields": {
                            "Id": "frost_lash_projectile",
                            "Variant": 0,
                            "Projectiles": [867],
                            "__col3": 3,
                            "Stat": None,
                        },
                    },
                    {
                        "key": "frost_lash_projectile.1",
                        "cloneFromRow": 231,
                        "fields": {
                            "Id": "frost_lash_projectile",
                            "Variant": 1,
                            "Projectiles": [148],
                            "__col3": 3,
                            "Stat": None,
                        },
                    },
                ]
            },
            "MiscEffectPacks": {
                "append": [
                    {
                        "key": "ExtraSkillsNoEffect",
                        "cloneFromRow": 39,
                        "fields": {
                            "Id": "ExtraSkillsNoEffect",
                            "EPKFile": "Metadata/Effects/StatusAilments/NoEffect.epk",
                            "__col2": 50,
                        },
                    }
                ]
            },
            "MiscEffectPacksArtVariations": {
                "append": [
                    {
                        "key": f"frost_lash_crit.{variant}",
                        "cloneFromRow": 204,
                        "fields": {
                            "Id": "frost_lash_crit",
                            "EffectPack": ["$ref:MiscEffectPacks:ExtraSkillsNoEffect"],
                            "Variant": variant,
                        },
                    }
                    for variant in [0, 1]
                ]
            },
            "SkillArtVariations": {
                "append": [
                    {
                        "key": "frost_lash",
                        "cloneFromRow": 176,
                        "fields": {
                            "Id": "frost_lash",
                            "EffectPacksArt": ["$ref:MiscEffectPacksArtVariations:frost_lash_crit.0"],
                            "Variants": ["Default", "Stygian"],
                            "ProjectileArt": [
                                "$ref:ProjectilesArtVariations:frost_lash_projectile.0",
                                "$ref:ProjectilesArtVariations:frost_lash_projectile.0",
                            ],
                            "Stat": 348,
                            "ActiveSkill": ["$ref:ActiveSkills:frost_lash"],
                        },
                    }
                ]
            },
        },
        "statFilterOverrides": [
            {
                "skillId": "frost_lash",
                "parent": "Metadata/StatDescriptions/skill_stat_descriptions.txt",
                "descriptions": [],
                "filters": [
                    "$weapon_damage",
                    "$supports_all",
                    "$supports_attack",
                    "$supports_damage",
                    "$supports_projectile",
                    "attack_speed_incr",
                    "active_skill_proj_speed_final",
                ],
            }
        ],
    }


def build_spectral_throw_rebounding(conn: sqlite3.Connection) -> dict[str, Any]:
    stock_hash = murmur2(b"SpectralThrow", 0xC58F1A7B)
    assert stock_hash == 1084738078, f"SpectralThrow murmur2 mismatch: {stock_hash}"
    new_hash = murmur2(b"SpectralThrowRebounding", 0xC58F1A7B)
    print(f"[ST of Rebounding] Verified Murmur2 seed 0xC58F1A7B: stock={stock_hash} new={new_hash}")

    gepl_rows = conn.execute(
        "SELECT _row, Level FROM GrantedEffectsPerLevel WHERE GrantedEffect=2860 ORDER BY Level"
    ).fetchall()
    gesspl_rows = conn.execute(
        "SELECT _row, GemLevel FROM GrantedEffectStatSetsPerLevel WHERE StatSet=2869 ORDER BY GemLevel"
    ).fetchall()
    assert [r[1] for r in gepl_rows] == list(range(1, 41)), "SpectralThrow GEPL levels mismatch"
    assert [r[1] for r in gesspl_rows] == list(range(1, 41)), "SpectralThrow GESSPL levels mismatch"

    sg = conn.execute(
        "SELECT BaseItemTypesKey, GemVariants FROM SkillGems WHERE _row=209"
    ).fetchone()
    assert sg == (1829, "[369,370,371]"), f"SkillGems 209 unexpected: {sg}"

    stat_check = dict(
        conn.execute("SELECT _row, Id FROM Stats WHERE _row IN (175, 501, 2858, 11813, 14506)").fetchall()
    )
    assert stat_check == {
        175: "number_of_additional_projectiles",
        501: "base_is_projectile",
        2858: "projectiles_can_shotgun",
        11813: "active_skill_additive_spell_damage_modifiers_apply_to_attack_damage_at_%_value",
        14506: "primary_projectile_chains_+",
    }, f"Unexpected stat rows: {stat_check}"

    proj_check = dict(
        conn.execute(
            "SELECT _row, Id FROM Projectiles WHERE _row IN (94, 99, 100, 101, 102, 226, 382, 433, 749)"
        ).fetchall()
    )
    assert proj_check == {
        94: "Metadata/Projectiles/ThrownWeapon",
        99: "Metadata/Projectiles/SpectralThrowEbonyMTXNew",
        100: "Metadata/Projectiles/SpectralThrowGold",
        101: "Metadata/Projectiles/SpectralThrowEbony",
        102: "Metadata/Projectiles/SpectralThrowBoomerang",
        226: "Metadata/Projectiles/StormflayLightningSlash",
        382: "Metadata/Projectiles/TripleBladeThrownWeapon",
        433: "Metadata/Projectiles/KitavaThrownWeaponMtx",
        749: "Metadata/Projectiles/CobraLash",
    }, f"Unexpected Projectiles rows: {proj_check}"

    sav_check = conn.execute("SELECT _row, Id FROM SkillArtVariations WHERE _row=176").fetchone()
    assert sav_check == (176, "cobra_lash"), f"Unexpected SkillArtVariations[176]: {sav_check}"
    pav_check = conn.execute("SELECT _row, Id FROM ProjectilesArtVariations WHERE _row=231").fetchone()
    assert pav_check == (231, "cobra_lash_projectile_default"), f"Unexpected ProjectilesArtVariations[231]: {pav_check}"
    mep_check = conn.execute("SELECT _row, Id, EPKFile FROM MiscEffectPacks WHERE _row=39").fetchone()
    assert mep_check == (39, "CobraLashCrit", "Metadata/Effects/Spells/cobra_lash/enemy_crit_hit.epk"), f"Unexpected MiscEffectPacks[39]: {mep_check}"
    mepav_check = conn.execute("SELECT _row, Id, EffectPack, __col2 FROM MiscEffectPacksArtVariations WHERE _row=204").fetchone()
    assert mepav_check == (204, "cobra_lash_crit", "[39]", 0), f"Unexpected MiscEffectPacksArtVariations[204]: {mepav_check}"

    return {
        "allocateDeadStat": [
            {
                "key": "terrain_bounces",
                "semantics": 3,
                "isScalable": True,
                "description": {
                    "variants": [
                        {"condition": "1", "text": "Projectiles Bounce off Terrain 1 time"},
                        {"condition": "2|#", "text": "Projectiles Bounce off Terrain {0} times"},
                    ]
                },
            },
        ],
        "tables": {
            "ActiveSkills": {
                "append": [
                    {
                        "key": "spectral_throw_rebounding",
                        "cloneFromId": "spectral_throw",
                        "fields": {
                            "Id": "spectral_throw_rebounding",
                            "DisplayedName": "Spectral Throw of Rebounding",
                            "Description": (
                                "Throws multiple spectral copies of your melee weapon which can pierce, fork, "
                                "chain, and return. Projectiles bounce off terrain, and multiple projectiles "
                                "from the same attack can hit the same enemy."
                            ),
                            "ActionType": 51,
                            "ActiveSkillTypes": [0, 40, 2, 56],
                            "WeaponRestriction_ItemClassesKeys": [
                                6, 7, 9, 10, 11, 12, 32, 14, 15, 16, 17, 57, 56
                            ],
                            "TransfigureBase": 367,
                        },
                    }
                ]
            },
            "GrantedEffectStatSets": {
                "append": [
                    {
                        "key": "SpectralThrowRebounding",
                        "cloneFromId": "SpectralThrow",
                        "fields": {
                            "Id": "SpectralThrowRebounding",
                            "ImplicitStats": [501, 2858],
                            "ConstantStats": [
                                175,
                                14506,
                                "$ref:Stats:terrain_bounces",
                                11813,
                            ],
                            "ConstantStatsValues": [2, 3, 3, 150],
                        },
                    }
                ]
            },
            "GrantedEffects": {
                "append": [
                    {
                        "key": "SpectralThrowRebounding",
                        "cloneFromId": "SpectralThrow",
                        "fields": {
                            "Id": "SpectralThrowRebounding",
                            "HASH32": new_hash,
                            "ActiveSkill": "$ref:ActiveSkills:spectral_throw_rebounding",
                            "StatSet1": "$ref:GrantedEffectStatSets:SpectralThrowRebounding",
                        },
                    }
                ]
            },
            "GrantedEffectQualityStats": {
                "append": [
                    {
                        "key": "SpectralThrowRebounding",
                        "cloneFromRow": 287,
                        "fields": {
                            "GrantedEffectsKey": "$ref:GrantedEffects:SpectralThrowRebounding",
                            "StatsKeys": ["$ref:Stats:terrain_bounces"],
                            "StatsValuesPermille": [100],
                        },
                    }
                ]
            },
            "GrantedEffectsPerLevel": {
                "append": [
                    {
                        "key": f"SpectralThrowRebounding.{lvl}",
                        "cloneFromRow": row,
                        "fields": {
                            "GrantedEffect": "$ref:GrantedEffects:SpectralThrowRebounding",
                        },
                    }
                    for row, lvl in gepl_rows
                ]
            },
            "GrantedEffectStatSetsPerLevel": {
                "append": [
                    {
                        "key": f"SpectralThrowRebounding.{lvl}",
                        "cloneFromRow": row,
                        "fields": {
                            "StatSet": "$ref:GrantedEffectStatSets:SpectralThrowRebounding",
                            "GrantedEffects": ["$ref:GrantedEffects:SpectralThrowRebounding"],
                        },
                    }
                    for row, lvl in gesspl_rows
                ]
            },
            "GemEffects": {
                "append": [
                    {
                        "key": "SpectralThrowRebounding",
                        "cloneFromId": "SpectralThrow",
                        "fields": {
                            "Id": "SpectralThrowRebounding",
                            "Name": "Spectral Throw of Rebounding",
                            "GrantedEffect": "$ref:GrantedEffects:SpectralThrowRebounding",
                            "GemTags": [10, 25, 13, 5],
                            "ItemColor": 5,
                        },
                    }
                ]
            },
            "SkillGems": {
                "modify": [
                    {
                        "rowIndex": 209,
                        "arrayOps": {
                            "GemVariants": {
                                "appendItems": ["$ref:GemEffects:SpectralThrowRebounding"]
                            }
                        },
                    }
                ]
            },
            "Projectiles": {
                "append": [
                    {
                        "key": "Metadata/Projectiles/SpectralThrowRebounding",
                        "cloneFromRow": 102,
                        "fields": {
                            "Id": "Metadata/Projectiles/SpectralThrowRebounding",
                            "ProjectileSpeed": 1500,
                        },
                    },
                    {
                        "key": "Metadata/Projectiles/SpectralThrowReboundingClientDummy",
                        "cloneFromRow": 749,
                        "fields": {
                            "Id": "Metadata/Projectiles/SpectralThrowReboundingClientDummy",
                            "AOFiles": ["Metadata/Effects/InvisibleEffect.ao"],
                            "LoopAnimationIds": [],
                            "ImpactAnimationIds": [],
                            "__col10": 5,
                            "MiscAnimated": None,
                            "ProjectileSpeed": 1500,
                            "CollisionRadius": 2,
                        },
                    },
                ]
            },
            "ProjectilesArtVariations": {
                "append": [
                    {
                        "key": f"spectral_throw_rebounding_projectile.{variant}",
                        "cloneFromRow": 231,
                        "fields": {
                            "Id": "spectral_throw_rebounding_projectile",
                            "Variant": variant,
                            "Projectiles": [
                                "$ref:Projectiles:Metadata/Projectiles/SpectralThrowReboundingClientDummy"
                            ],
                            "__col3": 3,
                            "Stat": None,
                        },
                    }
                    for variant in [0, 1, 2, 3, 9, 12, 15]
                ]
            },
            "MiscEffectPacks": {
                "append": [
                    {
                        "key": "ExtraSkillsNoEffect",
                        "cloneFromRow": 39,
                        "fields": {
                            "Id": "ExtraSkillsNoEffect",
                            "EPKFile": "Metadata/Effects/StatusAilments/NoEffect.epk",
                            "__col2": 50,
                        },
                    }
                ]
            },
            "MiscEffectPacksArtVariations": {
                "append": [
                    {
                        "key": f"spectral_throw_rebounding_crit.{variant}",
                        "cloneFromRow": 204,
                        "fields": {
                            "Id": "spectral_throw_rebounding_crit",
                            "EffectPack": ["$ref:MiscEffectPacks:ExtraSkillsNoEffect"],
                            "Variant": variant,
                        },
                    }
                    for variant in [0, 1, 2, 3, 9, 12, 15]
                ]
            },
            "SkillArtVariations": {
                "append": [
                    {
                        "key": "spectral_throw_rebounding",
                        "cloneFromRow": 176,
                        "fields": {
                            "Id": "spectral_throw_rebounding",
                            "EffectPacksArt": [
                                "$ref:MiscEffectPacksArtVariations:spectral_throw_rebounding_crit.0"
                            ],
                            "Variants": [
                                "Default",
                                "Golden",
                                "EbonyOld",
                                "Seraph",
                                "V4",
                                "V5",
                                "V6",
                                "V7",
                                "V8",
                                "Reaper",
                                "V10",
                                "V11",
                                "TripleBlade",
                                "V13",
                                "V14",
                                "Demonic",
                            ],
                            "ProjectileArt": [
                                "$ref:ProjectilesArtVariations:spectral_throw_rebounding_projectile.0",
                                "$ref:ProjectilesArtVariations:spectral_throw_rebounding_projectile.0",
                            ],
                            "Stat": 348,
                            "ActiveSkill": ["$ref:ActiveSkills:spectral_throw_rebounding"],
                        },
                    }
                ]
            },
        },
        "statFilterOverrides": [
            {
                "skillId": "spectral_throw_rebounding",
                "parent": "Metadata/StatDescriptions/skill_stat_descriptions.txt",
                "descriptions": [
                    {
                        "identifier": "terrain_bounces",
                        "stats": ["$ref:Stats:terrain_bounces"],
                        "description": {
                            "variants": [
                                {"condition": "1", "text": "Projectiles Bounce off Terrain 1 time"},
                                {"condition": "2|#", "text": "Projectiles Bounce off Terrain {0} times"},
                            ]
                        },
                    },
                ],
                "filters": [
                    "$weapon_damage",
                    "$supports_all",
                    "$supports_attack",
                    "$supports_damage",
                    "$supports_projectile",
                    "attack_speed_incr",
                    "additional_projectiles_num",
                    "primary_projectile_chain_num",
                    "active_skill_proj_speed_final",
                ],
            }
        ],
    }


def build_kinetic_blades(conn: sqlite3.Connection) -> dict[str, Any]:
    stock_bit_hash = murmur2(b"Metadata/Items/Gems/SkillGemKineticBlast", 0)
    assert stock_bit_hash == 391040268, f"SkillGemKineticBlast BIT hash mismatch: {stock_bit_hash}"
    new_bit_hash = murmur2(b"Metadata/Items/Gems/SkillGemKineticBlades", 0)
    stock_ge_hash = murmur2(b"KineticBlastAltX", 0xC58F1A7B)
    assert stock_ge_hash == 3987899602, f"KineticBlastAltX GE hash mismatch: {stock_ge_hash}"
    new_ge_hash = murmur2(b"KineticBlades", 0xC58F1A7B)
    print(f"[Kinetic Blades] Verified hashes: bit={new_bit_hash} ge={new_ge_hash}")

    gepl_rows = conn.execute(
        "SELECT _row, Level FROM GrantedEffectsPerLevel WHERE GrantedEffect=4604 ORDER BY Level"
    ).fetchall()
    gesspl_rows = conn.execute(
        "SELECT _row, GemLevel FROM GrantedEffectStatSetsPerLevel WHERE StatSet=4613 ORDER BY GemLevel"
    ).fetchall()
    assert [r[1] for r in gepl_rows] == list(range(1, 41)), "KineticBlastAltX GEPL levels mismatch"
    assert [r[1] for r in gesspl_rows] == list(range(1, 41)), "KineticBlastAltX GESSPL levels mismatch"

    bit_check = conn.execute("SELECT _row, Id FROM BaseItemTypes WHERE _row=1911").fetchone()
    assert bit_check == (1911, "Metadata/Items/Gems/SkillGemKineticBlast"), f"Unexpected BaseItemTypes[1911]: {bit_check}"
    ivi_check = conn.execute("SELECT _row, Id FROM ItemVisualIdentity WHERE _row=9688").fetchone()
    assert ivi_check == (9688, "SkillGemArcaneBurst"), f"Unexpected ItemVisualIdentity[9688]: {ivi_check}"
    sg_check = conn.execute("SELECT _row, BaseItemTypesKey FROM SkillGems WHERE _row=259").fetchone()
    assert sg_check == (259, 1911), f"Unexpected SkillGems[259]: {sg_check}"

    stat_check = dict(
        conn.execute(
            "SELECT _row, Id FROM Stats WHERE _row IN (501, 2557, 11813, 18548, 18550, 18551, 19638, 19846, 20458)"
        ).fetchall()
    )
    assert stat_check == {
        501: "base_is_projectile",
        2557: "cluster_burst_spawn_amount",
        11813: "active_skill_additive_spell_damage_modifiers_apply_to_attack_damage_at_%_value",
        18548: "active_skill_base_area_of_effect_radius",
        18550: "active_skill_area_of_effect_description_mode",
        18551: "active_skill_base_secondary_area_of_effect_radius",
        19638: "quality_display_spell_damage_to_attack_damage_is_gem",
        19846: "quality_display_active_skill_area_damage_is_gem",
        20458: "added_physical_damage_to_attacks_equal_to_%_maximum_mana",
    }, f"Unexpected stat rows: {stat_check}"

    proj_check = dict(
        conn.execute("SELECT _row, Id FROM Projectiles WHERE _row IN (62, 749)").fetchall()
    )
    assert proj_check == {
        62: "Metadata/Projectiles/WandProjectile",
        749: "Metadata/Projectiles/CobraLash",
    }, f"Unexpected Projectiles rows: {proj_check}"

    sav_check = conn.execute("SELECT _row, Id FROM SkillArtVariations WHERE _row=176").fetchone()
    assert sav_check == (176, "cobra_lash"), f"Unexpected SkillArtVariations[176]: {sav_check}"
    pav_check = conn.execute("SELECT _row, Id FROM ProjectilesArtVariations WHERE _row=231").fetchone()
    assert pav_check == (231, "cobra_lash_projectile_default"), f"Unexpected ProjectilesArtVariations[231]: {pav_check}"
    mep_check = conn.execute("SELECT _row, Id, EPKFile FROM MiscEffectPacks WHERE _row=39").fetchone()
    assert mep_check == (39, "CobraLashCrit", "Metadata/Effects/Spells/cobra_lash/enemy_crit_hit.epk"), f"Unexpected MiscEffectPacks[39]: {mep_check}"
    mepav_check = conn.execute("SELECT _row, Id, EffectPack, __col2 FROM MiscEffectPacksArtVariations WHERE _row=204").fetchone()
    assert mepav_check == (204, "cobra_lash_crit", "[39]", 0), f"Unexpected MiscEffectPacksArtVariations[204]: {mepav_check}"

    return {
        "allocateDeadStat": [],
        "tables": {
            "ItemVisualIdentity": {
                "append": [
                    {
                        "key": "SkillGemKineticBlades",
                        "cloneFromRow": 9688,
                        "fields": {
                            "Id": "SkillGemKineticBlades",
                            "DDSFile": "Art/2DItems/Gems/Mods/extra-skills/KineticBlades.dds",
                            "Composition": 0,
                        },
                    }
                ]
            },
            "BaseItemTypes": {
                "append": [
                    {
                        "key": "SkillGemKineticBlades",
                        "cloneFromRow": 1911,
                        "fields": {
                            "Id": "Metadata/Items/Gems/SkillGemKineticBlades",
                            "Name": "Kinetic Blades",
                            "ItemVisualIdentity": "$ref:ItemVisualIdentity:SkillGemKineticBlades",
                            "HASH32": new_bit_hash,
                        },
                    }
                ]
            },
            "ActiveSkills": {
                "append": [
                    {
                        "key": "kinetic_blades",
                        "cloneFromId": "kinetic_blast_alt_x",
                        "fields": {
                            "Id": "kinetic_blades",
                            "DisplayedName": "Kinetic Blades",
                            "Description": (
                                "Fires a projectile from a Sword or Dagger that causes a series of area "
                                "explosions in a secondary radius around its point of impact, each damaging enemies."
                            ),
                            "ActionType": 51,
                            "Icon_DDSFile": "Art/2DArt/SkillIcons/Mods/extra-skills/kinetic_blades.dds",
                            "ActiveSkillTypes": [0, 40, 2, 56, 7, 13, 15, 14, 27],
                            "WeaponRestriction_ItemClassesKeys": [7, 9, 10, 15, 56],
                            "TransfigureBase": None,
                            "GrantedEffect": "KineticBlades",
                        },
                    }
                ]
            },
            "GrantedEffectStatSets": {
                "append": [
                    {
                        "key": "KineticBlades",
                        "cloneFromId": "KineticBlastAltX",
                        "fields": {
                            "Id": "KineticBlades",
                            "ImplicitStats": [501, 19846, 19638],
                            "ConstantStats": [18548, 18551, 18550, 11813, 2557],
                            "ConstantStatsValues": [19, 28, 1, 150, 3],
                        },
                    }
                ]
            },
            "GrantedEffects": {
                "append": [
                    {
                        "key": "KineticBlades",
                        "cloneFromId": "KineticBlastAltX",
                        "fields": {
                            "Id": "KineticBlades",
                            "HASH32": new_ge_hash,
                            "ActiveSkill": "$ref:ActiveSkills:kinetic_blades",
                            "StatSet1": "$ref:GrantedEffectStatSets:KineticBlades",
                        },
                    }
                ]
            },
            "GrantedEffectQualityStats": {
                "append": [
                    {
                        "key": "KineticBlades",
                        "cloneFromRow": 347,
                        "fields": {
                            "GrantedEffectsKey": "$ref:GrantedEffects:KineticBlades",
                            "StatsKeys": [2557],
                            "StatsValuesPermille": [50],
                        },
                    }
                ]
            },
            "GrantedEffectsPerLevel": {
                "append": [
                    {
                        "key": f"KineticBlades.{lvl}",
                        "cloneFromRow": row,
                        "fields": {
                            "GrantedEffect": "$ref:GrantedEffects:KineticBlades",
                        },
                    }
                    for row, lvl in gepl_rows
                ]
            },
            "GrantedEffectStatSetsPerLevel": {
                "append": [
                    {
                        "key": f"KineticBlades.{lvl}",
                        "cloneFromRow": row,
                        "fields": {
                            "StatSet": "$ref:GrantedEffectStatSets:KineticBlades",
                            "GrantedEffects": ["$ref:GrantedEffects:KineticBlades"],
                        },
                    }
                    for row, lvl in gesspl_rows
                ]
            },
            "GemEffects": {
                "append": [
                    {
                        "key": "KineticBlades",
                        "cloneFromId": "KineticBlastAltX",
                        "fields": {
                            "Id": "KineticBlades",
                            "Name": "Kinetic Blades",
                            "GrantedEffect": "$ref:GrantedEffects:KineticBlades",
                            "GemTags": [11, 25, 13, 5, 14, 33],
                            "ItemColor": 5,
                        },
                    }
                ]
            },
            "SkillGems": {
                "append": [
                    {
                        "key": "SkillGemKineticBlades",
                        "cloneFromRow": 259,
                        "fields": {
                            "BaseItemTypesKey": "$ref:BaseItemTypes:SkillGemKineticBlades",
                            "GemVariants": ["$ref:GemEffects:KineticBlades"],
                            "MtxSlotTypes": [],
                        },
                    }
                ]
            },
            "Projectiles": {
                "append": [
                    {
                        "key": "Metadata/Projectiles/KineticBlades",
                        "cloneFromRow": 62,
                        "fields": {
                            "Id": "Metadata/Projectiles/KineticBlades",
                        },
                    },
                    {
                        "key": "Metadata/Projectiles/KineticBladesClientDummy",
                        "cloneFromRow": 749,
                        "fields": {
                            "Id": "Metadata/Projectiles/KineticBladesClientDummy",
                            "AOFiles": ["Metadata/Effects/InvisibleEffect.ao"],
                            "LoopAnimationIds": [],
                            "ImpactAnimationIds": [],
                            "__col10": 5,
                            "MiscAnimated": None,
                            "ProjectileSpeed": 3260,
                            "CollisionRadius": 2,
                        },
                    },
                ]
            },
            "ProjectilesArtVariations": {
                "append": [
                    {
                        "key": "kinetic_blades_projectile.0",
                        "cloneFromRow": 231,
                        "fields": {
                            "Id": "kinetic_blades_projectile",
                            "Variant": 0,
                            "Projectiles": [
                                "$ref:Projectiles:Metadata/Projectiles/KineticBladesClientDummy"
                            ],
                            "__col3": 3,
                            "Stat": None,
                        },
                    }
                ]
            },
            "MiscEffectPacks": {
                "append": [
                    {
                        "key": "ExtraSkillsNoEffect",
                        "cloneFromRow": 39,
                        "fields": {
                            "Id": "ExtraSkillsNoEffect",
                            "EPKFile": "Metadata/Effects/StatusAilments/NoEffect.epk",
                            "__col2": 50,
                        },
                    }
                ]
            },
            "MiscEffectPacksArtVariations": {
                "append": [
                    {
                        "key": "kinetic_blades_crit.0",
                        "cloneFromRow": 204,
                        "fields": {
                            "Id": "kinetic_blades_crit",
                            "EffectPack": ["$ref:MiscEffectPacks:ExtraSkillsNoEffect"],
                            "Variant": 0,
                        },
                    }
                ]
            },
            "SkillArtVariations": {
                "append": [
                    {
                        "key": "kinetic_blades",
                        "cloneFromRow": 176,
                        "fields": {
                            "Id": "kinetic_blades",
                            "EffectPacksArt": [
                                "$ref:MiscEffectPacksArtVariations:kinetic_blades_crit.0"
                            ],
                            "Variants": ["Default"],
                            "ProjectileArt": [
                                "$ref:ProjectilesArtVariations:kinetic_blades_projectile.0",
                                "$ref:ProjectilesArtVariations:kinetic_blades_projectile.0",
                            ],
                            "Stat": 348,
                            "ActiveSkill": ["$ref:ActiveSkills:kinetic_blades"],
                        },
                    }
                ]
            },
        },
        "statFilterOverrides": [
            {
                "skillId": "kinetic_blades",
                "parent": "Metadata/StatDescriptions/skill_stat_descriptions.txt",
                "descriptions": [],
                "filters": [
                    "$weapon_damage",
                    "$supports_all",
                    "$supports_attack",
                    "$supports_damage",
                    "$supports_projectile",
                    "$supports_area",
                    "attack_speed_incr",
                    "active_skill_proj_speed_final",
                ],
            }
        ],
    }


def build_lightning_strike_kinetic(conn: sqlite3.Connection) -> dict[str, Any]:
    stock_hash = murmur2(b"LightningStrike", 0xC58F1A7B)
    assert stock_hash == 1824006025, f"LightningStrike murmur2 mismatch: {stock_hash}"
    new_hash = murmur2(b"LightningStrikeKinetic", 0xC58F1A7B)
    print(f"[LS of Kinetic] Verified Murmur2 seed 0xC58F1A7B: stock={stock_hash} new={new_hash}")

    gepl_rows = conn.execute(
        "SELECT _row, Level FROM GrantedEffectsPerLevel WHERE GrantedEffect=1512 ORDER BY Level"
    ).fetchall()
    gesspl_rows = conn.execute(
        "SELECT _row, GemLevel FROM GrantedEffectStatSetsPerLevel WHERE StatSet=1523 ORDER BY GemLevel"
    ).fetchall()
    assert [r[1] for r in gepl_rows] == list(range(1, 41)), "LightningStrike GEPL levels mismatch"
    assert [r[1] for r in gesspl_rows] == list(range(1, 41)), "LightningStrike GESSPL levels mismatch"

    kb_zigzags_rows = conn.execute(
        "SELECT GemLevel, AdditionalStatsValues FROM GrantedEffectStatSetsPerLevel WHERE StatSet=10959 ORDER BY GemLevel"
    ).fetchall()
    kb_zigzags = {int(lvl): int(json.loads(vals)[0]) for lvl, vals in kb_zigzags_rows}
    assert sorted(kb_zigzags.keys()) == list(range(1, 41)), "KineticBolt zigzag levels mismatch"
    assert kb_zigzags[1] == 5 and kb_zigzags[20] == 8 and kb_zigzags[40] == 11, (
        f"Unexpected KineticBolt zigzags: {kb_zigzags[1]}, {kb_zigzags[20]}, {kb_zigzags[40]}"
    )

    sg = conn.execute(
        "SELECT BaseItemTypesKey, GemVariants FROM SkillGems WHERE _row=117"
    ).fetchone()
    assert sg == (1755, "[220,221,222]"), f"SkillGems 117 unexpected: {sg}"

    stat_check = dict(
        conn.execute(
            "SELECT _row, Id FROM Stats WHERE _row IN (790, 1107, 2569, 7218, 9756, 11022, 11813, 11928, 17510, 19273, 19602)"
        ).fetchall()
    )
    assert stat_check == {
        790: "show_number_of_projectiles",
        1107: "skill_physical_damage_%_to_convert_to_lightning",
        2569: "total_projectile_spread_angle_override",
        7218: "active_skill_projectile_speed_+%_variation_final",
        9756: "console_skill_dont_chase",
        11022: "kinetic_wand_base_number_of_zig_zags",
        11813: "active_skill_additive_spell_damage_modifiers_apply_to_attack_damage_at_%_value",
        11928: "kinetic_bolt_forks_apply_to_zig_zags",
        17510: "active_skill_hit_ailment_damage_with_projectile_+%_final",
        19273: "base_number_of_projectiles",
        19602: "quality_display_base_number_of_projectiles_is_gem",
    }, f"Unexpected stat rows: {stat_check}"

    proj_check = dict(
        conn.execute(
            "SELECT _row, Id FROM Projectiles WHERE _row IN (30, 861, 862)"
        ).fetchall()
    )
    assert proj_check == {
        30: "Metadata/Projectiles/LightningSlash",
        861: "Metadata/Projectiles/ZigZagWandProjectile",
        862: "Metadata/Projectiles/ZigZagSecondaryWandProjectile",
    }, f"Unexpected Projectiles rows: {proj_check}"

    sav_check = conn.execute("SELECT _row, Id FROM SkillArtVariations WHERE _row=58").fetchone()
    assert sav_check == (58, "lightning_strike"), f"Unexpected SkillArtVariations[58]: {sav_check}"
    pav85 = conn.execute("SELECT _row, Id FROM ProjectilesArtVariations WHERE _row=85").fetchone()
    pav86 = conn.execute("SELECT _row, Id FROM ProjectilesArtVariations WHERE _row=86").fetchone()
    assert pav85 == (85, "lightning_strike_projectile"), f"Unexpected ProjectilesArtVariations[85]: {pav85}"
    assert pav86 == (86, "lightning_strike_projectile_lite"), f"Unexpected ProjectilesArtVariations[86]: {pav86}"

    return {
        "allocateDeadStat": [],
        "tables": {
            "ActiveSkills": {
                "append": [
                    {
                        "key": "lightning_strike_kinetic",
                        "cloneFromId": "lightning_strike",
                        "fields": {
                            "Id": "lightning_strike_kinetic",
                            "DisplayedName": "Lightning Strike of Kinetic",
                            "Description": (
                                "Infuses your melee weapon with electrical and kinetic energies as you swing. "
                                "In addition to converting some of your physical damage to lightning damage, "
                                "the strike releases kinetic bolts that rapidly change direction as they fly, "
                                "firing secondary projectiles each time they turn."
                            ),
                            "ActionType": 101,
                            "ActiveSkillTypes": [0, 40, 2, 20, 23, 19, 30, 81],
                            "WeaponRestriction_ItemClassesKeys": [
                                6, 7, 9, 10, 11, 12, 32, 14, 15, 16, 17, 57, 56
                            ],
                            "TransfigureBase": 212,
                        },
                    }
                ]
            },
            "GrantedEffectStatSets": {
                "append": [
                    {
                        "key": "LightningStrikeKinetic",
                        "cloneFromId": "LightningStrike",
                        "fields": {
                            "Id": "LightningStrikeKinetic",
                            "ImplicitStats": [790, 9756, 19602, 11928],
                            "ConstantStats": [1107, 2569, 7218, 17510, 11813],
                            "ConstantStatsValues": [50, 70, 30, -50, 150],
                        },
                    }
                ]
            },
            "GrantedEffects": {
                "append": [
                    {
                        "key": "LightningStrikeKinetic",
                        "cloneFromId": "LightningStrike",
                        "fields": {
                            "Id": "LightningStrikeKinetic",
                            "HASH32": new_hash,
                            "ActiveSkill": "$ref:ActiveSkills:lightning_strike_kinetic",
                            "StatSet1": "$ref:GrantedEffectStatSets:LightningStrikeKinetic",
                        },
                    }
                ]
            },
            "GrantedEffectQualityStats": {
                "append": [
                    {
                        "key": "LightningStrikeKinetic",
                        "cloneFromRow": 155,
                        "fields": {
                            "GrantedEffectsKey": "$ref:GrantedEffects:LightningStrikeKinetic",
                            "StatsKeys": [19273],
                            "StatsValuesPermille": [50],
                        },
                    }
                ]
            },
            "GrantedEffectsPerLevel": {
                "append": [
                    {
                        "key": f"LightningStrikeKinetic.{lvl}",
                        "cloneFromRow": row,
                        "fields": {
                            "GrantedEffect": "$ref:GrantedEffects:LightningStrikeKinetic",
                        },
                    }
                    for row, lvl in gepl_rows
                ]
            },
            "GrantedEffectStatSetsPerLevel": {
                "append": [
                    {
                        "key": f"LightningStrikeKinetic.{lvl}",
                        "cloneFromRow": row,
                        "fields": {
                            "StatSet": "$ref:GrantedEffectStatSets:LightningStrikeKinetic",
                            "GrantedEffects": ["$ref:GrantedEffects:LightningStrikeKinetic"],
                            "StatInterpolations": [1, 1],
                            "AdditionalStats": [19273, 11022],
                            "AdditionalStatsValues": [3, kb_zigzags[lvl]],
                        },
                    }
                    for row, lvl in gesspl_rows
                ]
            },
            "GemEffects": {
                "append": [
                    {
                        "key": "LightningStrikeKinetic",
                        "cloneFromId": "LightningStrike",
                        "fields": {
                            "Id": "LightningStrikeKinetic",
                            "Name": "Lightning Strike of Kinetic",
                            "GrantedEffect": "$ref:GrantedEffects:LightningStrikeKinetic",
                            "GemTags": [10, 25, 13, 5, 7, 36, 2],
                            "ItemColor": 5,
                        },
                    }
                ]
            },
            "SkillGems": {
                "modify": [
                    {
                        "rowIndex": 117,
                        "arrayOps": {
                            "GemVariants": {
                                "appendItems": ["$ref:GemEffects:LightningStrikeKinetic"]
                            }
                        },
                    }
                ]
            },
            "Projectiles": {
                "append": [
                    {
                        "key": "Metadata/Projectiles/LightningStrikeKinetic",
                        "cloneFromRow": 861,
                        "fields": {
                            "Id": "Metadata/Projectiles/LightningStrikeKinetic",
                        },
                    },
                    {
                        "key": "Metadata/Projectiles/LightningStrikeKineticClientDummy",
                        "cloneFromRow": 30,
                        "fields": {
                            "Id": "Metadata/Projectiles/LightningStrikeKineticClientDummy",
                            "AOFiles": ["Metadata/Effects/InvisibleEffect.ao"],
                            "LoopAnimationIds": [],
                            "ImpactAnimationIds": [],
                            "__col10": 5,
                            "MiscAnimated": None,
                            "ProjectileSpeed": 2000,
                            "CollisionRadius": 1,
                        },
                    },
                ]
            },
            "ProjectilesArtVariations": {
                "append": [
                    {
                        "key": f"lightning_strike_kinetic_projectile.{variant}",
                        "cloneFromRow": 85,
                        "fields": {
                            "Id": "lightning_strike_kinetic_projectile",
                            "Variant": variant,
                            "Projectiles": [
                                "$ref:Projectiles:Metadata/Projectiles/LightningStrikeKineticClientDummy"
                            ],
                            "__col3": 3,
                            "Stat": None,
                        },
                    }
                    for variant in [0, 1, 2, 3, 4, 5]
                ]
                + [
                    {
                        "key": f"lightning_strike_kinetic_projectile_lite.{variant}",
                        "cloneFromRow": 86,
                        "fields": {
                            "Id": "lightning_strike_kinetic_projectile_lite",
                            "Variant": variant,
                            "Projectiles": [
                                "$ref:Projectiles:Metadata/Projectiles/LightningStrikeKineticClientDummy"
                            ],
                            "__col3": 3,
                            "Stat": None,
                        },
                    }
                    for variant in [0, 1, 2, 3, 4, 5]
                ]
            },
            "SkillArtVariations": {
                "append": [
                    {
                        "key": "lightning_strike_kinetic",
                        "cloneFromRow": 58,
                        "fields": {
                            "Id": "lightning_strike_kinetic",
                            "ProjectileArt": [
                                "$ref:ProjectilesArtVariations:lightning_strike_kinetic_projectile.0",
                                "$ref:ProjectilesArtVariations:lightning_strike_kinetic_projectile_lite.0",
                            ],
                            "ActiveSkill": ["$ref:ActiveSkills:lightning_strike_kinetic"],
                        },
                    }
                ]
            },
        },
        "statFilterOverrides": [
            {
                "skillId": "lightning_strike_kinetic",
                "parent": "Metadata/StatDescriptions/skill_stat_descriptions.txt",
                "descriptions": [],
                "filters": [
                    "$weapon_damage",
                    "$supports_all",
                    "$supports_attack",
                    "$supports_damage",
                    "$supports_projectile",
                    "active_skill_projectile_damage_incr",
                    "active_skill_projectile_hit_ailment_damage_incr",
                    "active_skill_projectile_dot_incr",
                    "ignite_double_damage_chance",
                    "projectile_chain_num",
                    "damage_final_per_chain",
                    "zig_zags",
                    "projectile_speed_incr",
                ],
            }
        ],
    }


def build_leap_slam_freedom(conn: sqlite3.Connection) -> dict[str, Any]:
    stock_hash = murmur2(b"LeapSlam", 0xC58F1A7B)
    assert stock_hash == 2442858200, f"LeapSlam murmur2 mismatch: {stock_hash}"
    new_hash = murmur2(b"LeapSlamFreedom", 0xC58F1A7B)
    print(f"[Leap Slam of Freedom] Verified Murmur2 seed 0xC58F1A7B: stock={stock_hash} new={new_hash}")

    gepl_rows = conn.execute(
        "SELECT _row, Level FROM GrantedEffectsPerLevel WHERE GrantedEffect=113 ORDER BY Level"
    ).fetchall()
    gesspl_rows = conn.execute(
        "SELECT _row, GemLevel FROM GrantedEffectStatSetsPerLevel WHERE StatSet=113 ORDER BY GemLevel"
    ).fetchall()
    assert [r[1] for r in gepl_rows] == list(range(1, 41)), "LeapSlam GEPL levels mismatch"
    assert [r[1] for r in gesspl_rows] == list(range(1, 41)), "LeapSlam GESSPL levels mismatch"

    sg = conn.execute(
        "SELECT BaseItemTypesKey, GemVariants FROM SkillGems WHERE _row=5"
    ).fetchone()
    assert sg == (1648, "[13,14,15]"), f"SkillGems 5 unexpected: {sg}"

    stat_check = dict(
        conn.execute(
            "SELECT _row, Id FROM Stats WHERE _row IN (620, 3640, 3641, 8710, 10007, 11813, 18548)"
        ).fetchall()
    )
    assert stat_check == {
        620: "is_area_damage",
        3640: "always_stun_enemies_that_are_on_full_life",
        3641: "stun_duration_+%_vs_enemies_that_are_on_full_life",
        8710: "additional_weapon_base_attack_time_ms",
        10007: "leap_slam_always_knockback_within_range",
        11813: "active_skill_additive_spell_damage_modifiers_apply_to_attack_damage_at_%_value",
        18548: "active_skill_base_area_of_effect_radius",
    }, f"Unexpected stat rows: {stat_check}"

    sav81 = conn.execute("SELECT _row, Id FROM SkillArtVariations WHERE _row=81").fetchone()
    sav82 = conn.execute("SELECT _row, Id FROM SkillArtVariations WHERE _row=82").fetchone()
    assert sav81 == (81, "leap_slam"), f"Unexpected SkillArtVariations[81]: {sav81}"
    assert sav82 == (82, "leap_slam_ancestral"), f"Unexpected SkillArtVariations[82]: {sav82}"

    return {
        "allocateDeadStat": [],
        "tables": {
            "ActiveSkills": {
                "append": [
                    {
                        "key": "leap_slam_freedom",
                        "cloneFromId": "leap_slam",
                        "fields": {
                            "Id": "leap_slam_freedom",
                            "DisplayedName": "Leap Slam of Freedom",
                            "Description": (
                                "Jump through the air, damaging and knocking back enemies where you land. "
                                "Enemies you would land on are pushed out of the way. "
                                "Usable with any weapon or while unarmed."
                            ),
                            "ActionType": 13,
                            "ActiveSkillTypes": [0, 7, 19, 33, 78, 91, 14],
                            "WeaponRestriction_ItemClassesKeys": [],
                            "TransfigureBase": 24,
                        },
                    }
                ]
            },
            "GrantedEffectStatSets": {
                "append": [
                    {
                        "key": "LeapSlamFreedom",
                        "cloneFromId": "LeapSlam",
                        "fields": {
                            "Id": "LeapSlamFreedom",
                            "ImplicitStats": [620, 3640, 10007],
                            "ConstantStats": [8710, 18548, 11813],
                            "ConstantStatsValues": [550, 15, 150],
                        },
                    }
                ]
            },
            "GrantedEffects": {
                "append": [
                    {
                        "key": "LeapSlamFreedom",
                        "cloneFromId": "LeapSlam",
                        "fields": {
                            "Id": "LeapSlamFreedom",
                            "HASH32": new_hash,
                            "ActiveSkill": "$ref:ActiveSkills:leap_slam_freedom",
                            "StatSet1": "$ref:GrantedEffectStatSets:LeapSlamFreedom",
                            "SkillID": 0,
                        },
                    }
                ]
            },
            "GrantedEffectQualityStats": {
                "append": [
                    {
                        "key": "LeapSlamFreedom",
                        "cloneFromRow": 8,
                        "fields": {
                            "GrantedEffectsKey": "$ref:GrantedEffects:LeapSlamFreedom",
                            "StatsKeys": [3641],
                            "StatsValuesPermille": [2000],
                        },
                    }
                ]
            },
            "GrantedEffectsPerLevel": {
                "append": [
                    {
                        "key": f"LeapSlamFreedom.{lvl}",
                        "cloneFromRow": row,
                        "fields": {
                            "GrantedEffect": "$ref:GrantedEffects:LeapSlamFreedom",
                        },
                    }
                    for row, lvl in gepl_rows
                ]
            },
            "GrantedEffectStatSetsPerLevel": {
                "append": [
                    {
                        "key": f"LeapSlamFreedom.{lvl}",
                        "cloneFromRow": row,
                        "fields": {
                            "StatSet": "$ref:GrantedEffectStatSets:LeapSlamFreedom",
                            "GrantedEffects": ["$ref:GrantedEffects:LeapSlamFreedom"],
                        },
                    }
                    for row, lvl in gesspl_rows
                ]
            },
            "GemEffects": {
                "append": [
                    {
                        "key": "LeapSlamFreedom",
                        "cloneFromId": "LeapSlam",
                        "fields": {
                            "Id": "LeapSlamFreedom",
                            "Name": "Leap Slam of Freedom",
                            "GrantedEffect": "$ref:GrantedEffects:LeapSlamFreedom",
                            "GemTags": [9, 25, 13, 14, 7, 22, 35, 40],
                            "ItemColor": 5,
                        },
                    }
                ]
            },
            "SkillGems": {
                "modify": [
                    {
                        "rowIndex": 5,
                        "arrayOps": {
                            "GemVariants": {
                                "appendItems": ["$ref:GemEffects:LeapSlamFreedom"]
                            }
                        },
                    }
                ]
            },
            "SkillArtVariations": {
                "append": [
                    {
                        "key": "leap_slam_freedom",
                        "cloneFromRow": 81,
                        "fields": {
                            "Id": "leap_slam_freedom",
                            "ActiveSkill": ["$ref:ActiveSkills:leap_slam_freedom"],
                        },
                    },
                    {
                        "key": "leap_slam_freedom_ancestral",
                        "cloneFromRow": 82,
                        "fields": {
                            "Id": "leap_slam_freedom_ancestral",
                            "ActiveSkill": ["$ref:ActiveSkills:leap_slam_freedom"],
                        },
                    },
                ]
            },
        },
        "statFilterOverrides": [
            {
                "skillId": "leap_slam_freedom",
                "parent": "Metadata/StatDescriptions/skill_stat_descriptions.txt",
                "descriptions": [],
                "filters": [
                    "$weapon_damage",
                    "$supports_all",
                    "$supports_attack",
                    "$supports_damage",
                    "$supports_area_radius",
                    "$supports_totemable",
                    "$supports_trappable",
                    "$supports_mineable",
                    "knockback",
                    "always_stun_full_life",
                    "primary_radius",
                ],
            }
        ],
    }


SkillBuilder = Callable[[sqlite3.Connection], dict[str, Any]]

SKILL_BUILDERS: list[SkillBuilder] = [
    build_spectral_shield_throw_ricochet,
    build_spectral_shield_throw_volley,
    build_frost_lash,
    build_spectral_throw_rebounding,
    build_kinetic_blades,
    build_lightning_strike_kinetic,
    build_leap_slam_freedom,
]


def _merge_modify_entries(existing: list[dict[str, Any]], incoming: list[dict[str, Any]]) -> None:
    by_row: dict[Any, dict[str, Any]] = {}
    for entry in existing:
        if "rowIndex" in entry:
            by_row[entry["rowIndex"]] = entry

    for entry in incoming:
        row_idx = entry.get("rowIndex")
        if row_idx is not None and row_idx in by_row:
            target = by_row[row_idx]
            target_ops = target.setdefault("arrayOps", {})
            for col_name, col_ops in entry.get("arrayOps", {}).items():
                dst_col_ops = target_ops.setdefault(col_name, {})
                for op_name, items in col_ops.items():
                    if op_name == "appendItems" and isinstance(items, list):
                        dst_list = dst_col_ops.setdefault(op_name, [])
                        for item in items:
                            if item not in dst_list:
                                dst_list.append(item)
                    else:
                        dst_col_ops[op_name] = items
        else:
            existing.append(entry)
            if row_idx is not None:
                by_row[row_idx] = entry


def merge_skill_patches(conn: sqlite3.Connection, builders: list[SkillBuilder]) -> dict[str, Any]:
    allocate_dead_stat: list[dict[str, Any]] = []
    seen_stats: set[str] = set()
    tables: dict[str, dict[str, list[dict[str, Any]]]] = {}
    stat_filter_overrides: list[dict[str, Any]] = []

    for builder in builders:
        part = builder(conn)
        for stat in part.get("allocateDeadStat", []):
            key = stat["key"]
            if key in seen_stats:
                continue
            seen_stats.add(key)
            allocate_dead_stat.append(stat)

        for table_name, ops in part.get("tables", {}).items():
            target = tables.setdefault(table_name, {})
            for op_name, entries in ops.items():
                dst = target.setdefault(op_name, [])
                if op_name == "modify":
                    _merge_modify_entries(dst, entries)
                elif op_name == "append":
                    seen_keys = {e["key"] for e in dst if "key" in e}
                    for entry in entries:
                        ekey = entry.get("key")
                        if ekey is not None and ekey in seen_keys:
                            continue
                        if ekey is not None:
                            seen_keys.add(ekey)
                        dst.append(entry)
                else:
                    dst.extend(entries)

        stat_filter_overrides.extend(part.get("statFilterOverrides", []))

    return {
        "schemaVersion": 1,
        "modId": MOD_ID,
        "allocateDeadStat": allocate_dead_stat,
        "tables": tables,
        "statFilterOverrides": stat_filter_overrides,
    }


def main() -> None:
    db_path = os.environ.get("LOCALEXILE_CLIENT_DB", DEFAULT_DB_PATH)
    with sqlite3.connect(db_path) as conn:
        doc = merge_skill_patches(conn, SKILL_BUILDERS)

    os.makedirs(os.path.dirname(OUT_PATH), exist_ok=True)
    with open(OUT_PATH, "w", encoding="utf-8", newline="\n") as f:
        json.dump(doc, f, indent=2)
        f.write("\n")
    print(f"Wrote {OUT_PATH} ({os.path.getsize(OUT_PATH)} bytes)")


if __name__ == "__main__":
    main()
