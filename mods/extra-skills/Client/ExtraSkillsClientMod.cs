using System.Globalization;
using System.Text.Json;
using ExtraSkills.Shared;
using LocalExile.Client.Sdk;

namespace ExtraSkills.Client;

/// <summary>
/// Pure-managed LECE client half of the dual-side Extra Skills mod (zero <c>rawAccess</c>).
/// Synchronizes per-skill settings between the server (<c>data/mods/extra-skills.json</c>) and
/// Pause Menu → Mods using raw dotted keys to avoid self-contained ALC System.Text.Json attribute issues
/// and without pinning the collectible ALC with static JSON serializer caches.
/// </summary>
public sealed class ExtraSkillsClientMod : IClientMod
{
    private IClientContext? _context;
    private ExtraSkillsSettingsSnapshot _lastSynced = ExtraSkillsSettingsSnapshot.Default;
    private bool _synced;
    private bool _suppressSettingsChanged;
    private bool _unloading;

    public void Load(IClientContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        _context = context;
        _unloading = false;
        _synced = false;
        _lastSynced = ExtraSkillsSettingsSnapshot.Default;

        context.Settings.Changed += OnSettingsChanged;
        context.Game.Lifecycle.Disconnected += OnDisconnected;
        context.TrackDisposable(context.Net.OnGameThread<ExtraSkillsSettingsSyncMessage>(OnServerStateSync));

        context.Logger.Info("Extra Skills client plugin loaded (managed settings sync, rawAccess=false).");
    }

    public void Unload()
    {
        _unloading = true;
        if (_context is { } ctx)
        {
            ctx.Settings.Changed -= OnSettingsChanged;
            ctx.Game.Lifecycle.Disconnected -= OnDisconnected;
        }

        _synced = false;
        _lastSynced = ExtraSkillsSettingsSnapshot.Default;
        _context = null;
    }

    private void OnDisconnected(string? _)
    {
        _synced = false;
        _lastSynced = ExtraSkillsSettingsSnapshot.Default;
    }

    private void OnServerStateSync(ExtraSkillsSettingsSyncMessage sync)
    {
        if (_unloading || _context is not { } ctx)
            return;

        ExtraSkillsSettingsSnapshot incoming = (sync.Settings ?? ExtraSkillsSettingsSnapshot.Default).Clamp();
        _synced = true;
        _lastSynced = incoming;

        IReadOnlyDictionary<string, object?> rawValues = ctx.Settings.GetRawValues();
        ExtraSkillsSettingsSnapshot current = ReadSettingsFromRaw(rawValues, fallback: incoming);

        bool needsWrite =
            !HasExactInt(rawValues, ExtraSkillsContract.SstBaseChainsKey, incoming.Sst.BaseChains)
            || !HasExactInt(rawValues, ExtraSkillsContract.SstBaseTerrainBouncesKey, incoming.Sst.BaseTerrainBounces)
            || !HasExactInt(rawValues, ExtraSkillsContract.SstBouncesPer20QualityKey, incoming.Sst.BouncesPer20Quality)
            || !HasExactInt(rawValues, ExtraSkillsContract.SstArcaneMightPctKey, incoming.Sst.ArcaneMightPct)
            || !HasExactInt(rawValues, ExtraSkillsContract.VolleyBaseAdditionalProjectilesKey, incoming.Volley.BaseAdditionalProjectiles)
            || !HasExactInt(rawValues, ExtraSkillsContract.VolleyBaseChainsKey, incoming.Volley.BaseChains)
            || !HasExactInt(rawValues, ExtraSkillsContract.VolleyBaseTerrainBouncesKey, incoming.Volley.BaseTerrainBounces)
            || !HasExactInt(rawValues, ExtraSkillsContract.VolleyBouncesPer20QualityKey, incoming.Volley.BouncesPer20Quality)
            || !HasExactInt(rawValues, ExtraSkillsContract.VolleyArcaneMightPctKey, incoming.Volley.ArcaneMightPct)
            || !HasExactInt(rawValues, ExtraSkillsContract.FrostLashBonusChainsKey, incoming.Frost.BonusChains)
            || !HasExactInt(rawValues, ExtraSkillsContract.FrostLashChainsPer20QualityKey, incoming.Frost.ChainsPer20Quality)
            || !HasExactInt(rawValues, ExtraSkillsContract.FrostLashChanceToFreezePctKey, incoming.Frost.ChanceToFreezePct)
            || !HasExactInt(rawValues, ExtraSkillsContract.FrostLashArcaneMightPctKey, incoming.Frost.ArcaneMightPct)
            || !HasExactInt(rawValues, ExtraSkillsContract.ReboundingBaseAdditionalProjectilesKey, incoming.Rebounding.BaseAdditionalProjectiles)
            || !HasExactInt(rawValues, ExtraSkillsContract.ReboundingBaseChainsKey, incoming.Rebounding.BaseChains)
            || !HasExactInt(rawValues, ExtraSkillsContract.ReboundingBaseTerrainBouncesKey, incoming.Rebounding.BaseTerrainBounces)
            || !HasExactInt(rawValues, ExtraSkillsContract.ReboundingBouncesPer20QualityKey, incoming.Rebounding.BouncesPer20Quality)
            || !HasExactInt(rawValues, ExtraSkillsContract.ReboundingArcaneMightPctKey, incoming.Rebounding.ArcaneMightPct)
            || TryGetValueIgnoreCase(rawValues, "spectralThrowRebounding.rangePerLegCells", out _)
            || !HasExactInt(rawValues, ExtraSkillsContract.KineticBladesBaseExplosionsKey, incoming.Kinetic.BaseExplosions)
            || !HasExactInt(rawValues, ExtraSkillsContract.KineticBladesExplosionsPer20QualityKey, incoming.Kinetic.ExplosionsPer20Quality)
            || !HasExactInt(rawValues, ExtraSkillsContract.KineticBladesArcaneMightPctKey, incoming.Kinetic.ArcaneMightPct)
            || !HasExactInt(rawValues, ExtraSkillsContract.LsKineticBonusProjectilesKey, incoming.LsKinetic.BonusProjectiles)
            || !HasExactInt(rawValues, ExtraSkillsContract.LsKineticBonusZigZagsKey, incoming.LsKinetic.BonusZigZags)
            || !HasExactInt(rawValues, ExtraSkillsContract.LsKineticProjectilesPer20QualityKey, incoming.LsKinetic.ProjectilesPer20Quality)
            || !HasExactInt(rawValues, ExtraSkillsContract.LsKineticArcaneMightPctKey, incoming.LsKinetic.ArcaneMightPct)
            || !HasExactInt(rawValues, ExtraSkillsContract.LeapSlamFreedomJumpRangeCellsKey, incoming.LeapFreedom.JumpRangeCells)
            || !HasExactInt(rawValues, ExtraSkillsContract.LeapSlamFreedomBaseRadiusKey, incoming.LeapFreedom.BaseRadius)
            || !HasExactInt(rawValues, ExtraSkillsContract.LeapSlamFreedomArcaneMightPctKey, incoming.LeapFreedom.ArcaneMightPct)
            || current != incoming;

        if (!needsWrite)
            return;

        var updated = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
        foreach (var kv in rawValues)
        {
            // Keep unrelated raw keys while normalizing Extra Skills group values onto flat dotted keys
            // matching LECE's ModConfigMenuService schema parser.
            if (string.Equals(kv.Key, ExtraSkillsContract.SstGroupKey, StringComparison.OrdinalIgnoreCase)
                || string.Equals(kv.Key, ExtraSkillsContract.VolleyGroupKey, StringComparison.OrdinalIgnoreCase)
                || string.Equals(kv.Key, ExtraSkillsContract.FrostLashGroupKey, StringComparison.OrdinalIgnoreCase)
                || string.Equals(kv.Key, ExtraSkillsContract.ReboundingGroupKey, StringComparison.OrdinalIgnoreCase)
                || string.Equals(kv.Key, ExtraSkillsContract.KineticBladesGroupKey, StringComparison.OrdinalIgnoreCase)
                || string.Equals(kv.Key, ExtraSkillsContract.LightningStrikeKineticGroupKey, StringComparison.OrdinalIgnoreCase)
                || string.Equals(kv.Key, ExtraSkillsContract.LeapSlamFreedomGroupKey, StringComparison.OrdinalIgnoreCase)
                || string.Equals(kv.Key, "spectralThrowRebounding.rangePerLegCells", StringComparison.OrdinalIgnoreCase))
                continue;
            updated[kv.Key] = kv.Value;
        }

        updated[ExtraSkillsContract.SstBaseChainsKey] = incoming.Sst.BaseChains;
        updated[ExtraSkillsContract.SstBaseTerrainBouncesKey] = incoming.Sst.BaseTerrainBounces;
        updated[ExtraSkillsContract.SstBouncesPer20QualityKey] = incoming.Sst.BouncesPer20Quality;
        updated[ExtraSkillsContract.SstArcaneMightPctKey] = incoming.Sst.ArcaneMightPct;

        updated[ExtraSkillsContract.VolleyBaseAdditionalProjectilesKey] = incoming.Volley.BaseAdditionalProjectiles;
        updated[ExtraSkillsContract.VolleyBaseChainsKey] = incoming.Volley.BaseChains;
        updated[ExtraSkillsContract.VolleyBaseTerrainBouncesKey] = incoming.Volley.BaseTerrainBounces;
        updated[ExtraSkillsContract.VolleyBouncesPer20QualityKey] = incoming.Volley.BouncesPer20Quality;
        updated[ExtraSkillsContract.VolleyArcaneMightPctKey] = incoming.Volley.ArcaneMightPct;

        updated[ExtraSkillsContract.FrostLashBonusChainsKey] = incoming.Frost.BonusChains;
        updated[ExtraSkillsContract.FrostLashChainsPer20QualityKey] = incoming.Frost.ChainsPer20Quality;
        updated[ExtraSkillsContract.FrostLashChanceToFreezePctKey] = incoming.Frost.ChanceToFreezePct;
        updated[ExtraSkillsContract.FrostLashArcaneMightPctKey] = incoming.Frost.ArcaneMightPct;

        updated[ExtraSkillsContract.ReboundingBaseAdditionalProjectilesKey] = incoming.Rebounding.BaseAdditionalProjectiles;
        updated[ExtraSkillsContract.ReboundingBaseChainsKey] = incoming.Rebounding.BaseChains;
        updated[ExtraSkillsContract.ReboundingBaseTerrainBouncesKey] = incoming.Rebounding.BaseTerrainBounces;
        updated[ExtraSkillsContract.ReboundingBouncesPer20QualityKey] = incoming.Rebounding.BouncesPer20Quality;
        updated[ExtraSkillsContract.ReboundingArcaneMightPctKey] = incoming.Rebounding.ArcaneMightPct;

        updated[ExtraSkillsContract.KineticBladesBaseExplosionsKey] = incoming.Kinetic.BaseExplosions;
        updated[ExtraSkillsContract.KineticBladesExplosionsPer20QualityKey] = incoming.Kinetic.ExplosionsPer20Quality;
        updated[ExtraSkillsContract.KineticBladesArcaneMightPctKey] = incoming.Kinetic.ArcaneMightPct;

        updated[ExtraSkillsContract.LsKineticBonusProjectilesKey] = incoming.LsKinetic.BonusProjectiles;
        updated[ExtraSkillsContract.LsKineticBonusZigZagsKey] = incoming.LsKinetic.BonusZigZags;
        updated[ExtraSkillsContract.LsKineticProjectilesPer20QualityKey] = incoming.LsKinetic.ProjectilesPer20Quality;
        updated[ExtraSkillsContract.LsKineticArcaneMightPctKey] = incoming.LsKinetic.ArcaneMightPct;

        updated[ExtraSkillsContract.LeapSlamFreedomJumpRangeCellsKey] = incoming.LeapFreedom.JumpRangeCells;
        updated[ExtraSkillsContract.LeapSlamFreedomBaseRadiusKey] = incoming.LeapFreedom.BaseRadius;
        updated[ExtraSkillsContract.LeapSlamFreedomArcaneMightPctKey] = incoming.LeapFreedom.ArcaneMightPct;

        _suppressSettingsChanged = true;
        try
        {
            ctx.Settings.SaveRawValues(updated);
        }
        finally
        {
            _suppressSettingsChanged = false;
        }
    }

    private void OnSettingsChanged()
    {
        if (_unloading || _suppressSettingsChanged || !_synced || _context is not { } ctx)
            return;

        ExtraSkillsSettingsSnapshot parsed = ReadSettingsFromRaw(ctx.Settings.GetRawValues(), fallback: _lastSynced).Clamp();
        if (parsed == _lastSynced)
            return;

        _lastSynced = parsed;
        ctx.Net.Send(new UpdateExtraSkillsSettingsMessage(parsed));
    }

    /// <summary>
    /// Reads Extra Skills settings from LECE's raw settings map, supporting both flat dotted keys
    /// (<c>"spectralShieldThrowRicochet.baseChains"</c>) and nested dictionaries.
    /// </summary>
    public static ExtraSkillsSettingsSnapshot ReadSettingsFromRaw(
        IReadOnlyDictionary<string, object?> rawValues,
        ExtraSkillsSettingsSnapshot fallback)
    {
        var fb = fallback.Sst;
        int baseChains = ReadGroupInt(
            rawValues,
            ExtraSkillsContract.SstBaseChainsKey,
            ExtraSkillsContract.SstGroupKey,
            "baseChains",
            fb.BaseChains);
        int baseBounces = ReadGroupInt(
            rawValues,
            ExtraSkillsContract.SstBaseTerrainBouncesKey,
            ExtraSkillsContract.SstGroupKey,
            "baseTerrainBounces",
            fb.BaseTerrainBounces);
        int bouncesPer20Quality = ReadGroupInt(
            rawValues,
            ExtraSkillsContract.SstBouncesPer20QualityKey,
            ExtraSkillsContract.SstGroupKey,
            "bouncesPer20Quality",
            fb.BouncesPer20Quality);
        int sstArcaneMightPct = ReadGroupInt(
            rawValues,
            ExtraSkillsContract.SstArcaneMightPctKey,
            ExtraSkillsContract.SstGroupKey,
            "arcaneMightPct",
            fb.ArcaneMightPct);

        var fbv = fallback.Volley;
        int volleyAddProj = ReadGroupInt(
            rawValues,
            ExtraSkillsContract.VolleyBaseAdditionalProjectilesKey,
            ExtraSkillsContract.VolleyGroupKey,
            "baseAdditionalProjectiles",
            fbv.BaseAdditionalProjectiles);
        int volleyChains = ReadGroupInt(
            rawValues,
            ExtraSkillsContract.VolleyBaseChainsKey,
            ExtraSkillsContract.VolleyGroupKey,
            "baseChains",
            fbv.BaseChains);
        int volleyBounces = ReadGroupInt(
            rawValues,
            ExtraSkillsContract.VolleyBaseTerrainBouncesKey,
            ExtraSkillsContract.VolleyGroupKey,
            "baseTerrainBounces",
            fbv.BaseTerrainBounces);
        int volleyBouncesPer20Quality = ReadGroupInt(
            rawValues,
            ExtraSkillsContract.VolleyBouncesPer20QualityKey,
            ExtraSkillsContract.VolleyGroupKey,
            "bouncesPer20Quality",
            fbv.BouncesPer20Quality);
        int volleyArcaneMightPct = ReadGroupInt(
            rawValues,
            ExtraSkillsContract.VolleyArcaneMightPctKey,
            ExtraSkillsContract.VolleyGroupKey,
            "arcaneMightPct",
            fbv.ArcaneMightPct);

        var fbf = fallback.Frost;
        int frostBonusChains = ReadGroupInt(
            rawValues,
            ExtraSkillsContract.FrostLashBonusChainsKey,
            ExtraSkillsContract.FrostLashGroupKey,
            "bonusChains",
            fbf.BonusChains);
        int frostChainsPer20Quality = ReadGroupInt(
            rawValues,
            ExtraSkillsContract.FrostLashChainsPer20QualityKey,
            ExtraSkillsContract.FrostLashGroupKey,
            "chainsPer20Quality",
            fbf.ChainsPer20Quality);
        int frostChanceToFreezePct = ReadGroupInt(
            rawValues,
            ExtraSkillsContract.FrostLashChanceToFreezePctKey,
            ExtraSkillsContract.FrostLashGroupKey,
            "chanceToFreezePct",
            fbf.ChanceToFreezePct);
        int frostArcaneMightPct = ReadGroupInt(
            rawValues,
            ExtraSkillsContract.FrostLashArcaneMightPctKey,
            ExtraSkillsContract.FrostLashGroupKey,
            "arcaneMightPct",
            fbf.ArcaneMightPct);

        var fbr = fallback.Rebounding;
        int reboundingAddProj = ReadGroupInt(
            rawValues,
            ExtraSkillsContract.ReboundingBaseAdditionalProjectilesKey,
            ExtraSkillsContract.ReboundingGroupKey,
            "baseAdditionalProjectiles",
            fbr.BaseAdditionalProjectiles);
        int reboundingChains = ReadGroupInt(
            rawValues,
            ExtraSkillsContract.ReboundingBaseChainsKey,
            ExtraSkillsContract.ReboundingGroupKey,
            "baseChains",
            fbr.BaseChains);
        int reboundingBounces = ReadGroupInt(
            rawValues,
            ExtraSkillsContract.ReboundingBaseTerrainBouncesKey,
            ExtraSkillsContract.ReboundingGroupKey,
            "baseTerrainBounces",
            fbr.BaseTerrainBounces);
        int reboundingBouncesPer20Quality = ReadGroupInt(
            rawValues,
            ExtraSkillsContract.ReboundingBouncesPer20QualityKey,
            ExtraSkillsContract.ReboundingGroupKey,
            "bouncesPer20Quality",
            fbr.BouncesPer20Quality);
        int reboundingArcaneMightPct = ReadGroupInt(
            rawValues,
            ExtraSkillsContract.ReboundingArcaneMightPctKey,
            ExtraSkillsContract.ReboundingGroupKey,
            "arcaneMightPct",
            fbr.ArcaneMightPct);

        var fbk = fallback.Kinetic;
        int kineticBaseExplosions = ReadGroupInt(
            rawValues,
            ExtraSkillsContract.KineticBladesBaseExplosionsKey,
            ExtraSkillsContract.KineticBladesGroupKey,
            "baseExplosions",
            fbk.BaseExplosions);
        int kineticExplosionsPer20Quality = ReadGroupInt(
            rawValues,
            ExtraSkillsContract.KineticBladesExplosionsPer20QualityKey,
            ExtraSkillsContract.KineticBladesGroupKey,
            "explosionsPer20Quality",
            fbk.ExplosionsPer20Quality);
        int kineticArcaneMightPct = ReadGroupInt(
            rawValues,
            ExtraSkillsContract.KineticBladesArcaneMightPctKey,
            ExtraSkillsContract.KineticBladesGroupKey,
            "arcaneMightPct",
            fbk.ArcaneMightPct);

        var fbl = fallback.LsKinetic;
        int lsBonusProjectiles = ReadGroupInt(
            rawValues,
            ExtraSkillsContract.LsKineticBonusProjectilesKey,
            ExtraSkillsContract.LightningStrikeKineticGroupKey,
            "bonusProjectiles",
            fbl.BonusProjectiles);
        int lsBonusZigZags = ReadGroupInt(
            rawValues,
            ExtraSkillsContract.LsKineticBonusZigZagsKey,
            ExtraSkillsContract.LightningStrikeKineticGroupKey,
            "bonusZigZags",
            fbl.BonusZigZags);
        int lsProjectilesPer20Quality = ReadGroupInt(
            rawValues,
            ExtraSkillsContract.LsKineticProjectilesPer20QualityKey,
            ExtraSkillsContract.LightningStrikeKineticGroupKey,
            "projectilesPer20Quality",
            fbl.ProjectilesPer20Quality);
        int lsArcaneMightPct = ReadGroupInt(
            rawValues,
            ExtraSkillsContract.LsKineticArcaneMightPctKey,
            ExtraSkillsContract.LightningStrikeKineticGroupKey,
            "arcaneMightPct",
            fbl.ArcaneMightPct);

        var fblf = fallback.LeapFreedom;
        int leapJumpRange = ReadGroupInt(
            rawValues,
            ExtraSkillsContract.LeapSlamFreedomJumpRangeCellsKey,
            ExtraSkillsContract.LeapSlamFreedomGroupKey,
            "jumpRangeCells",
            fblf.JumpRangeCells);
        int leapBaseRadius = ReadGroupInt(
            rawValues,
            ExtraSkillsContract.LeapSlamFreedomBaseRadiusKey,
            ExtraSkillsContract.LeapSlamFreedomGroupKey,
            "baseRadius",
            fblf.BaseRadius);
        int leapArcaneMightPct = ReadGroupInt(
            rawValues,
            ExtraSkillsContract.LeapSlamFreedomArcaneMightPctKey,
            ExtraSkillsContract.LeapSlamFreedomGroupKey,
            "arcaneMightPct",
            fblf.ArcaneMightPct);

        return new ExtraSkillsSettingsSnapshot(
            new SpectralShieldThrowRicochetSettings(baseChains, baseBounces, bouncesPer20Quality, sstArcaneMightPct),
            new SpectralShieldThrowVolleySettings(
                volleyAddProj, volleyChains, volleyBounces, volleyBouncesPer20Quality, volleyArcaneMightPct),
            new FrostLashSettings(
                frostBonusChains, frostChainsPer20Quality, frostChanceToFreezePct, frostArcaneMightPct),
            new SpectralThrowReboundingSettings(
                reboundingAddProj, reboundingChains, reboundingBounces, reboundingBouncesPer20Quality, reboundingArcaneMightPct),
            new KineticBladesSettings(
                kineticBaseExplosions, kineticExplosionsPer20Quality, kineticArcaneMightPct),
            new LightningStrikeKineticSettings(
                lsBonusProjectiles, lsBonusZigZags, lsProjectilesPer20Quality, lsArcaneMightPct),
            new LeapSlamFreedomSettings(
                leapJumpRange, leapBaseRadius, leapArcaneMightPct)).Clamp();
    }

    private static bool HasExactInt(IReadOnlyDictionary<string, object?> rawValues, string dottedKey, int expected) =>
        TryGetValueIgnoreCase(rawValues, dottedKey, out object? raw)
        && TryConvertInt(raw, out int value)
        && value == expected;

    private static int ReadGroupInt(
        IReadOnlyDictionary<string, object?> rawValues,
        string dottedKey,
        string groupKey,
        string leafKey,
        int fallback)
    {
        if (TryGetValueIgnoreCase(rawValues, dottedKey, out object? flatVal)
            && TryConvertInt(flatVal, out int flatInt))
            return flatInt;

        if (TryGetValueIgnoreCase(rawValues, groupKey, out object? groupObj))
        {
            if (groupObj is IReadOnlyDictionary<string, object?> readOnlyDict
                && TryGetValueIgnoreCase(readOnlyDict, leafKey, out object? nestedRo)
                && TryConvertInt(nestedRo, out int nestedRoInt))
                return nestedRoInt;

            if (groupObj is IDictionary<string, object?> dict
                && TryGetDictValueIgnoreCase(dict, leafKey, out object? nestedVal)
                && TryConvertInt(nestedVal, out int nestedInt))
                return nestedInt;

            if (groupObj is System.Collections.IDictionary nonGeneric)
            {
                foreach (System.Collections.DictionaryEntry entry in nonGeneric)
                {
                    if (entry.Key is string key
                        && string.Equals(key, leafKey, StringComparison.OrdinalIgnoreCase)
                        && TryConvertInt(entry.Value, out int ngInt))
                        return ngInt;
                }
            }

            if (groupObj is JsonElement jsonObj && jsonObj.ValueKind == JsonValueKind.Object)
            {
                foreach (JsonProperty prop in jsonObj.EnumerateObject())
                {
                    if (string.Equals(prop.Name, leafKey, StringComparison.OrdinalIgnoreCase)
                        && TryConvertInt(prop.Value, out int jsonInt))
                        return jsonInt;
                }
            }
        }

        return fallback;
    }

    private static bool TryGetValueIgnoreCase(
        IReadOnlyDictionary<string, object?> map,
        string key,
        out object? value)
    {
        if (map.TryGetValue(key, out value))
            return true;

        foreach (var kv in map)
        {
            if (string.Equals(kv.Key, key, StringComparison.OrdinalIgnoreCase))
            {
                value = kv.Value;
                return true;
            }
        }

        value = null;
        return false;
    }

    private static bool TryGetDictValueIgnoreCase(
        IDictionary<string, object?> map,
        string key,
        out object? value)
    {
        if (map.TryGetValue(key, out value))
            return true;

        foreach (var kv in map)
        {
            if (string.Equals(kv.Key, key, StringComparison.OrdinalIgnoreCase))
            {
                value = kv.Value;
                return true;
            }
        }

        value = null;
        return false;
    }

    private static bool TryConvertInt(object? raw, out int result)
    {
        switch (raw)
        {
            case int i:
                result = i;
                return true;
            case long l:
                result = (int)Math.Clamp(l, int.MinValue, int.MaxValue);
                return true;
            case short s:
                result = s;
                return true;
            case byte b:
                result = b;
                return true;
            case uint ui:
                result = (int)Math.Min(ui, int.MaxValue);
                return true;
            case ulong ul:
                result = (int)Math.Min(ul, int.MaxValue);
                return true;
            case double d when double.IsFinite(d):
                result = (int)Math.Clamp(Math.Round(d), int.MinValue, int.MaxValue);
                return true;
            case float f when float.IsFinite(f):
                result = (int)Math.Clamp(Math.Round(f), int.MinValue, int.MaxValue);
                return true;
            case decimal m:
                result = (int)Math.Clamp(Math.Round(m), int.MinValue, int.MaxValue);
                return true;
            case string text when int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsed):
                result = parsed;
                return true;
            case string text when double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double parsedDouble) && double.IsFinite(parsedDouble):
                result = (int)Math.Clamp(Math.Round(parsedDouble), int.MinValue, int.MaxValue);
                return true;
            case JsonElement el when el.ValueKind == JsonValueKind.Number && el.TryGetInt32(out int jInt):
                result = jInt;
                return true;
            case JsonElement el when el.ValueKind == JsonValueKind.Number && el.TryGetDouble(out double jDouble) && double.IsFinite(jDouble):
                result = (int)Math.Clamp(Math.Round(jDouble), int.MinValue, int.MaxValue);
                return true;
            case JsonElement el when el.ValueKind == JsonValueKind.String && int.TryParse(el.GetString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int jStr):
                result = jStr;
                return true;
            default:
                result = 0;
                return false;
        }
    }
}
