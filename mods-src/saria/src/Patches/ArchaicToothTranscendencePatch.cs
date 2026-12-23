using System;
using HarmonyLib;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Relics;
using Saria.Cards;

namespace Saria.Patches;

/// <summary>
/// 让塞雷娅的两张先古牌走原版的两条先古获得途径（与「极限功率」「渗透」的预期来源对齐）：
///
///   * 古老牙齿（ArchaicTooth，欧洛巴斯）：把起始牌「激发」变化为「渗透」。
///     v1.1.7 之前误以为 TranscendenceUpgrades 是字段，实际上它是每次访问都 new 一个字典的静态属性，
///     找不到字段导致注册静默失败（SetupForPlayer 返回 false → 欧洛巴斯不给古老牙齿；尘封魔典仍给渗透）。
///     现在不再读写那个字典，改为给真正消费映射的三个方法打补丁：
///       - GetTranscendenceStarterCard：没有原版起始牌时，认出牌组里的「激发」；
///       - GetTranscendenceTransformedCard：把「激发」变成「渗透」（保留升级/附魔，与原版规则一致）；
///       - DustyTome.SetupForPlayer：原版抽到「渗透」时改发「极限功率」（等价于把渗透列入 TranscendenceCards 排除）。
///     这几处是属性/事件选项实际调用的方法，不依赖会被内联的属性 getter。
/// </summary>
internal static class SariaArchaicToothHelper
{
    internal static bool IsIgnite(CardModel? card) =>
        card != null && card.Id.Equals(ModelDb.Card<ProbeIgnite>().Id);
}

/// <summary>古老牙齿：SetupForPlayer / AfterObtained 都通过它找可转化的起始牌，认不出「激发」就返回 null。</summary>
[HarmonyPatch(typeof(ArchaicTooth), "GetTranscendenceStarterCard")]
public static class SariaArchaicToothStarterPatch
{
    [HarmonyPostfix]
    private static void Postfix(Player player, ref CardModel? __result)
    {
        if (__result != null)
            return;
        try
        {
            foreach (var card in player.Deck.Cards)
            {
                if (SariaArchaicToothHelper.IsIgnite(card))
                {
                    __result = card;
                    return;
                }
            }
        }
        catch (Exception ex)
        {
            Log.Warn($"[saria] ArchaicTooth starter lookup failed: {ex}");
        }
    }
}

/// <summary>古老牙齿：原版只认自己字典里的五组映射；这里把「激发」按原版规则转成「渗透」。</summary>
[HarmonyPatch(typeof(ArchaicTooth), "GetTranscendenceTransformedCard")]
public static class SariaArchaicToothTransformPatch
{
    [HarmonyPrefix]
    private static bool Prefix(CardModel starterCard, ref CardModel? __result)
    {
        try
        {
            if (!SariaArchaicToothHelper.IsIgnite(starterCard))
                return true;

            CardModel card = starterCard.Owner.RunState.CreateCard(ModelDb.Card<ProbeOsmosis>(), starterCard.Owner);
            if (starterCard.IsUpgraded)
                CardCmd.Upgrade(card);
            if (starterCard.Enchantment != null)
            {
                var enchantment = (EnchantmentModel)starterCard.Enchantment.MutableClone();
                CardCmd.Enchant(enchantment, card, enchantment.Amount);
            }
            __result = card;
            return false;
        }
        catch (Exception ex)
        {
            Log.Warn($"[saria] ArchaicTooth transform 激发 -> 渗透 failed: {ex}");
            return true;
        }
    }
}

/// <summary>
/// 尘封魔典：v1.1.7 之前没把「渗透」加入排除名单，所以仍会抽到渗透。
/// 原版按 TranscendenceCards 排除后从剩余 Ancient 里随机抽；我们直接把抽到的「渗透」换成「极限功率」，
/// 等价于排除了渗透（塞雷娅的 Ancient 牌只有这两张）。
/// </summary>
[HarmonyPatch(typeof(DustyTome), nameof(DustyTome.SetupForPlayer))]
public static class SariaDustyTomeFallbackPatch
{
    [HarmonyPostfix]
    private static void Postfix(DustyTome __instance)
    {
        try
        {
            var ancient = __instance.AncientCard;
            if (ancient != null && ancient.Equals(ModelDb.Card<ProbeOsmosis>().Id))
            {
                __instance.AncientCard = ModelDb.Card<ProbeOverclock>().Id;
                Log.Info("[saria] DustyTome: 渗透 excluded, AncientCard -> 极限功率");
            }
        }
        catch (Exception ex)
        {
            Log.Warn($"[saria] DustyTome filter failed: {ex}");
        }
    }
}
