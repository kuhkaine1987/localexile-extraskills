namespace ExtraSkills.Shared;

/// <summary>Shared constants, settings snapshots, and wire messages for the Extra Skills mod.</summary>
public static class ExtraSkillsContract
{
    public const string ModId = "extra-skills";
    public const string SstGroupKey = "spectralShieldThrowRicochet";
    public const string VolleyGroupKey = "spectralShieldThrowVolley";

    public const string SstBaseChainsKey = "spectralShieldThrowRicochet.baseChains";
    public const string SstBaseTerrainBouncesKey = "spectralShieldThrowRicochet.baseTerrainBounces";
    public const string SstBouncesPer20QualityKey = "spectralShieldThrowRicochet.bouncesPer20Quality";

    public const string VolleyBaseAdditionalProjectilesKey = "spectralShieldThrowVolley.baseAdditionalProjectiles";
    public const string VolleyBaseChainsKey = "spectralShieldThrowVolley.baseChains";
    public const string VolleyBaseTerrainBouncesKey = "spectralShieldThrowVolley.baseTerrainBounces";
    public const string VolleyBouncesPer20QualityKey = "spectralShieldThrowVolley.bouncesPer20Quality";

    public const int SstMinValue = 0;
    public const int SstMaxValue = 20;

    public const int SstDefaultBaseChains = 3;
    public const int SstDefaultBaseTerrainBounces = 3;
    public const int SstDefaultBouncesPer20Quality = 2;

    public const int VolleyDefaultBaseAdditionalProjectiles = 2;
    public const int VolleyDefaultBaseChains = 3;
    public const int VolleyDefaultBaseTerrainBounces = 3;
    public const int VolleyDefaultBouncesPer20Quality = 2;

    public static int ClampSstSetting(int value) => Math.Clamp(value, SstMinValue, SstMaxValue);
}

/// <summary>Per-skill settings for Spectral Shield Throw of Ricochet.</summary>
public sealed record SpectralShieldThrowRicochetSettings(
    int BaseChains = ExtraSkillsContract.SstDefaultBaseChains,
    int BaseTerrainBounces = ExtraSkillsContract.SstDefaultBaseTerrainBounces,
    int BouncesPer20Quality = ExtraSkillsContract.SstDefaultBouncesPer20Quality)
{
    public static SpectralShieldThrowRicochetSettings Default { get; } = new();

    public SpectralShieldThrowRicochetSettings Clamp() => new(
        ExtraSkillsContract.ClampSstSetting(BaseChains),
        ExtraSkillsContract.ClampSstSetting(BaseTerrainBounces),
        ExtraSkillsContract.ClampSstSetting(BouncesPer20Quality));
}

/// <summary>Per-skill settings for Spectral Shield Throw of Volley.</summary>
public sealed record SpectralShieldThrowVolleySettings(
    int BaseAdditionalProjectiles = ExtraSkillsContract.VolleyDefaultBaseAdditionalProjectiles,
    int BaseChains = ExtraSkillsContract.VolleyDefaultBaseChains,
    int BaseTerrainBounces = ExtraSkillsContract.VolleyDefaultBaseTerrainBounces,
    int BouncesPer20Quality = ExtraSkillsContract.VolleyDefaultBouncesPer20Quality)
{
    public static SpectralShieldThrowVolleySettings Default { get; } = new();

    public SpectralShieldThrowVolleySettings Clamp() => new(
        ExtraSkillsContract.ClampSstSetting(BaseAdditionalProjectiles),
        ExtraSkillsContract.ClampSstSetting(BaseChains),
        ExtraSkillsContract.ClampSstSetting(BaseTerrainBounces),
        ExtraSkillsContract.ClampSstSetting(BouncesPer20Quality));
}

/// <summary>Snapshot of all Extra Skills settings shared between server and client.</summary>
public sealed record ExtraSkillsSettingsSnapshot(
    SpectralShieldThrowRicochetSettings? SpectralShieldThrowRicochet = null,
    SpectralShieldThrowVolleySettings? SpectralShieldThrowVolley = null)
{
    public static ExtraSkillsSettingsSnapshot Default { get; } = new(
        SpectralShieldThrowRicochetSettings.Default,
        SpectralShieldThrowVolleySettings.Default);

    public SpectralShieldThrowRicochetSettings Sst =>
        (SpectralShieldThrowRicochet ?? SpectralShieldThrowRicochetSettings.Default).Clamp();

    public SpectralShieldThrowVolleySettings Volley =>
        (SpectralShieldThrowVolley ?? SpectralShieldThrowVolleySettings.Default).Clamp();

    public ExtraSkillsSettingsSnapshot Clamp() => new(Sst, Volley);
}

/// <summary>Server → Client authoritative sync of current Extra Skills settings.</summary>
public sealed record ExtraSkillsSettingsSyncMessage(ExtraSkillsSettingsSnapshot Settings);

/// <summary>Client → Server request to update and persist Extra Skills settings from Pause Menu → Mods.</summary>
public sealed record UpdateExtraSkillsSettingsMessage(ExtraSkillsSettingsSnapshot Settings);
