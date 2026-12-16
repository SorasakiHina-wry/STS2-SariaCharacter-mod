using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using BaseLib.Abstracts;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;
using MegaCrit.Sts2.Core.HoverTips;

namespace Saria.Powers;

/// <summary>
/// 钙铠 — the character's signature defensive buff.
///
///   回合开始时（Early 阶段）：获得与层数相等的格挡，**然后**失去一半层数（向下取整，至少 1 层）。
///   衰减发生在获得格挡之后、同一个 Early 阶段内；掉层会走正常的「失去钙铠」链路
///   （覆还 / 防卫经验 / 牵引 / 失甲类遗物都会响应）。
///
///   旧机制（卡牌获得格挡时扣一半）已移除；「骨矿化」仍按「从卡牌中获得格挡时补层」结算。
/// </summary>
public sealed class CalciumArmorPower : CustomPowerModel
{
    public override PowerType Type => PowerType.Buff;

    public override PowerStackType StackType => PowerStackType.Counter;

    // Placeholder art: reuse a vanilla power icon until custom art exists.
    public override string? CustomPackedIconPath => "res://images/atlases/power_atlas.sprites/thorns_power.tres";
    public override string? CustomBigIconPath => "res://images/powers/thorns_power.png";

    /// <summary>
    /// Early start of the player's turn: gain block == stacks, then lose half the stacks (rounded
    /// half away from zero). Kept in the Early pass so it resolves before card-side turn-start
    /// powers (分神 / 凝神) that use the normal pass.
    /// </summary>
    public override async Task AfterPlayerTurnStartEarly(PlayerChoiceContext choiceContext, Player player)
    {
        if (player != Owner.Player)
            return;

        LostThisTurn = 0;
        GainedThisTurn = 0;

        // 回合开始的自然衰减：允许紧密防护挡掉
        await ResolvePayout(choiceContext, respectTightGuard: true);
    }

    /// <summary>
    /// 结算一次钙铠被动：按当前层数获得格挡，然后按自然衰减规则失去层数。
    /// 卡牌（护身打击）也调用这里，保证与回合开始的衰减逻辑只有一份。
    /// </summary>
    /// <param name="respectTightGuard">是否让紧密防护挡掉这次衰减（只有回合开始的自然衰减才吃）。</param>
    public async Task ResolvePayout(
        PlayerChoiceContext choiceContext, bool respectTightGuard, CardModel? cardSource = null)
    {
        if (Amount <= 0)
            return;

        int stacks = Amount;
        Flash();
        await CreatureCmd.GainBlock(Owner, stacks, ValueProp.Unpowered, null);

        if (respectTightGuard)
        {
            var guard = Owner.GetPower<ProbeTightGuardPower>();
            if (guard != null && guard.Amount > 0)
            {
                Flash();
                await PowerCmd.Decrement(guard);
                return;
            }
        }

        // 获得格挡之后立刻衰减：向下取整，但至少 1 层（7 -> 3，1 -> 1）
        int loss = Math.Max(1, stacks / 2);
        if (loss > 0)
            await PowerCmd.ModifyAmount(choiceContext, this, -loss, Owner, cardSource);
    }

    /// <summary>从卡牌获得格挡时只触发「骨矿化」补层（旧机制的衰减已移除）。</summary>
    public override async Task AfterBlockGained(Creature creature, decimal amount, ValueProp props, CardModel? cardSource)
    {
        if (creature != Owner || cardSource == null)
            return; // not us, or not block from a card

        var bone = Owner.GetPower<ProbeBoneMineralizePower>();
        if (bone != null && bone.Amount > 0)
            await PowerCmd.Apply<CalciumArmorPower>(new ThrowingPlayerChoiceContext(), Owner, bone.Amount, Owner, cardSource);
    }

    /// <summary>How many armour stacks have been gained in this combat.</summary>
    public int TotalGainedThisCombat { get; private set; }

    /// <summary>本场战斗累计失去过的钙铠层数（战略终结）。</summary>
    public int TotalLostThisCombat { get; private set; }

    /// <summary>本回合累计失去过的钙铠层数（覆还的动态描述用），回合开始时清零。</summary>
    public int LostThisTurn { get; private set; }

    /// <summary>本回合累计获得过的钙铠层数（共振用），回合开始时清零。</summary>
    public int GainedThisTurn { get; private set; }

    /// <summary>
    /// Tracks armour gained/lost so other cards can react:
    ///   共振  — every gained stack deals damage once
    ///   防卫经验 — the first 8 lost stacks each turn draw cards
    /// </summary>
    public override async Task AfterPowerAmountChanged(
        PlayerChoiceContext choiceContext,
        PowerModel power,
        decimal amount,
        Creature? applier,
        CardModel? cardSource)
    {
        if (power is not CalciumArmorPower armour || armour.Owner != Owner)
            return;

        if (amount > 0)
        {
            int gained = (int)amount;
            TotalGainedThisCombat += gained;
            GainedThisTurn += gained;

            var practice = Owner.GetPower<ProbePracticePower>();
            if (practice != null)
                await practice.OnArmourGained(choiceContext, gained);
        }
        else if (amount < 0)
        {
            int lostNow = (int)(-amount);
            TotalLostThisCombat += lostNow;
            LostThisTurn += lostNow;

            var experience = Owner.GetPower<ProbeDefenseExperiencePower>();
            if (experience != null)
                await experience.OnArmourLost(choiceContext, (int)(-amount));

        }
    }

    protected override IEnumerable<IHoverTip> ExtraHoverTips => new IHoverTip[]
    {
        HoverTipFactory.Static(StaticHoverTip.Block),
    };
    public override List<(string, string)>? Localization => new()
    {
        ("title", "钙铠"),
        // 原版范式：description 不带数字，smartDescription 用 [blue]{Amount}[/blue]
        ("description", "回合开始时，获得[gold]格挡[/gold]，然后失去一半的层数，至少失去1层。"),
        ("smartDescription", "回合开始时，获得[blue]{Amount}[/blue]点[gold]格挡[/gold]，然后失去一半的层数，至少失去1层。"),
    };
}
