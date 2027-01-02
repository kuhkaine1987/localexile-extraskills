using System.Reflection;
using ExtraSkills.Shared;
using GameServer.Core.Projectiles;
using GameServer.Core.Protocol.Instance;
using GameServer.Modding;

namespace ExtraSkills.Server.Skills;

/// <summary>
/// Spectral Shield Throw of Ricochet: throws a single primary shield that cannot pierce or return,
/// converts additional projectiles 1:1 into extra chains and terrain bounces, deals 60% of regular
/// Spectral Shield Throw damage/scaling, and supports stock Spectral Shield Throw MTX variants 0–4.
/// Auto-detects native PR #2818 terrain-bounce range refresh &amp; hit reset properties at runtime.
/// </summary>
public sealed class SpectralShieldThrowRicochetSkill : IExtraSkill
{
    public const string SkillEffectId = "SpectralShieldThrowRicochet";
    public const string ActiveSkillName = "Spectral Shield Throw of Ricochet";
    public const string GemBaseId = "Metadata/Items/Gems/SkillGemThrownShieldProjectile";
    public const string PrimaryProjectileId = "Metadata/Projectiles/ShieldThrow";

    // Must match the defaults baked into extra-skills.datpatch.json.
    public const int DatBaseChains = 3;
    public const int DatBaseTerrainBounces = 3;
    public const int DatQualityPermille = 100; // +2 bounces at 20% quality

    // Stock-main fallback settings when PR #2818 properties are unavailable.
    public const double ExtendedBounceRange = 300;
    public const double RangePerExtraBounce = 50;
    public const double RepeatHitIntervalSeconds = 0.15;

    static readonly PropertyInfo? RefreshRangeOnTerrainBounceProp = FindWritableBoolProperty("RefreshRangeOnTerrainBounce");
    static readonly PropertyInfo? ResetHitsOnTerrainBounceProp = FindWritableBoolProperty("ResetHitsOnTerrainBounce");

    public static bool HasNativeBounceReset =>
        RefreshRangeOnTerrainBounceProp is not null && ResetHitsOnTerrainBounceProp is not null;

    uint _terrainBounceStatKey;

    public string EffectId => SkillEffectId;
    public string DisplayName => ActiveSkillName;
    public string CommandName => "sstricochet";

    public void RegisterCommands(string owner)
    {
        ResolveTerrainBounceStatKey();
        GameEvents.Command(owner, CommandName,
            "/sstricochet [level] [quality] (gives a Spectral Shield Throw of Ricochet gem)",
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

        var sst = settings.Sst;

        int chainDelta = sst.BaseChains - DatBaseChains;
        if (chainDelta != 0)
        {
            int nextChains = Math.Max(0, own.GetValueOrDefault(Stat.PrimaryProjectileChainsPlus) + chainDelta);
            own[Stat.PrimaryProjectileChainsPlus] = nextChains;
        }

        uint bounceKey = ResolveTerrainBounceStatKey();
        int datQual = quality > 0 ? (DatQualityPermille * quality) / 1000 : 0;
        int desiredQual = quality > 0 ? (sst.BouncesPer20Quality * quality) / 20 : 0;
        int bounceDelta = (sst.BaseTerrainBounces - DatBaseTerrainBounces) + (desiredQual - datQual);

        if (bounceKey != 0 && bounceDelta != 0)
        {
            int nextBounces = Math.Max(0, own.GetValueOrDefault(bounceKey) + bounceDelta);
            own[bounceKey] = nextBounces;
        }

        if (sst.ArcaneMightPct <= 0)
            own.Remove(Stat.ActiveSkillAdditiveSpellDamageModifiersApplyToAttackDamageAtPctValue);
        else
            own[Stat.ActiveSkillAdditiveSpellDamageModifiersApplyToAttackDamageAtPctValue] = sst.ArcaneMightPct;
    }

    public ProjectileProfile TransformProjectileProfile(
        string effectId,
        ProjectileProfile profile,
        Func<uint, int> get,
        ExtraSkillsSettingsSnapshot settings)
    {
        if (!string.Equals(effectId, SkillEffectId, StringComparison.Ordinal))
            return profile;

        var sst = settings.Sst;
        uint bounceKey = ResolveTerrainBounceStatKey();

        int extraProjectiles = Math.Max(0, profile.Count - 1);
        int rawBounces = bounceKey != 0 ? get(bounceKey) : sst.BaseTerrainBounces;
        int bounces = Math.Clamp(rawBounces + extraProjectiles, 0, ProjectileLimits.Count);
        int extraChains = Game.FinalChainCount(
            Math.Max(0, get(Stat.PrimaryProjectileChainsPlus)) + extraProjectiles,
            get(Stat.SupportChainCountPlusPctFinal));
        int totalChains = Math.Clamp(profile.Chain + extraChains, 0, ProjectileLimits.Count);

        if (HasNativeBounceReset)
        {
            var updated = profile with
            {
                Id = PrimaryProjectileId,
                Count = 1,
                CountConsumer = ProjectileCountConsumer.Primary,
                NativeVolley = null,
                ParallelOrigins = null,
                EndEmission = null,
                CannotPierce = true,
                Pierce = 0,
                CannotReturn = true,
                Returns = false,
                ReturnChancePercent = 0,
                ReturnOvershoot = 0,
                Chain = totalChains,
                TerrainBounces = bounces,
                Lifetime = ProjectileRuntime.Time(20),
                HitRule = new(ProjectileHitScope.Projectile, ProjectileRepeat.Once),
            };
            RefreshRangeOnTerrainBounceProp!.SetValue(updated, true);
            ResetHitsOnTerrainBounceProp!.SetValue(updated, true);
            return updated;
        }

        return profile with
        {
            Id = PrimaryProjectileId,
            Count = 1,
            CountConsumer = ProjectileCountConsumer.Primary,
            NativeVolley = null,
            ParallelOrigins = null,
            EndEmission = null,
            CannotPierce = true,
            Pierce = 0,
            CannotReturn = true,
            Returns = false,
            ReturnChancePercent = 0,
            ReturnOvershoot = 0,
            Chain = totalChains,
            TerrainBounces = bounces,
            Range = Math.Max(profile.Range, ExtendedBounceRange + extraProjectiles * RangePerExtraBounce),
            Lifetime = ProjectileRuntime.Time(20),
            HitRule = new(ProjectileHitScope.Projectile, ProjectileRepeat.Interval,
                ProjectileRuntime.Time(RepeatHitIntervalSeconds)),
        };
    }

    public string FormatSettingsSummary(ExtraSkillsSettingsSnapshot settings)
    {
        var sst = settings.Sst;
        string mode = HasNativeBounceReset ? "native bounce reset" : "stock fallback";
        return $"{ActiveSkillName}: base chains={sst.BaseChains}, base bounces={sst.BaseTerrainBounces}, bounces/20% qual={sst.BouncesPer20Quality}, arcane might={sst.ArcaneMightPct}% ({mode})";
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
            await commands.Reply("Usage: /sstricochet [level 1-40] [quality 0-23]");
            return;
        }
        if (args.Length >= 2 && (!int.TryParse(args[1], out quality) || quality is < 0 or > 23))
        {
            await commands.Reply("Usage: /sstricochet [level 1-40] [quality 0-23]");
            return;
        }

        var catalog = Game.ItemsFor(player);
        var skills = Game.SkillsFor(player);
        var baseType = catalog.ById(GemBaseId);
        if (baseType is null || catalog.Gem(baseType) is not { } gemType)
        {
            await commands.Reply("Spectral Shield Throw gem base not found in catalog.");
            return;
        }

        var variant = gemType.Variants.FirstOrDefault(v =>
            string.Equals(skills.EffectId(v.Effect), SkillEffectId, StringComparison.Ordinal)
            || string.Equals(v.Name, ActiveSkillName, StringComparison.OrdinalIgnoreCase));
        if (variant is null)
        {
            await commands.Reply(
                "Spectral Shield Throw of Ricochet variant not found. Merge and load the mod's LECE datPatch first.");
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
            await commands.Reply("Could not place Spectral Shield Throw of Ricochet in your inventory.");
            return;
        }

        await Program.Send(player,
            InstanceItems.InventoryChange(
                PlayerInventories.InventoryId(PlayerInventories.MainInventory),
                items.NextRevision(PlayerInventories.MainInventory),
                [],
                [added]),
            "sstricochet gem granted");

        string note = level > gemType.MaxLevel
            ? $" (XP capped at gem max level {gemType.MaxLevel})"
            : "";
        await commands.Reply($"Granted {ActiveSkillName} (lvl {Math.Min(level, gemType.MaxLevel)}, {quality}% quality){note}.");
    }
}
