using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.addons.mega_text;

namespace Saria;

/// <summary>
/// 把正文里的能量图标标签换成**运行时贴图**。
///
/// 为什么不能直接让 `[img]res://...png[/img]` 生效：
/// 导出包里没有 `.png` 的资源加载器，日志会报
/// `No loader found for resource: ... (expected type: Texture2D)`，
/// 正文里只剩空白框。所以统一改成「按标签切开 → AppendText + AddImage」。
/// </summary>
internal static class ProbeInlineEnergyText
{
    internal static readonly Regex IconTag = new(
        @"\[img\]res://images/packed/sprite_fonts/saria_energy_icon\.png\[/img\]",
        RegexOptions.Compiled);

    /// <summary>任意角色的能量图标标签（铁甲/无色/……）。悬停提示里由游戏格式化器按当前角色前缀生成，
    /// JIT 内联可能让它退成 "ironclad" / 非对局退成 "colorless"，统一换成塞雷娅贴图。</summary>
    internal static readonly Regex AnyIconTag = new(
        @"\[img\]res://images/packed/sprite_fonts/[A-Za-z0-9_]+_energy_icon\.png\[/img\]",
        RegexOptions.Compiled);

    private static int _logged;
    private static int _tagLogged;

    /// <summary>就地重写 label 里的能量图标；返回是否发生了替换。</summary>
    /// <param name="anyEnergyIcon">true 时把任意角色的能量图标标签都换成塞雷娅贴图（用于对局中本地是塞雷娅的悬停提示）。</param>
    internal static bool Replace(RichTextLabel? label, bool anyEnergyIcon = false)
    {
        if (label == null)
            return false;

        string text = label.Text;

        // [img] 走 ResourceLoader 的路线在「资源被 AssetCache 卸载」后会失效，
        // 所以这里**始终**用 AddImage 重画（占位测量完会把 Text 复位成不含占位符的纯文本）。
        var tag = anyEnergyIcon ? AnyIconTag : IconTag;

        if (string.IsNullOrEmpty(text) || !tag.IsMatch(text))
            return false;

        if (anyEnergyIcon && _tagLogged < 3)
        {
            var first = tag.Match(text);
            if (first.Success && !first.Value.Contains("saria_energy_icon", StringComparison.Ordinal))
            {
                _tagLogged++;
                Log.Info($"[saria][energy-icon] tooltip energy tag converted: {first.Value}");
            }
        }

        var texture = ProbeEnergyIcons.TextTexture;
        if (texture == null)
            return false;

        try
        {
            // 先用「图标占两个字符」的占位文本量一次字号，再重建真实内容。
            var setAutoSize = AccessTools.Method(label.GetType(), "SetTextAutoSize", new[] { typeof(string) });
            setAutoSize?.Invoke(label, new object[] { tag.Replace(text, "OO") });

            // 关键：SetTextAutoSize 会把 label.Text 改成占位串（OO）。Text 属性不会随
            // Clear/AppendText 更新，牌堆/商店这类会复用或重建 NCard 的界面重新解析 Text 时
            // 就会把 "OO" 画出来。这里先把 Text 换成不含占位符的纯文本，再重建缓冲区。
            label.Text = tag.Replace(text, "");

            label.Clear();
            int last = 0;
            foreach (Match match in tag.Matches(text))
            {
                if (match.Index > last)
                    label.AppendText(text.Substring(last, match.Index - last));

                label.AddImage(texture, 0, 0, null, InlineAlignment.Center);
                last = match.Index + match.Length;
            }

            if (last < text.Length)
                label.AppendText(text.Substring(last));

            if (_logged < 5)
            {
                _logged++;
                Log.Info("[saria][energy-icon] inline icon inserted");
            }

            return true;
        }
        catch (Exception ex)
        {
            Log.Warn($"[saria][energy-icon] inline rewrite failed: {ex.Message}");
            return false;
        }
    }
}

/// <summary>卡牌描述（NCard.UpdateVisuals 之后）。</summary>
[HarmonyPatch(typeof(MegaCrit.Sts2.Core.Nodes.Cards.NCard), "UpdateVisuals")]
public static class ProbeCardInlineEnergyIconPatch
{
    private static readonly System.Reflection.FieldInfo? DescriptionField =
        AccessTools.Field(typeof(MegaCrit.Sts2.Core.Nodes.Cards.NCard), "_descriptionLabel");

    [HarmonyPostfix]
    private static void Postfix(MegaCrit.Sts2.Core.Nodes.Cards.NCard __instance)
    {
        if (DescriptionField?.GetValue(__instance) is RichTextLabel label)
            ProbeInlineEnergyText.Replace(label);
    }
}

/// <summary>
/// 通用悬浮提示（遗物 / 状态 / 事件等）：`NHoverTipSet.Init` 里给每个 tip 的 %Description 赋值之后，
/// 把能量图标换成运行时贴图。原版遗物（双截棍、孙子兵法…）的描述里就带 `[img]...ironclad_energy_icon.png`。
/// </summary>
[HarmonyPatch(typeof(MegaCrit.Sts2.Core.Nodes.HoverTips.NHoverTipSet), "Init")]
public static class ProbeTooltipEnergyIconPatch
{
    private static readonly System.Reflection.FieldInfo? ContainerField =
        AccessTools.Field(typeof(MegaCrit.Sts2.Core.Nodes.HoverTips.NHoverTipSet), "_textHoverTipContainer");

    private static readonly System.Reflection.FieldInfo? CardContainerField =
        AccessTools.Field(typeof(MegaCrit.Sts2.Core.Nodes.HoverTips.NHoverTipSet), "_cardHoverTipContainer");

    private static string? _energyTitle;
    private static int _logged;

    /// <summary>「能量」提示的本地化标题（用原版工厂拿，避免硬编码语言）。</summary>
    private static string? TryGetEnergyTitle()
    {
        try
        {
            var tip = HoverTipFactory.Static(StaticHoverTip.Energy);
            return tip is HoverTip hoverTip ? hoverTip.Title : null;
        }
        catch
        {
            return null;
        }
    }

    /// <summary>这个悬停提示组合里是否包含我们自己卡牌的卡片悬停（牌库/图鉴里用来判断上下文）。</summary>
    private static bool HasOursCard(MegaCrit.Sts2.Core.Nodes.HoverTips.NHoverTipSet set)
    {
        try
        {
            if (CardContainerField?.GetValue(set) is not Node cardContainer)
                return false;
            foreach (Node child in cardContainer.GetChildren())
            {
                var ncard = child.GetNodeOrNull<MegaCrit.Sts2.Core.Nodes.Cards.NCard>("%Card");
                var model = ncard?.Model;
                if (model != null && ProbeEnergyPrefix.IsOurs(model))
                    return true;
            }
        }
        catch (Exception ex)
        {
            Log.Warn($"[saria][orb] hover card context check failed: {ex.Message}");
        }
        return false;
    }

    private static HashSet<string>? _ourTitles;

    /// <summary>我们所有模型（卡牌/状态/遗物）的本地化标题集合，用于在「没有卡片悬停」的
    /// 检查界面（牌库详情 NInspectCardScreen 只给卡牌 HoverTips 文本，不含 CardHoverTip）
    /// 判断这个提示组合是否属于我们的内容。</summary>
    private static HashSet<string> GetOurTitles()
    {
        if (_ourTitles != null)
            return _ourTitles;
        var set = new HashSet<string>(StringComparer.Ordinal);
        try
        {
            foreach (var model in MegaCrit.Sts2.Core.Models.ModelDb.All)
            {
                if (!ProbeEnergyPrefix.IsOurs(model))
                    continue;
                string? title = model switch
                {
                    MegaCrit.Sts2.Core.Models.CardModel c => c.Title,
                    MegaCrit.Sts2.Core.Models.PowerModel p => p.Title?.GetFormattedText(),
                    MegaCrit.Sts2.Core.Models.RelicModel r => r.Title?.GetFormattedText(),
                    _ => null,
                };
                if (!string.IsNullOrEmpty(title))
                    set.Add(title!);
            }
        }
        catch (Exception ex)
        {
            Log.Warn($"[saria][orb] collect our titles failed: {ex.Message}");
        }
        _ourTitles = set;
        return set;
    }

    /// <summary>这个提示组合里是否有标题属于我们内容的文本提示。</summary>
    private static bool HasOurTipTitle(Control container)
    {
        try
        {
            var titles = GetOurTitles();
            if (titles.Count == 0)
                return false;
            foreach (Node child in container.GetChildren())
            {
                if (child is not Control control)
                    continue;
                var titleLabel = control.GetNodeOrNull<MegaLabel>("%Title");
                if (titleLabel == null)
                    continue;
                var text = titleLabel.Text?.Trim();
                if (!string.IsNullOrEmpty(text) && titles.Contains(text!))
                    return true;
            }
        }
        catch (Exception ex)
        {
            Log.Warn($"[saria][orb] hover title context check failed: {ex.Message}");
        }
        return false;
    }

    [HarmonyPostfix]
    private static void Postfix(MegaCrit.Sts2.Core.Nodes.HoverTips.NHoverTipSet __instance)
    {
        if (ContainerField?.GetValue(__instance) is not Control container)
            return;

        // 允许替换的上下文：
        //   1) 对局中本地角色是塞雷娅（所有提示都跟随玩家能量色）；
        //   2) 非对局（牌库/图鉴）时，这个提示组合属于我们自己的内容——
        //      卡片悬停容器里有我们的卡（NCardHolder 路径），或文本提示里出现我们的卡/状态/遗物标题
        //      （检查界面 NInspectCardScreen 只给文本 HoverTips，没有 CardHoverTip）。
        bool localSaria = ProbeEnergyPrefix.IsLocalSaria();
        bool oursContext = localSaria || HasOursCard(__instance) || HasOurTipTitle(container);
        if (!oursContext)
            return;

        // 「能量」词义提示的图标：它的 HoverTip 由 ForEnergy 构建；可能被 JIT 内联导致
        // ProbeEnergyHoverTip 的 ForEnergy postfix 不触发；这里在节点层兜底按标题识别并换图。
        string? energyTitle = _energyTitle ??= TryGetEnergyTitle();

        foreach (Node child in container.GetChildren())
        {
            if (child is not Control control)
                continue;

            if (control.GetNodeOrNull<RichTextLabel>("%Description") is { } label)
                ProbeInlineEnergyText.Replace(label, anyEnergyIcon: true);

            if (energyTitle == null)
                continue;

            var titleLabel = control.GetNodeOrNull<MegaLabel>("%Title");
            if (titleLabel == null || !string.Equals(titleLabel.Text, energyTitle, StringComparison.Ordinal))
                continue;

            var icon = control.GetNodeOrNull<TextureRect>("%Icon");
            var texture = ProbeOrbSkin.Load("energy_saria.png");
            if (icon != null && texture != null && icon.Texture != texture)
            {
                icon.Texture = texture;
                icon.Visible = true;
                if (_logged < 5)
                {
                    _logged++;
                    Log.Info("[saria][orb] energy keyword tip icon replaced");
                }
            }
        }
    }
}
