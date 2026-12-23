# Harmony 补丁清单（调试用）

> 每加一个补丁，**必须**在本表登记一行（用户 2026-11-22 要求）。
> 调试时按「目标方法」或「日志前缀」定位；上线前用它核对补丁数量。

---

## 0. 先看这里：怎么判断补丁生效

启动日志（`%APPDATA%\SlayTheSpire2\logs\godot.log`）里有且只有一行：

```
[saria] harmony patches: 57 applied, 0 skipped
```

- **数量不对**（比如少了一个） → 说明某个类没被 `PatchAll` 扫到，或目标方法改名（游戏更新）；
- **skipped > 0** → 日志里会有 `[saria] patch <类名> skipped: <原因>`，通常是参数名对不上或方法不存在；
- 运行时行为日志统一带 `[saria]` 前缀，按子系统再分：

| 前缀 | 含义 |
|---|---|
| `[saria][art]` | 卡图（解码失败、缺文件、NCard 挂钩异常） |
| `[saria][power-art]` | 状态图标 |
| `[saria][orb]` | 能量球图层、能量图标、悬停提示图标 |
| `[saria][spine]` | 战斗/商店/火堆骨骼、缩放 |
| `[saria] dialogue …` | 先古对话构建 |

调试某个补丁时，先 grep 它对应的日志前缀，确认**是否被调用**，再判断逻辑。

---

## 1. 视觉与资源类

| 补丁类 | 目标 | 类型 | 作用 | 关键日志 |
|---|---|---|---|---|
| `ProbeCardPortraitPatch` | `NCard.UpdatePortrait` | Postfix | 卡面换成自制卡图（散文件） | `[saria][art] missing portrait` |
| `ProbeCardBigPortraitPatch` | `NCard.SetPortraitTexture` | Postfix | 检视大图同样换图（否则回落到打击图） | 同上 |
| `ProbePowerIconPatch` | `NPower.Reload` | Postfix | 状态栏图标换成 64×64 自制图 | `[saria][power-art]` |
| `ProbePowerHoverIconPatch` | `PowerModel.get_Icon` | Postfix | 状态悬停提示图标 | 同上 |
| `ProbeOrbPatch` | `NEnergyCounter.Create` | Postfix | 能量球 5 层换图 + 粒子染色 `#f5f98e` + 获得能量特效贴图替换 | `[saria][orb] custom energy orb applied` / `custom energy vfx textures: N` |
| `ProbeCardEnergyIconPatch` | `NCard.Reload` | Postfix | 卡面费用图标换成 `energy_saria.png` | 无（失败才 warn） |
| `ProbeRelicReloadPatch` | `NRelic.Reload` | Postfix | 遗物栏图标（按 Small/Large 选 80 或 256） | `[saria][relic]` |
| `ProbeRelicFlashPatch` | `NRelicInventoryHolder.DoFlash` | Postfix | 获得/触发遗物时顶栏闪光粒子的贴图 | `[saria][relic]` |
| `ProbeRelicFlashVfxPatch` | `NRelicFlashVfx.StartVfx` | Postfix | 遗物触发时的闪电特效贴图 | `[saria][relic]` |
| `ProbeRelicCharacterSelectPatch` | `NCharacterSelectScreen.SelectCharacter` | Postfix | 选人界面右下角初始遗物图标 + 影子 | 同上 |
| `ProbeRelicInspectPatch` | `NInspectRelicScreen.UpdateRelicDisplay` | Postfix | 遗物检视界面大图 | 同上 |
| `ProbeRelicRewardPatch` | `RelicReward.CreateIcon` | Postfix | 遗物奖励弹窗图标 | 同上 |
| `ProbePowerAppliedVfxPatch` | `NPowerAppliedVfx.StartVfx` | Postfix | 状态**获得**飘字的两个图标 | `[saria][power-vfx]` |
| `ProbePowerRemovedVfxPatch` | `NPowerRemovedVfx.StartVfx` | Postfix | 状态**移除/结束**飘字的图标 | 同上 |
| `ProbePowerFlashVfxPatch` | `NPowerFlashVfx.StartVfx` | Postfix | 状态**触发**闪光的图标 | 同上 |
| `ProbeTransitionMaterialPatch` | `AssetCache.GetMaterial` | Prefix | 选中的是塞雷娅时，把铁甲战士的转场材质换成运行时构造的自制遮罩材质 | `[saria][transition] material built (2560x1200)` |
| `ProbeHandPointPatch` | `CharacterModel.ArmPointingTexture`（getter） | Prefix | 猜拳「指向」手部换成自制贴图 | `[saria][hand] missing file` |
| `ProbeHandRockPatch` | `CharacterModel.ArmRockTexture`（getter） | Prefix | 猜拳「石头」 | 同上 |
| `ProbeHandPaperPatch` | `CharacterModel.ArmPaperTexture`（getter） | Prefix | 猜拳「布」 | 同上 |
| `ProbeHandScissorsPatch` | `CharacterModel.ArmScissorsTexture`（getter） | Prefix | 猜拳「剪刀」 | 同上 |
| `ProbeEnergyPrefixPatch` | `EnergyIconHelper.GetPrefix(AbstractModel)` | Postfix | 文本里的 `{Energy}` 用 `saria` 前缀（**只有这里**用虚拟路径） | 无 |
| `ProbeEnergyGetPathPatch` | `EnergyIconHelper.GetPath(AbstractModel)` | Postfix | 取路径时回退铁甲战士真实路径，避免同步加载失败 | 无 |
| `ProbeEnergyGetPathStringPatch` | `EnergyIconHelper.GetPath(string)` | Postfix | 同上（字符串重载），命中时打 warn | `[saria][energy-icon] GetPath(...) fell back` |
| `ProbeEnergyHoverTip*Patch`（卡 / 药水 / 能力 / 遗物 / 玩家 5 个） | `HoverTipFactory.ForEnergy(...)` 的 5 个重载 | Postfix | **能量悬停提示框图标**：`IsOurs(model) \|\| IsLocalSaria()` 时换成 `energy_saria.png`（不依赖战斗状态，牌库/图鉴也生效） | `[saria][orb] energy hover tip icon -> saria` |
| `ProbeCardInlineEnergyIconPatch` | `NCard.UpdateVisuals` | Postfix | 卡面描述里的 `[img]` 能量图标改为 `AppendText`+`AddImage` 自绘（不依赖 ResourceLoader） | `[saria][energy-icon] inline icon inserted` |
| `ProbeTooltipEnergyIconPatch` | `NHoverTipSet.Init` | Postfix | 遗物/状态悬停提示里的能量图标自绘 + 能量词条图标换图 | `[saria][orb] energy keyword tip icon replaced` |
| `ProbeRelicEnergyPrefixPatch` / `ProbeRelicEventEnergyPrefixPatch` / `ProbePotionEnergyPrefixPatch` | `RelicModel.DynamicDescription` / `DynamicEventDescription`、`PotionModel.DynamicDescription`（getter） | Postfix | 对局中本地角色是塞雷娅时，把原版遗物/药水描述里的 `energyPrefix` 与 `EnergyVar.ColorPrefix` 改成 saria（卡牌另走描述路径替换） | `[saria][energy-icon] EnergyVar prefix ironclad -> saria` |
| `ProbeCardDescriptionEnergyPathPatch` `…PreviewPatch` `…UpgradePatch` | `CardModel.GetDescriptionForPile`（两个重载）、`GetDescriptionForUpgradePreview` | Postfix | 正文里的 `ironclad_energy_icon` 换成 `saria_energy_icon`（前缀取法被内联，拦不到 `GetPrefix`） | `[saria][energy-icon] card description path -> saria` |
| `ProbeEnergyIconFormatLoader`（非 Harmony） | 注册 `ResourceFormatLoader` | — | 只认 `sprite_fonts/*_energy_icon.png`，返回运行时 24×24 贴图，让 `[img]` 原生可用 | `[saria][energy-icon] format loader registered` |
| `ProbeCharacterSelectBgPatch` | `NCharacterSelectScreen.SelectCharacter` | Postfix | 选人界面背景换成自制图 | `[saria] character select background replaced` |
| `ProbeIconTexturePatch` / `ProbeIconOutlineTexturePatch` / `ProbeTopBarIconPatch` / `ProbeCharacterSelectButtonPatch` | `CharacterModel.get_IconTexture` / `get_Icon` / `get_IconOutlineTexture`、`NCharacterSelectButton.Init`（及顶栏） | Postfix | 顶部栏/选人栏头像 | `[saria] character select portrait applied` |
| `ProbeVisualsPatch` | `CharacterModel.CreateVisuals` | Prefix | 程序化构建战斗 Spine 视觉 | `[saria][spine] creature visuals built` |
| `SariaRestSiteSpinePatch` | `NRestSiteCharacter._Ready` | Postfix | 火堆骨骼换塞雷娅 + `Sit` + 缩放 1.6 | `[saria][spine] rest site: swapping…` |
| `SariaMerchantSpinePatch` | `NMerchantRoom.AfterRoomIsLoaded` | Postfix | 商店骨骼换塞雷娅 + `Relax` + 缩放 1.15 | `[saria][spine] merchant: swapping…` |
| `ProbeSelectSfxPatch` | `NCharacterSelectScreen.SelectCharacter` | Postfix | 选中音效播本地 ogg（+0.2 s 空档） | `[saria] character select sfx scheduled` |
| `ProbeMapMarkerPatch` | `NMapMarker.Initialize` | Postfix | 地图节点标记换成自制图 `map_marker_saria.png` | `[saria] map marker applied` |

> `ProbeEnergyHoverTip*Patch` 的判定是「**这张模型是我们的** 或 **当前对局本地角色是塞雷娅**」，
> 直接取 `HoverTipFactory.ForEnergy` 的模型参数判定（不再用 `CombatManager.DebugOnlyGetState()` 的战斗状态——
> 牌库/地图/卡组界面没有战斗状态，旧写法会让它们全部跳过、显示铁甲战士能量球）。
> 非对局（牌库/图鉴）只换我们自己的卡，其它角色的卡保持原样。

---

## 2. 游戏规则类

| 补丁类 | 目标 | 类型 | 作用 |
|---|---|---|---|
| `CalciumArmorPersistPatch` | `PowerModel.ShouldRemoveDueToAmount` | Prefix | 钙铠永不移除 |
| `CalciumArmorClampPatch` | `PowerModel.SetAmount` | Prefix | 钙铠层数不为负（这两个方法非 virtual，只能打补丁） |
| `CalcifyDamagePatch` | `Hook.ModifyDamage` | Postfix | 钙质化 / 脆化技艺的「易伤倍率之后」加伤（钩子层无法表达顺序） |
| `ProbeHemostasisTickPatch` | `Hook.BeforeDamageReceived` | Postfix | 止血的「受击次数」计数（power 自身的钩子在这条链路上不触发） |
| `MadSciencePowerAnimPatch` | `MadScience` 的 `ExecutePower` 状态机 `MoveNext` | Transpiler | 把 `"Cast"` 换成 `"PowerUp"`，让能力型疯狂科学播能力动画 |
| `ProbeAncientDialoguePatch` | `AncientDialogueSet.GetValidDialogues` | Postfix | 塞雷娅的先古对话按原版优先级参与抽取 |
| `ArchitectWinRunPatch` | `TheArchitect.WinRun` | Prefix | 自定义角色缺少终局对话时补占位对话（否则 NRE、无法通关） |
| `ProbeNextButtonLabelPatch` | `NAncientEventLayout.UpdateFakeNextButton` | Postfix | 先古对话「继续」按钮文字 |
| `SariaArchaicToothStarterPatch` | `ArchaicTooth.GetTranscendenceStarterCard` | Postfix | 没有原版起始牌时，把牌组里的「激发」认作可转化起始牌（欧洛巴斯事件出现古老牙齿选项） |
| `SariaArchaicToothTransformPatch` | `ArchaicTooth.GetTranscendenceTransformedCard` | Prefix | 「激发」→「渗透」，保留升级/附魔（与原版映射规则一致） |
| `SariaDustyTomeFallbackPatch` | `DustyTome.SetupForPlayer` | Postfix | 抽到「渗透」时改发「极限功率」（等价于把渗透列入 `TranscendenceCards` 排除） |

> **v1.1.8 修正**：`ArchaicTooth.TranscendenceUpgrades` 不是字段，而是每次访问都 new 一个字典的静态属性；
> v1.1.7 用反射找同名字段得到 null，注册静默失败（`SetupForPlayer` 返回 false → 欧洛巴斯不给古老牙齿；尘封魔典仍给渗透）。
> 现在改为直接给上表三个真正消费映射的方法打补丁，不再依赖该属性。

> `MadSciencePowerAnimPatch` 是 **async 方法**：IL 在编译器生成的状态机里，
> 所以目标写成 `TargetMethod()` 动态定位 `<ExecutePower>d__N.MoveNext`；直接打 `ExecutePower` 会找不到 `"Cast"` 字面量。

---

## 3. 已废弃 / 需要注意

| 项 | 说明 |
|---|---|
| `SariaArchaicToothSetupPatch` / `SariaDustyTomeSetupPatch`（v1.1.7） | 误以为 `ArchaicTooth.TranscendenceUpgrades` 是字段 → 反射取不到，Ensure 失败后没有注册任何映射。已删除，见 §2 的三个新补丁 |
| `get_Portrait` 补丁 | 早期尝试，属性 getter 可能被内联，已删除；改用 `NCard.UpdatePortrait` |
| `SfxCmd.Play` 补丁 | 早期尝试，日志显示未触发；改用 `NCharacterSelectScreen.SelectCharacter` |
| 文本内联能量图标（卡面描述里的 `{Energy}`） | **已实装**（v0.4.12–14）：不走补丁，见 §5「虚拟 res:// 路径」 |

---

## 4. 新增补丁的检查清单

1. 目标方法是 **virtual 或 public/private 方法**（避免属性 getter，可能被内联）；
2. 有明确的**判定条件**，不要影响原版角色/卡牌；
3. 至少一条**成功或失败日志**（带 `[saria]` 前缀），否则出问题无法定位；
4. 在本文件登记：目标、类型、作用、日志关键词、已知限制；
5. 启动日志里的补丁计数 +1，确认 `applied` 数量对得上。

---

## 5. 虚拟 res:// 路径（能量图标用的机制，不是补丁）

正文里的 `{Energy}` 走的是 RichTextLabel 的 BBCode：

```csharp
"[img]res://images/packed/sprite_fonts/<前缀>_energy_icon.png[/img]"
```

这类图片由引擎按 `res://` 路径加载，mod 的 PCK 贴图加载不了（`Exists=True / Load=null`）。
解决办法不是补丁，而是 **`Resource.TakeOverPath()`**：

```csharp
var tex = ImageTexture.CreateFromImage(image);
tex.TakeOverPath("res://images/packed/sprite_fonts/saria_energy_icon.png");
// 之后 ResourceLoader.Load(该路径) 直接返回这张运行时贴图
```

配套（v0.5.4 修正后）：
- `EnergyColorName` **保持 `ironclad`** —— `PreloadManager` 会预加载 `ModelDb.AllCardPools` 的
  `EnergyIconPath`，指到只存在于缓存的虚拟路径会抛 `AssetLoadException`、房间加载中断
  （事故表现：**开局卡在涅奥对话界面、点不动**）；
- 只把**文本前缀**换成 `saria`（`ProbeEnergyPrefixPatch` 打在 `EnergyIconHelper.GetPrefix`），
  这条路径只出现在 BBCode 里，不参与预加载；
- `EnergyIconHelper.GetPath` 对 `saria` 一律回退铁甲战士的真实路径
  （`ProbeEnergyGetPathPatch` / `ProbeEnergyGetPathStringPatch`），保证任何同步加载都成功。

### 两个必须记住的坑

1. **一个 Resource 只能占住一个路径**：对同一张贴图连续 `TakeOverPath` 两次，第二次会覆盖第一次
   （先前表现为 `text=False packed=True`，正文图标变成缺失图）。→ 每条路径各建一张 `ImageTexture`。
2. **正文 `[img]` 按贴图原始像素渲染**：注册 148×148 会在正文里显示成巨图。
   → 正文那条路径要单独注册一张 **24×24**（原版 sprite_fonts 尺寸）的副本；
   卡面/提示那条保留原尺寸。

### 相关日志

```
[saria][energy-icon] registered: text=True packed=True size=148x148
```

`text` / `packed` 分别对应「正文内联」与「卡面/提示」两条虚拟路径是否可被 `ResourceLoader` 取到。

---
