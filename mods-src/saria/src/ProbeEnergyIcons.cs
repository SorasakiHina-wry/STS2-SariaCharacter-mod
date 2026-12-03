using System;
using Godot;
using MegaCrit.Sts2.Core.Logging;

namespace Saria;

/// <summary>
/// 能量图标（正文内联 / 卡面 / 提示）的统一注册。
///
/// 原版三处用的是两张不同的图：
///   * 卡面与悬停提示：`res://images/packed/energy_icons/energy_&lt;池&gt;.png`（74×74）
///   * 卡牌描述正文的 `{Energy}`：RichTextLabel `[img]res://images/packed/sprite_fonts/&lt;前缀&gt;_energy_icon.png[/img]`（24×24）
///
/// mod 的 PCK 贴图 `ResourceLoader.Load` 返回 null，所以用 `Resource.TakeOverPath()`：
/// 把运行时解码的贴图**占住那个 res:// 路径**，之后 ResourceLoader（含 RichTextLabel 的 [img]）读该路径即得我们的图。
///
/// ⚠️ 一个 Resource 只能占住**一个**路径：对同一张贴图调用两次 TakeOverPath 会覆盖前一次
/// （曾经的 bug：text=False packed=True，正文图标变成缺失图）。因此这里为每个路径各建一张贴图。
/// </summary>
internal static class ProbeEnergyIcons
{
    /// <summary>与 ProbeCardPool.EnergyColorName 保持一致。</summary>
    internal const string Prefix = "saria";

    /// <summary>正文内联图标的边长（原版 sprite_fonts 图标就是 24×24）。</summary>
    internal const int TextIconSize = 24;

    /// <summary>正文内联图标（原版 24×24）。</summary>
    internal const string TextIconPath = "res://images/packed/sprite_fonts/" + Prefix + "_energy_icon.png";

    /// <summary>卡面 / 提示用的能量图标（原版 74×74）。</summary>
    internal const string PackedIconPath = "res://images/packed/energy_icons/energy_" + Prefix + ".png";

    private static Texture2D? _textTexture;
    private static Texture2D? _packedTexture;
    private static bool _registered;
    private static bool _failed;

    /// <summary>mod 初始化时调用：解码贴图并占用两条虚拟路径（各用一张独立贴图）。</summary>
    internal static void Register()
    {
        if (_registered || _failed)
            return;

        try
        {
            var image = DecodeSource();
            if (image == null)
            {
                Log.Warn("[saria][energy-icon] source texture missing; inline energy icons stay vanilla");
                _failed = true;
                return;
            }

            // 正文 [img] 按贴图原始像素渲染，原版 sprite_fonts 图标是 24×24；
            // 直接注册 148×148 会让正文里出现一张巨大的图，所以这里缩到原版尺寸。
            var textImage = (Image)image.Duplicate();
            textImage.Resize(TextIconSize, TextIconSize, Image.Interpolation.Lanczos);
            _textTexture = ImageTexture.CreateFromImage(textImage);
            _textTexture.TakeOverPath(TextIconPath);

            _packedTexture = ImageTexture.CreateFromImage(image);
            _packedTexture.TakeOverPath(PackedIconPath);

            _registered = true;

            // CacheMode.Ignore：绕过可能存在的「失败缓存」，强制走 TakeOverPath / 我们的 loader，
            // 并把结果写回全局缓存（否则之前失败过一次的路径会一直 No loader found）。
            var textCheck = ResourceLoader.Load<Texture2D>(TextIconPath, null, ResourceLoader.CacheMode.Ignore);
            var packedCheck = ResourceLoader.Load<Texture2D>(PackedIconPath, null, ResourceLoader.CacheMode.Ignore);
            Log.Info($"[saria][energy-icon] registered: text={textCheck != null} packed={packedCheck != null} " +
                     $"size={image.GetWidth()}x{image.GetHeight()}");
        }
        catch (Exception ex)
        {
            _failed = true;
            Log.Error($"[saria][energy-icon] registration failed: {ex.Message}");
        }
    }

    private static Image? DecodeSource()
    {
        string path = ProbeOrbSkin.OrbDir.PathJoin("energy_saria.png");
        if (!FileAccess.FileExists(path))
        {
            Log.Warn($"[saria][energy-icon] missing file: {path}");
            return null;
        }

        byte[] bytes = FileAccess.GetFileAsBytes(path);
        var image = new Image();
        var err = image.LoadPngFromBuffer(bytes);
        if (err != Error.Ok || image.IsEmpty())
        {
            Log.Warn($"[saria][energy-icon] decode failed ({err}): {path}");
            return null;
        }

        return image;
    }

    /// <summary>
    /// 贴图是否还活着。游戏在回主菜单等安全点会 `AssetCache.UnloadMissedCacheAssets()`，
    /// 把「非预加载」路径上的资源释放掉——我们的虚拟路径贴图就在其中。释放后
    /// `ResourceLoader.Load` 会直接报 `No loader found`（图鉴里刚打开时是好的，过一会儿就没了）。
    /// </summary>
    private static bool Alive(Texture2D? texture) =>
        texture != null && GodotObject.IsInstanceValid(texture);

    /// <summary>重建被引擎释放掉的贴图（重新解码 + 重新 TakeOverPath）。</summary>
    private static void EnsureRegistered()
    {
        if (_failed)
            return;

        if (_registered && Alive(_textTexture) && Alive(_packedTexture))
            return;

        // 有任一贴图失效：整体重建，避免「一张有效一张失效」的半状态。
        _registered = false;
        _textTexture = null;
        _packedTexture = null;
        Register();
    }

    /// <summary>正文内联用的 24×24 贴图（RichTextLabel.AddImage 直接用它，绕过资源加载器）。</summary>
    internal static Texture2D? TextTexture
    {
        get
        {
            EnsureRegistered();
            return _textTexture;
        }
    }

    /// <summary>给其它补丁复用的贴图（优先用卡面那张 74×74 的注册贴图）。</summary>
    internal static Texture2D? Texture
    {
        get
        {
            EnsureRegistered();
            return _packedTexture ?? _textTexture;
        }
    }
}
