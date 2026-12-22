using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BaseLib.Abstracts;
using BaseLib.Utils;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using Saria.Pools;
using Saria.Powers;
using Saria.Cards;

namespace Saria.Cards;

/// <summary>苛化 — 全体多段伤害，每一段未被格挡的伤害抽一张牌。</summary>
[Pool(typeof(ProbeCardPool))]
public sealed class ProbeCausticize : SariaCardModel
{
    public ProbeCausticize() : base(1, CardType.Attack, CardRarity.Uncommon, TargetType.AllEnemies) { }

    protected override IEnumerable<DynamicVar> CanonicalVars => new DynamicVar[]
    {
        new DamageVar(3m, ValueProp.Move),
        new RepeatVar(2),
    };

    protected override async Task OnPlay(PlayerChoiceContext ctx, CardPlay play)
    {
        var attack = await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .FromCard(this, play)
            .TargetingAllOpponents(CombatState)
            .WithHitCount((int)DynamicVars.Repeat.BaseValue)
            .WithHitFx("vfx/vfx_attack_blunt")
            .Execute(ctx);

        int unblocked = attack.Results.SelectMany(r => r).Count(r => r.UnblockedDamage > 0);
        for (int i = 0; i < unblocked; i++)
            await CardPileCmd.Draw(ctx, 1m, Owner);
    }

    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(2m);
    protected override IEnumerable<IHoverTip> ExtraHoverTips => new IHoverTip[]
    {
        HoverTipFactory.Static(StaticHoverTip.Block),
    };
    public override List<(string, string)>? Localization => new()
    {
        ("title", "苛化"),
        ("description", "对所有敌人造成{Damage:diff()}点伤害{Repeat:diff()}次。\n每造成一次未被[gold]格挡[/gold]的伤害，就抽1张牌。"),
    };
}

/// <summary>脉化结构 — 花钙铠抽牌，并回到手牌。</summary>
[Pool(typeof(ProbeCardPool))]
public sealed class ProbeVascularize : SariaCardModel
{
    public ProbeVascularize() : base(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self) { }

    public override bool GainsBlock => true;

    private int ArmorCost => 4;

    protected override IEnumerable<DynamicVar> CanonicalVars => new DynamicVar[]
    {
        new BlockVar(15m, ValueProp.Move),
    };

    protected override async Task OnPlay(PlayerChoiceContext ctx, CardPlay play)
    {
        await ProbeCardKit.SpendArmor(ctx, this, ArmorCost);
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, play);
    }

    protected override void OnUpgrade() => DynamicVars.Block.UpgradeValueBy(3m);

    protected override IEnumerable<IHoverTip> ExtraHoverTips => new IHoverTip[]
    {
        HoverTipFactory.FromPower<CalciumArmorPower>(),
        HoverTipFactory.Static(StaticHoverTip.Block),
    };
    public override List<(string, string)>? Localization => new()
    {
        ("title", "脉化结构"),
        ("description", "失去4层[gold]钙铠[/gold]。\n获得{Block:diff()}点[gold]格挡[/gold]。"),
    };
}

/// <summary>低姿搏斗 — 保留越久越便宜、段数越少。</summary>
[Pool(typeof(ProbeCardPool))]
public sealed class ProbeLowStance : SariaCardModel
{
    public ProbeLowStance() : base(3, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy) { }

    public override IEnumerable<CardKeyword> CanonicalKeywords => new[] { CardKeyword.Retain };

    protected override IEnumerable<DynamicVar> CanonicalVars => new DynamicVar[]
    {
        new DamageVar(5m, ValueProp.Move),
        new RepeatVar(6),
    };

    /// <summary>打出后要把段数重置回这张牌的「初始段数」：基础 6，升级 8。</summary>
    private int ResetHits => IsUpgraded ? 8 : 6;

    protected override async Task OnPlay(PlayerChoiceContext ctx, CardPlay play)
    {
        ArgumentNullException.ThrowIfNull(play.Target, "cardPlay.Target");

        int hits = Math.Max(0, (int)DynamicVars.Repeat.BaseValue);
        if (hits > 0)
        {
            await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
                .FromCard(this, play)
                .Targeting(play.Target)
                .WithHitCount(hits)
                .WithHitFx("vfx/vfx_attack_slash")
                .Execute(ctx);
        }

        // 打出后重置段数（耗能由 AddUntilPlayed 自动重置）；否则下一轮抽到时会继承上一轮的衰减。
        // 升级版初始段数是 8，不能写死 6，否则升级牌第二张抽到就掉回 6 段。
        DynamicVars.Repeat.BaseValue = ResetHits;
        DynamicVars.Repeat.PreviewValue = ResetHits;
    }

    /// <summary>每次被保留：耗能 -1（不低于 0），伤害段数 -2。</summary>
    public override Task AfterFlush(
        PlayerChoiceContext choiceContext, Player player,
        IReadOnlyCollection<CardModel> flushedCards, IReadOnlyCollection<CardModel> retainedCards)
    {
        if (player == Owner && retainedCards.Contains(this))
        {
            if (EnergyCost.GetResolved() > 0)
                EnergyCost.AddUntilPlayed(-1, reduceOnly: true);

            int hits = Math.Max(0, (int)DynamicVars.Repeat.BaseValue - 2);
            DynamicVars.Repeat.BaseValue = hits;
            DynamicVars.Repeat.PreviewValue = hits;
        }

        return Task.CompletedTask;
    }

    protected override void OnUpgrade() => DynamicVars.Repeat.UpgradeValueBy(2m);

    public override List<(string, string)>? Localization => new()
    {
        ("title", "低姿搏斗"),
        ("description", "造成{Damage:diff()}点伤害{Repeat:diff()}次。\n每当这张牌被[gold]保留[/gold]时，其在被打出之前的耗能减少1且造成的伤害减少2次。"),
    };
}

/// <summary>预演 — 自选消耗一张手牌，抽牌、保留手牌、结束回合。</summary>
[Pool(typeof(ProbeCardPool))]
public sealed class ProbeRehearsal : SariaCardModel
{
    public ProbeRehearsal() : base(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self) { }

    protected override async Task OnPlay(PlayerChoiceContext ctx, CardPlay play)
    {
        var picked = await CardSelectCmd.FromHand(
            prefs: new CardSelectorPrefs(CardSelectorPrefs.ExhaustSelectionPrompt, 1),
            context: ctx, player: Owner, filter: null, source: this);
        var card = picked.FirstOrDefault();
        if (card != null)
            await CardCmd.Exhaust(ctx, card);

        await PowerCmd.Apply<RetainHandPower>(ctx, Owner.Creature, 1m, Owner.Creature, this);
        PlayerCmd.EndTurn(Owner, canBackOut: false);
    }

    protected override void OnUpgrade() => EnergyCost.UpgradeBy(-1);

    protected override IEnumerable<IHoverTip> ExtraHoverTips => new IHoverTip[]
    {
        HoverTipFactory.FromKeyword(CardKeyword.Retain),
        HoverTipFactory.FromKeyword(CardKeyword.Exhaust),
    };
    public override List<(string, string)>? Localization => new()
    {
        ("title", "预演"),
        ("description", "[gold]消耗[/gold]一张牌。\n在本回合[gold]保留[/gold]你的[gold]手牌[/gold]。\n结束你的回合。"),
    };
}

/// <summary>复分解 — 最多 5 张手牌随机变化，然后回到抽牌堆顶。</summary>
[Pool(typeof(ProbeCardPool))]
public sealed class ProbeDecomposition : SariaCardModel
{
    public ProbeDecomposition() : base(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self) { }

    protected override IEnumerable<DynamicVar> CanonicalVars => new DynamicVar[]
    {
        new CardsVar(2),
    };

    protected override async Task OnPlay(PlayerChoiceContext ctx, CardPlay play)
    {
        var picked = await CardSelectCmd.FromHand(
            prefs: new CardSelectorPrefs(CardSelectorPrefs.TransformSelectionPrompt, 0, DynamicVars.Cards.IntValue),
            context: ctx, player: Owner, filter: null, source: this);

        foreach (var card in picked.ToList())
        {
            var result = await CardCmd.TransformToRandom(card, Owner.RunState.Rng.CombatCardSelection);
            // 升级版：变化出来的牌额外升级
            if (IsUpgraded && result.cardAdded != null)
                CardCmd.Upgrade(result.cardAdded);
        }
    }

    protected override void OnUpgrade() { }

    protected override IEnumerable<IHoverTip> ExtraHoverTips => new IHoverTip[]
    {
        HoverTipFactory.Static(StaticHoverTip.Transform),
    };
    public override List<(string, string)>? Localization => new()
    {
        ("title", "复分解"),
        ("description", "从[gold]手牌[/gold]中选择最多{Cards:diff()}张牌[gold]{IfUpgraded:show:变化并升级。|变化。}[/gold]"),
    };
}

/// <summary>连续压制 — 每失去 1 层钙铠打一段、抽一张。</summary>
[Pool(typeof(ProbeCardPool))]
public sealed class ProbeSuppression : SariaCardModel
{
    public ProbeSuppression() : base(2, CardType.Attack, CardRarity.Common, TargetType.AnyEnemy) { }

    protected override IEnumerable<DynamicVar> CanonicalVars => new DynamicVar[]
    {
        new CalculationBaseVar(12m),
        new ExtraDamageVar(2m),
        new CalculatedDamageVar(ValueProp.Move).WithMultiplier(
            (card, _) => card.Owner.Creature.GetPowerAmount<CalciumArmorPower>()),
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

    protected override void OnUpgrade() => DynamicVars.ExtraDamage.UpgradeValueBy(1m);

    protected override IEnumerable<IHoverTip> ExtraHoverTips => new IHoverTip[]
    {
        HoverTipFactory.FromPower<CalciumArmorPower>(),
    };
    public override List<(string, string)>? Localization => new()
    {
        ("title", "连续压制"),
        ("description", "造成{CalculatedDamage:diff()}点伤害。\n你每拥有1层[gold]钙铠[/gold]，伤害增加{ExtraDamage:diff()}。"),
    };
}

/// <summary>护身打击 — 单体伤害：按钙铠层数获得格挡并衰减，然后造成当前格挡值的伤害。</summary>
[Pool(typeof(ProbeCardPool))]
public sealed class ProbeGuardStrike : SariaCardModel
{
    public ProbeGuardStrike() : base(1, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy) { }

    public override bool GainsBlock => true;

    /// <summary>名称含「打击」，带上打击标签，原版的打击相关效果才能识别。</summary>
    protected override HashSet<CardTag> CanonicalTags => new HashSet<CardTag> { CardTag.Strike };

    protected override async Task OnPlay(PlayerChoiceContext ctx, CardPlay play)
    {
        ArgumentNullException.ThrowIfNull(play.Target, "cardPlay.Target");

        // 钙铠为 0 时也继续结算伤害（伤害取当前格挡值，可能来自其它来源）；
        // ResolvePayout 内部对 Amount<=0 会直接返回，不会产生副作用。
        var power = Owner.Creature.GetPower<CalciumArmorPower>();
        if (power != null && power.Amount > 0)
        {
            // 与回合开始的钙铠被动共用同一段结算（获得格挡 + 自然衰减）；
            // 护身打击是主动触发，所以不让「紧密防护」挡掉这次衰减。
            await power.ResolvePayout(ctx, respectTightGuard: false, cardSource: this);
        }

        // 造成当前格挡值的伤害
        int damage = (int)Owner.Creature.Block;
        if (damage <= 0)
            return;

        await DamageCmd.Attack(damage)
            .FromCard(this, play)
            .Targeting(play.Target)
            .WithHitFx("vfx/vfx_attack_blunt")
            .Execute(ctx);
    }

    protected override void OnUpgrade() => EnergyCost.UpgradeBy(-1);

    protected override IEnumerable<IHoverTip> ExtraHoverTips => new IHoverTip[]
    {
        HoverTipFactory.FromPower<CalciumArmorPower>(),
        HoverTipFactory.Static(StaticHoverTip.Block),
    };
    public override List<(string, string)>? Localization => new()
    {
        ("title", "护身打击"),
        ("description", "获得等量于你当前[gold]钙铠[/gold]层数的[gold]格挡[/gold]。\n失去一半层数的[gold]钙铠[/gold]。\n造成你当前[gold]格挡[/gold]值的伤害。"),
    };
}

/// <summary>锋刃 — 每次打出自身伤害降低，被消耗时补一张。</summary>
[Pool(typeof(ProbeCardPool))]
public sealed class ProbeEdge : SariaCardModel
{
    public ProbeEdge() : base(1, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy) { }

    protected override IEnumerable<DynamicVar> CanonicalVars => new DynamicVar[]
    {
        new DamageVar(10m, ValueProp.Move),
        new RepeatVar(2),
    };

    protected override async Task OnPlay(PlayerChoiceContext ctx, CardPlay play)
    {
        ArgumentNullException.ThrowIfNull(play.Target, "cardPlay.Target");

        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .FromCard(this, play)
            .Targeting(play.Target)
            .WithHitCount((int)DynamicVars.Repeat.BaseValue)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(ctx);

        // 本场战斗内自身伤害 -3（不低于 0）
        decimal next = Math.Max(0m, DynamicVars.Damage.BaseValue - 3m);
        DynamicVars.Damage.BaseValue = next;
        DynamicVars.Damage.PreviewValue = next;
    }

    /// <summary>被消耗时把一张自己（升级则升级版）加入手牌。</summary>
    public override async Task AfterCardExhausted(PlayerChoiceContext ctx, CardModel card, bool causedByEthereal)
    {
        if (card != this || CombatState == null)
            return;

        var copy = CombatState.CreateCard<ProbeEdge>(Owner);
        if (IsUpgraded)
            CardCmd.Upgrade(copy);
        await CardPileCmd.AddGeneratedCardToCombat(copy, PileType.Hand, Owner);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(3m);
        AddKeyword(CardKeyword.Retain);
    }
    protected override IEnumerable<IHoverTip> ExtraHoverTips => new IHoverTip[]
    {
        HoverTipFactory.FromKeyword(CardKeyword.Exhaust),
    };
    public override List<(string, string)>? Localization => new()
    {
        ("title", "锋刃"),
        ("description", "造成{Damage:diff()}点伤害{Repeat:diff()}次。\n将这张牌在本场战斗中的伤害降低3。\n这张牌被[gold]消耗[/gold]时，将一张[gold]{IfUpgraded:show:锋刃+|锋刃}[/gold]加入你的[gold]手牌[/gold]。"),
    };
}

/// <summary>歼灭战术 — 手牌越多力量越高，然后全体多段伤害。</summary>
[Pool(typeof(ProbeCardPool))]
public sealed class ProbeAnnihilation : SariaCardModel
{
    public ProbeAnnihilation() : base(3, CardType.Attack, CardRarity.Rare, TargetType.AllEnemies) { }

    public override IEnumerable<CardKeyword> CanonicalKeywords => new[] { CardKeyword.Exhaust };

    protected override IEnumerable<DynamicVar> CanonicalVars => new DynamicVar[]
    {
        new DamageVar(8m, ValueProp.Move),
        new RepeatVar(2),
    };

    protected override async Task OnPlay(PlayerChoiceContext ctx, CardPlay play)
    {
        int hand = PileType.Hand.GetPile(Owner).Cards.Count;
        // 逐次获得 1 点力量（不是一次性给 n 点），这样「获得力量」类联动会触发 n 次
        for (int i = 0; i < hand; i++)
            await PowerCmd.Apply<StrengthPower>(ctx, Owner.Creature, 1m, Owner.Creature, this);

        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .FromCard(this, play)
            .TargetingAllOpponents(CombatState)
            .WithHitCount((int)DynamicVars.Repeat.BaseValue)
            .WithHitFx("vfx/vfx_attack_blunt")
            .Execute(ctx);
    }

    protected override void OnUpgrade() => EnergyCost.UpgradeBy(-1);

    protected override IEnumerable<IHoverTip> ExtraHoverTips => new IHoverTip[]
    {
        HoverTipFactory.FromPower<StrengthPower>(),
    };
    public override List<(string, string)>? Localization => new()
    {
        ("title", "歼灭战术"),
        ("description", "每有1张[gold]手牌[/gold]，就获得1点[gold]力量[/gold]一次。\n对所有敌人造成{Damage:diff()}点伤害{Repeat:diff()}次。"),
    };
}

/// <summary>超重拳 — 高伤 + 击晕。</summary>
[Pool(typeof(ProbeCardPool))]
public sealed class ProbeHeavyPunch : SariaCardModel
{
    public ProbeHeavyPunch() : base(3, CardType.Attack, CardRarity.Rare, TargetType.AnyEnemy) { }

    public override IEnumerable<CardKeyword> CanonicalKeywords => new[] { CardKeyword.Retain, CardKeyword.Exhaust };

    protected override IEnumerable<DynamicVar> CanonicalVars => new DynamicVar[]
    {
        new DamageVar(28m, ValueProp.Move),
    };

    protected override async Task OnPlay(PlayerChoiceContext ctx, CardPlay play)
    {
        ArgumentNullException.ThrowIfNull(play.Target, "cardPlay.Target");

        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .FromCard(this, play)
            .Targeting(play.Target)
            .WithHitFx("vfx/vfx_attack_blunt")
            .Execute(ctx);

        await CreatureCmd.Stun(play.Target);
    }

    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(7m);

    protected override IEnumerable<IHoverTip> ExtraHoverTips => new IHoverTip[]
    {
        StunIntentHelpTip,
        HoverTipFactory.Static(StaticHoverTip.Stun),
    };

    private static IHoverTip StunIntentHelpTip => MegaCrit.Sts2.Core.MonsterMoves.Intents.StunIntent.GetStaticHoverTip();
    public override List<(string, string)>? Localization => new()
    {
        ("title", "超重拳"),
        ("description", "造成{Damage:diff()}点伤害。\n[gold]击晕[/gold]该敌人。"),
    };
}

/// <summary>刺穿 — 全体多段小额伤害。</summary>
[Pool(typeof(ProbeCardPool))]
public sealed class ProbeImpale : SariaCardModel
{
    public ProbeImpale() : base(1, CardType.Attack, CardRarity.Rare, TargetType.AnyEnemy) { }

    protected override IEnumerable<DynamicVar> CanonicalVars => new DynamicVar[]
    {
        new DamageVar(3m, ValueProp.Move),
        new RepeatVar(5),
    };

    protected override async Task OnPlay(PlayerChoiceContext ctx, CardPlay play)
    {
        ArgumentNullException.ThrowIfNull(play.Target, "cardPlay.Target");
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .FromCard(this, play)
            .Targeting(play.Target)
            .WithHitCount((int)DynamicVars.Repeat.BaseValue)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(ctx);
    }

    protected override void OnUpgrade() => DynamicVars.Repeat.UpgradeValueBy(1m);
    public override List<(string, string)>? Localization => new()
    {
        ("title", "刺穿"),
        ("description", "造成{Damage:diff()}点伤害{Repeat:diff()}次。"),
    };
}
