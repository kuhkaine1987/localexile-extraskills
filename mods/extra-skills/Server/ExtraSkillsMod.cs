using System.Collections.Concurrent;
using System.Reflection;
using ExtraSkills.Server.Skills;
using ExtraSkills.Shared;
using GameServer.Core.Projectiles;
using GameServer.Core.Protocol.Instance;
using GameServer.Modding;
using LocalExile.Client.ServerBridge.Lite;

namespace ExtraSkills.Server;

/// <summary>
/// Server half of the dual-side Extra Skills mod (pure managed, zero <c>rawAccess</c>).
/// Hosts modular custom skill gems, applies live per-skill settings via <see cref="GameHooks.SkillStats"/>
/// and <see cref="GatewayProjectileSkillProfiles.ResolvedHook"/>, and syncs settings bidirectionally
/// with Waypoint (<c>data/mods/extra-skills.json</c>) and LECE Pause Menu → Mods.
/// </summary>
public sealed class ExtraSkillsMod : IMod, IDisposable
{
    const byte HostRulesetId = LiteWireCodec.DefaultHostRulesetId; // 0xA0

    static readonly Lock HookGate = new();

    /// <summary>Host-bound settings model matching <c>settings.json</c> group/property names.</summary>
    public sealed class SpectralShieldThrowRicochetServerModel
    {
        public int BaseChains { get; set; } = ExtraSkillsContract.SstDefaultBaseChains;
        public int BaseTerrainBounces { get; set; } = ExtraSkillsContract.SstDefaultBaseTerrainBounces;
        public int BouncesPer20Quality { get; set; } = ExtraSkillsContract.SstDefaultBouncesPer20Quality;
        public int ArcaneMightPct { get; set; } = ExtraSkillsContract.DefaultArcaneMightPct;
    }

    public sealed class SpectralShieldThrowVolleyServerModel
    {
        public int BaseAdditionalProjectiles { get; set; } = ExtraSkillsContract.VolleyDefaultBaseAdditionalProjectiles;
        public int BaseChains { get; set; } = ExtraSkillsContract.VolleyDefaultBaseChains;
        public int BaseTerrainBounces { get; set; } = ExtraSkillsContract.VolleyDefaultBaseTerrainBounces;
        public int BouncesPer20Quality { get; set; } = ExtraSkillsContract.VolleyDefaultBouncesPer20Quality;
        public int ArcaneMightPct { get; set; } = ExtraSkillsContract.DefaultArcaneMightPct;
    }

    public sealed class FrostLashServerModel
    {
        public int BonusChains { get; set; } = ExtraSkillsContract.FrostLashDefaultBonusChains;
        public int ChainsPer20Quality { get; set; } = ExtraSkillsContract.FrostLashDefaultChainsPer20Quality;
        public int ChanceToFreezePct { get; set; } = ExtraSkillsContract.FrostLashDefaultChanceToFreezePct;
        public int ArcaneMightPct { get; set; } = ExtraSkillsContract.DefaultArcaneMightPct;
    }

    public sealed class SpectralThrowReboundingServerModel
    {
        public int BaseAdditionalProjectiles { get; set; } = ExtraSkillsContract.ReboundingDefaultBaseAdditionalProjectiles;
        public int BaseChains { get; set; } = ExtraSkillsContract.ReboundingDefaultBaseChains;
        public int BaseTerrainBounces { get; set; } = ExtraSkillsContract.ReboundingDefaultBaseTerrainBounces;
        public int BouncesPer20Quality { get; set; } = ExtraSkillsContract.ReboundingDefaultBouncesPer20Quality;
        public int ArcaneMightPct { get; set; } = ExtraSkillsContract.DefaultArcaneMightPct;
    }

    public sealed class KineticBladesServerModel
    {
        public int BaseExplosions { get; set; } = ExtraSkillsContract.KineticBladesDefaultBaseExplosions;
        public int ExplosionsPer20Quality { get; set; } = ExtraSkillsContract.KineticBladesDefaultExplosionsPer20Quality;
        public int ArcaneMightPct { get; set; } = ExtraSkillsContract.DefaultArcaneMightPct;
    }

    public sealed class LightningStrikeKineticServerModel
    {
        public int BonusProjectiles { get; set; } = ExtraSkillsContract.LsKineticDefaultBonusProjectiles;
        public int BonusZigZags { get; set; } = ExtraSkillsContract.LsKineticDefaultBonusZigZags;
        public int ProjectilesPer20Quality { get; set; } = ExtraSkillsContract.LsKineticDefaultProjectilesPer20Quality;
        public int ArcaneMightPct { get; set; } = ExtraSkillsContract.DefaultArcaneMightPct;
    }

    public sealed class LeapSlamFreedomServerModel
    {
        public int JumpRangeCells { get; set; } = ExtraSkillsContract.LeapSlamFreedomDefaultJumpRangeCells;
        public int BaseRadius { get; set; } = ExtraSkillsContract.LeapSlamFreedomDefaultBaseRadius;
        public int ArcaneMightPct { get; set; } = ExtraSkillsContract.DefaultArcaneMightPct;
    }

    public sealed class ExtraSkillsServerSettingsModel
    {
        public SpectralShieldThrowRicochetServerModel SpectralShieldThrowRicochet { get; set; } = new();
        public SpectralShieldThrowVolleyServerModel SpectralShieldThrowVolley { get; set; } = new();
        public FrostLashServerModel FrostLash { get; set; } = new();
        public SpectralThrowReboundingServerModel SpectralThrowRebounding { get; set; } = new();
        public KineticBladesServerModel KineticBlades { get; set; } = new();
        public LightningStrikeKineticServerModel LightningStrikeKinetic { get; set; } = new();
        public LeapSlamFreedomServerModel LeapSlamFreedom { get; set; } = new();
    }

    readonly IExtraSkill[] _skills =
    [
        new SpectralShieldThrowRicochetSkill(),
        new SpectralShieldThrowVolleySkill(),
        new FrostLashSkill(),
        new SpectralThrowReboundingSkill(),
        new KineticBladesSkill(),
        new LightningStrikeKineticSkill(),
        new LeapSlamFreedomSkill(),
    ];
    readonly Dictionary<string, IExtraSkill> _skillsByEffect;
    readonly ConcurrentDictionary<Player, long> _seenPlayerVersion = new();
    readonly Lock _settingsGate = new();

    IModContext? _mod;
    string _owner = ExtraSkillsContract.ModId;
    ServerBridgeLite<Player>? _bridge;
    IDisposable? _skillStatsHandle;
    Func<string, ProjectileProfile, Func<uint, int>, ProjectileProfile>? _resolvedHandler;
    Func<string, ProjectileProfile, Func<uint, int>, ProjectileProfile>? _previousResolvedHandler;
    ExtraSkillsSettingsSnapshot _settings = ExtraSkillsSettingsSnapshot.Default;
    long _settingsVersion = 1;
    bool _disposed;

    public ExtraSkillsMod()
    {
        _skillsByEffect = _skills.ToDictionary(s => s.EffectId, StringComparer.Ordinal);
    }

    public void Load(IModContext mod)
    {
        _mod = mod;
        _owner = mod.Manifest.Id;
        _disposed = false;
        _settings = ReadSettingsSnapshot(mod);
        _seenPlayerVersion.Clear();

        InstallSkillStatsHook();
        EnsureResolvedHookInstalled(isInitial: true);
        GameEventOwners.Own(_owner, new ActionDisposable(UninstallResolvedHook));

        foreach (var skill in _skills)
        {
            skill.RegisterCommands(_owner);
            if (skill is LightningStrikeKineticSkill lsKinetic)
                lsKinetic.RegisterDefinition();
        }

        var bridge = ServerBridgeLite.Create<Player>(
            channel: ExtraSkillsContract.ModId,
            sendFullPacketAsync: static (player, packet, log) => Program.Send(player, packet, log),
            clientModId: ExtraSkillsContract.ModId,
            isClientClosed: static player => player.Closed || player.LeavingArea,
            getConnectionKey: static player => $"{player.Connection.Remote}#{player.Id}",
            sendChatReplyAsync: static (player, text) =>
                player.Commands is { } commands ? commands.Reply(text) : Task.CompletedTask,
            onError: (where, ex) => Console.WriteLine($"[{_owner}] bridge {where} failed: {ex.Message}"));
        _bridge = bridge;

        bridge.OnPluginReady(async (player, _, _) =>
            await SendStateSyncAsync(player).ConfigureAwait(false));

        bridge.On<UpdateExtraSkillsSettingsMessage>(async (player, msg) =>
            await HandleClientSettingsUpdateAsync(player, msg.Settings).ConfigureAwait(false));

        global::Client.OnRuleset(_owner, HostRulesetId, async (channel, innerPayload) =>
        {
            byte[] fullPacket = LiteWireCodec.EncodeFullRulesetPacket(
                LiteWireCodec.ClientRulesetOpcode,
                HostRulesetId,
                innerPayload.Span);
            return await bridge.TryHandleRulesetActionAsync(channel.Player, fullPacket).ConfigureAwait(false);
        });

        global::Client.OnCommand(_owner, async (channel, line) =>
            await bridge.TryHandleChatCommandAsync(channel.Player, line).ConfigureAwait(false));

        GameEvents.ClientReady.Add(_owner, OnClientReady);
        GameEvents.AreaTick.Add(_owner, GameEvents.Always(OnPlayerTick));
        GameEvents.PlayerLeaving.Add(_owner, OnPlayerLeaving);

        GameEvents.Command(_owner, "extraskills",
            "/extraskills [reset] (show or reset Extra Skills settings)",
            OnExtraSkillsCommand);

        Console.WriteLine(
            $"[{_owner}] Loaded {_skills.Length} skill(s) (native bounce reset: {SpectralShieldThrowRicochetSkill.HasNativeBounceReset}).");
    }

    public void Dispose()
    {
        _disposed = true;
        UninstallResolvedHook();
        lock (_settingsGate)
        {
            _skillStatsHandle?.Dispose();
            _skillStatsHandle = null;
        }
        _bridge?.Dispose();
        _bridge = null;
        _seenPlayerVersion.Clear();
        foreach (var skill in _skills)
        {
            if (skill is IDisposable disposable)
                disposable.Dispose();
        }
        _mod = null;
    }

    ExtraSkillsSettingsSnapshot ReadSettingsSnapshot(IModContext mod)
    {
        try
        {
            var model = mod.Settings<ExtraSkillsServerSettingsModel>();
            var sst = model?.SpectralShieldThrowRicochet ?? new();
            var volley = model?.SpectralShieldThrowVolley ?? new();
            var frost = model?.FrostLash ?? new();
            var rebounding = model?.SpectralThrowRebounding ?? new();
            var kinetic = model?.KineticBlades ?? new();
            var lsKinetic = model?.LightningStrikeKinetic ?? new();
            var leapFreedom = model?.LeapSlamFreedom ?? new();
            return new ExtraSkillsSettingsSnapshot(
                new SpectralShieldThrowRicochetSettings(
                    sst.BaseChains,
                    sst.BaseTerrainBounces,
                    sst.BouncesPer20Quality,
                    sst.ArcaneMightPct),
                new SpectralShieldThrowVolleySettings(
                    volley.BaseAdditionalProjectiles,
                    volley.BaseChains,
                    volley.BaseTerrainBounces,
                    volley.BouncesPer20Quality,
                    volley.ArcaneMightPct),
                new FrostLashSettings(
                    frost.BonusChains,
                    frost.ChainsPer20Quality,
                    frost.ChanceToFreezePct,
                    frost.ArcaneMightPct),
                new SpectralThrowReboundingSettings(
                    rebounding.BaseAdditionalProjectiles,
                    rebounding.BaseChains,
                    rebounding.BaseTerrainBounces,
                    rebounding.BouncesPer20Quality,
                    rebounding.ArcaneMightPct),
                new KineticBladesSettings(
                    kinetic.BaseExplosions,
                    kinetic.ExplosionsPer20Quality,
                    kinetic.ArcaneMightPct),
                new LightningStrikeKineticSettings(
                    lsKinetic.BonusProjectiles,
                    lsKinetic.BonusZigZags,
                    lsKinetic.ProjectilesPer20Quality,
                    lsKinetic.ArcaneMightPct),
                new LeapSlamFreedomSettings(
                    leapFreedom.JumpRangeCells,
                    leapFreedom.BaseRadius,
                    leapFreedom.ArcaneMightPct)).Clamp();
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[{_owner}] Failed to read settings, using defaults: {ex.Message}");
            return ExtraSkillsSettingsSnapshot.Default;
        }
    }

    ExtraSkillsSettingsSnapshot CurrentSettings() => Volatile.Read(ref _settings);

    static ExtraSkillsServerSettingsModel ToServerModel(ExtraSkillsSettingsSnapshot snapshot)
    {
        var sst = snapshot.Sst;
        var volley = snapshot.Volley;
        var frost = snapshot.Frost;
        var rebounding = snapshot.Rebounding;
        var kinetic = snapshot.Kinetic;
        var lsKinetic = snapshot.LsKinetic;
        var leapFreedom = snapshot.LeapFreedom;
        return new ExtraSkillsServerSettingsModel
        {
            SpectralShieldThrowRicochet = new SpectralShieldThrowRicochetServerModel
            {
                BaseChains = sst.BaseChains,
                BaseTerrainBounces = sst.BaseTerrainBounces,
                BouncesPer20Quality = sst.BouncesPer20Quality,
                ArcaneMightPct = sst.ArcaneMightPct,
            },
            SpectralShieldThrowVolley = new SpectralShieldThrowVolleyServerModel
            {
                BaseAdditionalProjectiles = volley.BaseAdditionalProjectiles,
                BaseChains = volley.BaseChains,
                BaseTerrainBounces = volley.BaseTerrainBounces,
                BouncesPer20Quality = volley.BouncesPer20Quality,
                ArcaneMightPct = volley.ArcaneMightPct,
            },
            FrostLash = new FrostLashServerModel
            {
                BonusChains = frost.BonusChains,
                ChainsPer20Quality = frost.ChainsPer20Quality,
                ChanceToFreezePct = frost.ChanceToFreezePct,
                ArcaneMightPct = frost.ArcaneMightPct,
            },
            SpectralThrowRebounding = new SpectralThrowReboundingServerModel
            {
                BaseAdditionalProjectiles = rebounding.BaseAdditionalProjectiles,
                BaseChains = rebounding.BaseChains,
                BaseTerrainBounces = rebounding.BaseTerrainBounces,
                BouncesPer20Quality = rebounding.BouncesPer20Quality,
                ArcaneMightPct = rebounding.ArcaneMightPct,
            },
            KineticBlades = new KineticBladesServerModel
            {
                BaseExplosions = kinetic.BaseExplosions,
                ExplosionsPer20Quality = kinetic.ExplosionsPer20Quality,
                ArcaneMightPct = kinetic.ArcaneMightPct,
            },
            LightningStrikeKinetic = new LightningStrikeKineticServerModel
            {
                BonusProjectiles = lsKinetic.BonusProjectiles,
                BonusZigZags = lsKinetic.BonusZigZags,
                ProjectilesPer20Quality = lsKinetic.ProjectilesPer20Quality,
                ArcaneMightPct = lsKinetic.ArcaneMightPct,
            },
            LeapSlamFreedom = new LeapSlamFreedomServerModel
            {
                JumpRangeCells = leapFreedom.JumpRangeCells,
                BaseRadius = leapFreedom.BaseRadius,
                ArcaneMightPct = leapFreedom.ArcaneMightPct,
            },
        };
    }

    void InstallSkillStatsHook()
    {
        lock (_settingsGate)
        {
            if (_disposed) return;
            _skillStatsHandle?.Dispose();
            _skillStatsHandle = GameHooks.SkillStats.Add(_owner, OnSkillStats);
        }
    }

    void OnSkillStats(
        Player player,
        ushort skillId,
        int effect,
        int level,
        int quality,
        Item gem,
        Item host,
        Dictionary<uint, int> own)
    {
        EnsureResolvedHookInstalled();
        string? effectId = Game.SkillsFor(player).EffectId(effect);
        if (effectId is null || !_skillsByEffect.TryGetValue(effectId, out var skill))
            return;

        skill.ApplySkillStats(player, skillId, effect, level, quality, gem, host, own, CurrentSettings());
    }

    public void EnsureResolvedHookInstalled(bool isInitial = false)
    {
        var current = GatewayProjectileSkillProfiles.ResolvedHook;
        var active = Volatile.Read(ref _resolvedHandler);
        if (active is not null && ReferenceEquals(current, active))
            return;

        bool reChained = false;
        string? wrappedName = null;
        lock (HookGate)
        {
            if (_disposed) return;
            current = GatewayProjectileSkillProfiles.ResolvedHook;
            if (_resolvedHandler is not null
                && (ReferenceEquals(current, _resolvedHandler)
                    || ContainsDelegate(current, _resolvedHandler)))
            {
                return;
            }

            var previous = current;
            Func<string, ProjectileProfile, Func<uint, int>, ProjectileProfile> handler = (effect, profile, get) =>
            {
                if (previous is not null)
                    profile = previous(effect, profile, get);
                if (_skillsByEffect.TryGetValue(effect, out var skill))
                    return skill.TransformProjectileProfile(effect, profile, get, CurrentSettings());
                return profile;
            };
            Volatile.Write(ref _resolvedHandler, handler);
            _previousResolvedHandler = previous;
            GatewayProjectileSkillProfiles.ResolvedHook = handler;

            if (!isInitial)
            {
                reChained = true;
                wrappedName = previous is { Method: { } m }
                    ? $"{m.DeclaringType?.Name ?? "<unknown>"}.{m.Name}"
                    : "null";
                Interlocked.Increment(ref _settingsVersion);
            }
        }

        if (reChained)
        {
            Console.WriteLine(
                $"[{_owner}] Re-chained GatewayProjectileSkillProfiles.ResolvedHook over {wrappedName}.");
        }
    }

    void UninstallResolvedHook()
    {
        lock (HookGate)
        {
            var handler = Volatile.Read(ref _resolvedHandler);
            if (handler is not null && ReferenceEquals(GatewayProjectileSkillProfiles.ResolvedHook, handler))
                GatewayProjectileSkillProfiles.ResolvedHook = _previousResolvedHandler;
            Volatile.Write(ref _resolvedHandler, null);
            _previousResolvedHandler = null;
        }
    }

    static bool ContainsDelegate(Delegate? root, Delegate target) =>
        ContainsDelegate(root, target, 0, new HashSet<object>(ReferenceEqualityComparer.Instance));

    static bool ContainsDelegate(Delegate? root, Delegate target, int depth, HashSet<object> visited)
    {
        if (root is null || depth > 6) return false;
        if (ReferenceEquals(root, target)) return true;

        var invocationList = root.GetInvocationList();
        if (invocationList.Length > 1)
        {
            foreach (var entry in invocationList)
                if (ContainsDelegate(entry, target, depth + 1, visited))
                    return true;
            return false;
        }

        object? holder = root.Target;
        if (holder is null || !visited.Add(holder)) return false;

        foreach (var field in holder.GetType().GetFields(
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
        {
            if (!typeof(Delegate).IsAssignableFrom(field.FieldType)) continue;
            if (field.GetValue(holder) is Delegate nested
                && ContainsDelegate(nested, target, depth + 1, visited))
            {
                return true;
            }
        }

        return false;
    }

    sealed class ActionDisposable(Action action) : IDisposable
    {
        int _disposed;
        public void Dispose()
        {
            if (Interlocked.Exchange(ref _disposed, 1) == 0)
                action();
        }
    }

    async Task HandleClientSettingsUpdateAsync(Player player, ExtraSkillsSettingsSnapshot? incoming)
    {
        var clamped = (incoming ?? ExtraSkillsSettingsSnapshot.Default).Clamp();
        if (!ApplyNewSettings(clamped))
        {
            await SendStateSyncAsync(player).ConfigureAwait(false);
            return;
        }

        if (!player.Closed && !player.LeavingArea)
        {
            try { await Game.SendSkills(player).ConfigureAwait(false); }
            catch (Exception ex) { Console.WriteLine($"[{_owner}] SendSkills failed: {ex.Message}"); }
            await SendStateSyncAsync(player).ConfigureAwait(false);
        }
    }

    bool ApplyNewSettings(ExtraSkillsSettingsSnapshot clamped)
    {
        bool changed;
        lock (_settingsGate)
        {
            if (_disposed || _settings == clamped)
                return false;

            _settings = clamped;
            changed = true;
            Interlocked.Increment(ref _settingsVersion);
            _skillStatsHandle?.Dispose();
            _skillStatsHandle = GameHooks.SkillStats.Add(_owner, OnSkillStats);
        }

        if (changed && _mod is { } mod)
        {
            try
            {
                mod.SaveSettings(ToServerModel(clamped));
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[{_owner}] Failed to persist settings: {ex.Message}");
            }
        }

        return changed;
    }

    async Task OnClientReady(Player player)
    {
        EnsureResolvedHookInstalled();
        if (player.Closed || player.LeavingArea) return;
        await SendStateSyncAsync(player).ConfigureAwait(false);
    }

    Task OnPlayerTick(Player player, double seconds)
    {
        if (_disposed || player.Closed || player.LeavingArea) return Task.CompletedTask;
        EnsureResolvedHookInstalled();

        long version = Volatile.Read(ref _settingsVersion);
        if (_seenPlayerVersion.TryGetValue(player, out long seen) && seen == version)
            return Task.CompletedTask;

        _seenPlayerVersion[player] = version;
        return RefreshPlayerAsync(player);
    }

    async Task RefreshPlayerAsync(Player player)
    {
        if (_disposed || player.Closed || player.LeavingArea) return;
        try { await Game.SendSkills(player).ConfigureAwait(false); }
        catch (Exception ex) { Console.WriteLine($"[{_owner}] SendSkills failed: {ex.Message}"); }
        await SendStateSyncAsync(player).ConfigureAwait(false);
    }

    Task OnPlayerLeaving(Player player, string reason)
    {
        _seenPlayerVersion.TryRemove(player, out _);
        _bridge?.Remove(player);
        return Task.CompletedTask;
    }

    async Task SendStateSyncAsync(Player player)
    {
        if (_bridge is null || player.Closed || player.LeavingArea) return;
        await _bridge.TrySendAsync(player, new ExtraSkillsSettingsSyncMessage(CurrentSettings()))
            .ConfigureAwait(false);
    }

    async Task OnExtraSkillsCommand(Player player, string[] args)
    {
        var commands = player.Commands;
        if (commands is null) return;

        if (args.Length >= 1 && args[0].Equals("reset", StringComparison.OrdinalIgnoreCase))
        {
            bool changed = ApplyNewSettings(ExtraSkillsSettingsSnapshot.Default);
            if (changed)
            {
                await RefreshPlayerAsync(player).ConfigureAwait(false);
                await commands.Reply("Extra Skills settings reset to defaults.");
            }
            else
            {
                await commands.Reply("Extra Skills settings are already at defaults.");
            }
            return;
        }

        var snapshot = CurrentSettings();
        foreach (var skill in _skills)
            await commands.Reply(skill.FormatSettingsSummary(snapshot));
    }
}
