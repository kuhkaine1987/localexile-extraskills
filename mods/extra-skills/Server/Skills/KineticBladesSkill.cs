using System.Collections.Concurrent;
using System.Reflection;
using ExtraSkills.Shared;
using GameServer.Core.Projectiles;
using GameServer.Core.Protocol.Instance;
using GameServer.Modding;

namespace ExtraSkills.Server.Skills;

/// <summary>
/// Kinetic Blades: standalone Intelligence skill gem usable with 1H/2H Swords, Thrusting Swords,
/// Daggers, and Rune Daggers. Looks and behaves like Kinetic Blast of Clustering (staggered
/// <c>cluster_burst/mini.ao</c> explosions, base radii 19/28, and 10%–18% of Maximum Mana as added
/// physical damage across levels 1–40), except additional projectiles fire extra main projectiles
/// (<see cref="ProjectileCountConsumer.Primary"/>) and Split is allowed (<c>CannotSplit = false</c>).
/// </summary>
public sealed class KineticBladesSkill : IExtraSkill, IDisposable
{
    public const string SkillEffectId = "KineticBlades";
    public const string ActiveSkillName = "Kinetic Blades";
    public const string GemBaseId = "Metadata/Items/Gems/SkillGemKineticBlades";
    public const string PrimaryProjectileId = "Metadata/Projectiles/WandProjectile";

    // Must match the defaults baked into extra-skills.datpatch.json.
    public const int DatBaseExplosions = 3;
    public const int DatQualityPermille = 50; // +1 explosion at 20% quality
    public const int DefaultBlastBaseRadius = 19;
    public const int DefaultPlacementBaseRadius = 28;
    // 1-based Stats key for row 20458 (added_physical_damage_to_attacks_equal_to_%_maximum_mana).
    public const uint AddedPhysEqualToPctMaxManaStatKey = 20459u;

    static readonly IReadOnlySet<ProjectileEndReason> NonContactStops = new HashSet<ProjectileEndReason>
    {
        ProjectileEndReason.Distance,
        ProjectileEndReason.Returned,
    };

    static readonly FieldInfo? ProjectileRecipesField =
        typeof(Game).GetField("ProjectileRecipes", BindingFlags.Static | BindingFlags.NonPublic);

    static readonly PropertyInfo? CapturedStatsProperty =
        typeof(Game.ProjectileReleaseContext).GetProperty("CapturedStats", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

    static readonly Func<ProjectileEntity, int, Func<float>>? KineticBlastPlacementRandomDelegate =
        ResolvePlacementRandomDelegate();

    readonly List<(int EffectRow, Game.ProjectileSkillDefinition Definition)> _registeredDefinitions = [];
    readonly Lock _recipeGate = new();
    bool _disposed;

    public string EffectId => SkillEffectId;
    public string DisplayName => ActiveSkillName;
    public string CommandName => "kineticblades";

    public void RegisterCommands(string owner)
    {
        GameEvents.Command(owner, CommandName,
            "/kineticblades [level 1-40] [quality 0-23] (gives a Kinetic Blades gem)",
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

        EnsureProjectileRecipeInstalled(effect);

        var kinetic = settings.Kinetic;
        int datQual = quality > 0 ? (DatQualityPermille * quality) / 1000 : 0;
        int desiredQual = quality > 0 ? (kinetic.ExplosionsPer20Quality * quality) / 20 : 0;
        int explosionDelta = (kinetic.BaseExplosions - DatBaseExplosions) + (desiredQual - datQual);

        if (explosionDelta != 0)
        {
            int nextExplosions = Math.Max(1, own.GetValueOrDefault(Stat.ClusterBurstSpawnAmount) + explosionDelta);
            own[Stat.ClusterBurstSpawnAmount] = nextExplosions;
        }

        if (kinetic.ArcaneMightPct <= 0)
            own.Remove(Stat.ActiveSkillAdditiveSpellDamageModifiersApplyToAttackDamageAtPctValue);
        else
            own[Stat.ActiveSkillAdditiveSpellDamageModifiersApplyToAttackDamageAtPctValue] = kinetic.ArcaneMightPct;

        int manaPct = own.GetValueOrDefault(AddedPhysEqualToPctMaxManaStatKey);
        if (manaPct > 0 && player.Pools.Mana > 0)
        {
            int added = (int)Math.Clamp(
                Math.Floor(player.Pools.Mana * (double)manaPct / 100.0),
                0,
                int.MaxValue);
            if (added > 0)
            {
                own[Stat.AttackMinimumAddedPhysicalDamage] = (int)Math.Clamp(
                    (long)own.GetValueOrDefault(Stat.AttackMinimumAddedPhysicalDamage) + added,
                    0,
                    int.MaxValue);
                own[Stat.AttackMaximumAddedPhysicalDamage] = (int)Math.Clamp(
                    (long)own.GetValueOrDefault(Stat.AttackMaximumAddedPhysicalDamage) + added,
                    0,
                    int.MaxValue);
            }
        }
    }

    public ProjectileProfile TransformProjectileProfile(
        string effectId,
        ProjectileProfile profile,
        Func<uint, int> get,
        ExtraSkillsSettingsSnapshot settings)
    {
        if (!string.Equals(effectId, SkillEffectId, StringComparison.Ordinal))
            return profile;

        var kinetic = settings.Kinetic;
        int count = get(Stat.ClusterBurstSpawnAmount) is > 0 and var amount
            ? amount
            : kinetic.BaseExplosions;
        count = Math.Clamp(count, 1, ProjectileLimits.Count);

        int areaFinal = get(Stat.ActiveSkillAreaDamagePlusPctFinal);
        double multiplier = Math.Max(0, 1 + areaFinal / 100d);

        int baseBlast = get(Stat.ActiveSkillBaseAreaOfEffectRadius) is > 0 and var b ? b : DefaultBlastBaseRadius;
        int basePlacement = get(Stat.ActiveSkillBaseSecondaryAreaOfEffectRadius) is > 0 and var pl ? pl : DefaultPlacementBaseRadius;
        int blast = SkillArea.Radius(baseBlast, get, spell: false);
        int placement = SkillArea.Radius(basePlacement, get, spell: false);

        var area = new ProjectileAreaRecipe("kinetic-blast", blast, count, Offset: placement, Multiplier: multiplier)
        {
            MinimumOffset = placement,
            SectorPlacement = true,
            RespectTerrain = true,
            ExcludeContactTarget = true,
            NativePlacementRandom = KineticBlastPlacementRandomDelegate,
            IncludeTargetSize = true,
            RequireOpenAreaEndpoint = true,
            CentreOnContactTargetBelowSize = 5,
            Delay = ProjectileRuntime.Time(GatewayProjectileSkillProfiles.ClusterDelaySeconds),
            Interval = ProjectileRuntime.Time(GatewayProjectileSkillProfiles.ClusterIntervalSeconds),
            UpdateTimer = true,
            PlacementAttempts = GatewayProjectileSkillProfiles.ClusterPlacementAttempts,
            ExtraCountChancePercent = get(Stat.KineticBlastPctChanceForAdditionalBlast),
        };

        return profile with
        {
            Id = PrimaryProjectileId,
            CannotSplit = false,
            CountConsumer = ProjectileCountConsumer.Primary,
            ContactAreaOnForceWall = true,
            ContactArea = area,
            EndArea = area,
            EndAreaReasons = NonContactStops,
            EndAreaOnReturnTurnaround = true,
        };
    }

    public string FormatSettingsSummary(ExtraSkillsSettingsSnapshot settings)
    {
        var kinetic = settings.Kinetic;
        return $"{ActiveSkillName}: base explosions={kinetic.BaseExplosions}, explosions/20% qual={kinetic.ExplosionsPer20Quality}, arcane might={kinetic.ArcaneMightPct}%";
    }

    public void Dispose()
    {
        lock (_recipeGate)
        {
            _disposed = true;
            if (_registeredDefinitions.Count == 0)
                return;
            if (ProjectileRecipesField?.GetValue(null) is ConcurrentDictionary<int, Game.ProjectileSkillDefinition?> recipes)
            {
                foreach (var (effectRow, def) in _registeredDefinitions)
                {
                    if (recipes.TryGetValue(effectRow, out var existing) && ReferenceEquals(existing, def))
                        recipes.TryRemove(new KeyValuePair<int, Game.ProjectileSkillDefinition?>(effectRow, existing));
                }
            }
            _registeredDefinitions.Clear();
        }
    }

    void EnsureProjectileRecipeInstalled(int effectRow)
    {
        if (ProjectileRecipesField?.GetValue(null) is not ConcurrentDictionary<int, Game.ProjectileSkillDefinition?> recipes)
            return;

        lock (_recipeGate)
        {
            if (_disposed) return;
            foreach (var (registeredRow, registeredDef) in _registeredDefinitions)
            {
                if (registeredRow == effectRow)
                {
                    if (!recipes.TryGetValue(effectRow, out var existing) || !ReferenceEquals(existing, registeredDef))
                        recipes[effectRow] = registeredDef;
                    return;
                }
            }

            var parameters = new Game.ProjectileSkillParameters(
                (get, speed, _) => GatewayProjectileSkillProfiles.Resolve(
                    SkillEffectId, PrimaryProjectileId, get, speed, attack: true, arrows: false))
            {
                PanelStats = (profile, stats) =>
                {
                    if (profile.ContactArea is { } area)
                        stats[Stat.VirtualKinecticBlastNumberOfClusters] = area.Count;
                },
            };

            var definition = new Game.ProjectileSkillDefinition(PrimaryProjectileId, parameters)
            {
                SpecializeRelease = (context, use) =>
                {
                    var captured = CapturedStatsProperty?.GetValue(context) as IReadOnlyDictionary<uint, int>;
                    var own = captured ?? Game.SupportedSkill(context.Player, context.SkillId).Stats;
                    var areaStats = Game.SkillAreaStats(context.Player, own, context.Gem.Effect);
                    int GetAreaStat(uint key) => areaStats.GetValueOrDefault(key);

                    var profile = use.Profile;
                    if (profile.ContactArea is { } contact)
                    {
                        int baseBlast = GetAreaStat(Stat.ActiveSkillBaseAreaOfEffectRadius) is > 0 and var b ? b : DefaultBlastBaseRadius;
                        int basePlacement = GetAreaStat(Stat.ActiveSkillBaseSecondaryAreaOfEffectRadius) is > 0 and var pl ? pl : DefaultPlacementBaseRadius;
                        int blast = SkillArea.Radius(baseBlast, GetAreaStat, spell: false);
                        int placement = SkillArea.Radius(basePlacement, GetAreaStat, spell: false);
                        var scaled = contact with { Radius = blast, Offset = placement, MinimumOffset = placement };
                        profile = profile with { ContactArea = scaled, EndArea = scaled };
                    }

                    if (use.Payload is ProjectileOffense shot)
                    {
                        use = use with
                        {
                            Profile = profile,
                            Payload = shot with
                            {
                                AreaVisual = Game.KineticBlastExplosionAo,
                                Presentation = new Game.ProjectilePresentation
                                {
                                    EffectLifetime = ProjectileRuntime.Time(0.35),
                                },
                            },
                        };
                    }
                    else
                    {
                        use = use with { Profile = profile };
                    }

                    return use;
                },
            };

            recipes[effectRow] = definition;
            _registeredDefinitions.Add((effectRow, definition));
        }
    }

    static Func<ProjectileEntity, int, Func<float>>? ResolvePlacementRandomDelegate()
    {
        var method = typeof(GatewayProjectileSkillProfiles).GetMethod(
            "KineticBlastPlacementRandom",
            BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
        if (method is null) return null;
        return Delegate.CreateDelegate(
            typeof(Func<ProjectileEntity, int, Func<float>>),
            method,
            throwOnBindFailure: false) as Func<ProjectileEntity, int, Func<float>>;
    }

    static async Task GiveGemCommand(Player player, string[] args)
    {
        var commands = player.Commands;
        if (commands is null) return;

        int level = 20;
        int quality = 20;
        if (args.Length >= 1 && (!int.TryParse(args[0], out level) || level is < 1 or > 40))
        {
            await commands.Reply("Usage: /kineticblades [level 1-40] [quality 0-23]");
            return;
        }
        if (args.Length >= 2 && (!int.TryParse(args[1], out quality) || quality is < 0 or > 23))
        {
            await commands.Reply("Usage: /kineticblades [level 1-40] [quality 0-23]");
            return;
        }

        var catalog = Game.ItemsFor(player);
        var skills = Game.SkillsFor(player);
        var baseType = catalog.ById(GemBaseId);
        if (baseType is null || catalog.Gem(baseType) is not { } gemType)
        {
            await commands.Reply(
                "Kinetic Blades gem base not found. Merge and load the mod's LECE datPatch first.");
            return;
        }

        var variant = gemType.Variants.FirstOrDefault(v =>
            string.Equals(skills.EffectId(v.Effect), SkillEffectId, StringComparison.Ordinal)
            || string.Equals(v.Name, ActiveSkillName, StringComparison.OrdinalIgnoreCase))
            ?? gemType.Variants.FirstOrDefault();
        if (variant is null)
        {
            await commands.Reply(
                "Kinetic Blades gem variant not found. Merge and load the mod's LECE datPatch first.");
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
            await commands.Reply("Could not place Kinetic Blades in your inventory.");
            return;
        }

        await Program.Send(player,
            InstanceItems.InventoryChange(
                PlayerInventories.InventoryId(PlayerInventories.MainInventory),
                items.NextRevision(PlayerInventories.MainInventory),
                [],
                [added]),
            "kineticblades gem granted");

        string note = level > gemType.MaxLevel
            ? $" (XP capped at gem max level {gemType.MaxLevel})"
            : "";
        await commands.Reply($"Granted {ActiveSkillName} (lvl {Math.Min(level, gemType.MaxLevel)}, {quality}% quality){note}.");
    }
}
