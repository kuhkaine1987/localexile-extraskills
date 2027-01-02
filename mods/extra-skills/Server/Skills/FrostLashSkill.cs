using ExtraSkills.Shared;
using GameServer.Core.Projectiles;
using GameServer.Core.Protocol.Instance;
using GameServer.Modding;

namespace ExtraSkills.Server.Skills;

/// <summary>
/// Frost Lash: Cold/Freeze variant of Cobra Lash with 100% Cobra Lash damage/level scaling,
/// 60% Physical converted to Cold, base chance to Freeze (default 40%), usable with any melee
/// weapon, using Frost Blades projectile visuals and sharing Frost Blades MTX.
/// </summary>
public sealed class FrostLashSkill : IExtraSkill
{
    public const string SkillEffectId = "FrostLash";
    public const string ActiveSkillName = "Frost Lash";
    public const string GemBaseId = "Metadata/Items/Gems/SkillGemFrostBlades";
    public const string PrimaryProjectileId = "Metadata/Projectiles/IceStrikeProjectileNew";
    public const string StygianProjectileId = "Metadata/Projectiles/FrostBladesProjectileStygian";

    // Must match the defaults baked into extra-skills.datpatch.json.
    public const int DatQualityPermille = 100; // +2 chains at 20% quality
    public const int DatBaseChanceToFreezePct = 40;

    public string EffectId => SkillEffectId;
    public string DisplayName => ActiveSkillName;
    public string CommandName => "frostlash";

    public void RegisterCommands(string owner)
    {
        GameEvents.Command(owner, CommandName,
            "/frostlash [level] [quality] (gives a Frost Lash gem)",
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

        var fl = settings.Frost;

        int datQual = quality > 0 ? (DatQualityPermille * quality) / 1000 : 0;
        int desiredQual = quality > 0 ? (fl.ChainsPer20Quality * quality) / 20 : 0;
        int chainDelta = fl.BonusChains + (desiredQual - datQual);
        if (chainDelta != 0)
        {
            int nextChains = Math.Max(0, own.GetValueOrDefault(Stat.NumberOfChains) + chainDelta);
            own[Stat.NumberOfChains] = nextChains;
        }

        int freezeDelta = fl.ChanceToFreezePct - DatBaseChanceToFreezePct;
        if (freezeDelta != 0)
        {
            int nextFreeze = Math.Max(0, own.GetValueOrDefault(Stat.BaseChanceToFreezePct) + freezeDelta);
            own[Stat.BaseChanceToFreezePct] = nextFreeze;
        }

        if (fl.ArcaneMightPct <= 0)
            own.Remove(Stat.ActiveSkillAdditiveSpellDamageModifiersApplyToAttackDamageAtPctValue);
        else
            own[Stat.ActiveSkillAdditiveSpellDamageModifiersApplyToAttackDamageAtPctValue] = fl.ArcaneMightPct;
    }

    public ProjectileProfile TransformProjectileProfile(
        string effectId,
        ProjectileProfile profile,
        Func<uint, int> get,
        ExtraSkillsSettingsSnapshot settings)
    {
        if (!string.Equals(effectId, SkillEffectId, StringComparison.Ordinal))
            return profile;

        string projectileId = get(Stat.SkillArtVariation) == 1 ? StygianProjectileId : PrimaryProjectileId;
        return profile with { Id = projectileId };
    }

    public string FormatSettingsSummary(ExtraSkillsSettingsSnapshot settings)
    {
        var fl = settings.Frost;
        return $"{ActiveSkillName}: bonus chains=+{fl.BonusChains}, chains/20% qual={fl.ChainsPer20Quality}, freeze chance={fl.ChanceToFreezePct}%, arcane might={fl.ArcaneMightPct}%";
    }

    static async Task GiveGemCommand(Player player, string[] args)
    {
        var commands = player.Commands;
        if (commands is null) return;

        int level = 20;
        int quality = 20;
        if (args.Length >= 1 && (!int.TryParse(args[0], out level) || level is < 1 or > 40))
        {
            await commands.Reply("Usage: /frostlash [level 1-40] [quality 0-23]");
            return;
        }
        if (args.Length >= 2 && (!int.TryParse(args[1], out quality) || quality is < 0 or > 23))
        {
            await commands.Reply("Usage: /frostlash [level 1-40] [quality 0-23]");
            return;
        }

        var catalog = Game.ItemsFor(player);
        var skills = Game.SkillsFor(player);
        var baseType = catalog.ById(GemBaseId);
        if (baseType is null || catalog.Gem(baseType) is not { } gemType)
        {
            await commands.Reply("Frost Blades gem base not found in catalog.");
            return;
        }

        var variant = gemType.Variants.FirstOrDefault(v =>
            string.Equals(skills.EffectId(v.Effect), SkillEffectId, StringComparison.Ordinal)
            || string.Equals(v.Name, ActiveSkillName, StringComparison.OrdinalIgnoreCase));
        if (variant is null)
        {
            await commands.Reply(
                "Frost Lash variant not found. Merge and load the mod's LECE datPatch first.");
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
            await commands.Reply("Could not place Frost Lash in your inventory.");
            return;
        }

        await Program.Send(player,
            InstanceItems.InventoryChange(
                PlayerInventories.InventoryId(PlayerInventories.MainInventory),
                items.NextRevision(PlayerInventories.MainInventory),
                [],
                [added]),
            "frostlash gem granted");

        string note = level > gemType.MaxLevel
            ? $" (XP capped at gem max level {gemType.MaxLevel})"
            : "";
        await commands.Reply($"Granted {ActiveSkillName} (lvl {Math.Min(level, gemType.MaxLevel)}, {quality}% quality){note}.");
    }
}
