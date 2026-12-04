using System;
using Godot;
using MegaCrit.Sts2.Core.Logging;

namespace Saria;

/// <summary>
/// 给 RichTextLabel 的 `[img]res://...energy_icon.png[/img]` 提供加载器。
///
/// 导出包里没有 `.png` 的资源加载器，`[img]` 会报
/// `No loader found for resource ... (expected type: Texture2D)`。
/// 之前用 `ImageTexture.TakeOverPath()` 占住路径，但 RichTextLabel 的图片解析并不总走
/// 那条路径（牌堆 / 商店会重新解析描述，导致占位符 "OO" 露出来）。
///
/// 这里照抄原版 `AtlasResourceLoader` 的做法，注册一个只认「能量图标」路径的
/// `ResourceFormatLoader`，直接返回运行时贴图；其它路径一律不认，交回引擎。
/// </summary>
internal sealed class ProbeEnergyIconFormatLoader : ResourceFormatLoader
{
    private static ProbeEnergyIconFormatLoader? _instance;

    internal static bool Registered { get; private set; }

    internal static void Register()
    {
        if (Registered)
            return;

        try
        {
            _instance = new ProbeEnergyIconFormatLoader();
            ResourceLoader.AddResourceFormatLoader(_instance, true);
            Registered = true;
            Log.Info("[saria][energy-icon] format loader registered");
        }
        catch (Exception ex)
        {
            Log.Warn($"[saria][energy-icon] loader registration failed: {ex.Message}");
        }
    }

    private static bool IsEnergyIcon(string path)
    {
        // 只接管 saria 的图标；铁甲战士等原版角色的路径必须交回引擎，
        // 否则他们的卡面会显示成塞雷娅的能量球。
        return path.Contains("saria_energy_icon.png", StringComparison.Ordinal);
    }

    public override string[] _GetRecognizedExtensions() => new[] { "png" };

    public override string _GetResourceType(string path) =>
        IsEnergyIcon(path) ? "Texture2D" : "";

    public override bool _RecognizePath(string path, StringName type) => IsEnergyIcon(path);

    private static int _loggedExists;
    private static int _loggedLoad;

    public override bool _Exists(string path)
    {
        bool ok = IsEnergyIcon(path) && ProbeEnergyIcons.TextTexture != null;
        if (ok && _loggedExists < 8)
        {
            _loggedExists++;
            Log.Info($"[saria][energy-icon] exists: {path}");
        }
        return ok;
    }

    public override Variant _Load(string path, string originalPath, bool useSubThreads, int cacheMode)
    {
        if (!IsEnergyIcon(path))
            return default;

        var texture = ProbeEnergyIcons.TextTexture;
        if (_loggedLoad < 8)
        {
            _loggedLoad++;
            Log.Info($"[saria][energy-icon] load: {path} -> {(texture == null ? "null" : texture.GetSize().ToString())}");
        }
        return texture == null ? default : Variant.From(texture);
    }

    public override string[] _GetDependencies(string path, bool addTypes) => Array.Empty<string>();
}
