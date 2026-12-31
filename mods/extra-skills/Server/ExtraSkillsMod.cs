using System.Collections.Concurrent;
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
    }

    public sealed class ExtraSkillsServerSettingsModel
    {
        public SpectralShieldThrowRicochetServerModel SpectralShieldThrowRicochet { get; set; } = new();
    }

    readonly IExtraSkill[] _skills = [new SpectralShieldThrowRicochetSkill()];
    readonly Dictionary<string, IExtraSkill> _skillsByEffect;
    readonly ConcurrentDictionary<Player, long> _seenPlayerVersion = new();
    readonly Lock _settingsGate = new();

    IModContext? _mod;
    string _owner = ExtraSkillsContract.ModId;
    ServerBridgeLite<Player>? _bridge;
    IDisposable? _skillStatsHandle;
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
        GameEventOwners.Own(_owner, InstallResolvedHook());

        foreach (var skill in _skills)
            skill.RegisterCommands(_owner);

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
        lock (_settingsGate)
        {
            _skillStatsHandle?.Dispose();
            _skillStatsHandle = null;
        }
        _bridge?.Dispose();
        _bridge = null;
        _seenPlayerVersion.Clear();
        _mod = null;
    }

    ExtraSkillsSettingsSnapshot ReadSettingsSnapshot(IModContext mod)
    {
        try
        {
            var model = mod.Settings<ExtraSkillsServerSettingsModel>();
            var sst = model?.SpectralShieldThrowRicochet ?? new();
            return new ExtraSkillsSettingsSnapshot(
                new SpectralShieldThrowRicochetSettings(
                    sst.BaseChains,
                    sst.BaseTerrainBounces,
                    sst.BouncesPer20Quality)).Clamp();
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
        return new ExtraSkillsServerSettingsModel
        {
            SpectralShieldThrowRicochet = new SpectralShieldThrowRicochetServerModel
            {
                BaseChains = sst.BaseChains,
                BaseTerrainBounces = sst.BaseTerrainBounces,
                BouncesPer20Quality = sst.BouncesPer20Quality,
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
        string? effectId = Game.SkillsFor(player).EffectId(effect);
        if (effectId is null || !_skillsByEffect.TryGetValue(effectId, out var skill))
            return;

        skill.ApplySkillStats(player, skillId, effect, level, quality, gem, host, own, CurrentSettings());
    }

    IDisposable InstallResolvedHook()
    {
        lock (HookGate)
        {
            var previous = GatewayProjectileSkillProfiles.ResolvedHook;
            Func<string, ProjectileProfile, Func<uint, int>, ProjectileProfile>? handler = null;
            handler = (effect, profile, get) =>
            {
                if (previous is not null)
                    profile = previous(effect, profile, get);
                if (_skillsByEffect.TryGetValue(effect, out var skill))
                    return skill.TransformProjectileProfile(effect, profile, get, CurrentSettings());
                return profile;
            };
            GatewayProjectileSkillProfiles.ResolvedHook = handler;
            return new HookRegistration(handler, previous);
        }
    }

    sealed class HookRegistration(
        Func<string, ProjectileProfile, Func<uint, int>, ProjectileProfile> handler,
        Func<string, ProjectileProfile, Func<uint, int>, ProjectileProfile>? previous) : IDisposable
    {
        int _disposed;
        public void Dispose()
        {
            if (Interlocked.Exchange(ref _disposed, 1) != 0) return;
            lock (HookGate)
            {
                if (ReferenceEquals(GatewayProjectileSkillProfiles.ResolvedHook, handler))
                    GatewayProjectileSkillProfiles.ResolvedHook = previous;
            }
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
        if (player.Closed || player.LeavingArea) return;
        await SendStateSyncAsync(player).ConfigureAwait(false);
    }

    Task OnPlayerTick(Player player, double seconds)
    {
        if (_disposed || player.Closed || player.LeavingArea) return Task.CompletedTask;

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
