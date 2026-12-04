using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using BaseLib.Abstracts;
using BaseLib.Utils;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.Powers;
using Saria.Pools;
using Saria.Powers;

namespace Saria.Cards;

/// <summary>硬化 — basic skill: gain 钙铠 stacks.</summary>
[Pool(typeof(ProbeCardPool))]
public sealed class ProbeHardening : SariaCardModel
{
    public ProbeHardening()
        : base(1, CardType.Skill, CardRarity.Basic, TargetType.Self)
    {
    }

    protected override IEnumerable<DynamicVar> CanonicalVars => new DynamicVar[]
    {
        new PowerVar<CalciumArmorPower>(4m),
    };

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {

        await PowerCmd.Apply<CalciumArmorPower>(
            choiceContext,
            Owner.Creature,
            DynamicVars["CalciumArmorPower"].BaseValue,
            Owner.Creature,
            this);
    }

    protected override void OnUpgrade() => DynamicVars["CalciumArmorPower"].UpgradeValueBy(2m);

    protected override IEnumerable<IHoverTip> ExtraHoverTips => new IHoverTip[]
    {
        HoverTipFactory.FromPower<CalciumArmorPower>(),
    };

    public override List<(string, string)>? Localization => new()
    {
        ("title", "硬化"),
        ("description", "获得{CalciumArmorPower:diff()}层[gold]钙铠[/gold]。"),
    };
}

/// <summary>
/// 激发 — basic skill: if you have at least 1 钙铠, spend 1 stack to apply Vulnerable.
/// Upgrading only lowers the cost (1 -> 0).
/// </summary>
[Pool(typeof(ProbeCardPool))]
public sealed class ProbeIgnite : SariaCardModel
{
    public ProbeIgnite()
        : base(1, CardType.Skill, CardRarity.Basic, TargetType.AnyEnemy)
    {
    }

    protected override IEnumerable<DynamicVar> CanonicalVars => new DynamicVar[]
    {
        new PowerVar<VulnerablePower>(2m),
    };

    private int Threshold => IsUpgraded ? 2 : 1;
    private int ExtraVulnerable => IsUpgraded ? 2 : 1;

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target, "cardPlay.Target");

        await PowerCmd.Apply<VulnerablePower>(
            choiceContext, cardPlay.Target, DynamicVars.Vulnerable.BaseValue, Owner.Creature, this);

        if (Owner.Creature.GetPowerAmount<CalciumArmorPower>() < Threshold)
            return;

        var armour = Owner.Creature.GetPower<CalciumArmorPower>();
        if (armour != null)
            await PowerCmd.Decrement(armour);

        await PowerCmd.Apply<VulnerablePower>(
            choiceContext, cardPlay.Target, ExtraVulnerable, Owner.Creature, this);
    }

    protected override void OnUpgrade() { }

    protected override IEnumerable<IHoverTip> ExtraHoverTips => new IHoverTip[]
    {
        HoverTipFactory.FromPower<VulnerablePower>(),
        HoverTipFactory.FromPower<CalciumArmorPower>(),
    };

    public override List<(string, string)>? Localization => new()
    {
        ("title", "激发"),
        ("description", "给予{VulnerablePower:diff()}层[gold]易伤[/gold]。\n若拥有大于等于{IfUpgraded:show:2|1}层[gold]钙铠[/gold]，则失去1层[gold]钙铠[/gold]，给予{IfUpgraded:show:2|1}层[gold]易伤[/gold]。"),
    };
}
