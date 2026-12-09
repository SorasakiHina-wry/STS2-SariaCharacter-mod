using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using BaseLib.Abstracts;
using BaseLib.Utils;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using Saria.Pools;
using Saria.Powers;

namespace Saria.Cards;

/// <summary>稳定 — block, then armour.</summary>
[Pool(typeof(ProbeCardPool))]
public sealed class ProbeSteady : SariaCardModel
{
    public ProbeSteady() : base(1, CardType.Skill, CardRarity.Common, TargetType.Self) { }

    public override bool GainsBlock => true;

    protected override IEnumerable<DynamicVar> CanonicalVars => new DynamicVar[]
    {
        new BlockVar(4m, ValueProp.Move),
        new PowerVar<CalciumArmorPower>(3m),
    };

    protected override async Task OnPlay(PlayerChoiceContext ctx, CardPlay play)
    {

        // block first: armour gained afterwards is not eaten by its own decay
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, play);
        await PowerCmd.Apply<CalciumArmorPower>(ctx, Owner.Creature, DynamicVars["CalciumArmorPower"].BaseValue, Owner.Creature, this);
    }

    protected override void OnUpgrade()
    {
        DynamicVars["CalciumArmorPower"].UpgradeValueBy(2m);
    }

    protected override IEnumerable<IHoverTip> ExtraHoverTips => new IHoverTip[]
    {
        HoverTipFactory.FromPower<CalciumArmorPower>(),
        HoverTipFactory.Static(StaticHoverTip.Block),
    };
    public override List<(string, string)>? Localization => new()
    {
        ("title", "稳定"),
        ("description", "获得{Block:diff()}点[gold]格挡[/gold]。\n获得{CalciumArmorPower:diff()}层[gold]钙铠[/gold]。"),
    };
}

/// <summary>爆裂 — cash every armour stack into one hit per stack, against everything.</summary>
[Pool(typeof(ProbeCardPool))]
public sealed class ProbeDetonate : SariaCardModel
{
    public ProbeDetonate() : base(2, CardType.Attack, CardRarity.Uncommon, TargetType.AllEnemies) { }

    protected override IEnumerable<DynamicVar> CanonicalVars => new DynamicVar[]
    {
        new DamageVar(3m, ValueProp.Move),
    };

    protected override async Task OnPlay(PlayerChoiceContext ctx, CardPlay play)
    {

        int armour = Owner.Creature.GetPowerAmount<CalciumArmorPower>();
        var power = Owner.Creature.GetPower<CalciumArmorPower>();
        if (armour <= 0 || power == null)
            return;

        await PowerCmd.ModifyAmount(ctx, power, -armour, Owner.Creature, this);
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .FromCard(this, play)
            .TargetingAllOpponents(CombatState)
            .WithHitCount(armour)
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
        ("title", "爆裂"),
        ("description", "失去所有[gold]钙铠[/gold]，每失去1层[gold]钙铠[/gold]，就对所有敌人造成{Damage:diff()}点伤害。"),
    };
}

/// <summary>全弹发射 — X-cost: X Vulnerable, then X hits.</summary>
[Pool(typeof(ProbeCardPool))]
public sealed class ProbeFullSalvo : SariaCardModel
{
    public ProbeFullSalvo() : base(0, CardType.Attack, CardRarity.Rare, TargetType.AnyEnemy) { }

    protected override bool HasEnergyCostX => true;

    protected override IEnumerable<DynamicVar> CanonicalVars => new DynamicVar[]
    {
        new DamageVar(7m, ValueProp.Move),
    };

    protected override async Task OnPlay(PlayerChoiceContext ctx, CardPlay play)
    {
        ArgumentNullException.ThrowIfNull(play.Target, "cardPlay.Target");

        // X = 实际支付 + X化合物加成；判定与伤害/次数统一用这个 X。
        int x = ResolveEnergyXValue();
        if (x <= 0)
            return;

        int armour = Owner.Creature.GetPowerAmount<CalciumArmorPower>();
        int perHit = (int)DynamicVars.Damage.BaseValue;

        if (armour >= 4 * x)
        {
            // 条件满足：把「6X 点伤害」这段重复 X 次（X=3 -> 18 点伤害 3 次）
            await DamageCmd.Attack(perHit * x)
                .FromCard(this, play)
                .Targeting(play.Target)
                .WithHitCount(x)
                .WithHitFx("vfx/vfx_attack_slash")
                .Execute(ctx);
        }
        else
        {
            // 条件不满足：一次性造成 6X 点伤害
            await DamageCmd.Attack(perHit * x)
                .FromCard(this, play)
                .Targeting(play.Target)
                .WithHitFx("vfx/vfx_attack_slash")
                .Execute(ctx);
        }
    }

    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(2m);

    /// <summary>
    /// 描述末尾的提示：战斗中按「含 X 化合物加成的 X」实时算出「需要多少层钙铠、命中几次」，
    /// 免得玩家自己算 X；非战斗时给空字符串（这一行就不显示）。
    /// </summary>
    protected override void AddExtraArgsToDescription(LocString description)
    {
        base.AddExtraArgsToDescription(description);

        string note = string.Empty;
        if (CombatManager.Instance.IsInProgress && Owner != null)
        {
            int spent = Owner.PlayerCombatState?.Energy ?? 0;
            int x = CombatState != null ? Hook.ModifyXValue(CombatState, this, spent) : spent;
            if (x > 0)
            {
                int need = 4 * x;
                int armour = Owner.Creature.GetPowerAmount<CalciumArmorPower>();
                int hits = armour >= need ? x : 1;
                note = $"\n（需[blue]{need}[/blue]层钙铠，命中[blue]{hits}[/blue]次）";
            }
        }

        description.Add("HitNote", note);
    }

    protected override IEnumerable<IHoverTip> ExtraHoverTips => new IHoverTip[]
    {
        HoverTipFactory.FromPower<CalciumArmorPower>(),
    };
    public override List<(string, string)>? Localization => new()
    {
        ("title", "全弹发射"),
        ("description", "造成{Damage:diff()}X点伤害。\n若拥有大于等于4X层[gold]钙铠[/gold]，则攻击X次。{HitNote}"),
    };
}

/// <summary>充能 — armour and Vigor.</summary>
[Pool(typeof(ProbeCardPool))]
public sealed class ProbeChargeUp : SariaCardModel
{
    public ProbeChargeUp() : base(0, CardType.Skill, CardRarity.Uncommon, TargetType.Self) { }

    public override IEnumerable<CardKeyword> CanonicalKeywords => new[] { CardKeyword.Exhaust };

    private const int ARMOR_COST = 2;

    protected override IEnumerable<DynamicVar> CanonicalVars => new DynamicVar[]
    {
        new PowerVar<StrengthPower>(2m),
    };

    protected override async Task OnPlay(PlayerChoiceContext ctx, CardPlay play)
    {
        var armour = Owner.Creature.GetPower<CalciumArmorPower>();
        if (armour != null && armour.Amount > 0)
        {
            int loss = Math.Min(ARMOR_COST, armour.Amount);
            await PowerCmd.ModifyAmount(ctx, armour, -loss, Owner.Creature, this);
        }

        await PowerCmd.Apply<StrengthPower>(ctx, Owner.Creature, DynamicVars["StrengthPower"].BaseValue, Owner.Creature, this);
    }

    protected override void OnUpgrade() => DynamicVars["StrengthPower"].UpgradeValueBy(1m);

    protected override IEnumerable<IHoverTip> ExtraHoverTips => new IHoverTip[]
    {
        HoverTipFactory.FromPower<StrengthPower>(),
        HoverTipFactory.FromPower<CalciumArmorPower>(),
    };
    public override List<(string, string)>? Localization => new()
    {
        ("title", "充能"),
        ("description", "失去2层[gold]钙铠[/gold]。\n获得{StrengthPower:diff()}点[gold]力量[/gold]。"),
    };
}

/// <summary>分神 — power: turn start loses block, gains armour.</summary>
[Pool(typeof(ProbeCardPool))]
public sealed class ProbeDistract : SariaCardModel
{
    public ProbeDistract() : base(1, CardType.Power, CardRarity.Uncommon, TargetType.Self) { }

    protected override IEnumerable<DynamicVar> CanonicalVars => new DynamicVar[]
    {
        new PowerVar<ProbeDistractPower>(2m),
    };

    protected override async Task OnPlay(PlayerChoiceContext ctx, CardPlay play)
    {

        await CreatureCmd.TriggerAnim(Owner.Creature, "PowerUp", Owner.Character.PowerUpAnimDelay);
        var power = await PowerCmd.Apply<ProbeDistractPower>(
            ctx, Owner.Creature, DynamicVars["ProbeDistractPower"].BaseValue, Owner.Creature, this);
        power?.SetBlockLoss(IsUpgraded ? 1 : 4);
    }

    protected override void OnUpgrade() { }

    protected override IEnumerable<IHoverTip> ExtraHoverTips => new IHoverTip[]
    {
        HoverTipFactory.FromPower<CalciumArmorPower>(),
        HoverTipFactory.Static(StaticHoverTip.Block),
    };
    public override List<(string, string)>? Localization => new()
    {
        ("title", "分神"),
        ("description", "在你的回合开始时，失去{IfUpgraded:show:1|4}点[gold]格挡[/gold]并获得2层[gold]钙铠[/gold]。"),
    };
}

/// <summary>凝神 — power: turn start spends armour, grants Vigor.</summary>
[Pool(typeof(ProbeCardPool))]
public sealed class ProbeFocusMind : SariaCardModel
{
    public ProbeFocusMind() : base(1, CardType.Power, CardRarity.Uncommon, TargetType.Self) { }

    public override IEnumerable<CardKeyword> CanonicalKeywords => new[] { CardKeyword.Innate };

    protected override IEnumerable<DynamicVar> CanonicalVars => new DynamicVar[]
    {
        // 每张「凝神」让每次能力牌多给 3 点格挡；叠层时 Amount 相加
        new PowerVar<ProbeFocusMindPower>(3m),
    };

    protected override async Task OnPlay(PlayerChoiceContext ctx, CardPlay play)
    {
        await CreatureCmd.TriggerAnim(Owner.Creature, "PowerUp", Owner.Character.PowerUpAnimDelay);
        await PowerCmd.Apply<ProbeFocusMindPower>(
            ctx, Owner.Creature, DynamicVars["ProbeFocusMindPower"].BaseValue, Owner.Creature, this);
    }

    protected override void OnUpgrade() => EnergyCost.UpgradeBy(-1);

    protected override IEnumerable<IHoverTip> ExtraHoverTips => new IHoverTip[]
    {
        HoverTipFactory.FromPower<ProbeFocusMindPower>(),
        HoverTipFactory.Static(StaticHoverTip.Block),
    };
    public override List<(string, string)>? Localization => new()
    {
        ("title", "凝神"),
        ("description", "每当你打出一张[gold]能力牌[/gold]时，获得3点[gold]格挡[/gold]。"),
    };
}
