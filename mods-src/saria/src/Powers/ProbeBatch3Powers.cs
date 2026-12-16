using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BaseLib.Abstracts;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using MegaCrit.Sts2.Core.HoverTips;
using Saria.Powers;

namespace Saria.Powers;

// 2026-11-08 batch. All follow the vanilla pattern: one power per mechanic, Amount on the icon,
// extra numbers in named DynamicVars (docs 9.3 / 9.4).

/// <summary>
/// 煅烧 — Amount = damage each turn (icon), ArmorLose = 钙铠 consumed each turn (counter, +1 per play).
/// </summary>
public sealed class ProbeBurnPower : CustomPowerModel
{
    public override PowerType Type => PowerType.Buff;

    public override PowerStackType StackType => PowerStackType.Counter;

    public override string? CustomPackedIconPath => "res://images/atlases/power_atlas.sprites/thorns_power.tres";
    public override string? CustomBigIconPath => "res://images/powers/thorns_power.png";

    protected override IEnumerable<DynamicVar> CanonicalVars => new DynamicVar[]
    {
        new IntVar("ArmorLose", 1m),
    };

    /// <summary>每打出一张煅烧，多失去 1 层。</summary>
    public void IncrementArmorLose()
    {
        AssertMutable();
        DynamicVars["ArmorLose"].BaseValue++;
        DynamicVars["ArmorLose"].PreviewValue = DynamicVars["ArmorLose"].BaseValue;
    }

    public override async Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        if (player != Owner.Player || Amount <= 0)
            return;

        var armour = Owner.GetPower<CalciumArmorPower>();
        if (armour != null && armour.Amount > 0)
        {
            int loss = Math.Min(DynamicVars["ArmorLose"].IntValue, armour.Amount);
            if (loss > 0)
                await PowerCmd.ModifyAmount(choiceContext, armour, -loss, Owner, null);
        }
    }

    /// <summary>任意来源失去钙铠时，对所有敌人造成 Amount 伤害。</summary>
    public override async Task AfterPowerAmountChanged(
        PlayerChoiceContext choiceContext, PowerModel power, decimal amount, Creature? applier, CardModel? cardSource)
    {
        if (power is not CalciumArmorPower || power.Owner != Owner || amount >= 0 || Amount <= 0)
            return;

        var combatState = Owner.CombatState;
        if (combatState == null || combatState.HittableEnemies.Count == 0)
            return;

        Flash();
        await CreatureCmd.Damage(choiceContext, combatState.HittableEnemies, Amount, ValueProp.Unpowered, Owner);
    }

    protected override IEnumerable<IHoverTip> ExtraHoverTips => new IHoverTip[]
    {
        HoverTipFactory.FromPower<CalciumArmorPower>(),
    };
    public override List<(string, string)>? Localization => new()
    {
        ("title", "煅烧"),
        ("description", "在你的回合开始时，失去[gold]钙铠[/gold]。每当你失去[gold]钙铠[/gold]时，对所有敌人造成伤害。"),
        ("smartDescription", "在你的回合开始时，失去[blue]{ArmorLose}[/blue]层[gold]钙铠[/gold]。每当你失去[gold]钙铠[/gold]时，对所有敌人造成[blue]{Amount}[/blue]点伤害。"),
    };
}

/// <summary>
/// 急救 — Amount = 剩余触发次数（图标显示）。回合结束且生命 ≤25 时，用至多 15 层钙铠换取等量治疗，然后次数 -1。
/// </summary>
public sealed class ProbeFirstAidPower : CustomPowerModel
{
    private const int ArmorCap = 7;
    private const int HpThreshold = 25;

    public override PowerType Type => PowerType.Buff;

    public override PowerStackType StackType => PowerStackType.Counter;

    public override string? CustomPackedIconPath => "res://images/atlases/power_atlas.sprites/thorns_power.tres";
    public override string? CustomBigIconPath => "res://images/powers/thorns_power.png";

    public override async Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        if (player != Owner.Player || Amount <= 0 || Owner.CurrentHp > HpThreshold)
            return;

        var armour = Owner.GetPower<CalciumArmorPower>();
        int available = armour?.Amount ?? 0;
        int loss = Math.Min(available, ArmorCap);
        if (loss > 0 && armour != null)
        {
            await PowerCmd.ModifyAmount(choiceContext, armour, -loss, Owner, null);
            await CreatureCmd.Heal(Owner, loss * 2);
        }

        Flash();
        await PowerCmd.Decrement(this);
    }

    protected override IEnumerable<IHoverTip> ExtraHoverTips => new IHoverTip[]
    {
        HoverTipFactory.FromPower<CalciumArmorPower>(),
    };
    public override List<(string, string)>? Localization => new()
    {
        ("title", "急救"),
        ("description", "回合开始时，若生命小于等于[blue]25[/blue]，则仅一次失去至多[blue]7[/blue]层[gold]钙铠[/gold]，并回复等量于其数值两倍的生命。"),
        ("smartDescription", "回合开始时，若生命小于等于[blue]25[/blue]，则仅[blue]{Amount}[/blue]次失去至多[blue]7[/blue]层[gold]钙铠[/gold]，并回复等量于其数值两倍的生命。"),
    };
}

/// <summary>钙质化 — Amount = 每层易伤带来的额外伤害。伤害结算由 <see cref="Probe.Patches.CalcifyDamagePatch"/> 加上。</summary>
public sealed class ProbeVulnerableBonusPower : CustomPowerModel
{
    public override PowerType Type => PowerType.Buff;

    public override PowerStackType StackType => PowerStackType.Counter;

    public override string? CustomPackedIconPath => "res://images/atlases/power_atlas.sprites/thorns_power.tres";
    public override string? CustomBigIconPath => "res://images/powers/thorns_power.png";

    protected override IEnumerable<IHoverTip> ExtraHoverTips => new IHoverTip[]
    {
        HoverTipFactory.FromPower<VulnerablePower>(),
    };
    public override List<(string, string)>? Localization => new()
    {
        ("title", "钙质化"),
        ("description", "目标每有[blue]1[/blue]层[gold]易伤[/gold]，攻击就额外造成伤害。"),
        ("smartDescription", "目标每有[blue]1[/blue]层[gold]易伤[/gold]，攻击就额外造成[blue]{Amount}[/blue]点伤害。"),
    };
}

/// <summary>牵引 — 每当你失去钙铠，获得 Amount 点格挡。</summary>
public sealed class ProbeTractionPower : CustomPowerModel
{
    public override PowerType Type => PowerType.Buff;

    public override PowerStackType StackType => PowerStackType.Counter;

    public override string? CustomPackedIconPath => "res://images/atlases/power_atlas.sprites/thorns_power.tres";
    public override string? CustomBigIconPath => "res://images/powers/thorns_power.png";

    public override async Task AfterPowerAmountChanged(
        PlayerChoiceContext choiceContext, PowerModel power, decimal amount, Creature? applier, CardModel? cardSource)
    {
        if (power is not CalciumArmorPower || power.Owner != Owner || amount >= 0 || Amount <= 0)
            return;

        Flash();
        await CreatureCmd.GainBlock(Owner, Amount, ValueProp.Unpowered, null);
    }

    protected override IEnumerable<IHoverTip> ExtraHoverTips => new IHoverTip[]
    {
        HoverTipFactory.FromPower<CalciumArmorPower>(),
        HoverTipFactory.Static(StaticHoverTip.Block),
    };
    public override List<(string, string)>? Localization => new()
    {
        ("title", "牵引"),
        ("description", "每当你失去[gold]钙铠[/gold]时，获得[gold]格挡[/gold]。"),
        ("smartDescription", "每当你失去[gold]钙铠[/gold]时，获得[blue]{Amount}[/blue]点[gold]格挡[/gold]。"),
    };
}

/// <summary>充能护服 — Amount = 剩余回合数（图标）。每回合开始时获得 1 力量 1 敏捷，然后 -1。</summary>
public sealed class ProbeChargeSuitPower : CustomPowerModel
{
    public override PowerType Type => PowerType.Buff;

    public override PowerStackType StackType => PowerStackType.Counter;

    public override string? CustomPackedIconPath => "res://images/atlases/power_atlas.sprites/thorns_power.tres";
    public override string? CustomBigIconPath => "res://images/powers/thorns_power.png";

    /// <summary>每个打出的「充能护服」各自记自己的剩余回合数。</summary>
    private class Data
    {
        public readonly List<int> Durations = new();
    }

    protected override object InitInternalData() => new Data();

    /// <summary>由卡牌在施加后调用：新开一个独立实例。</summary>
    public void AddInstance(int turns)
    {
        AssertMutable();
        var data = GetInternalData<Data>();
        if (turns <= 0)
            return;

        data.Durations.Add(turns);
        SyncDisplay();
    }

    private void SyncDisplay()
    {
        var data = GetInternalData<Data>();
        int remaining = data.Durations.Count == 0 ? 0 : data.Durations.Max();
        SetAmount(remaining, silent: true);
    }

    public override async Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        if (player != Owner.Player)
            return;

        var data = GetInternalData<Data>();
        if (data.Durations.Count == 0)
            return;

        Flash();

        // 每个仍未过期的实例各给 1 力量 + 1 敏捷
        int active = 0;
        for (int i = 0; i < data.Durations.Count; i++)
        {
            if (data.Durations[i] <= 0)
                continue;

            await PowerCmd.Apply<StrengthPower>(choiceContext, Owner, 1m, Owner, null);
            await PowerCmd.Apply<DexterityPower>(choiceContext, Owner, 1m, Owner, null);
            data.Durations[i]--;
            active++;
        }

        data.Durations.RemoveAll(d => d <= 0);

        if (data.Durations.Count == 0)
            await PowerCmd.Remove(this);
        else
            SyncDisplay();
    }

    protected override IEnumerable<IHoverTip> ExtraHoverTips => new IHoverTip[]
    {
        HoverTipFactory.FromPower<StrengthPower>(),
        HoverTipFactory.FromPower<DexterityPower>(),
    };
    public override List<(string, string)>? Localization => new()
    {
        ("title", "充能护服"),
        ("description", "在你的回合开始时，获得[gold]力量[/gold]与[gold]敏捷[/gold]。"),
        ("smartDescription", "在你的下[blue]{Amount}[/blue]个回合开始时，获得[blue]1[/blue]点[gold]力量[/gold]与[blue]1[/blue]点[gold]敏捷[/gold]。"),
    };
}

