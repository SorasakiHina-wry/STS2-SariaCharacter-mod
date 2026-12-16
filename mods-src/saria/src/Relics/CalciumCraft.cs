using System.Collections.Generic;
using System.Threading.Tasks;
using BaseLib.Abstracts;
using BaseLib.Utils;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using Saria.Pools;
using Saria.Powers;
using MegaCrit.Sts2.Core.HoverTips;

namespace Saria.Relics;

/// <summary>
/// 钙质技艺 — 初始遗物：每场战斗开始获得 5 层钙铠。
///
/// Applying the stacks also creates the power instance, so the signature bar shows up from turn one.
/// </summary>
[Pool(typeof(ProbeRelicPool))]
public sealed class CalciumCraft : CustomRelicModel
{
    private const int StartingArmour = 5;

    public override RelicRarity Rarity => RelicRarity.Starter;

    protected override string IconBaseName => "anchor";

    /// <summary>
    /// 欧洛巴斯事件里的「欧洛巴斯之触」会把初始遗物换成升级版：
    /// 原版靠 TouchOfOrobas.GetUpgradedStarterRelic，BaseLib 对自定义遗物走这个钩子。
    /// </summary>
    public override RelicModel? GetUpgradeReplacement() => ModelDb.Relic<CalciumManipulation>();

    public override async Task BeforeCombatStart()
    {
        await PowerCmd.Apply<CalciumArmorPower>(
            new ThrowingPlayerChoiceContext(), Owner.Creature, StartingArmour, Owner.Creature, null);
    }

    protected override IEnumerable<IHoverTip> ExtraHoverTips => new IHoverTip[]
    {
        HoverTipFactory.FromPower<CalciumArmorPower>(),
    };
    public override List<(string, string)>? Localization => new()
    {
        ("title", "钙质技艺"),
        ("description", "在每场战斗开始时，获得[blue]5[/blue]层[gold]钙铠[/gold]。"),
    };
}
