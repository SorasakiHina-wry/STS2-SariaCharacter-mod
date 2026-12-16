using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BaseLib.Abstracts;
using BaseLib.Utils;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Combat.History.Entries;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using Saria.Pools;
using Saria.Powers;

namespace Saria.Cards;

// 2026-11-09 batch (8 cards).

/// <summary>战术 — block now, armour + block next turn.</summary>
[Pool(typeof(ProbeCardPool))]
public sealed class ProbeTactics : SariaCardModel
{
    public ProbeTactics() : base(2, CardType.Skill, CardRarity.Common, TargetType.Self) { }

    public override bool GainsBlock => true;

    protected override IEnumerable<IHoverTip> ExtraHoverTips => new IHoverTip[]
    {
        HoverTipFactory.FromPower<CalciumArmorPower>(),
        HoverTipFactory.Static(StaticHoverTip.Block),
    };

    protected override IEnumerable<DynamicVar> CanonicalVars => new DynamicVar[]
    {
        new BlockVar(6m, ValueProp.Move),
        new PowerVar<ProbeNextTurnArmorPower>(6m),
        new PowerVar<BlockNextTurnPower>(6m),
    };

    protected override async Task OnPlay(PlayerChoiceContext ctx, CardPlay play)
    {

        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, play);
        await PowerCmd.Apply<ProbeNextTurnArmorPower>(
            ctx, Owner.Creature, DynamicVars["ProbeNextTurnArmorPower"].BaseValue, Owner.Creature, this);
        await PowerCmd.Apply<BlockNextTurnPower>(
            ctx, Owner.Creature, DynamicVars["BlockNextTurnPower"].BaseValue, Owner.Creature, this);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Block.UpgradeValueBy(1m);
        DynamicVars["ProbeNextTurnArmorPower"].UpgradeValueBy(3m);
        DynamicVars["BlockNextTurnPower"].UpgradeValueBy(1m);
    }
    public override List<(string, string)>? Localization => new()
    {
        ("title", "战术"),
        ("description", "获得{Block:diff()}点[gold]格挡[/gold]。\n在下个回合开始时，获得{ProbeNextTurnArmorPower:diff()}层[gold]钙铠[/gold]与{BlockNextTurnPower:diff()}点[gold]格挡[/gold]。"),
    };
}

/// <summary>强制唤醒 — armour now, more armour next turn.</summary>
[Pool(typeof(ProbeCardPool))]
public sealed class ProbeForcedWake : SariaCardModel
{
    public ProbeForcedWake() : base(2, CardType.Skill, CardRarity.Common, TargetType.Self) { }

    public override IEnumerable<CardKeyword> CanonicalKeywords => new[] { CardKeyword.Ethereal };

    protected override IEnumerable<IHoverTip> ExtraHoverTips => new IHoverTip[]
    {
        HoverTipFactory.FromPower<CalciumArmorPower>(),
        HoverTipFactory.FromPower<BlockNextTurnPower>(),
        HoverTipFactory.Static(StaticHoverTip.Block),
    };

    protected override IEnumerable<DynamicVar> CanonicalVars => new DynamicVar[]
    {
        new BlockVar(9m, ValueProp.Move),
        new PowerVar<ProbeNextTurnArmorPower>(8m),
    };

    protected override async Task OnPlay(PlayerChoiceContext ctx, CardPlay play)
    {
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, play);
        await PowerCmd.Apply<ProbeNextTurnArmorPower>(
            ctx, Owner.Creature, DynamicVars["ProbeNextTurnArmorPower"].BaseValue, Owner.Creature, this);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Block.UpgradeValueBy(2m);
        DynamicVars["ProbeNextTurnArmorPower"].UpgradeValueBy(2m);
    }
    public override List<(string, string)>? Localization => new()
    {
        ("title", "强制唤醒"),
        ("description", "获得{Block:diff()}点[gold]格挡[/gold]。\n在下个回合开始时，获得{ProbeNextTurnArmorPower:diff()}层[gold]钙铠[/gold]。"),
    };
}

/// <summary>拓印 — armour, plus a copy of the next attack you play this turn.</summary>
[Pool(typeof(ProbeCardPool))]
public sealed class ProbeImprint : SariaCardModel
{
    public ProbeImprint() : base(0, CardType.Attack, CardRarity.Common, TargetType.AnyEnemy) { }

    protected override IEnumerable<IHoverTip> ExtraHoverTips => new IHoverTip[]
    {
        HoverTipFactory.FromPower<ProbeImprintPower>(),
    };

    protected override IEnumerable<DynamicVar> CanonicalVars => new DynamicVar[]
    {
        new DamageVar(4m, ValueProp.Move),
        new PowerVar<ProbeImprintPower>(1m),
    };

    protected override async Task OnPlay(PlayerChoiceContext ctx, CardPlay play)
    {
        ArgumentNullException.ThrowIfNull(play.Target, "cardPlay.Target");

        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .FromCard(this, play)
            .Targeting(play.Target)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(ctx);

        await PowerCmd.Apply<ProbeImprintPower>(
            ctx, Owner.Creature, DynamicVars["ProbeImprintPower"].BaseValue, Owner.Creature, this);
    }

    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(2m);

    public override List<(string, string)>? Localization => new()
    {
        ("title", "拓印"),
        ("description", "造成{Damage:diff()}点伤害。\n将你本回合打出的下一张[gold]攻击牌[/gold]的复制品加入你的[gold]手牌[/gold]。"),
    };
}

/// <summary>紊乱 — damage, and the enemy pays you armour if it drops low.</summary>
[Pool(typeof(ProbeCardPool))]
public sealed class ProbeDisorder : SariaCardModel
{
    public ProbeDisorder() : base(1, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy) { }

    public override IEnumerable<CardKeyword> CanonicalKeywords => new[] { CardKeyword.Exhaust };

    protected override IEnumerable<IHoverTip> ExtraHoverTips => new IHoverTip[]
    {
        HoverTipFactory.FromPower<CalciumArmorPower>(),
        HoverTipFactory.FromPower<ProbeDisorderPower>(),
    };

    protected override IEnumerable<DynamicVar> CanonicalVars => new DynamicVar[]
    {
        new DamageVar(7m, ValueProp.Move),
        new PowerVar<ProbeDisorderPower>(10m),
    };

    protected override async Task OnPlay(PlayerChoiceContext ctx, CardPlay play)
    {

        ArgumentNullException.ThrowIfNull(play.Target, "cardPlay.Target");

        await PowerCmd.Apply<ProbeDisorderPower>(
            ctx, play.Target, DynamicVars["ProbeDisorderPower"].BaseValue, Owner.Creature, this);
        await ProbeCardKit.Hit(ctx, play, this, "vfx/vfx_attack_slash");
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(2m);
        DynamicVars["ProbeDisorderPower"].UpgradeValueBy(5m);
    }
    public override List<(string, string)>? Localization => new()
    {
        ("title", "紊乱"),
        ("description", "当该敌人生命小于等于50%时，仅一次使你获得{ProbeDisorderPower:diff()}层[gold]钙铠[/gold]。\n造成{Damage:diff()}点伤害。"),
    };
}

/// <summary>精密操作 — heavy hit, next armour gain this turn refunds energy.</summary>
[Pool(typeof(ProbeCardPool))]
public sealed class ProbePrecision : SariaCardModel
{
    public ProbePrecision() : base(2, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy) { }

    protected override IEnumerable<IHoverTip> ExtraHoverTips => new IHoverTip[]
    {
        HoverTipFactory.FromPower<CalciumArmorPower>(),
        HoverTipFactory.FromPower<ProbePrecisionPower>(),
    };

    protected override IEnumerable<DynamicVar> CanonicalVars => new DynamicVar[]
    {
        new DamageVar(13m, ValueProp.Move),
        new EnergyVar(1),
        new EnergyVar("NextTurnEnergy", 1),
    };

    protected override async Task OnPlay(PlayerChoiceContext ctx, CardPlay play)
    {

        ArgumentNullException.ThrowIfNull(play.Target, "cardPlay.Target");

        await PowerCmd.Apply<ProbePrecisionPower>(
            ctx, Owner.Creature, DynamicVars.Energy.BaseValue, Owner.Creature, this);
        await ProbeCardKit.Hit(ctx, play, this, "vfx/vfx_attack_blunt");
        await PowerCmd.Apply<EnergyNextTurnPower>(
            ctx, Owner.Creature, DynamicVars["NextTurnEnergy"].BaseValue, Owner.Creature, this);
    }

    protected override void OnUpgrade()
    {
        DynamicVars["NextTurnEnergy"].UpgradeValueBy(1m);
        DynamicVars.Damage.UpgradeValueBy(2m);
    }
    public override List<(string, string)>? Localization => new()
    {
        ("title", "精密操作"),
        ("description", "在本回合你下一次获得[gold]钙铠[/gold]时，获得{Energy:energyIcons()}。\n造成{Damage:diff()}点伤害。\n下回合，获得{NextTurnEnergy:energyIcons()}。"),
    };
}

/// <summary>冲拳 — four (upgraded five) small hits.</summary>
[Pool(typeof(ProbeCardPool))]
public sealed class ProbeRushPunch : SariaCardModel
{
    public ProbeRushPunch() : base(1, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy) { }

    private const string HitsKey = "CalculatedHits";

    protected override IEnumerable<DynamicVar> CanonicalVars => new DynamicVar[]
    {
        new DamageVar(4m, ValueProp.Move),
        new CalculationBaseVar(0m),
        new CalculationExtraVar(1m),
        new CalculatedHitCountVar(HitsKey).WithMultiplier((card, _) =>
            CombatManager.Instance.History.CardPlaysFinished.Count(e =>
                e.HappenedThisTurn(card.CombatState) && e.CardPlay.Player == card.Owner)),
    };

    protected override async Task OnPlay(PlayerChoiceContext ctx, CardPlay play)
    {

        ArgumentNullException.ThrowIfNull(play.Target, "cardPlay.Target");
        await ProbeCardKit.SpendArmor(ctx, this, 2);

        // 参照原版「终结技」：命中次数 = 本回合已打出的牌数（不含本张）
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
        ("title", "冲拳"),
        ("description", "失去2层[gold]钙铠[/gold]。\n在这个回合内每打出过一张牌，就造成{Damage:diff()}点伤害一次。"),
    };
}

/// <summary>止血 — spend armour; only the first two hits a turn land.</summary>
[Pool(typeof(ProbeCardPool))]
public sealed class ProbeHemostasis : SariaCardModel
{
    public ProbeHemostasis() : base(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self) { }

    private int ArmorCost => IsUpgraded ? 2 : 4;

    protected override IEnumerable<IHoverTip> ExtraHoverTips => new IHoverTip[]
    {
        HoverTipFactory.FromPower<CalciumArmorPower>(),
        HoverTipFactory.FromPower<ProbeHemostasisPower>(),
    };

    protected override async Task OnPlay(PlayerChoiceContext ctx, CardPlay play)
    {

        var armour = Owner.Creature.GetPower<CalciumArmorPower>();
        if (armour != null && armour.Amount > 0)
        {
            int loss = Math.Min(ArmorCost, armour.Amount);
            if (loss > 0)
                await PowerCmd.ModifyAmount(ctx, armour, -loss, Owner.Creature, this);
        }

        await PowerCmd.Apply<ProbeHemostasisPower>(ctx, Owner.Creature, 1m, Owner.Creature, this);
    }
    public override List<(string, string)>? Localization => new()
    {
        ("title", "止血"),
        ("description", "失去{IfUpgraded:show:2|4}层[gold]钙铠[/gold]。\n你在下个回合开始前至多受到2次伤害。"),
    };
}

/// <summary>创始人 — big hits build armour.</summary>
[Pool(typeof(ProbeCardPool))]
public sealed class ProbeFounder : SariaCardModel
{
    public ProbeFounder() : base(1, CardType.Power, CardRarity.Rare, TargetType.Self) { }

    protected override IEnumerable<IHoverTip> ExtraHoverTips => new IHoverTip[]
    {
        HoverTipFactory.FromPower<CalciumArmorPower>(),
        HoverTipFactory.FromPower<ProbeFounderPower>(),
    };

    protected override IEnumerable<DynamicVar> CanonicalVars => new DynamicVar[]
    {
        new PowerVar<ProbeFounderPower>(2m),
    };

    protected override async Task OnPlay(PlayerChoiceContext ctx, CardPlay play)
    {

        await CreatureCmd.TriggerAnim(Owner.Creature, "PowerUp", Owner.Character.PowerUpAnimDelay);
        await PowerCmd.Apply<ProbeFounderPower>(
            ctx, Owner.Creature, DynamicVars["ProbeFounderPower"].BaseValue, Owner.Creature, this);
    }

    protected override void OnUpgrade() => DynamicVars["ProbeFounderPower"].UpgradeValueBy(2m);
    public override List<(string, string)>? Localization => new()
    {
        ("title", "创始人"),
        ("description", "每当你单次命中造成18或更多攻击伤害时，获得{ProbeFounderPower:diff()}层[gold]钙铠[/gold]。"),
    };
}
