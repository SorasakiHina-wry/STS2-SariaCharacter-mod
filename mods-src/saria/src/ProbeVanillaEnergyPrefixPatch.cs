using System;
using System.Collections.Generic;
using HarmonyLib;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Models;

namespace Saria;

/// <summary>
/// 让**原版遗物 / 药水**描述里的能量图标跟随本地角色。
///
/// 原版遗物描述由 `RelicModel.DynamicDescription` 用 `EnergyIconHelper.GetPrefix(this)` 决定前缀；
/// 对遗物来说 `GetPool` 落到角色的卡池，而我们的 `EnergyColorName` 为了预加载安全保持 "ironclad"，
/// 于是塞雷娅对局里遗物描述一直显示铁甲战士的能量球。
///
/// 这里在描述生成之后把 `energyPrefix` 与 `EnergyVar.ColorPrefix` 改成 saria。
/// 只改遗物 / 药水，不影响卡牌（其它角色的卡仍显示自己的图标）。
/// </summary>
internal static class ProbeVanillaEnergyPrefix
{
    private static int _logged;

    internal static void Apply(LocString? description)
    {
        if (description == null || !ProbeEnergyPrefix.IsLocalSaria())
            return;

        bool changed = false;
        description.Add("energyPrefix", ProbeEnergyPrefix.Prefix);

        foreach (var pair in description.Variables)
        {
            if (pair.Value is EnergyVar energyVar)
            {
                energyVar.ColorPrefix = ProbeEnergyPrefix.Prefix;
                changed = true;
            }
        }

        if (changed && _logged < 5)
        {
            _logged++;
            Log.Info("[saria][energy-icon] relic/potion energy prefix -> saria");
        }
    }
}

[HarmonyPatch(typeof(RelicModel), "get_DynamicDescription")]
public static class ProbeRelicEnergyPrefixPatch
{
    [HarmonyPostfix]
    private static void Postfix(LocString __result) => ProbeVanillaEnergyPrefix.Apply(__result);
}

[HarmonyPatch(typeof(RelicModel), "get_DynamicEventDescription")]
public static class ProbeRelicEventEnergyPrefixPatch
{
    [HarmonyPostfix]
    private static void Postfix(LocString __result) => ProbeVanillaEnergyPrefix.Apply(__result);
}

[HarmonyPatch(typeof(PotionModel), "get_DynamicDescription")]
public static class ProbePotionEnergyPrefixPatch
{
    [HarmonyPostfix]
    private static void Postfix(LocString __result) => ProbeVanillaEnergyPrefix.Apply(__result);
}
