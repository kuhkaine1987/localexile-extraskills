using System.Collections.Concurrent;
using System.Reflection;
using System.Runtime.CompilerServices;
using ExtraSkills.Shared;
using GameServer.Core.Projectiles;
using GameServer.Core.Protocol.Instance;
using GameServer.Modding;

namespace ExtraSkills.Server.Skills;

/// <summary>
/// Lightning Strike of Kinetic: transfigured Lightning Strike variant (<c>SkillGems[117]</c>) that
/// retains Lightning Strike's melee strike, sky lightning visuals, 50% physical-to-lightning conversion,
/// 100% Lightning Strike damage/level scaling (levels 1–40), Multistrike &amp; Additional Strike Targets
/// support, melee weapon restrictions, <c>ActionType 101</c>, and Lightning Strike MTX (0–5), while its
/// projectiles behave and look visually like Kinetic Bolt (<c>ZigZagWandProjectile</c> +
/// <c>ZigZagSecondaryWandProjectile</c>, zig-zag turns 5–11 by level + Fork conversion).
/// </summary>
public sealed class LightningStrikeKineticSkill : IExtraSkill, IDisposable
{
    public const string SkillEffectId = "LightningStrikeKinetic";
    public const string ActiveSkillName = "Lightning Strike of Kinetic";
    public const string GemBaseId = "Metadata/Items/Gems/SkillGemLightningStrike";
    public const string PrimaryProjectileId = "Metadata/Projectiles/ZigZagWandProjectile";

    // Must match the defaults baked into extra-skills.datpatch.json.
    public const int DatQualityPermille = 50; // +1 projectile at 20% quality

    static readonly FieldInfo? ProjectileRecipesField =
        typeof(Game).GetField("ProjectileRecipes", BindingFlags.Static | BindingFlags.NonPublic);

    static readonly FieldInfo? ProjectileDefinitionsField =
        typeof(Game).GetField("ProjectileDefinitions", BindingFlags.Static | BindingFlags.NonPublic);

    static readonly PropertyInfo? CapturedStatsProperty =
        typeof(Game.ProjectileReleaseContext).GetProperty(
            "CapturedStats",
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

    static readonly PropertyInfo? NotHandCastProperty =
        typeof(Game.ProjectileReleaseContext).GetProperty(
            "NotHandCast",
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

    static readonly MethodInfo? LightningStrikeTargetMethod =
        typeof(Game).GetMethod("LightningStrikeTarget", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);

    static readonly MethodInfo? StrikeExtrasLockedMethod =
        typeof(Game).GetMethod("StrikeExtrasLocked", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);

    static readonly MethodInfo? AreaSkillHitForUseMethod =
        typeof(Game).GetMethod("AreaSkillHitForUse", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);

    readonly HashSet<int> _registeredEffectRows = [];
    readonly Lock _recipeGate = new();
    Game.ProjectileSkillDefinition? _definition;
    bool _registeredInDefinitions;
    bool _disposed;

    public string EffectId => SkillEffectId;
    public string DisplayName => ActiveSkillName;
    public string CommandName => "lskinetic";

    public void RegisterCommands(string owner)
    {
        GameEvents.Command(owner, CommandName,
            "/lskinetic [level 1-40] [quality 0-23] (gives a Lightning Strike of Kinetic gem)",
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

        var ls = settings.LsKinetic;
        int datQual = quality > 0 ? (DatQualityPermille * quality) / 1000 : 0;
        int desiredQual = quality > 0 ? (ls.ProjectilesPer20Quality * quality) / 20 : 0;
        int projDelta = ls.BonusProjectiles + (desiredQual - datQual);

        if (projDelta != 0)
        {
            int nextProj = Math.Max(0, own.GetValueOrDefault(Stat.BaseNumberOfProjectiles) + projDelta);
            own[Stat.BaseNumberOfProjectiles] = nextProj;
        }

        if (ls.BonusZigZags != 0)
        {
            int nextZigZags = Math.Max(0, own.GetValueOrDefault(Stat.KineticWandBaseNumberOfZigZags) + ls.BonusZigZags);
            own[Stat.KineticWandBaseNumberOfZigZags] = nextZigZags;
        }

        if (ls.ArcaneMightPct <= 0)
            own.Remove(Stat.ActiveSkillAdditiveSpellDamageModifiersApplyToAttackDamageAtPctValue);
        else
            own[Stat.ActiveSkillAdditiveSpellDamageModifiersApplyToAttackDamageAtPctValue] = ls.ArcaneMightPct;
    }

    public ProjectileProfile TransformProjectileProfile(
        string effectId,
        ProjectileProfile profile,
        Func<uint, int> get,
        ExtraSkillsSettingsSnapshot settings)
    {
        if (!string.Equals(effectId, SkillEffectId, StringComparison.Ordinal))
            return profile;

        return GatewayProjectileSkillProfiles.WithKineticBoltLegs(
            profile with { Id = PrimaryProjectileId });
    }

    public string FormatSettingsSummary(ExtraSkillsSettingsSnapshot settings)
    {
        var ls = settings.LsKinetic;
        return $"{ActiveSkillName}: bonus +proj={ls.BonusProjectiles}, proj/20% qual={ls.ProjectilesPer20Quality}, bonus zig-zags={ls.BonusZigZags}, arcane might={ls.ArcaneMightPct}%";
    }

    public void RegisterDefinition()
    {
        lock (_recipeGate)
        {
            if (_disposed || Program.Skills is null)
                return;

            var definition = GetOrCreateDefinitionLocked();
            if (TryGetProjectileDefinitionsDictionary() is { } defs)
            {
                defs[SkillEffectId] = definition;
                _registeredInDefinitions = true;
            }

            int effectRow = Program.Skills.EffectRow(SkillEffectId);
            if (effectRow >= 0)
                InstallRecipeRowLocked(effectRow, definition);
        }
    }

    public void Dispose()
    {
        lock (_recipeGate)
        {
            _disposed = true;
            if (_definition is not null)
            {
                if (_registeredInDefinitions
                    && TryGetProjectileDefinitionsDictionary() is { } defs
                    && defs.TryGetValue(SkillEffectId, out var curDef)
                    && ReferenceEquals(curDef, _definition))
                {
                    defs.Remove(SkillEffectId);
                }

                if (_registeredEffectRows.Count > 0
                    && ProjectileRecipesField?.GetValue(null) is ConcurrentDictionary<int, Game.ProjectileSkillDefinition?> recipes)
                {
                    foreach (int effectRow in _registeredEffectRows)
                    {
                        if (recipes.TryGetValue(effectRow, out var existing) && ReferenceEquals(existing, _definition))
                            recipes.TryRemove(new KeyValuePair<int, Game.ProjectileSkillDefinition?>(effectRow, existing));
                    }
                }
            }

            _registeredEffectRows.Clear();
            _registeredInDefinitions = false;
            _definition = null;
        }
    }

    static IDictionary<string, Game.ProjectileSkillDefinition>? TryGetProjectileDefinitionsDictionary()
    {
        if (Program.Skills is null)
            return null;

        return ProjectileDefinitionsField?.GetValue(null) is ITuple tuple
            && tuple.Length >= 1
            && tuple[0] is IDictionary<string, Game.ProjectileSkillDefinition> dict
            ? dict
            : null;
    }

    Game.ProjectileSkillDefinition GetOrCreateDefinitionLocked()
    {
        return _definition ??= new Game.ProjectileSkillDefinition(
            PrimaryProjectileId,
            new Game.ProjectileSkillParameters(
                (get, speed, _) => GatewayProjectileSkillProfiles.Resolve(
                    SkillEffectId, PrimaryProjectileId, get, speed, attack: true, arrows: false))
            {
                PanelStats = (profile, stats) =>
                {
                    if (profile.ZigZags > 0)
                        stats[Stat.KineticBoltNumberOfZigZags] = profile.ZigZags;
                },
            })
        {
            SpecializeRelease = SpecializeKineticStrikeRelease,
            Presentation = ResolveKineticBoltPresentation,
        };
    }

    void InstallRecipeRowLocked(int effectRow, Game.ProjectileSkillDefinition definition)
    {
        if (ProjectileRecipesField?.GetValue(null) is not ConcurrentDictionary<int, Game.ProjectileSkillDefinition?> recipes)
            return;

        if (!recipes.TryGetValue(effectRow, out var existing) || !ReferenceEquals(existing, definition))
            recipes[effectRow] = definition;
        _registeredEffectRows.Add(effectRow);
    }

    void EnsureProjectileRecipeInstalled(int effectRow)
    {
        RegisterDefinition();

        lock (_recipeGate)
        {
            if (_disposed) return;
            var definition = GetOrCreateDefinitionLocked();
            InstallRecipeRowLocked(effectRow, definition);
        }
    }

    static Game.ProjectilePresentation ResolveKineticBoltPresentation(ProjectileEntity p)
    {
        var clips = Program.Skills?.Clips(p.Profile.Id);
        double speed = p.Speed > 0 ? p.Speed : p.Profile.Speed;
        double flightSeconds = p.Profile.Range / Math.Max(1.0, speed);
        return Game.MonsterProjectilePresentation(clips, flightSeconds)
            ?? new Game.ProjectilePresentation();
    }

    ProjectileUse SpecializeKineticStrikeRelease(Game.ProjectileReleaseContext context, ProjectileUse use)
    {
        var baseProfile = GatewayProjectileSkillProfiles.WithKineticBoltLegs(
            use.Profile with { Id = PrimaryProjectileId },
            use.Sequence);

        if (use.Payload is not ProjectileOffense shot)
            return use with { Profile = baseProfile };

        int projFinalPct = context.Get(Stat.ActiveSkillHitAilmentDamageWithProjectilePlusPctFinal);
        double projFactor = Math.Max(0, 1.0 + projFinalPct / 100.0);
        Game.ProjectilePresentation? presentation = shot.Presentation is { EventEffect: not null } custom
            ? custom
            : _registeredInDefinitions
                ? null
                : Game.WithProjectileClips(
                    shot.Presentation,
                    Game.SkillsFor(context.Player).Clips(PrimaryProjectileId),
                    baseProfile.Range / Math.Max(1.0, baseProfile.Speed));
        var scaledShot = shot.ScaleHitAndAilmentDamage(projFactor) with
        {
            HitPacket = true,
            ActionSequence = use.Sequence,
            Presentation = presentation,
        };

        var player = context.Player;
        var session = context.Session;
        var captured = CapturedStatsProperty?.GetValue(context) as IReadOnlyDictionary<uint, int>;
        var ownStats = captured ?? Game.SupportedSkill(player, context.SkillId).Stats;
        double now = session.Runtime.Now / (double)ProjectileRuntime.QuantaPerSecond;
        var from = player.Walk.Position(now);
        var aim = ((int)Math.Round(use.Aim.X), (int)Math.Round(use.Aim.Y));

        var primaryUse = use with
        {
            Profile = baseProfile,
            Payload = scaledShot,
        };

        if (NotHandCastProperty?.GetValue(context) is true)
            return primaryUse;

        var (primaryExcluded, primaryHit, extras) = ExecuteStrikeAndExtras(
            player, session, context.SkillId, context.Gem, ownStats, scaledShot,
            from, aim, use.Sequence, repeat: 0, repeatMore: 1.0, now);

        primaryUse = primaryUse with
        {
            Payload = ApplyStrikeContactModifiers(scaledShot, primaryExcluded, primaryHit),
        };

        if (extras.Count > 0)
        {
            foreach (var extra in extras)
            {
                var startVec = Game.ProjectileSession.Vector(extra.From);
                var targetVec = Game.ProjectileSession.Vector(extra.Aim);
                var ray = targetVec - startVec;
                var origin = startVec + ray.Unit * Math.Min(3.0, ray.Length / 2.0);
                var extraUse = use with
                {
                    Origin = origin,
                    Aim = targetVec,
                    Profile = baseProfile,
                    Payload = ApplyStrikeContactModifiers(scaledShot, extra.Excluded, extra.Hit),
                };
                session.ReleaseNow(extraUse);
            }
        }

        int meleeRepeats = Game.MeleeAttackRepeats(player, context.SkillId);
        if (meleeRepeats > 0)
        {
            int action = player.ActionCount;
            double attackSeconds = Game.SupportedAttackSeconds(player, context.SkillId, use.Sequence);
            for (int repeat = 1; repeat <= meleeRepeats; repeat++)
            {
                int repeatIndex = repeat;
                ushort repeatSeq = unchecked((ushort)(use.Sequence + repeatIndex));
                double fireAt = now + repeatIndex * attackSeconds;
                long fireAtQuanta = ProjectileRuntime.Time(fireAt);
                session.ScheduleContact(
                    fireAtQuanta,
                    () => session.Active && player.ActionCount == action && player.PlayerLife > 0,
                    () =>
                    {
                        double stepNow = session.Runtime.Now / (double)ProjectileRuntime.QuantaPerSecond;
                        var stepFrom = player.Walk.Position(stepNow);
                        double repeatMore = Game.MeleeRepeatDamageMore(player, context.SkillId, repeatIndex);
                        var repeatProfile = GatewayProjectileSkillProfiles.WithKineticBoltLegs(
                            use.Profile with { Id = PrimaryProjectileId },
                            repeatSeq);
                        var repeatShot = scaledShot.ScaleHitAndAilmentDamage(repeatMore) with
                        {
                            ActionSequence = repeatSeq,
                        };
                        var (repExcluded, repHit, repExtras) = ExecuteStrikeAndExtras(
                            player, session, context.SkillId, context.Gem, ownStats, repeatShot,
                            stepFrom, aim, repeatSeq, repeat: repeatIndex, repeatMore: repeatMore, stepNow);

                        session.ReleaseNow(use with
                        {
                            Origin = Game.ProjectileSession.Vector(stepFrom),
                            Aim = Game.ProjectileSession.Vector(aim),
                            Sequence = repeatSeq,
                            Profile = repeatProfile,
                            Payload = ApplyStrikeContactModifiers(repeatShot, repExcluded, repHit),
                        });

                        foreach (var extra in repExtras)
                        {
                            var startVec = Game.ProjectileSession.Vector(extra.From);
                            var targetVec = Game.ProjectileSession.Vector(extra.Aim);
                            var ray = targetVec - startVec;
                            var origin = startVec + ray.Unit * Math.Min(3.0, ray.Length / 2.0);
                            session.ReleaseNow(use with
                            {
                                Origin = origin,
                                Aim = targetVec,
                                Sequence = repeatSeq,
                                Profile = repeatProfile,
                                Payload = ApplyStrikeContactModifiers(repeatShot, extra.Excluded, extra.Hit),
                            });
                        }
                    });
            }
        }

        return primaryUse;
    }

    readonly record struct ExtraStrikeResult(
        (int X, int Y) From,
        (int X, int Y) Aim,
        ProjectileActorKey? Excluded,
        bool Hit);

    static ProjectileOffense ApplyStrikeContactModifiers(
        ProjectileOffense shot,
        ProjectileActorKey? excluded,
        bool meleeHit) =>
        shot with
        {
            ExcludedTarget = excluded,
            AccuracyProfile = meleeHit && shot.AccuracyProfile is { } acc
                ? acc with { CannotBeEvaded = true }
                : shot.AccuracyProfile,
        };

    static (ProjectileActorKey? PrimaryExcluded, bool PrimaryHit, List<ExtraStrikeResult> Extras)
        ExecuteStrikeAndExtras(
            Player player,
            Game.ProjectileSession session,
            ushort skillId,
            (ushort Id, int Effect, string Name, int Level, int Quality, uint Gem) gem,
            IReadOnlyDictionary<uint, int> ownStats,
            ProjectileOffense shot,
            (int X, int Y) from,
            (int X, int Y) aim,
            ushort sequence,
            int repeat,
            double repeatMore,
            double now)
    {
        var extras = new List<ExtraStrikeResult>();
        if (LightningStrikeTargetMethod is null || AreaSkillHitForUseMethod is null)
            return (null, false, extras);

        uint primaryTarget = InvokeLightningStrikeTarget(player, from, aim, 0, now);
        var extraEntries = new List<(uint Target, (int X, int Y) From, (int X, int Y) Aim)>();

        if (StrikeExtrasLockedMethod is not null)
        {
            var (spirits, echo) = InvokeStrikeExtrasLocked(
                player, skillId, gem.Effect, ownStats, from, aim, sequence, primaryTarget, now);
            foreach (uint id in spirits)
            {
                if (player.Area.Monsters.TryGetValue(id, out var monster))
                {
                    var cell = monster.Walk.Position(now);
                    var towards = (Game.ProjectileSession.Vector(cell) - Game.ProjectileSession.Vector(from)).Unit;
                    var copy = (
                        cell.X - (int)Math.Floor(towards.X * 8.0 + 0.5),
                        cell.Y - (int)Math.Floor(towards.Y * 8.0 + 0.5));
                    extraEntries.Add((id, copy, cell));
                }
            }
            if (echo is { } prev)
            {
                uint echoTarget = InvokeLightningStrikeTarget(player, prev.Player, prev.Centre, 0, now);
                if (echoTarget != 0)
                    extraEntries.Add((echoTarget, prev.Player, prev.Centre));
            }
        }

        List<uint>? additionalTargets = null;
        var seen = new HashSet<uint>();
        if (primaryTarget != 0)
            seen.Add(primaryTarget);
        foreach (var entry in extraEntries)
        {
            if (entry.Target != 0 && seen.Add(entry.Target))
                (additionalTargets ??= []).Add(entry.Target);
        }

        bool primaryHit = false;
        var extraHits = new HashSet<uint>();
        if (primaryTarget != 0 || additionalTargets is { Count: > 0 })
        {
            int reach = Game.WeaponFor(player).Range;
            int stopRange = primaryTarget != 0 && player.Area.Monsters.TryGetValue(primaryTarget, out var pm)
                ? pm.StopRange
                : 0;
            var hitCenter = primaryTarget != 0 && player.Area.Monsters.TryGetValue(primaryTarget, out var pm2)
                ? pm2.Walk.Position(now)
                : aim;

            Action<uint> onHit = target =>
            {
                if (target == primaryTarget)
                    primaryHit = true;
                else
                    extraHits.Add(target);
            };

            InvokeAreaSkillHitForUse(
                player, skillId, gem, from, hitCenter, sequence,
                criticalRoll: shot.CriticalRoll,
                targetId: primaryTarget,
                radiusOverride: reach + stopRange,
                damageMore: repeatMore,
                singleStrikeTarget: primaryTarget,
                onHit: onHit,
                scheduledSession: session,
                cryExerted: shot.IntimidatingCryExerted,
                repeat: repeat,
                additionalStrikeTargets: additionalTargets);
        }

        ProjectileActorKey? primaryExcluded = null;
        if (primaryTarget != 0 && player.Area.Monsters.TryGetValue(primaryTarget, out var primaryMonster))
            primaryExcluded = session.ActorKey(primaryTarget, primaryMonster);

        foreach (var entry in extraEntries)
        {
            ProjectileActorKey? excluded = null;
            if (entry.Target != 0 && player.Area.Monsters.TryGetValue(entry.Target, out var extraMonster))
                excluded = session.ActorKey(entry.Target, extraMonster);
            extras.Add(new ExtraStrikeResult(
                entry.From,
                entry.Aim,
                excluded,
                extraHits.Contains(entry.Target)));
        }

        return (primaryExcluded, primaryHit, extras);
    }

    static uint InvokeLightningStrikeTarget(
        Player player,
        (int X, int Y) from,
        (int X, int Y) aim,
        uint targetId,
        double now)
    {
        if (LightningStrikeTargetMethod is null) return 0;
        var parameters = LightningStrikeTargetMethod.GetParameters();
        var args = new object?[parameters.Length];
        for (int i = 0; i < parameters.Length; i++)
        {
            var p = parameters[i];
            args[i] = p.Name switch
            {
                "player" => player,
                "from" => from,
                "aim" => aim,
                "targetId" => targetId,
                "now" => now,
                _ => p.HasDefaultValue ? p.DefaultValue : GetDefault(p.ParameterType),
            };
        }
        return LightningStrikeTargetMethod.Invoke(null, args) is uint id ? id : 0;
    }

    static (List<uint> Spirits, ((int X, int Y) Player, (int X, int Y) Centre)? Echo) InvokeStrikeExtrasLocked(
        Player player,
        ushort skillId,
        int effect,
        IReadOnlyDictionary<uint, int> ownStats,
        (int X, int Y) playerAt,
        (int X, int Y) centre,
        ushort sequence,
        uint mainTarget,
        double now)
    {
        if (StrikeExtrasLockedMethod is null)
            return ([], null);

        Func<uint> groundTarget = () => InvokeLightningStrikeTarget(player, playerAt, centre, 0, now);
        var parameters = StrikeExtrasLockedMethod.GetParameters();
        var args = new object?[parameters.Length];
        for (int i = 0; i < parameters.Length; i++)
        {
            var p = parameters[i];
            args[i] = p.Name switch
            {
                "player" => player,
                "skillId" => skillId,
                "effect" => effect,
                "ownStats" => ownStats,
                "playerAt" => playerAt,
                "centre" => centre,
                "sequence" => sequence,
                "mainTarget" => mainTarget,
                "now" => now,
                "groundTarget" => groundTarget,
                "recordLocation" => true,
                _ => p.HasDefaultValue ? p.DefaultValue : GetDefault(p.ParameterType),
            };
        }

        if (StrikeExtrasLockedMethod.Invoke(null, args) is not ITuple tuple || tuple.Length < 2)
            return ([], null);

        var spirits = tuple[0] as List<uint> ?? [];
        ((int X, int Y) Player, (int X, int Y) Centre)? echo = null;
        if (tuple[1] is ITuple echoTuple && echoTuple.Length >= 2
            && echoTuple[0] is ValueTuple<int, int> ep
            && echoTuple[1] is ValueTuple<int, int> ec)
        {
            echo = (ep, ec);
        }

        return (spirits, echo);
    }

    static void InvokeAreaSkillHitForUse(
        Player player,
        ushort skillId,
        (ushort Id, int Effect, string Name, int Level, int Quality, uint Gem) gem,
        (int X, int Y) from,
        (int X, int Y) to,
        ushort sequence,
        SkillCriticalRoll? criticalRoll,
        uint targetId,
        int radiusOverride,
        double damageMore,
        uint singleStrikeTarget,
        Action<uint> onHit,
        Game.ProjectileSession scheduledSession,
        bool cryExerted,
        int repeat,
        IReadOnlyList<uint>? additionalStrikeTargets)
    {
        if (AreaSkillHitForUseMethod is null) return;
        var parameters = AreaSkillHitForUseMethod.GetParameters();
        var args = new object?[parameters.Length];
        for (int i = 0; i < parameters.Length; i++)
        {
            var p = parameters[i];
            args[i] = p.Name switch
            {
                "ruthlessUse" => null,
                "player" => player,
                "skillId" => skillId,
                "gem" => gem,
                "from" => from,
                "to" => to,
                "immediate" => true,
                "sequence" => sequence,
                "criticalRoll" => criticalRoll,
                "targetId" => targetId,
                "radiusOverride" => (int?)radiusOverride,
                "damageMore" => damageMore,
                "singleStrikeTarget" => (uint?)singleStrikeTarget,
                "onHit" => onHit,
                "scheduledSession" => scheduledSession,
                "cryExerted" => (bool?)cryExerted,
                "repeat" => repeat,
                "additionalStrikeTargets" => additionalStrikeTargets,
                _ => p.HasDefaultValue ? p.DefaultValue : GetDefault(p.ParameterType),
            };
        }

        if (AreaSkillHitForUseMethod.Invoke(null, args) is Task task && !task.IsCompleted)
            throw new InvalidOperationException("Scheduled Lightning Strike of Kinetic contact must not yield.");
    }

    static object? GetDefault(Type type) =>
        type.IsValueType ? Activator.CreateInstance(type) : null;

    static async Task GiveGemCommand(Player player, string[] args)
    {
        var commands = player.Commands;
        if (commands is null) return;

        int level = 20;
        int quality = 20;
        if (args.Length >= 1 && (!int.TryParse(args[0], out level) || level is < 1 or > 40))
        {
            await commands.Reply("Usage: /lskinetic [level 1-40] [quality 0-23]");
            return;
        }
        if (args.Length >= 2 && (!int.TryParse(args[1], out quality) || quality is < 0 or > 23))
        {
            await commands.Reply("Usage: /lskinetic [level 1-40] [quality 0-23]");
            return;
        }

        var catalog = Game.ItemsFor(player);
        var skills = Game.SkillsFor(player);
        var baseType = catalog.ById(GemBaseId);
        if (baseType is null || catalog.Gem(baseType) is not { } gemType)
        {
            await commands.Reply("Lightning Strike gem base not found in catalog.");
            return;
        }

        var variant = gemType.Variants.FirstOrDefault(v =>
            string.Equals(skills.EffectId(v.Effect), SkillEffectId, StringComparison.Ordinal)
            || string.Equals(v.Name, ActiveSkillName, StringComparison.OrdinalIgnoreCase));
        if (variant is null)
        {
            await commands.Reply(
                "Lightning Strike of Kinetic variant not found. Merge and load the mod's LECE datPatch first.");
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
            await commands.Reply("Could not place Lightning Strike of Kinetic in your inventory.");
            return;
        }

        await Program.Send(player,
            InstanceItems.InventoryChange(
                PlayerInventories.InventoryId(PlayerInventories.MainInventory),
                items.NextRevision(PlayerInventories.MainInventory),
                [],
                [added]),
            "lskinetic gem granted");

        string note = level > gemType.MaxLevel
            ? $" (XP capped at gem max level {gemType.MaxLevel})"
            : "";
        await commands.Reply($"Granted {ActiveSkillName} (lvl {Math.Min(level, gemType.MaxLevel)}, {quality}% quality){note}.");
    }
}
