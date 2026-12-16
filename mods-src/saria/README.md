# Saria / 塞雷娅 — 实现细节与踩坑记录

在《杀戮尖塔 2》（最低 0.111.0，依赖 BaseLib ≥ 3.4.5）上新增可玩角色「塞雷娅」与原创卡牌（**钙铠** 机制）。
日常开发入口见 [`../../docs/onboarding-saria.md`](../../docs/onboarding-saria.md)；本文只记录**实现层**的事实与踩过的坑。

## 当前状态

| 项目 | 状态 |
|---|---|
| 版本 | `mod_manifest.json` 里的 `version`（当前 1.1.2）；每次任务 patch +1 |
| 角色 | Mod ID `saria`，角色 entry `SARIA-SARIA`，显示名 **塞雷娅**，HP **75**，金币 99 |
| 起手遗物 | **钙质技艺**（每场战斗开始获得 5 层钙铠） |
| 起手牌组 | 打击×4、防御×4、硬化×1、激发×1 |
| 卡池 | **89 张**（基础 4 / 普通 20 / 罕见 36 / 稀有 24 / 先古 2 / 无色 Token 3：破阵、升温、捕集），配比表见 `design/cards.md` 顶部（自动生成） |
| 自定义状态 | **31 个 power**（30 张图标，`ProbeFullArmamentPlusPower` 复用 `ProbeFullArmamentPower.png`） |
| 遗物 | **8 件**（初始 1、普通 1、罕见 2、稀有 2、商店 1、先古 1） |
| 先古对话 | 9 位先古共 54 行：`design/character-writing.md` → `assets/localization/zhs/ancients.json` + `ProbeAncientDialogueData.cs` |
| 文本位置 | 卡牌 / 状态 / 遗物文本在 C# 的 `Localization` 里；只有**先古对话**走 PCK 里的 JSON |

## 目录

```
mods-src/saria/
  saria.csproj / mod_manifest.json / lib/BaseLib.dll
  design/         ★ 设计表（cards / powers / relics / mechanics / character-writing）
                  card-ids.md、power-ids.md 为生成物，别手改
  assets/         PCK 源：localization/zhs/*.json + spine/
  build/          构建产物（gitignore）：saria.pck + saria.pck.inputs.json
  src/
    Cards/        ProbeStrike / ProbeDefend / ProbeCalciumCards / ProbeNewCards /
                  ProbeBatch2..10Cards / ProbeFillerCards + SariaCardModel（基类）
    Powers/       CalciumArmorPower + ProbeBatch*Powers / ProbeTurnStartPowers
    Relics/       8 件遗物
    Characters/   Saria.cs（角色模型）
    Pools/        ProbePools.cs（卡池 / 遗物池 / 药水池）
    Patches/      钙铠常驻、建筑师胜利、钙质化加伤、止血计数
    ProbeMain.cs  入口 + 应用 Harmony 补丁
    Probe*.cs     能量图标、卡图/状态图/遗物图、头像、Spine、对话等补丁
```

## 钙铠（核心机制）

`src/Powers/CalciumArmorPower.cs`：

- 回合开始（Early 阶段）：获得**等于层数**的格挡，然后失去 `max(1, floor(层数/2))` 层；
- 衰减**算「失去钙铠」**，触发覆还、煅烧、牵引、防卫经验、失甲遗物、工牌等联动；
- 「紧密防护」会消耗 1 层挡掉这一次自然衰减；
- 被动结算集中在 `ResolvePayout(ctx, respectTightGuard, cardSource)`；「护身打击」也调它；
- `ProbeNextTurnArmorPower`（延迟到下回合开始获得钙铠）挂在普通回合开始，晚于钙铠 Early 结算；
- 该 power 从战斗开始就以 0 层常驻（`CalciumArmorPersistPatch` 阻止被清理），并记录
  `TotalGainedThisCombat` / `LostThisTurn` 等供其它卡引用。

## 卡池规模的两个硬性要求

1. 每个稀有度（Common / Uncommon / Rare）都要有牌，否则奖励抽取会抛异常；
2. Attack / Skill / Power 三种类型都要有非 Basic 牌，否则商店生成会抛异常。

`cardspec.py` 的默认校验会检查这两条。

## 自定义角色接入的约束（实测）

1. **视觉节点必须有 5 个**：`%Visuals`、`%Bounds`、`%IntentPos`、`%CenterPos`、`%FormVfx`；缺 `%FormVfx` 时死亡后的事件链全部不触发；
2. **`%Bounds` 决定鼠标判定框**：`Position = (-W/2, -H)`、`Size = (W, H)`、`MouseFilter = Ignore`；
3. **`%CenterPos` 决定特效位置**：血条与特效必须同中心；
4. **路径型属性保持指向原版**，否则预加载失败角色会从选择栏消失（显示层覆盖，不改路径属性）。

其它接入点：角色/卡牌靠 BaseLib 自动注册（卡牌必须带 `[Pool(typeof(...))]`）；模型 ID 前缀取自**根命名空间** `Saria`
（`SARIA-*`，角色 entry `SARIA-SARIA`）；先古对话由 `ProbeAncientDialogues` 注入（键格式
`NEOW.talk.SARIA-SARIA.1-0r.ancient`，可重复标记 `r` 挂在行号后面；`[钮]` 的文字需注入后自行补 `NextButtonText`）。

## 能量图标与悬停

- 卡面描述正文：`ProbeCardDescriptionEnergyPathPatch` 把 `sprite_fonts/*_energy_icon.png` 改写成 `saria`；
  对局中本地角色是塞雷娅时所有卡都换，非对局只换我们自己的卡；
- 内联渲染（`AppendText`+`AddImage`，`ProbeInlineEnergyText`）始终开启；
- 格式加载器只接管 `saria_energy_icon.png`；**不要**重新引入全局 `EnergyVar.ColorPrefix` 补丁；
- 原版遗物/药水描述的能量前缀由 `ProbeVanillaEnergyPrefixPatch` 处理；
- 能量悬浮提示由 `ProbeEnergyHoverTip` 打在 `HoverTipFactory.ForEnergy` 的 5 个重载上，
  判定 `IsOurs(model) || IsLocalSaria()`，**不要用战斗状态**（牌库/图鉴/地图没有战斗状态）；
- 悬停链接规则见 `docs/onboarding-saria.md` §3.7（自链接排除、升级版指向升级版、允许有意多余链接）。

## 美术替换方式

| 资源 | 实现 |
|---|---|
| 战斗立绘 | 运行时构建 `NCreatureVisuals`（`ProbeSpineVisuals`） |
| 选人背景 / 选人头像 / 顶栏头像 | `ProbeCharacterBg` / `ProbeCharacterIcons` |
| 卡图（89） | `ProbeCardArt`（散文件解码） |
| 状态图标（30） | `ProbePowerArt` + `ProbePowerVfx` |
| 能量球 / 获得能量特效 | `ProbeOrbSkin` |
| 能量图标 | `ProbeEnergyIcons`（TakeOverPath） + `ProbeEnergyIconLoader` |
| 商店 / 火堆 Spine | `ProbeSceneSpinePatch` |
| 地图标记 / 猜拳手部 / 转场 / 选中音效 | `ProbeMapMarker` / `ProbeHands` / `ProbeTransition` / `ProbeSelectSfx` |
| 遗物图标 | `ProbeRelicArt` + `ProbeRelicFlashVfx` |

素材索引与图片规格见 [`../../docs/art-assets.md`](../../docs/art-assets.md)；补丁清单见
[`../../docs/patches.md`](../../docs/patches.md)。

## 编译 / 部署 / 打包

```powershell
cd D:\STS2
# 编译 + 关游戏 + 部署 dll/manifest/pck + 素材（先跑素材门禁）
powershell -ExecutionPolicy Bypass -File tools\apply.ps1 -Character saria
# 出包（dist\saria\<version>.zip 与 dist\saria\<version> 文件夹）
powershell -ExecutionPolicy Bypass -File tools\package.ps1 -Character saria
```

工具统一在 `D:\STS2\tools\`（Python 用 `D:\STS2\.python312\python.exe`，带 Pillow）。
常用：`cardspec.py`（校验）、`design_check.py`（表↔代码文本）、`preflight.py`（6 项呈现层检查）、
`gold_tags.py` / `hover_tips.py` / `sort_powers.py`、`tag_implemented.py`、`assets_sync.py`、`import_writing.py`。
真实改数值流程见 [`../../docs/card-code-guide.md`](../../docs/card-code-guide.md)。

验证（需要实机时由用户操作，不主动启动游戏）：看 `%APPDATA%\SlayTheSpire2\logs\godot.log`，
搜 `[saria] harmony patches: N applied`（N=当前补丁数，见 `docs/patches.md`）与各 `[saria][…]` 日志前缀。

## 已知的坑

1. **mod PCK 里的图片（`.ctex`）加载失败** → 所有图片放散文件，运行时 `Image.LoadPngFromBuffer` + `ImageTexture.CreateFromImage`；
2. **mod PCK 里放 `.tscn` 也加载不了** → 需要场景的地方运行时构建节点；
3. **`CalculatedVar` 必须配 `CalculationBaseVar` + `CalculationExtraVar`**（`CalculatedDamageVar` 配 `CalculationBaseVar` + `ExtraDamageVar`），
   否则 `Calculate()` 抛 `KeyNotFoundException`：卡面数字变 0、牌库滚动时闪烁/重复行；
4. **Harmony 字段注入 `___field` 对应字段名 `field`**：字段 `_dialogue` 写 `____dialogue`；建议 `AccessTools.Field` + 找不到就 warn；
5. **别在事件初始化阶段塞占位台词**（`OnRoomEnter` 发现「有台词」会清空选项 → 卡在无选项事件）；
6. 控制台 `godmode` 在战斗初始化早期会 NRE（原版 `CombatHistoryEntry` bug），`fight` 强传偶尔在 `CardPileCmd` NRE；
7. `bridge_click_node` 对 `NClickableControl` 系按钮常无效，改用 `ForceClick` / `OnPressHandler` / `OnReleaseHandler`；
8. 从 DSH 命令里启动的游戏会随命令结束被杀，用 `Start-Process 'steam://rungameid/2868840'`；
9. AutoSlay 默认随机选角色，`bridge_autoslay_start(character=...)` 才指定角色；`AutoSlayConfig` 是 readonly 静态字段；
10. 游戏结束界面「继续」在结算动画跑完前是 disabled（约十几秒），别误判卡死。

## 历史适配备注

游戏更新（v0.113.0 / 2026-11-12）时改过：`NCharacterSelectScreen.SelectCharacter` 签名、`Hook.AfterDeath` 多 `CardModel? source`、
`DynamicVar` 的显示路径（改为 `PreviewValue` + `Refresh`）。游戏再更新时先查 `Hook` / `Node` 方法签名是否变化，
启动日志里 `skipped > 0` 或 `impl` 数量不对就是补丁目标失效。
