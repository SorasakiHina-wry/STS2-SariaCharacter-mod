using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text.RegularExpressions;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Models;

namespace Saria;

/// <summary>
/// 卡面描述里的能量图标路径纠正。
///
/// `CardModel.GetDescriptionForPile` 里的 `EnergyIconHelper.GetPrefix(this)` 会被 JIT 内联，
/// Harmony 补丁拦不到，正文于是写成 `sprite_fonts/ironclad_energy_icon.png`；
/// 这条路径在启动时已被缓存，`ResourceFormatLoader` 不会被询问，最终显示原版能量球。
///
/// 在所有返回描述的入口上做一次字符串替换（只对我们自己的卡）：
///   * `GetDescriptionForPile(PileType, Creature)`
///   * `GetDescriptionForPile(PileType, DescriptionPreviewType, Creature)` ← 真正干活的重载（私有枚举参数）
///   * `GetDescriptionForUpgradePreview()`
/// 把 ironclad 换成 saria；saria 路径没有缓存，会走 `ProbeEnergyIconFormatLoader` 返回自制贴图。
/// </summary>
internal static class ProbeEnergyPathRewrite
{
    private const string From = "sprite_fonts/ironclad_energy_icon.png";
    private const string To = "sprite_fonts/saria_energy_icon.png";
    private static int _logged;

    /// <summary>任意角色的 sprite_fonts/<x>_energy_icon.png。</summary>
    private static readonly Regex AnyEnergyIcon = new(
        @"sprite_fonts/[A-Za-z0-9_]+_energy_icon\.png", RegexOptions.Compiled);

    internal static void Apply(CardModel card, ref string result)
    {
        if (string.IsNullOrEmpty(result) || !result.Contains("_energy_icon.png", StringComparison.Ordinal))
            return;

        bool ours = ProbeEnergyPrefix.IsOurs(card);
        bool localSaria = ProbeEnergyPrefix.IsLocalSaria();
        if (!ours && !localSaria)
            return;

        // 对局里本地角色是塞雷娅时，所有卡牌（含其它角色/无色的牌）的能量图标都跟随玩家能量色；
        // 不在对局里（牌库/图鉴）只改我们自己的卡，避免污染其它角色的展示。
        //
        // 注意：非对局时 `EnergyIconsFormatter` 拿不到本地角色，会退回 "colorless" 前缀，
        // 所以这里不能只替换 ironclad —— 我们的卡在牌库里也要统一成 saria 图标。
        string next = AnyEnergyIcon.Replace(result, To);
        if (next == result)
            return;

        result = next;

        if (_logged < 5)
        {
            _logged++;
            Log.Info("[saria][energy-icon] card description path -> saria");
        }
    }
}

[HarmonyPatch(typeof(CardModel), nameof(CardModel.GetDescriptionForPile), typeof(PileType), typeof(Creature))]
public static class ProbeCardDescriptionEnergyPathPatch
{
    [HarmonyPostfix]
    private static void Postfix(CardModel __instance, ref string __result) =>
        ProbeEnergyPathRewrite.Apply(__instance, ref __result);
}

/// <summary>`DescriptionPreviewType` 是 CardModel 的私有枚举，只能反射取到。</summary>
[HarmonyPatch]
public static class ProbeCardDescriptionEnergyPathPreviewPatch
{
    [HarmonyTargetMethods]
    private static IEnumerable<MethodBase> TargetMethods()
    {
        var previewType = AccessTools.Inner(typeof(CardModel), "DescriptionPreviewType");
        if (previewType == null)
            yield break;

        var method = AccessTools.Method(typeof(CardModel), "GetDescriptionForPile",
            new[] { typeof(PileType), previewType, typeof(Creature) });
        if (method != null)
            yield return method;
    }

    [HarmonyPostfix]
    private static void Postfix(CardModel __instance, ref string __result) =>
        ProbeEnergyPathRewrite.Apply(__instance, ref __result);
}

[HarmonyPatch(typeof(CardModel), nameof(CardModel.GetDescriptionForUpgradePreview))]
public static class ProbeCardDescriptionEnergyPathUpgradePatch
{
    [HarmonyPostfix]
    private static void Postfix(CardModel __instance, ref string __result) =>
        ProbeEnergyPathRewrite.Apply(__instance, ref __result);
}
