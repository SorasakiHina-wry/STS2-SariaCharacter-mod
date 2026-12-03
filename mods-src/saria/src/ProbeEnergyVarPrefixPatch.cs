using System;
using HarmonyLib;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Logging;

namespace Saria;

/// <summary>
/// 把能量变量的颜色前缀从 "ironclad" 改成 "saria"（药水 / 遗物等自行构造描述时有效）。
///
/// 注意：**卡牌描述**不靠这里——`CardModel.GetDescriptionForPile` 里的前缀调用会被 JIT 内联，
/// 这个 setter 补丁在卡牌路径上并不触发；卡牌走
/// <see cref="ProbeCardDescriptionEnergyPathPatch"/> 在返回字符串上替换路径。
/// 之所以保留：药水/遗物没有内联问题，这条能在源头把前缀改对。
/// </summary>
[HarmonyPatch(typeof(EnergyVar), "set_ColorPrefix")]
public static class ProbeEnergyVarPrefixPatch
{
    private static int _logged;

    [HarmonyPostfix]
    private static void Postfix(EnergyVar __instance, string value)
    {
        if (!string.Equals(value, "ironclad", StringComparison.OrdinalIgnoreCase))
            return;

        if (!ProbeEnergyPrefix.IsLocalSaria())
            return;

        __instance.ColorPrefix = ProbeEnergyPrefix.Prefix;

        if (_logged < 5)
        {
            _logged++;
            Log.Info("[saria][energy-icon] EnergyVar prefix ironclad -> saria");
        }
    }
}
