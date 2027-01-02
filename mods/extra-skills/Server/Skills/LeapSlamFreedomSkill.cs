using System.Reflection;
using ExtraSkills.Shared;
using GameServer.Core.Projectiles;
using GameServer.Core.Protocol.Instance;
using GameServer.Modding;

namespace ExtraSkills.Server.Skills;

/// <summary>
/// Leap Slam of Freedom: pure-managed, zero-PR transfigured Leap Slam variant (<c>SkillGems[5]</c>)
/// usable with any weapon or unarmed (<c>WeaponRestriction_ItemClassesKeys: []</c>). Retains Leap Slam's
/// exact jump arc, 100% damage/level scaling (levels 1–40), stun on full life, knockback, displacement,
/// and MTX (<c>__col23 = 19</c>), with live adjustable native jump range (<c>60</c> cells standard /
/// <c>30</c> cells short), base area radius, and Arcane Might.
/// </summary>
public sealed class LeapSlamFreedomSkill : IExtraSkill, IDisposable
{
    public const string SkillEffectId = "LeapSlamFreedom";
    public const string ActiveSkillName = "Leap Slam of Freedom";
    public const string GemBaseId = "Metadata/Items/Gems/SkillGemLeapSlam";
    public const int DatBaseRadius = 15;

    static readonly FieldInfo? SkillIdsField =
        typeof(SkillCatalog).GetField("_skillIds", BindingFlags.Instance | BindingFlags.NonPublic);

    readonly List<(SkillCatalog Catalog, int EffectRow)> _overriddenSkillIds = [];
    readonly Lock _gate = new();
    bool _disposed;

    public string EffectId => SkillEffectId;
    public string DisplayName => ActiveSkillName;
    public string CommandName => "leapslamfreedom";

    public void RegisterCommands(string owner)
    {
        GameEvents.Command(owner, CommandName,
            "/leapslamfreedom [level 1-40] [quality 0-23] (gives a Leap Slam of Freedom gem)",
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
        var skills = Game.SkillsFor(player);
        if (!string.Equals(skills.EffectId(effect), SkillEffectId, StringComparison.Ordinal))
            return;

        var lf = settings.LeapFreedom;
        int behaviour = lf.JumpRangeCells < 45 ? 2 : 0;

        ApplyBehaviourVariation(skills, effect, behaviour);
        if (behaviour == 0)
            own.Remove(Stat.SkillBehaviourVariation);
        else
            own[Stat.SkillBehaviourVariation] = behaviour;

        own[Stat.ActiveSkillBaseAreaOfEffectRadius] = lf.BaseRadius;

        if (lf.ArcaneMightPct <= 0)
            own.Remove(Stat.ActiveSkillAdditiveSpellDamageModifiersApplyToAttackDamageAtPctValue);
        else
            own[Stat.ActiveSkillAdditiveSpellDamageModifiersApplyToAttackDamageAtPctValue] = lf.ArcaneMightPct;
    }

    public ProjectileProfile TransformProjectileProfile(
        string effectId,
        ProjectileProfile profile,
        Func<uint, int> get,
        ExtraSkillsSettingsSnapshot settings) => profile;

    public string FormatSettingsSummary(ExtraSkillsSettingsSnapshot settings)
    {
        var lf = settings.LeapFreedom;
        int behaviour = lf.JumpRangeCells < 45 ? 2 : 0;
        return $"{ActiveSkillName}: jump range={lf.JumpRangeCells} cells (behaviour={behaviour}), base radius={lf.BaseRadius}, arcane might={lf.ArcaneMightPct}%";
    }

    public void Dispose()
    {
        lock (_gate)
        {
            _disposed = true;
            if (_overriddenSkillIds.Count == 0)
                return;

            foreach (var (catalog, effectRow) in _overriddenSkillIds)
            {
                if (SkillIdsField?.GetValue(catalog) is Dictionary<int, int> map)
                    map[effectRow] = 0;
            }
            _overriddenSkillIds.Clear();
        }
    }

    void ApplyBehaviourVariation(SkillCatalog catalog, int effectRow, int behaviour)
    {
        if (SkillIdsField?.GetValue(catalog) is not Dictionary<int, int> map)
            return;

        lock (_gate)
        {
            if (_disposed) return;
            map[effectRow] = behaviour;
            bool tracked = false;
            foreach (var (existingCatalog, existingRow) in _overriddenSkillIds)
            {
                if (ReferenceEquals(existingCatalog, catalog) && existingRow == effectRow)
                {
                    tracked = true;
                    break;
                }
            }
            if (!tracked)
                _overriddenSkillIds.Add((catalog, effectRow));
        }
    }

    static async Task GiveGemCommand(Player player, string[] args)
    {
        var commands = player.Commands;
        if (commands is null) return;

        int level = 20;
        int quality = 20;
        if (args.Length >= 1 && (!int.TryParse(args[0], out level) || level is < 1 or > 40))
        {
            await commands.Reply("Usage: /leapslamfreedom [level 1-40] [quality 0-23]");
            return;
        }
        if (args.Length >= 2 && (!int.TryParse(args[1], out quality) || quality is < 0 or > 23))
        {
            await commands.Reply("Usage: /leapslamfreedom [level 1-40] [quality 0-23]");
            return;
        }

        var catalog = Game.ItemsFor(player);
        var skills = Game.SkillsFor(player);
        var baseType = catalog.ById(GemBaseId);
        if (baseType is null || catalog.Gem(baseType) is not { } gemType)
        {
            await commands.Reply("Leap Slam gem base not found in catalog.");
            return;
        }

        var variant = gemType.Variants.FirstOrDefault(v =>
            string.Equals(skills.EffectId(v.Effect), SkillEffectId, StringComparison.Ordinal)
            || string.Equals(v.Name, ActiveSkillName, StringComparison.OrdinalIgnoreCase));
        if (variant is null)
        {
            await commands.Reply(
                "Leap Slam of Freedom variant not found. Merge and load the mod's LECE datPatch first.");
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
            await commands.Reply("Could not place Leap Slam of Freedom in your inventory.");
            return;
        }

        await Program.Send(player,
            InstanceItems.InventoryChange(
                PlayerInventories.InventoryId(PlayerInventories.MainInventory),
                items.NextRevision(PlayerInventories.MainInventory),
                [],
                [added]),
            "leapslamfreedom gem granted");

        string note = level > gemType.MaxLevel
            ? $" (XP capped at gem max level {gemType.MaxLevel})"
            : "";
        await commands.Reply($"Granted {ActiveSkillName} (lvl {Math.Min(level, gemType.MaxLevel)}, {quality}% quality){note}.");
    }
}
