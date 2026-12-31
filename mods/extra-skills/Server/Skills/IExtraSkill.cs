using ExtraSkills.Shared;
using GameServer.Core.Projectiles;
using GameServer.Core.Protocol.Instance;

namespace ExtraSkills.Server.Skills;

/// <summary>Modular contract implemented by each custom skill gem bundled inside Extra Skills.</summary>
public interface IExtraSkill
{
    string EffectId { get; }
    string DisplayName { get; }
    string CommandName { get; }

    void RegisterCommands(string owner);

    void ApplySkillStats(
        Player player,
        ushort skillId,
        int effect,
        int level,
        int quality,
        Item gem,
        Item host,
        Dictionary<uint, int> own,
        ExtraSkillsSettingsSnapshot settings);

    ProjectileProfile TransformProjectileProfile(
        string effectId,
        ProjectileProfile profile,
        Func<uint, int> get,
        ExtraSkillsSettingsSnapshot settings);

    string FormatSettingsSummary(ExtraSkillsSettingsSnapshot settings);
}
