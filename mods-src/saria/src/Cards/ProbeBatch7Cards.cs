using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BaseLib.Abstracts;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Combat.History.Entries;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using BaseLib.Utils;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using Saria.Pools;
using Saria.Powers;

namespace Saria.Cards;

/// <summary>封装 — armour, block, and a card back from the discard pile next turn.</summary>
[Pool(typeof(ProbeCardPool))]
public sealed class ProbeEncapsulate : SariaCardModel
{
    public ProbeEncapsulate() : base(1, CardType.Skill, CardRarity.Common, TargetType.Self) { }

    public override bool GainsBlock => true;

    protected override IEnumerable<DynamicVar> CanonicalVars => new DynamicVar[]
    {
        new PowerVar<CalciumArmorPower>(3m),
        new PowerVar<ProbeEncapsulatePower>(1m),
    };

    protected override async Task OnPlay(PlayerChoiceContext ctx, CardPlay play)
    {
        await PowerCmd.Apply<CalciumArmorPower>(ctx, Owner.Creature, DynamicVars["CalciumArmorPower"].BaseValue, Owner.Creature, this);
        await PowerCmd.Apply<ProbeEncapsulatePower>(ctx, Owner.Creature, DynamicVars["ProbeEncapsulatePower"].BaseValue, Owner.Creature, this);
    }

    protected override void OnUpgrade()
    {
        DynamicVars["CalciumArmorPower"].UpgradeValueBy(1m);
    }

    protected override IEnumerable<IHoverTip> ExtraHoverTips => new IHoverTip[]
    {
        HoverTipFactory.FromPower<CalciumArmorPower>(),
        HoverTipFactory.Static(StaticHoverTip.Block),
    };
    public override List<(string, string)>? Localization => new()
    {
        ("title", "封装"),
        ("description", "获得{CalciumArmorPower:diff()}层[gold]钙铠[/gold]。\n在下个回合开始时，将[gold]弃牌堆[/gold]中的一张牌加入你的[gold]手牌[/gold]。"),
    };
}

/// <summary>膨化 — hit everything, then cash every armour stack into block.</summary>
[Pool(typeof(ProbeCardPool))]
public sealed class ProbePuffUp : SariaCardModel
{
    public ProbePuffUp() : base(1, CardType.Attack, CardRarity.Uncommon, TargetType.AllEnemies) { }

    protected override IEnumerable<DynamicVar> CanonicalVars => new DynamicVar[]
    {
        new DamageVar(7m, ValueProp.Move),
    };

    protected override async Task OnPlay(PlayerChoiceContext ctx, CardPlay play)
    {
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .FromCard(this, play)
            .TargetingAllOpponents(CombatState)
            .WithHitFx("vfx/vfx_attack_blunt")
            .Execute(ctx);

        int armour = Owner.Creature.GetPowerAmount<CalciumArmorPower>();
        var power = Owner.Creature.GetPower<CalciumArmorPower>();
        if (armour > 0 && power != null)
        {
            await PowerCmd.ModifyAmount(ctx, power, -armour, Owner.Creature, this);
            await CreatureCmd.GainBlock(Owner.Creature, armour * 2, ValueProp.Unpowered, play);
        }
    }

    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(3m);

    protected override IEnumerable<IHoverTip> ExtraHoverTips => new IHoverTip[]
    {
        HoverTipFactory.FromPower<CalciumArmorPower>(),
        HoverTipFactory.Static(StaticHoverTip.Block),
    };
    public override List<(string, string)>? Localization => new()
    {
        ("title", "膨化"),
        ("description", "对所有敌人造成{Damage:diff()}点伤害。\n失去所有[gold]钙铠[/gold]，并获得等量于其数值两倍的[gold]格挡[/gold]。"),
    };
}

/// <summary>围歼 — spend up to five armour stacks as separate hits, gain Vigor, return to hand.</summary>
[Pool(typeof(ProbeCardPool))]
public sealed class ProbeEncircle : SariaCardModel
{
    public ProbeEncircle() : base(1, CardType.Attack, CardRarity.Rare, TargetType.AnyEnemy) { }

    protected override IEnumerable<DynamicVar> CanonicalVars => new DynamicVar[]
    {
        new DamageVar(3m, ValueProp.Move),
        new PowerVar<SetupStrikePower>(2m),
        new DynamicVar("ArmorCost", 3m),
    };

    protected override async Task OnPlay(PlayerChoiceContext ctx, CardPlay play)
    {
        int available = Owner.Creature.GetPowerAmount<CalciumArmorPower>();
        int spend = (int)DynamicVars["ArmorCost"].BaseValue;
        if (spend > available)
            spend = available;

        var power = Owner.Creature.GetPower<CalciumArmorPower>();
        if (spend > 0 && power != null)
        {
            await PowerCmd.ModifyAmount(ctx, power, -spend, Owner.Creature, this);
            ArgumentNullException.ThrowIfNull(play.Target, "cardPlay.Target");
            await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
                .FromCard(this, play)
                .Targeting(play.Target)
                .WithHitCount(spend)
                .WithHitFx("vfx/vfx_attack_blunt")
                .Execute(ctx);
        }

        await PowerCmd.Apply<SetupStrikePower>(ctx, Owner.Creature, DynamicVars["SetupStrikePower"].BaseValue, Owner.Creature, this);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(1m);
        DynamicVars["SetupStrikePower"].UpgradeValueBy(1m);
    }

    /// <summary>Returns to hand instead of the discard pile.</summary>
    protected override CardLocation GetResultLocationForCardPlay()
    {
        var location = base.GetResultLocationForCardPlay();
        if (location.pileType == PileType.Discard)
            location.pileType = PileType.Hand;
        return location;
    }

    protected override IEnumerable<IHoverTip> ExtraHoverTips => new IHoverTip[]
    {
        HoverTipFactory.FromPower<CalciumArmorPower>(),
        HoverTipFactory.FromPower<SetupStrikePower>(),
    };
    public override List<(string, string)>? Localization => new()
    {
        ("title", "围歼"),
        ("description", "失去至多{ArmorCost}层[gold]钙铠[/gold]，每层造成{Damage:diff()}点伤害。\n在本回合获得{SetupStrikePower:diff()}点[gold]力量[/gold]。\n将此牌返回你的[gold]手牌[/gold]。"),
    };
}

/// <summary>战略终结 — damage grows with every armour stack gained this combat.</summary>
[Pool(typeof(ProbeCardPool))]
public sealed class ProbeStrategicEnd : SariaCardModel
{
    public ProbeStrategicEnd() : base(1, CardType.Attack, CardRarity.Rare, TargetType.AnyEnemy) { }

    protected override IEnumerable<DynamicVar> CanonicalVars => new DynamicVar[]
    {
        new CalculationBaseVar(8m),
        new ExtraDamageVar(2m),
        new CalculatedDamageVar(ValueProp.Move).WithMultiplier(
            (card, _) => card.Owner.Creature.GetPower<CalciumArmorPower>()?.TotalLostThisCombat ?? 0),
    };

    protected override async Task OnPlay(PlayerChoiceContext ctx, CardPlay play)
    {
        ArgumentNullException.ThrowIfNull(play.Target, "cardPlay.Target");
        await DamageCmd.Attack(DynamicVars.CalculatedDamage)
            .FromCard(this, play)
            .Targeting(play.Target)
            .WithHitFx("vfx/vfx_attack_blunt")
            .Execute(ctx);
    }

    protected override void OnUpgrade() => DynamicVars.ExtraDamage.UpgradeValueBy(2m);

    protected override IEnumerable<IHoverTip> ExtraHoverTips => new IHoverTip[]
    {
        HoverTipFactory.FromPower<CalciumArmorPower>(),
    };
    public override List<(string, string)>? Localization => new()
    {
        ("title", "战略终结"),
        ("description", "造成{CalculatedDamage:diff()}点伤害。\n在本场战斗中，你每失去过1层[gold]钙铠[/gold]，伤害增加{ExtraDamage:diff()}。"),
    };
}

/// <summary>缠斗 — damage equal to current armour, then back on top of the draw pile.</summary>
[Pool(typeof(ProbeCardPool))]
public sealed class ProbeTangle : SariaCardModel
{
    public ProbeTangle() : base(1, CardType.Attack, CardRarity.Rare, TargetType.AnyEnemy) { }

    public override bool GainsBlock => true;

    protected override IEnumerable<DynamicVar> CanonicalVars => new DynamicVar[]
    {
        new DamageVar(4m, ValueProp.Move),
    };

    protected override async Task OnPlay(PlayerChoiceContext ctx, CardPlay play)
    {
        ArgumentNullException.ThrowIfNull(play.Target, "cardPlay.Target");

        var attack = await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .FromCard(this, play)
            .Targeting(play.Target)
            .WithHitFx("vfx/vfx_attack_blunt")
            .Execute(ctx);

        decimal total = attack.Results.SelectMany(r => r).Sum(r => r.TotalDamage + r.OverkillDamage);
        if (total > 0)
            await PowerCmd.Apply<CalciumArmorPower>(ctx, Owner.Creature, total, Owner.Creature, this);
    }

    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(3m);

    protected override IEnumerable<IHoverTip> ExtraHoverTips => new IHoverTip[]
    {
        HoverTipFactory.FromPower<CalciumArmorPower>(),
    };
    public override List<(string, string)>? Localization => new()
    {
        ("title", "缠斗"),
        ("description", "造成{Damage:diff()}点伤害。\n获得等量于所造成伤害的[gold]钙铠[/gold]。"),
    };
}

/// <summary>臂甲 — cheap Strength that copies itself into the discard pile.</summary>
[Pool(typeof(ProbeCardPool))]
public sealed class ProbeArmguard : SariaCardModel
{
    public ProbeArmguard() : base(1, CardType.Skill, CardRarity.Rare, TargetType.Self) { }

    protected override IEnumerable<DynamicVar> CanonicalVars => new DynamicVar[]
    {
        new PowerVar<VigorPower>(5m),
    };

    protected override async Task OnPlay(PlayerChoiceContext ctx, CardPlay play)
    {
        await PowerCmd.Apply<VigorPower>(ctx, Owner.Creature, DynamicVars["VigorPower"].BaseValue, Owner.Creature, this);

        var copy = CreateClone();
        CardCmd.PreviewCardPileAdd(await CardPileCmd.AddGeneratedCardToCombat(copy, PileType.Discard, Owner), 2.2f);
    }

    protected override void OnUpgrade() => DynamicVars["VigorPower"].UpgradeValueBy(2m);

    protected override IEnumerable<IHoverTip> ExtraHoverTips => new IHoverTip[]
    {
        HoverTipFactory.FromPower<VigorPower>(),
    };
    public override List<(string, string)>? Localization => new()
    {
        ("title", "臂甲"),
        ("description", "获得{VigorPower:diff()}点[gold]活力[/gold]。\n将一张此牌的复制品加入你的[gold]弃牌堆[/gold]。"),
    };
}

/// <summary>渗透 — spend a stack, then apply Vulnerable + Weak several times to everything.</summary>
[Pool(typeof(ProbeCardPool))]
public sealed class ProbeOsmosis : SariaCardModel
{
    public ProbeOsmosis() : base(1, CardType.Skill, CardRarity.Ancient, TargetType.AnyEnemy) { }

    protected override IEnumerable<DynamicVar> CanonicalVars => new DynamicVar[]
    {
        new DamageVar(18m, ValueProp.Move),
        new PowerVar<VulnerablePower>(2m),
        new PowerVar<WeakPower>(1m),
    };

    protected override async Task OnPlay(PlayerChoiceContext ctx, CardPlay play)
    {
        ArgumentNullException.ThrowIfNull(play.Target, "cardPlay.Target");

        var power = Owner.Creature.GetPower<CalciumArmorPower>();
        if (power != null && power.Amount > 0)
            await PowerCmd.ModifyAmount(ctx, power, -1m, Owner.Creature, this);

        for (int i = 0; i < 2; i++)
        {
            await PowerCmd.Apply<WeakPower>(ctx, play.Target, DynamicVars.Weak.BaseValue, Owner.Creature, this);
            await PowerCmd.Apply<VulnerablePower>(ctx, play.Target, DynamicVars.Vulnerable.BaseValue, Owner.Creature, this);
        }

        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .FromCard(this, play)
            .Targeting(play.Target)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(ctx);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(5m);
        DynamicVars.Weak.UpgradeValueBy(1m);
    }

    protected override IEnumerable<IHoverTip> ExtraHoverTips => new IHoverTip[]
    {
        HoverTipFactory.FromPower<CalciumArmorPower>(),
        HoverTipFactory.FromPower<VulnerablePower>(),
        HoverTipFactory.FromPower<WeakPower>(),
    };
    public override List<(string, string)>? Localization => new()
    {
        ("title", "渗透"),
        ("description", "失去1层[gold]钙铠[/gold]。\n给予{WeakPower:diff()}层[gold]虚弱[/gold]与{VulnerablePower:diff()}层[gold]易伤[/gold]2次。\n造成{Damage:diff()}点伤害。"),
    };
}

/// <summary>极限功率 — the permanent power behind the card of the same name.</summary>
[Pool(typeof(ProbeCardPool))]
public sealed class ProbeOverclock : SariaCardModel
{
    public ProbeOverclock() : base(2, CardType.Power, CardRarity.Ancient, TargetType.Self) { }

    protected override IEnumerable<DynamicVar> CanonicalVars => new DynamicVar[]
    {
        new PowerVar<ProbeOverclockPower>(1m),
    };

    protected override async Task OnPlay(PlayerChoiceContext ctx, CardPlay play)
    {
        await PowerCmd.Apply<ProbeOverclockPower>(ctx, Owner.Creature, DynamicVars["ProbeOverclockPower"].BaseValue, Owner.Creature, this);
    }

    protected override void OnUpgrade() => EnergyCost.UpgradeBy(-1);

    protected override IEnumerable<IHoverTip> ExtraHoverTips => new IHoverTip[]
    {
        HoverTipFactory.FromPower<CalciumArmorPower>(),
    };
    public override List<(string, string)>? Localization => new()
    {
        ("title", "极限功率"),
        ("description", "在你的回合开始时，失去所有[gold]格挡[/gold]，并获得相同数值的[gold]钙铠[/gold]。"),
    };
}

/// <summary>共振 — every armour stack gained this turn hits the chosen enemy once.</summary>
[Pool(typeof(ProbeCardPool))]
public sealed class ProbeResonance : SariaCardModel
{
    private const string HitsKey = "CalculatedHits";

    public ProbeResonance() : base(1, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy) { }

    public override IEnumerable<CardKeyword> CanonicalKeywords => new[] { CardKeyword.Retain };

    protected override IEnumerable<DynamicVar> CanonicalVars => new DynamicVar[]
    {
        new DamageVar(2m, ValueProp.Move),
        new CalculationBaseVar(0m),
        new CalculationExtraVar(1m),
        new CalculatedHitCountVar(HitsKey).WithMultiplier((card, _) =>
            CombatManager.Instance.History.Entries
                .OfType<PowerReceivedEntry>()
                .Where(e => e.Power is CalciumArmorPower
                            && e.Actor == card.Owner.Creature
                            && e.Amount > 0
                            && e.HappenedThisTurn(card.CombatState))
                .Sum(e => (int)e.Amount)),
    };

    protected override async Task OnPlay(PlayerChoiceContext ctx, CardPlay play)
    {
        ArgumentNullException.ThrowIfNull(play.Target, "cardPlay.Target");

        int hits = (int)((CalculatedVar)DynamicVars[HitsKey]).Calculate(play.Target);
        if (hits <= 0)
            return;

        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .FromCard(this, play)
            .Targeting(play.Target)
            .WithHitCount(hits)
            .WithHitFx("vfx/vfx_attack_blunt")
            .Execute(ctx);
    }

    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(1m);

    protected override IEnumerable<IHoverTip> ExtraHoverTips => new IHoverTip[]
    {
        HoverTipFactory.FromPower<CalciumArmorPower>(),
    };

    public override List<(string, string)>? Localization => new()
    {
        ("title", "共振"),
        ("description", "在本回合每获得1层[gold]钙铠[/gold]，就造成{Damage:diff()}点伤害一次。"),
    };
}

/// <summary>防卫经验 — the first eight armour stacks lost each turn draw cards.</summary>
[Pool(typeof(ProbeCardPool))]
public sealed class ProbeDefenseExperience : SariaCardModel
{
    public ProbeDefenseExperience() : base(1, CardType.Power, CardRarity.Uncommon, TargetType.Self) { }

    protected override IEnumerable<DynamicVar> CanonicalVars => new DynamicVar[]
    {
        new PowerVar<ProbeDefenseExperiencePower>(1m),
    };

    protected override async Task OnPlay(PlayerChoiceContext ctx, CardPlay play)
    {
        await CreatureCmd.TriggerAnim(Owner.Creature, "PowerUp", Owner.Character.PowerUpAnimDelay);
        await PowerCmd.Apply<ProbeDefenseExperiencePower>(
            ctx, Owner.Creature, DynamicVars["ProbeDefenseExperiencePower"].BaseValue, Owner.Creature, this);
    }

    protected override void OnUpgrade() => EnergyCost.UpgradeBy(-1);

    protected override IEnumerable<IHoverTip> ExtraHoverTips => new IHoverTip[]
    {
        HoverTipFactory.FromPower<CalciumArmorPower>(),
    };
    public override List<(string, string)>? Localization => new()
    {
        ("title", "防卫经验"),
        ("description", "你在每回合第一次累计失去7层[gold]钙铠[/gold]时，获得1点[gold]力量[/gold]。"),
    };
}
