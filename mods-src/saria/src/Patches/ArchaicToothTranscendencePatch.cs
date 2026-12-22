using System;
using System.Collections.Generic;
using HarmonyLib;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Relics;
using Saria.Cards;

namespace Saria.Patches;

/// <summary>
/// 让塞雷娅的两张先古牌走原版的两条先古获得途径（与「极限功率」「渗透」的预期来源对齐）：
///
///   * 古老牙齿（ArchaicTooth，欧洛巴斯）：把起始牌「激发」变化为「渗透」。
///     原版内部有一张写死的 TranscendenceUpgrades 字典，Saria 不在里面时这个选项根本不会出现。
///   * 尘封魔典（DustyTome，达弗）：从卡池 Ancient 牌里随机抽一张，但会排除 TranscendenceCards
///     （TranscendenceUpgrades 的值）。注册「激发→渗透」后，塞雷娅的先古牌只剩「极限功率」，
///     于是尘封魔典必给极限功率。
///
/// 做法：往 ArchaicTooth 的私有静态字典里补一项（反射），在两个遗物的 SetupForPlayer 前 ensure。
/// </summary>
internal static class SariaArchaicToothTranscendence
{
    private static bool _done;
    private static bool _failed;

    internal static void Ensure()
    {
        if (_done || _failed)
            return;
        try
        {
            var field = AccessTools.Field(typeof(ArchaicTooth), "TranscendenceUpgrades");
            if (field?.GetValue(null) is not Dictionary<ModelId, CardModel> map)
            {
                _failed = true;
                Log.Warn("[saria] ArchaicTooth: TranscendenceUpgrades dictionary not found; 激发->渗透 unavailable");
                return;
            }

            var starter = ModelDb.Card<ProbeIgnite>();
            map[starter.Id] = ModelDb.Card<ProbeOsmosis>();
            _done = true;
            Log.Info("[saria] ArchaicTooth: registered transcendence 激发 -> 渗透");
        }
        catch (Exception ex)
        {
            _failed = true;
            Log.Warn($"[saria] ArchaicTooth registration failed: {ex.Message}");
        }
    }
}

/// <summary>古老牙齿：欧洛巴斯事件里给塞雷娅的选项出现前先注册映射（SetupForPlayer 内部读字典）。</summary>
[HarmonyPatch(typeof(ArchaicTooth), nameof(ArchaicTooth.SetupForPlayer))]
public static class SariaArchaicToothSetupPatch
{
    [HarmonyPrefix]
    private static void Prefix() => SariaArchaicToothTranscendence.Ensure();
}

/// <summary>尘封魔典：它按 TranscendenceCards（字典的 Values）过滤候选，也要在它 setup 前注册。</summary>
[HarmonyPatch(typeof(DustyTome), nameof(DustyTome.SetupForPlayer))]
public static class SariaDustyTomeSetupPatch
{
    [HarmonyPrefix]
    private static void Prefix() => SariaArchaicToothTranscendence.Ensure();
}
