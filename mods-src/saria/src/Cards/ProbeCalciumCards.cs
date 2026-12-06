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
using MegaCrit.Sts2.Core.ValueProps;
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
        : base(0, CardType.Attack, CardRarity.Basic, TargetType.AnyEnemy)
    {
    }

    protected override IEnumerable<DynamicVar> CanonicalVars => new DynamicVar[]
    {
        new DamageVar(4m, ValueProp.Move),
    };

    private int ExtraVulnerable => IsUpgraded ? 3 : 2;

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target, "cardPlay.Target");

        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .FromCard(this, cardPlay)
            .Targeting(cardPlay.Target)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);

        if (Owner.Creature.GetPowerAmount<CalciumArmorPower>() < 2)
            return;

        var armour = Owner.Creature.GetPower<CalciumArmorPower>();
        if (armour != null)
            await PowerCmd.ModifyAmount(choiceContext, armour, -2m, Owner.Creature, this);

        await PowerCmd.Apply<VulnerablePower>(
            choiceContext, cardPlay.Target, ExtraVulnerable, Owner.Creature, this);
    }

    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(1m);

    protected override IEnumerable<IHoverTip> ExtraHoverTips => new IHoverTip[]
    {
        HoverTipFactory.FromPower<VulnerablePower>(),
        HoverTipFactory.FromPower<CalciumArmorPower>(),
    };

    public override List<(string, string)>? Localization => new()
    {
        ("title", "激发"),
        ("description", "造成{Damage:diff()}点伤害。\n若拥有大于等于2层[gold]钙铠[/gold]，则失去2层[gold]钙铠[/gold]，给予{IfUpgraded:show:3|2}层[gold]易伤[/gold]。"),
    };
}
