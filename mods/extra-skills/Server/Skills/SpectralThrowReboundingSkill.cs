using System.Reflection;
using ExtraSkills.Shared;
using GameServer.Core.Projectiles;
using GameServer.Core.Protocol.Instance;
using GameServer.Modding;

namespace ExtraSkills.Server.Skills;

/// <summary>
/// Spectral Throw of Rebounding: server-driven Spectral Throw variant using ActionType 51 (CobraLash)
/// whose projectiles behave like Spectral Shield Throw of Volley (multiple primary projectiles,
/// pierce/fork/chain/split/return allowed, terrain bounces with range &amp; hit reset, shotgunning enabled),
/// while keeping 100% Spectral Throw damage/level scaling (levels 1–40), melee weapon restrictions,
/// Seraph Spectral Throw (<c>SpectralThrowBoomerang</c>) as the default projectile visual, and stock
/// Spectral Throw MTX variants 1, 2, 3, 9, 12, and 15.
/// Auto-detects native PR #2818 terrain-bounce range refresh &amp; hit reset properties at runtime.
/// </summary>
public sealed class SpectralThrowReboundingSkill : IExtraSkill
{
    public const string SkillEffectId = "SpectralThrowRebounding";
    public const string ActiveSkillName = "Spectral Throw of Rebounding";
    public const string GemBaseId = "Metadata/Items/Gems/SkillGemThrownWeapon";
    public const string PrimaryProjectileId = "Metadata/Projectiles/SpectralThrowBoomerang";

    // Must match the defaults baked into extra-skills.datpatch.json.
    public const int DatBaseAdditionalProjectiles = 2;
    public const int DatBaseChains = 3;
    public const int DatBaseTerrainBounces = 3;
    public const int DatQualityPermille = 100; // +2 bounces at 20% quality

    // Stock-main fallback settings when PR #2818 properties are unavailable.
    public const double ExtendedBounceRange = 300;
    public const double RepeatHitIntervalSeconds = 0.15;

    static readonly PropertyInfo? RefreshRangeOnTerrainBounceProp = FindWritableBoolProperty("RefreshRangeOnTerrainBounce");
    static readonly PropertyInfo? ResetHitsOnTerrainBounceProp = FindWritableBoolProperty("ResetHitsOnTerrainBounce");

    public static bool HasNativeBounceReset =>
        RefreshRangeOnTerrainBounceProp is not null && ResetHitsOnTerrainBounceProp is not null;

    uint _terrainBounceStatKey;

    public string EffectId => SkillEffectId;
    public string DisplayName => ActiveSkillName;
    public string CommandName => "strebounding";

    public void RegisterCommands(string owner)
    {
        ResolveTerrainBounceStatKey();
        GameEvents.Command(owner, CommandName,
            "/strebounding [level] [quality] (gives a Spectral Throw of Rebounding gem)",
            GiveGemCommand);
    }

    public void ApplySkillStats(
        Player player,
        ushort skillId,
        int effect,
        int level,
        int quality,
        Item gem,
        Item host,
        Dictionary<uint, int> own,
        ExtraSkillsSettingsSnapshot settings)
    {
        if (!string.Equals(Game.SkillsFor(player).EffectId(effect), SkillEffectId, StringComparison.Ordinal))
            return;

        var rebounding = settings.Rebounding;

        int projDelta = rebounding.BaseAdditionalProjectiles - DatBaseAdditionalProjectiles;
        if (projDelta != 0)
        {
            int nextProj = Math.Max(0, own.GetValueOrDefault(Stat.NumberOfAdditionalProjectiles) + projDelta);
            own[Stat.NumberOfAdditionalProjectiles] = nextProj;
        }

        int chainDelta = rebounding.BaseChains - DatBaseChains;
        if (chainDelta != 0)
        {
            int nextChains = Math.Max(0, own.GetValueOrDefault(Stat.PrimaryProjectileChainsPlus) + chainDelta);
            own[Stat.PrimaryProjectileChainsPlus] = nextChains;
        }

        uint bounceKey = ResolveTerrainBounceStatKey();
        int datQual = quality > 0 ? (DatQualityPermille * quality) / 1000 : 0;
        int desiredQual = quality > 0 ? (rebounding.BouncesPer20Quality * quality) / 20 : 0;
        int bounceDelta = (rebounding.BaseTerrainBounces - DatBaseTerrainBounces) + (desiredQual - datQual);

        if (bounceKey != 0 && bounceDelta != 0)
        {
            int nextBounces = Math.Max(0, own.GetValueOrDefault(bounceKey) + bounceDelta);
            own[bounceKey] = nextBounces;
        }

        if (rebounding.ArcaneMightPct <= 0)
            own.Remove(Stat.ActiveSkillAdditiveSpellDamageModifiersApplyToAttackDamageAtPctValue);
        else
            own[Stat.ActiveSkillAdditiveSpellDamageModifiersApplyToAttackDamageAtPctValue] = rebounding.ArcaneMightPct;
    }

    public ProjectileProfile TransformProjectileProfile(
        string effectId,
        ProjectileProfile profile,
        Func<uint, int> get,
        ExtraSkillsSettingsSnapshot settings)
    {
        if (!string.Equals(effectId, SkillEffectId, StringComparison.Ordinal))
            return profile;

        var rebounding = settings.Rebounding;
        uint bounceKey = ResolveTerrainBounceStatKey();

        int rawBounces = bounceKey != 0 ? get(bounceKey) : rebounding.BaseTerrainBounces;
        int bounces = Math.Clamp(rawBounces, 0, ProjectileLimits.Count);
        int extraChains = Game.FinalChainCount(
            Math.Max(0, get(Stat.PrimaryProjectileChainsPlus)),
            get(Stat.SupportChainCountPlusPctFinal));
        int totalChains = Math.Clamp(profile.Chain + extraChains, 0, ProjectileLimits.Count);

        string projectileId = get(Stat.SkillArtVariation) switch
        {
            1 => "Metadata/Projectiles/SpectralThrowGold",
            2 => "Metadata/Projectiles/SpectralThrowEbony",
            3 => "Metadata/Projectiles/SpectralThrowBoomerang",
            9 => "Metadata/Projectiles/SpectralThrowEbonyMTXNew",
            12 => "Metadata/Projectiles/TripleBladeThrownWeapon",
            15 => "Metadata/Projectiles/KitavaThrownWeaponMtx",
            _ => PrimaryProjectileId,
        };

        if (HasNativeBounceReset)
        {
            var updated = profile with
            {
                Id = projectileId,
                CountConsumer = ProjectileCountConsumer.Primary,
                EndEmission = null,
                Chain = totalChains,
                TerrainBounces = bounces,
                Lifetime = ProjectileRuntime.Time(20),
                HitRule = new(ProjectileHitScope.Projectile, ProjectileRepeat.Once),
                ReturnHitRule = null,
            };
            RefreshRangeOnTerrainBounceProp!.SetValue(updated, true);
            ResetHitsOnTerrainBounceProp!.SetValue(updated, true);
            return updated;
        }

        return profile with
        {
            Id = projectileId,
            CountConsumer = ProjectileCountConsumer.Primary,
            EndEmission = null,
            Chain = totalChains,
            TerrainBounces = bounces,
            Range = Math.Max(profile.Range, ExtendedBounceRange),
            Lifetime = ProjectileRuntime.Time(20),
            HitRule = new(ProjectileHitScope.Projectile, ProjectileRepeat.Interval,
                ProjectileRuntime.Time(RepeatHitIntervalSeconds)),
            ReturnHitRule = null,
        };
    }

    public string FormatSettingsSummary(ExtraSkillsSettingsSnapshot settings)
    {
        var rebounding = settings.Rebounding;
        string mode = HasNativeBounceReset ? "native bounce reset" : "stock fallback";
        return $"{ActiveSkillName}: base +proj={rebounding.BaseAdditionalProjectiles}, base chains={rebounding.BaseChains}, base bounces={rebounding.BaseTerrainBounces}, bounces/20% qual={rebounding.BouncesPer20Quality}, arcane might={rebounding.ArcaneMightPct}% ({mode})";
    }

    uint ResolveTerrainBounceStatKey()
    {
        uint cached = Volatile.Read(ref _terrainBounceStatKey);
        if (cached != 0) return cached;

        var map = MergedContentSnapshot.Current?.Map ?? ContentRowMap.Load();
        if (map?.Find("Stats", "terrain_bounces") is { } entry && entry.RowIndex >= 0)
        {
            uint key = (uint)(entry.RowIndex + 1);
            Volatile.Write(ref _terrainBounceStatKey, key);
            return key;
        }

        return 0;
    }

    static PropertyInfo? FindWritableBoolProperty(string name)
    {
        var prop = typeof(ProjectileProfile).GetProperty(name, BindingFlags.Public | BindingFlags.Instance);
        return prop is not null && prop.PropertyType == typeof(bool) && prop.CanWrite ? prop : null;
    }

    static async Task GiveGemCommand(Player player, string[] args)
    {
        var commands = player.Commands;
        if (commands is null) return;

        int level = 20;
        int quality = 20;
        if (args.Length >= 1 && (!int.TryParse(args[0], out level) || level is < 1 or > 40))
        {
            await commands.Reply("Usage: /strebounding [level 1-40] [quality 0-23]");
            return;
        }
        if (args.Length >= 2 && (!int.TryParse(args[1], out quality) || quality is < 0 or > 23))
        {
            await commands.Reply("Usage: /strebounding [level 1-40] [quality 0-23]");
            return;
        }

        var catalog = Game.ItemsFor(player);
        var skills = Game.SkillsFor(player);
        var baseType = catalog.ById(GemBaseId);
        if (baseType is null || catalog.Gem(baseType) is not { } gemType)
        {
            await commands.Reply("Spectral Throw gem base not found in catalog.");
            return;
        }

        var variant = gemType.Variants.FirstOrDefault(v =>
            string.Equals(skills.EffectId(v.Effect), SkillEffectId, StringComparison.Ordinal)
            || string.Equals(v.Name, ActiveSkillName, StringComparison.OrdinalIgnoreCase));
        if (variant is null)
        {
            await commands.Reply(
                "Spectral Throw of Rebounding variant not found. Merge and load the mod's LECE datPatch first.");
            return;
        }

        int experience = level <= gemType.MaxLevel
            ? gemType.ExperienceFor(level)
            : gemType.Thresholds.Count > 0 ? gemType.Thresholds[^1] : 0;

        var gemItem = ItemCatalog.Create(baseType) with
        {
            GemVariant = variant.Index,
            Quality = (byte)quality,
            GemExperience = experience,
        };

        var items = Game.ItemsOf(player);
        if (items.FreeCell(PlayerInventories.MainInventory, 1, 1, Game.ShapeOf) is not { } cell)
        {
            await commands.Reply("Your inventory is full.");
            return;
        }

        var added = items.Add(PlayerInventories.MainInventory, cell.X, cell.Y, gemItem);
        if (added is null)
        {
            await commands.Reply("Could not place Spectral Throw of Rebounding in your inventory.");
            return;
        }

        await Program.Send(player,
            InstanceItems.InventoryChange(
                PlayerInventories.InventoryId(PlayerInventories.MainInventory),
                items.NextRevision(PlayerInventories.MainInventory),
                [],
                [added]),
            "strebounding gem granted");

        string note = level > gemType.MaxLevel
            ? $" (XP capped at gem max level {gemType.MaxLevel})"
            : "";
        await commands.Reply($"Granted {ActiveSkillName} (lvl {Math.Min(level, gemType.MaxLevel)}, {quality}% quality){note}.");
    }
}
