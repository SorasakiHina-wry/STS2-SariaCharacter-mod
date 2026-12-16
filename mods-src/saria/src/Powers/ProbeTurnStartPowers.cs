using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using BaseLib.Abstracts;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;
using MegaCrit.Sts2.Core.HoverTips;
using Saria.Powers;

namespace Saria.Powers;

// Turn-start companions for 钙铠 cards. They run in AfterPlayerTurnStart, which fires after
// AfterSideTurnStart - the hook 钙铠 pays its block out in - so "after the armour gives block"
// holds regardless of model iteration order.

/// <summary>
/// 分神 — vanilla-style single power with an internal counter.
///
///   Amount        = 回合开始时将失去的格挡总量（分神每次 +3，分神+ 每次 +2）
///   ArmorGain     = 打出次数（内部计数器，不显示在图标上；每次打出 +1）
///   Turn start    : 失去 min(Amount, 当前格挡) 点格挡，获得 ArmorGain 层钙铠
///
/// The card bumps ArmorGain through IncrementArmorGain(), exactly like vanilla InfernoPower.
/// </summary>
public sealed class ProbeDistractPower : CustomPowerModel
{
    public override PowerType Type => PowerType.Buff;

    public override PowerStackType StackType => PowerStackType.Counter;

    public override string? CustomPackedIconPath => "res://images/atlases/power_atlas.sprites/thorns_power.tres";
    public override string? CustomBigIconPath => "res://images/powers/thorns_power.png";

    protected override IEnumerable<DynamicVar> CanonicalVars => new DynamicVar[]
    {
        new IntVar("BlockLoss", 4m),
    };

    /// <summary>由分神卡设置：回合开始时要失去的格挡量。</summary>
    public void SetBlockLoss(int amount)
    {
        AssertMutable();
        DynamicVars["BlockLoss"].BaseValue = amount;
        DynamicVars["BlockLoss"].PreviewValue = amount;
    }

    public override async Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        if (player != Owner.Player || Amount <= 0)
            return;

        int blockLoss = DynamicVars["BlockLoss"].IntValue;
        if (blockLoss > 0 && Owner.Block > 0)
        {
            decimal loss = Math.Min(blockLoss, Owner.Block);
            if (loss > 0)
                await CreatureCmd.LoseBlock(choiceContext, Owner, loss, null);
        }

        Flash();
        await PowerCmd.Apply<CalciumArmorPower>(choiceContext, Owner, Amount, Owner, null);
    }

    protected override IEnumerable<IHoverTip> ExtraHoverTips => new IHoverTip[]
    {
        HoverTipFactory.Static(StaticHoverTip.Block),
        HoverTipFactory.FromPower<CalciumArmorPower>(),
    };
    public override List<(string, string)>? Localization => new()
    {
        ("title", "分神"),
        ("description", "回合开始时，失去[gold]格挡[/gold]，获得[gold]钙铠[/gold]。"),
        ("smartDescription", "回合开始时，失去[blue]{BlockLoss}[/blue]点[gold]格挡[/gold]，获得[blue]{Amount}[/blue]层[gold]钙铠[/gold]。"),
    };
}

/// <summary>
/// 凝神 — 每当你打出一张能力牌，获得 Amount 层钙铠（每张卡叠加 Amount）。
/// </summary>
public sealed class ProbeFocusMindPower : CustomPowerModel
{
    public override PowerType Type => PowerType.Buff;

    public override PowerStackType StackType => PowerStackType.Counter;

    public override string? CustomPackedIconPath => "res://images/atlases/power_atlas.sprites/thorns_power.tres";
    public override string? CustomBigIconPath => "res://images/powers/thorns_power.png";

    /// <summary>
    /// 每打出一张能力牌获得 Amount 层钙铠。
    /// 先记录、在 AfterCardPlayed 统一结算（照原版「余像」的做法）：这样打出的若是「凝神」自身，
    /// 结算时它才刚被挂上，不会给自己加层；同时也能拿到 PlayerChoiceContext，让「获得钙铠」类联动正常触发。
    /// </summary>
    private sealed class Data
    {
        public readonly Dictionary<CardModel, int> amountsForPlayedCards = new();
    }

    protected override object? InitInternalData() => new Data();

    public override async Task BeforeCardPlayed(CardPlay cardPlay)
    {
        if (Amount <= 0 || cardPlay.Card.Owner != Owner.Player || cardPlay.Card.Type != CardType.Power)
            return;

        GetInternalData<Data>().amountsForPlayedCards.Add(cardPlay.Card, Amount);
        await Task.CompletedTask;
    }

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (!GetInternalData<Data>().amountsForPlayedCards.Remove(cardPlay.Card, out int value) || value <= 0)
            return;

        Flash();
        await PowerCmd.Apply<CalciumArmorPower>(choiceContext, Owner, value, Owner, null);
    }

    protected override IEnumerable<IHoverTip> ExtraHoverTips => new IHoverTip[]
    {
        HoverTipFactory.FromPower<CalciumArmorPower>(),
    };
    public override List<(string, string)>? Localization => new()
    {
        ("title", "凝神"),
        ("description", "你每打出一张[gold]能力牌[/gold]，就获得[gold]钙铠[/gold]。"),
        ("smartDescription", "你每打出一张[gold]能力牌[/gold]，就获得[blue]{Amount}[/blue]层[gold]钙铠[/gold]。"),
    };
}
