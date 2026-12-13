using System;
using System.Reflection;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Models;

namespace Saria;

/// <summary>
/// 能量悬浮提示里的图标（原版 `HoverTipFactory.ForEnergyWithIconPath` 用 `PreloadManager` 按 res:// 路径取图，
/// mod 的贴图不在导出包里，所以这里后置替换成运行时贴图）。
///
/// 判定口径（2026-12-13 修）：
///   * **对局中本地角色是塞雷娅** → 所有能量提示都显示塞雷娅的能量球（和卡面正文一致）；
///   * **不在对局里（牌库 / 图鉴）** → 只换我们自己的卡（`ProbeEnergyPrefix.IsOurs`），其它角色的卡保持原样。
///
/// ⚠️ 之前这里判断的是「战斗中的本地角色」（`CombatManager.Instance.DebugOnlyGetState()`），
/// 所以牌库、地图、卡组界面这类**非战斗场景**全部跳过，显示成铁甲战士的能量球。
/// 现在改用 `ProbeEnergyPrefix.IsLocalSaria()`（走 `RunManager.GetLocalCharacterEnergyIconPrefix()`，
/// 不依赖战斗状态），并对每个带模型的 `ForEnergy` 重载单独打补丁，以便在牌库里按卡牌归属判断。
///
/// ⚠️ `HoverTip` 是 **record struct**，方法返回的是装箱后的 `IHoverTip`。
/// 必须在装箱对象上调用 setter（`ref IHoverTip __result`），否则改的是拆箱拷贝。
/// </summary>
internal static class ProbeEnergyHoverTip
{
    private static readonly MethodInfo? IconSetter =
        AccessTools.PropertySetter(typeof(HoverTip), nameof(HoverTip.Icon))
        ?? AccessTools.Property(typeof(HoverTip), nameof(HoverTip.Icon))?.GetSetMethod(true);

    private static int _logged;

    /// <param name="model">这个能量提示对应的模型；`ForEnergy(Player)` 传玩家的卡池。</param>
    internal static void Apply(ref IHoverTip __result, AbstractModel? model)
    {
        try
        {
            if (__result is not HoverTip tip || tip.Icon == null)
                return;

            string? iconPath = tip.Icon.ResourcePath;
            if (iconPath == null || !iconPath.Contains("energy_", StringComparison.OrdinalIgnoreCase))
                return;

            bool ours = model != null && ProbeEnergyPrefix.IsOurs(model);
            if (!ours && !ProbeEnergyPrefix.IsLocalSaria())
                return;

            var texture = ProbeOrbSkin.Load("energy_saria.png");
            if (texture == null || IconSetter == null)
                return;

            IconSetter.Invoke(__result, new object?[] { texture });

            if (_logged < 5)
            {
                _logged++;
                Log.Info($"[saria][orb] energy hover tip icon -> saria (ours={ours}, path={iconPath})");
            }
        }
        catch (Exception ex)
        {
            Log.Warn($"[saria][orb] hover tip icon failed: {ex.Message}");
        }
    }
}

/// <summary>卡牌（卡面 / 牌库 / 图鉴）的能量提示。</summary>
[HarmonyPatch(typeof(HoverTipFactory), nameof(HoverTipFactory.ForEnergy), typeof(CardModel))]
public static class ProbeEnergyHoverTipCardPatch
{
    [HarmonyPostfix]
    private static void Postfix(CardModel __0, ref IHoverTip __result) =>
        ProbeEnergyHoverTip.Apply(ref __result, __0);
}

/// <summary>药水的能量提示。</summary>
[HarmonyPatch(typeof(HoverTipFactory), nameof(HoverTipFactory.ForEnergy), typeof(PotionModel))]
public static class ProbeEnergyHoverTipPotionPatch
{
    [HarmonyPostfix]
    private static void Postfix(PotionModel __0, ref IHoverTip __result) =>
        ProbeEnergyHoverTip.Apply(ref __result, __0);
}

/// <summary>能力的能量提示。</summary>
[HarmonyPatch(typeof(HoverTipFactory), nameof(HoverTipFactory.ForEnergy), typeof(PowerModel))]
public static class ProbeEnergyHoverTipPowerPatch
{
    [HarmonyPostfix]
    private static void Postfix(PowerModel __0, ref IHoverTip __result) =>
        ProbeEnergyHoverTip.Apply(ref __result, __0);
}

/// <summary>遗物的能量提示。</summary>
[HarmonyPatch(typeof(HoverTipFactory), nameof(HoverTipFactory.ForEnergy), typeof(RelicModel))]
public static class ProbeEnergyHoverTipRelicPatch
{
    [HarmonyPostfix]
    private static void Postfix(RelicModel __0, ref IHoverTip __result) =>
        ProbeEnergyHoverTip.Apply(ref __result, __0);
}

/// <summary>玩家（按角色卡池）的能量提示。</summary>
[HarmonyPatch(typeof(HoverTipFactory), nameof(HoverTipFactory.ForEnergy), typeof(Player))]
public static class ProbeEnergyHoverTipPlayerPatch
{
    [HarmonyPostfix]
    private static void Postfix(Player __0, ref IHoverTip __result) =>
        ProbeEnergyHoverTip.Apply(ref __result, __0?.Character?.CardPool);
}
