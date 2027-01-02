namespace ExtraSkills.Shared;

/// <summary>Shared constants, settings snapshots, and wire messages for the Extra Skills mod.</summary>
public static class ExtraSkillsContract
{
    public const string ModId = "extra-skills";
    public const string SstGroupKey = "spectralShieldThrowRicochet";
    public const string VolleyGroupKey = "spectralShieldThrowVolley";
    public const string FrostLashGroupKey = "frostLash";
    public const string ReboundingGroupKey = "spectralThrowRebounding";
    public const string KineticBladesGroupKey = "kineticBlades";
    public const string LightningStrikeKineticGroupKey = "lightningStrikeKinetic";
    public const string LeapSlamFreedomGroupKey = "leapSlamFreedom";

    public const string SstBaseChainsKey = "spectralShieldThrowRicochet.baseChains";
    public const string SstBaseTerrainBouncesKey = "spectralShieldThrowRicochet.baseTerrainBounces";
    public const string SstBouncesPer20QualityKey = "spectralShieldThrowRicochet.bouncesPer20Quality";
    public const string SstArcaneMightPctKey = "spectralShieldThrowRicochet.arcaneMightPct";

    public const string VolleyBaseAdditionalProjectilesKey = "spectralShieldThrowVolley.baseAdditionalProjectiles";
    public const string VolleyBaseChainsKey = "spectralShieldThrowVolley.baseChains";
    public const string VolleyBaseTerrainBouncesKey = "spectralShieldThrowVolley.baseTerrainBounces";
    public const string VolleyBouncesPer20QualityKey = "spectralShieldThrowVolley.bouncesPer20Quality";
    public const string VolleyArcaneMightPctKey = "spectralShieldThrowVolley.arcaneMightPct";

    public const string FrostLashBonusChainsKey = "frostLash.bonusChains";
    public const string FrostLashChainsPer20QualityKey = "frostLash.chainsPer20Quality";
    public const string FrostLashChanceToFreezePctKey = "frostLash.chanceToFreezePct";
    public const string FrostLashArcaneMightPctKey = "frostLash.arcaneMightPct";

    public const string ReboundingBaseAdditionalProjectilesKey = "spectralThrowRebounding.baseAdditionalProjectiles";
    public const string ReboundingBaseChainsKey = "spectralThrowRebounding.baseChains";
    public const string ReboundingBaseTerrainBouncesKey = "spectralThrowRebounding.baseTerrainBounces";
    public const string ReboundingBouncesPer20QualityKey = "spectralThrowRebounding.bouncesPer20Quality";
    public const string ReboundingArcaneMightPctKey = "spectralThrowRebounding.arcaneMightPct";

    public const string KineticBladesBaseExplosionsKey = "kineticBlades.baseExplosions";
    public const string KineticBladesExplosionsPer20QualityKey = "kineticBlades.explosionsPer20Quality";
    public const string KineticBladesArcaneMightPctKey = "kineticBlades.arcaneMightPct";

    public const string LsKineticBonusProjectilesKey = "lightningStrikeKinetic.bonusProjectiles";
    public const string LsKineticBonusZigZagsKey = "lightningStrikeKinetic.bonusZigZags";
    public const string LsKineticProjectilesPer20QualityKey = "lightningStrikeKinetic.projectilesPer20Quality";
    public const string LsKineticArcaneMightPctKey = "lightningStrikeKinetic.arcaneMightPct";

    public const string LeapSlamFreedomJumpRangeCellsKey = "leapSlamFreedom.jumpRangeCells";
    public const string LeapSlamFreedomBaseRadiusKey = "leapSlamFreedom.baseRadius";
    public const string LeapSlamFreedomArcaneMightPctKey = "leapSlamFreedom.arcaneMightPct";

    public const int SstMinValue = 0;
    public const int SstMaxValue = 20;

    public const int FrostLashMinFreezePct = 0;
    public const int FrostLashMaxFreezePct = 100;

    public const int MinArcaneMightPct = 0;
    public const int MaxArcaneMightPct = 300;
    public const int DefaultArcaneMightPct = 150;

    public const int SstDefaultBaseChains = 3;
    public const int SstDefaultBaseTerrainBounces = 3;
    public const int SstDefaultBouncesPer20Quality = 2;

    public const int VolleyDefaultBaseAdditionalProjectiles = 2;
    public const int VolleyDefaultBaseChains = 3;
    public const int VolleyDefaultBaseTerrainBounces = 3;
    public const int VolleyDefaultBouncesPer20Quality = 2;

    public const int FrostLashDefaultBonusChains = 0;
    public const int FrostLashDefaultChainsPer20Quality = 2;
    public const int FrostLashDefaultChanceToFreezePct = 40;

    public const int ReboundingDefaultBaseAdditionalProjectiles = 2;
    public const int ReboundingDefaultBaseChains = 3;
    public const int ReboundingDefaultBaseTerrainBounces = 3;
    public const int ReboundingDefaultBouncesPer20Quality = 2;

    public const int KineticBladesMinBaseExplosions = 1;
    public const int KineticBladesMaxBaseExplosions = 20;
    public const int KineticBladesMinExplosionsPer20Quality = 0;
    public const int KineticBladesMaxExplosionsPer20Quality = 10;
    public const int KineticBladesDefaultBaseExplosions = 3;
    public const int KineticBladesDefaultExplosionsPer20Quality = 1;

    public const int LsKineticMinProjectilesPer20Quality = 0;
    public const int LsKineticMaxProjectilesPer20Quality = 10;
    public const int LsKineticDefaultBonusProjectiles = 0;
    public const int LsKineticDefaultBonusZigZags = 0;
    public const int LsKineticDefaultProjectilesPer20Quality = 1;

    public const int LeapSlamFreedomDefaultJumpRangeCells = 60;
    public const int LeapSlamFreedomMinBaseRadius = 10;
    public const int LeapSlamFreedomMaxBaseRadius = 35;
    public const int LeapSlamFreedomDefaultBaseRadius = 15;

    public static int ClampSstSetting(int value) => Math.Clamp(value, SstMinValue, SstMaxValue);
    public static int ClampFreezePct(int value) => Math.Clamp(value, FrostLashMinFreezePct, FrostLashMaxFreezePct);
    public static int ClampArcaneMightPct(int value) =>
        Math.Clamp(value, MinArcaneMightPct, MaxArcaneMightPct);
    public static int ClampKineticBladesBaseExplosions(int value) =>
        Math.Clamp(value, KineticBladesMinBaseExplosions, KineticBladesMaxBaseExplosions);
    public static int ClampKineticBladesExplosionsPer20Quality(int value) =>
        Math.Clamp(value, KineticBladesMinExplosionsPer20Quality, KineticBladesMaxExplosionsPer20Quality);
    public static int ClampLsKineticProjectilesPer20Quality(int value) =>
        Math.Clamp(value, LsKineticMinProjectilesPer20Quality, LsKineticMaxProjectilesPer20Quality);
    public static int ClampLeapSlamRangeCells(int value) => value < 45 ? 30 : 60;
    public static int ClampLeapSlamBaseRadius(int value) =>
        Math.Clamp(value, LeapSlamFreedomMinBaseRadius, LeapSlamFreedomMaxBaseRadius);
}

/// <summary>Per-skill settings for Spectral Shield Throw of Ricochet.</summary>
public sealed record SpectralShieldThrowRicochetSettings(
    int BaseChains = ExtraSkillsContract.SstDefaultBaseChains,
    int BaseTerrainBounces = ExtraSkillsContract.SstDefaultBaseTerrainBounces,
    int BouncesPer20Quality = ExtraSkillsContract.SstDefaultBouncesPer20Quality,
    int ArcaneMightPct = ExtraSkillsContract.DefaultArcaneMightPct)
{
    public static SpectralShieldThrowRicochetSettings Default { get; } = new();

    public SpectralShieldThrowRicochetSettings Clamp() => new(
        ExtraSkillsContract.ClampSstSetting(BaseChains),
        ExtraSkillsContract.ClampSstSetting(BaseTerrainBounces),
        ExtraSkillsContract.ClampSstSetting(BouncesPer20Quality),
        ExtraSkillsContract.ClampArcaneMightPct(ArcaneMightPct));
}

/// <summary>Per-skill settings for Spectral Shield Throw of Volley.</summary>
public sealed record SpectralShieldThrowVolleySettings(
    int BaseAdditionalProjectiles = ExtraSkillsContract.VolleyDefaultBaseAdditionalProjectiles,
    int BaseChains = ExtraSkillsContract.VolleyDefaultBaseChains,
    int BaseTerrainBounces = ExtraSkillsContract.VolleyDefaultBaseTerrainBounces,
    int BouncesPer20Quality = ExtraSkillsContract.VolleyDefaultBouncesPer20Quality,
    int ArcaneMightPct = ExtraSkillsContract.DefaultArcaneMightPct)
{
    public static SpectralShieldThrowVolleySettings Default { get; } = new();

    public SpectralShieldThrowVolleySettings Clamp() => new(
        ExtraSkillsContract.ClampSstSetting(BaseAdditionalProjectiles),
        ExtraSkillsContract.ClampSstSetting(BaseChains),
        ExtraSkillsContract.ClampSstSetting(BaseTerrainBounces),
        ExtraSkillsContract.ClampSstSetting(BouncesPer20Quality),
        ExtraSkillsContract.ClampArcaneMightPct(ArcaneMightPct));
}

/// <summary>Per-skill settings for Frost Lash.</summary>
public sealed record FrostLashSettings(
    int BonusChains = ExtraSkillsContract.FrostLashDefaultBonusChains,
    int ChainsPer20Quality = ExtraSkillsContract.FrostLashDefaultChainsPer20Quality,
    int ChanceToFreezePct = ExtraSkillsContract.FrostLashDefaultChanceToFreezePct,
    int ArcaneMightPct = ExtraSkillsContract.DefaultArcaneMightPct)
{
    public static FrostLashSettings Default { get; } = new();

    public FrostLashSettings Clamp() => new(
        ExtraSkillsContract.ClampSstSetting(BonusChains),
        ExtraSkillsContract.ClampSstSetting(ChainsPer20Quality),
        ExtraSkillsContract.ClampFreezePct(ChanceToFreezePct),
        ExtraSkillsContract.ClampArcaneMightPct(ArcaneMightPct));
}

/// <summary>Per-skill settings for Spectral Throw of Rebounding.</summary>
public sealed record SpectralThrowReboundingSettings(
    int BaseAdditionalProjectiles = ExtraSkillsContract.ReboundingDefaultBaseAdditionalProjectiles,
    int BaseChains = ExtraSkillsContract.ReboundingDefaultBaseChains,
    int BaseTerrainBounces = ExtraSkillsContract.ReboundingDefaultBaseTerrainBounces,
    int BouncesPer20Quality = ExtraSkillsContract.ReboundingDefaultBouncesPer20Quality,
    int ArcaneMightPct = ExtraSkillsContract.DefaultArcaneMightPct)
{
    public static SpectralThrowReboundingSettings Default { get; } = new();

    public SpectralThrowReboundingSettings Clamp() => new(
        ExtraSkillsContract.ClampSstSetting(BaseAdditionalProjectiles),
        ExtraSkillsContract.ClampSstSetting(BaseChains),
        ExtraSkillsContract.ClampSstSetting(BaseTerrainBounces),
        ExtraSkillsContract.ClampSstSetting(BouncesPer20Quality),
        ExtraSkillsContract.ClampArcaneMightPct(ArcaneMightPct));
}

/// <summary>Per-skill settings for Kinetic Blades.</summary>
public sealed record KineticBladesSettings(
    int BaseExplosions = ExtraSkillsContract.KineticBladesDefaultBaseExplosions,
    int ExplosionsPer20Quality = ExtraSkillsContract.KineticBladesDefaultExplosionsPer20Quality,
    int ArcaneMightPct = ExtraSkillsContract.DefaultArcaneMightPct)
{
    public static KineticBladesSettings Default { get; } = new();

    public KineticBladesSettings Clamp() => new(
        ExtraSkillsContract.ClampKineticBladesBaseExplosions(BaseExplosions),
        ExtraSkillsContract.ClampKineticBladesExplosionsPer20Quality(ExplosionsPer20Quality),
        ExtraSkillsContract.ClampArcaneMightPct(ArcaneMightPct));
}

/// <summary>Per-skill settings for Lightning Strike of Kinetic.</summary>
public sealed record LightningStrikeKineticSettings(
    int BonusProjectiles = ExtraSkillsContract.LsKineticDefaultBonusProjectiles,
    int BonusZigZags = ExtraSkillsContract.LsKineticDefaultBonusZigZags,
    int ProjectilesPer20Quality = ExtraSkillsContract.LsKineticDefaultProjectilesPer20Quality,
    int ArcaneMightPct = ExtraSkillsContract.DefaultArcaneMightPct)
{
    public static LightningStrikeKineticSettings Default { get; } = new();

    public LightningStrikeKineticSettings Clamp() => new(
        ExtraSkillsContract.ClampSstSetting(BonusProjectiles),
        ExtraSkillsContract.ClampSstSetting(BonusZigZags),
        ExtraSkillsContract.ClampLsKineticProjectilesPer20Quality(ProjectilesPer20Quality),
        ExtraSkillsContract.ClampArcaneMightPct(ArcaneMightPct));
}

/// <summary>Per-skill settings for Leap Slam of Freedom.</summary>
public sealed record LeapSlamFreedomSettings(
    int JumpRangeCells = ExtraSkillsContract.LeapSlamFreedomDefaultJumpRangeCells,
    int BaseRadius = ExtraSkillsContract.LeapSlamFreedomDefaultBaseRadius,
    int ArcaneMightPct = ExtraSkillsContract.DefaultArcaneMightPct)
{
    public static LeapSlamFreedomSettings Default { get; } = new();

    public LeapSlamFreedomSettings Clamp() => new(
        ExtraSkillsContract.ClampLeapSlamRangeCells(JumpRangeCells),
        ExtraSkillsContract.ClampLeapSlamBaseRadius(BaseRadius),
        ExtraSkillsContract.ClampArcaneMightPct(ArcaneMightPct));
}

/// <summary>Snapshot of all Extra Skills settings shared between server and client.</summary>
public sealed record ExtraSkillsSettingsSnapshot(
    SpectralShieldThrowRicochetSettings? SpectralShieldThrowRicochet = null,
    SpectralShieldThrowVolleySettings? SpectralShieldThrowVolley = null,
    FrostLashSettings? FrostLash = null,
    SpectralThrowReboundingSettings? SpectralThrowRebounding = null,
    KineticBladesSettings? KineticBlades = null,
    LightningStrikeKineticSettings? LightningStrikeKinetic = null,
    LeapSlamFreedomSettings? LeapSlamFreedom = null)
{
    public static ExtraSkillsSettingsSnapshot Default { get; } = new(
        SpectralShieldThrowRicochetSettings.Default,
        SpectralShieldThrowVolleySettings.Default,
        FrostLashSettings.Default,
        SpectralThrowReboundingSettings.Default,
        KineticBladesSettings.Default,
        LightningStrikeKineticSettings.Default,
        LeapSlamFreedomSettings.Default);

    public SpectralShieldThrowRicochetSettings Sst =>
        (SpectralShieldThrowRicochet ?? SpectralShieldThrowRicochetSettings.Default).Clamp();

    public SpectralShieldThrowVolleySettings Volley =>
        (SpectralShieldThrowVolley ?? SpectralShieldThrowVolleySettings.Default).Clamp();

    public FrostLashSettings Frost =>
        (FrostLash ?? FrostLashSettings.Default).Clamp();

    public SpectralThrowReboundingSettings Rebounding =>
        (SpectralThrowRebounding ?? SpectralThrowReboundingSettings.Default).Clamp();

    public KineticBladesSettings Kinetic =>
        (KineticBlades ?? KineticBladesSettings.Default).Clamp();

    public LightningStrikeKineticSettings LsKinetic =>
        (LightningStrikeKinetic ?? LightningStrikeKineticSettings.Default).Clamp();

    public LeapSlamFreedomSettings LeapFreedom =>
        (LeapSlamFreedom ?? LeapSlamFreedomSettings.Default).Clamp();

    public ExtraSkillsSettingsSnapshot Clamp() => new(Sst, Volley, Frost, Rebounding, Kinetic, LsKinetic, LeapFreedom);
}

/// <summary>Server → Client authoritative sync of current Extra Skills settings.</summary>
public sealed record ExtraSkillsSettingsSyncMessage(ExtraSkillsSettingsSnapshot Settings);

/// <summary>Client → Server request to update and persist Extra Skills settings from Pause Menu → Mods.</summary>
public sealed record UpdateExtraSkillsSettingsMessage(ExtraSkillsSettingsSnapshot Settings);
