namespace ExtraSkills.Shared;

/// <summary>Shared constants, settings snapshots, and wire messages for the Extra Skills mod.</summary>
public static class ExtraSkillsContract
{
    public const string ModId = "extra-skills";
    public const string SstGroupKey = "spectralShieldThrowRicochet";

    public const string SstBaseChainsKey = "spectralShieldThrowRicochet.baseChains";
    public const string SstBaseTerrainBouncesKey = "spectralShieldThrowRicochet.baseTerrainBounces";
    public const string SstBouncesPer20QualityKey = "spectralShieldThrowRicochet.bouncesPer20Quality";

    public const int SstMinValue = 0;
    public const int SstMaxValue = 20;

    public const int SstDefaultBaseChains = 3;
    public const int SstDefaultBaseTerrainBounces = 3;
    public const int SstDefaultBouncesPer20Quality = 2;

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

/// <summary>Snapshot of all Extra Skills settings shared between server and client.</summary>
public sealed record ExtraSkillsSettingsSnapshot(
    SpectralShieldThrowRicochetSettings? SpectralShieldThrowRicochet = null)
{
    public static ExtraSkillsSettingsSnapshot Default { get; } = new(SpectralShieldThrowRicochetSettings.Default);

    public SpectralShieldThrowRicochetSettings Sst =>
        (SpectralShieldThrowRicochet ?? SpectralShieldThrowRicochetSettings.Default).Clamp();

    public ExtraSkillsSettingsSnapshot Clamp() => new(Sst);
}

/// <summary>Server → Client authoritative sync of current Extra Skills settings.</summary>
public sealed record ExtraSkillsSettingsSyncMessage(ExtraSkillsSettingsSnapshot Settings);

/// <summary>Client → Server request to update and persist Extra Skills settings from Pause Menu → Mods.</summary>
public sealed record UpdateExtraSkillsSettingsMessage(ExtraSkillsSettingsSnapshot Settings);
