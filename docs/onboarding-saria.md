# saria 开发入口（二级）

> 先读框架的 [`docs/onboarding.md`](../../docs/onboarding.md) 和 [`docs/agent-workflow.md`](../../docs/agent-workflow.md)。
> 本文只补 **saria 这个角色特有**的东西：仓库地图、当前状态、必须知道的机制坑、常用命令。

---

## 0. 30 秒版

- 你负责 `D:\STS2\saria\` 这个仓库；`D:\STS2\tools\`、`D:\STS2\docs\` 是框架仓库，**只读**。
- 设计表在 `mods-src/saria/design/`，是**唯一事实来源**；先改表 → 改代码 → 校验 → 推标记。
- 角色：塞雷娅，HP **75**，初始遗物「钙质技艺」（战斗开始 5 层钙铠）。
- 当前规模：**89 张卡 / 31 个状态 / 8 个遗物 / 1 个机制**；版本 **1.1.7**（tag `v1.1.7` 指向 HEAD，工作区干净）。
- 招牌机制是 **钙铠**：回合开始换成格挡、然后减半；它同时是防御和「燃料」，很多卡围绕「获得/失去钙铠」联动。

---

## 1. 仓库地图

```
saria/
├─ mods-src/saria/
│  ├─ design/                 ★ 设计表
│  │  ├─ cards.md             卡牌（含 基础/升级/词条/备注）
│  │  ├─ powers.md            自定义状态（按首次被卡牌引用排序）
│  │  ├─ relics.md / mechanics.md
│  │  ├─ character-writing.md 角色文本与先古对话的**源**
│  │  ├─ power-ids.md / card-ids.md  自动生成，不要手改
│  │  └─ image.png            用户临时参考图（未跟踪，不要提交）
│  ├─ src/                    C#：Cards / Powers / Relics / Characters / Patches / Pools / Probe*.cs
│  ├─ assets/                 PCK 输入：localization/zhs/*.json + spine/
│  ├─ build/                  构建产物（已 gitignore）：saria.pck + .inputs.json
│  └─ mod_manifest.json       版本号 / has_pck / 依赖
├─ resources/                 素材源（不入库，派生图例外）
│  ├─ png/cards/              旧卡图（89 张）
│  ├─ png/new-cards/          新卡图（74 张，优先）
│  ├─ png/final-cards/        ★ 打包实际使用的压缩图（入库）
│  ├─ assets_manifest.json    ★ 全量素材哈希清单（入库）
│  ├─ png/{powers,orb,hand,vfx,relics,sundry,derived}/
│  ├─ spine/fight/4.2 + spine/4.2
│  └─ ogg/
├─ docs/                      ★ 角色专属文档（见下一节）
└─ README.md
```

**入库/不入库**：`resources/` 默认不入库，例外是 `assets_manifest.json`、`final-cards/`、`cards-little/`、`powers/`、`hand/`、`orb/`、`vfx/`、`relics/derived/`、`sundry/`。`build/`、`dist/`、`.cache/` 均不入库。

---

## 2. saria 专属文档（按需读）

| 文档 | 内容 |
|---|---|
[`card-code-guide.md`](card-code-guide.md) | 代码结构、`SariaCardModel`、标签/攻击命令、常见写法 |
[`patches.md`](patches.md) | 全部 Harmony 补丁清单（能量图标、地图、遗物图等），改补丁前必读 |
[`art-assets.md`](art-assets.md) | 素材目录、派生流程、`assets_sync` 用法、命名规则 |
[`how-to-adjust.md`](how-to-adjust.md) | **计价模型**（VP 表、五种消耗形态、阈值建议）。用户会亲自审数值，你不要擅自改牌效 |
[`release.md`](release.md) | 发版流程（打包/推送/Release）；其中 PCK 部分以本文 §6 为准 |
`design/character-writing.md` | 角色选择文案、先古对话源文本（改完跑 `import_writing.py`） |

框架文档：`docs/onboarding.md`（总入口）、`docs/agent-workflow.md`（硬规则）、`docs/tool-json.md`（`--json`）、`docs/pitfalls.md`（通用坑）。
实现细节与历史踩坑见 [`../mods-src/saria/README.md`](../mods-src/saria/README.md)。

呈现层工具（2026-12 新增/重写）：
- `preflight.py -c saria`：6 项只读检查（非末句换行 / 高亮词条 / 悬停链接 / 配比表 / 卡牌排序 / power 排序），默认只提示，`--strict` 才非 0 退出；
- `gold_tags.py -c saria`（`--check` 只读）、`hover_tips.py -c saria`（`--check` 只读）：自动补 `[gold]` 与 `ExtraHoverTips`；
- `sort_powers.py -c saria`（`--dry-run` / `--check`）：按 `cards.md` 首次引用顺序重排 `powers.md`，只动精确匹配卡名的 power，说明行原样保留。

---

## 3. 必知的 saria 机制坑

### 3.1 钙铠（`CalciumArmorPower`）

- 回合开始 **Early** 阶段：`获得等于层数的格挡`，然后 `失去 max(1, floor(层数/2))` 层；
- 衰减**算「失去钙铠」**，会触发覆还、煅烧、牵引、防卫经验、失甲遗物、工牌；
- 「紧密防护」会消耗 1 层挡掉这一次**自然衰减**；
- 被动结算已抽成 `ResolvePayout(ctx, respectTightGuard, cardSource)`；「护身打击」也调它，
  所以**改衰减规则只改一处**；
- 「下回合获得钙铠」（`ProbeNextTurnArmorPower`）挂在**普通回合开始**，晚于钙铠 Early 结算 ——
  所以延迟到账的层数当回合不产生格挡，但会被完整保留。

### 3.2 动态描述（卡面最后一行）

- 用 `AddExtraArgsToDescription` + `description.Add("HitNote"/"ReturnNote", ...)`；
- 现在 `cardspec` / `design_check` 会**自动扫描** `AddExtraArgsToDescription` 里的 `description.Add`，
  新变量不用再改工具；
- 只在战斗内显示，非战斗给空串（避免牌库/图鉴里多一行）。

### 3.3 卡面伤害必须与结算同源

- 动态伤害卡用 `CalculationBaseVar` + `ExtraDamageVar` + `CalculatedDamageVar`，
  描述用 `{CalculatedDamage:diff()}`（参考 连续压制、共振、战略终结）；
- 不要「描述写固定 `{Damage}`、代码里自己算」——历史上连续压制/共振都因此显示错值。

### 3.4 X 费与 X 化合物

- `CapturedXValue` = 实付；`ResolveEnergyXValue()` = 实付 + X 化合物加成；
- 「全弹发射」两者统一用 `ResolveEnergyXValue()`（判定、伤害、次数），卡面提示行显示计算结果；
- X 费卡不要假设 X 只等于能量。

### 3.5 能量图标（容易回归）

- 对局中本地角色是塞雷娅时，**所有卡牌**描述里的 `sprite_fonts/*_energy_icon.png` 都改写成 saria；
  非对局只改我们自己的卡；
- `ResourceFormatLoader` 只接管 `saria_energy_icon.png`；**不要**重新引入全局 `EnergyVar.ColorPrefix`
  补丁——那会让铁甲战士的卡也变成塞雷娅能量球；
- 原版遗物/药水的能量前缀由 `ProbeVanillaEnergyPrefixPatch` 处理；
- 内联渲染（`AppendText`+`AddImage`）始终开启，不要改回只依赖 ResourceLoader；
- **能量悬浮提示**（卡面费用图标 / 正文能量图标 / 牌库与图鉴）口径与正文一致：
  对局中跟随本地角色，非对局只换我们自己的卡。判定走
  `ProbeEnergyPrefix.IsOurs(model) || IsLocalSaria()`，由 `ProbeEnergyHoverTip` 打在
  `HoverTipFactory.ForEnergy` 的 5 个重载上（卡/药水/能力/遗物/玩家）。
  **不要再依赖战斗状态**（`CombatManager.DebugOnlyGetState()`）——牌库、地图、卡组界面
  没有战斗状态，会整片跳过并显示铁甲战士能量球（2026-12-13 修的就是这个）。
- **悬停提示正文里的内联能量图标**（`power.smartDescription` 的 `{Amount:energyIcons()}` 等）：
  游戏格式化器 `EnergyIconsFormatter` 走 `RunManager.GetLocalCharacterEnergyIconPrefix()` → `GetPrefix(pool)`，
  该调用可能被 JIT 内联而绕过 Harmony，前缀退成 `ironclad`（非对局为 `colorless`）。
  所以 `ProbeInlineEnergyText.Replace(label, anyEnergyIcon: true)` 在悬停提示里把**任意**
  `*_energy_icon.png` 标签都换成塞雷娅 24×24 贴图；`IsLocalSaria()` 直接检查本地玩家的
  `CardPool` 是否我们的，**不依赖** `GetPrefix` 的补丁结果。

### 3.6 遗物图标

- `ProbeRelicArt` 优先读 `images/relics/<类名>.png`，缺失才回退 `IconBaseName` 的原版图集；
- `design/relics.md` 的「图标」字段写**成品文件名**（如 `CalciumCraft.png`）。

### 3.7 悬停链接（`[gold]` 词条 ↔ `ExtraHoverTips`）

- 卡牌 / 状态 / 遗物描述里被 `[gold]…[/gold]` 包住、且在词表里的词，都必须有对应的
  `ExtraHoverTips`（`gold_tags.py --check` 查高亮，`hover_tips.py --check` 查链接，都接进 `preflight`）；
- **自链接要排除**：卡牌描述提到**这张卡自己或它的升级版**（如「锋刃」描述里的「锋刃+/锋刃」）时，
  **不生成链接**（用户 2026-12-16 确认）。工具侧尚未自动排除，`hover_tips --check` 会把这类报成缺失
  （见 `.tmp/toolchain-gaps-saria.md` P1-11）；
- **允许有意多给的链接**：描述没提到、但为了展示派生卡而额外挂的 `ExtraHoverTips`（例如「循环」额外链接
  「捕集」）是设计有意为之；工具只查缺失、不查多余，不会拦也不会删；
- 升级版卡牌/状态对应的悬停目标要是**升级版**（`FromCard<T>(IsUpgraded)` / `FromCard<T>(true)`），
  不能写死未升级版。

---

## 4. 素材 / PCK 流水线

### 4.1 卡图

```text
resources/png/cards/ + resources/png/new-cards/
        └─ prepare_final_cards.py（new-cards 优先）
              └─ resources/png/final-cards/  ← 打包用
                    └─ assets_sync --deploy → 游戏 images/portraits/
```

- 改图流程：放 `new-cards/` → `assets_sync.py -c saria --apply`（重建派生+清单）→ `--deploy`；
- `assets_manifest.json` 记录每张卡来源（new-cards/cards）与哈希；`--source-only` 是打包门禁；
- **废弃素材不删源文件**，只从部署/打包映射排除；游戏目录孤立文件用 `--prune` 清。

### 4.2 PCK

- 只装 `assets/localization/*` + `assets/spine/*`，内路径前缀 **`saria/`**；
- 由 `build_pck.py` 构建到 `mods-src/saria/build/saria.pck`，旁边有 `.inputs.json`（哈希 sidecar）；
- 改本地化/Spine 后**必须重建**；`apply.ps1` / `package.ps1` 会自动判断；
- 图片一律散文件，PCK 里的 `.ctex` 在 mod 环境不可靠（见框架 `pitfalls.md`）。

### 4.3 部署

```powershell
powershell -ExecutionPolicy Bypass -File D:\STS2\tools\apply.ps1 -Character saria
```

= 素材门禁（源→派生，`assets_sync --source-only`）→ 编译 → 按需重建 PCK →（关闭游戏进程）→ 部署 dll/manifest/pck + `assets_sync --deploy` 素材。
**会关掉正在运行的游戏**；启动游戏需要用户明确要求，不要主动 `-Launch`。

---

## 5. 日常命令（saria）

```powershell
cd D:\STS2
$env:PYTHONUTF8='1'
$py = 'D:\STS2\.python312\python.exe'

# 看待办 / 本轮设计表改动
& $py tools\cardspec.py -c saria --pending
& $py tools\cardspec.py -c saria --changed

# 结构校验 + 表↔代码一致性
& $py tools\cardspec.py -c saria
& $py tools\design_check.py -c saria --verbose

# 呈现层 6 项只读检查（换行/高亮/悬停链接/配比表/卡牌排序/power 排序）
& $py tools\preflight.py -c saria
& $py tools\gold_tags.py -c saria --check
& $py tools\hover_tips.py -c saria --check
& $py tools\sort_powers.py -c saria --check

# 补齐高亮/悬停/排序（直接写入，先看预览可加 --dry-run）
& $py tools\gold_tags.py -c saria
& $py tools\hover_tips.py -c saria
& $py tools\sort_powers.py -c saria

# 推进「待修改/待实装 → 已实装」
& $py tools\tag_implemented.py -c saria --dry-run
& $py tools\tag_implemented.py -c saria

# 素材（改图后）
& $py tools\assets_sync.py -c saria --apply
& $py tools\assets_sync.py -c saria --deploy

# 本地化 / 先古对话
& $py tools\import_writing.py -c saria --dry-run
& $py tools\import_writing.py -c saria      # 会重写 ancients.json + ProbeAncientDialogueData.cs

# 状态 ID 表（新增/改名状态后）
& $py tools\power_ids.py -c saria

# 编译 + 部署
powershell -ExecutionPolicy Bypass -File tools\apply.ps1 -Character saria
```

发版（用户点名后）：

```powershell
powershell -ExecutionPolicy Bypass -File D:\STS2\tools\package.ps1 -Character saria
& $py tools\release_check.py -c saria --expect v1.1.7
```

> `release_check` 要求 **tag 指向 HEAD**；tag 要打在最后一个提交（含 chore）之后。
> 推送 / GitHub Release / 创意工坊都等用户点名。

---

## 6. 版本与提交

- 每次任务把 `mod_manifest.json` 的 patch +1（`0.12.3` → `0.12.4`），同一提交里改；
- 提交标题 `vX.Y.Z: 一句话`；纯文档/chore 可以用 `docs:` / `chore:`，但 tag 要跟着移动；
- 发版 zip 名 `dist/saria-<version>.zip`；github Release 附件同名；
- 推送 token 由用户放进 `D:\STS2\.local\repo.json`，用完立即清空并提醒用户撤销。

---

## 7. 当前状态快照（2026-12-16）

> 快照日期 2026-12-13。版本与 tag 随发版变化，以 `mods-src/saria/mod_manifest.json`
> 与 `git describe --tags` 为准；下表只保证「当天看是这样」。

| 项 | 值 |
|---|---|
| saria HEAD | 以 `git log -1 --format=%h` 为准（本节不锁哈希，避免每次提交即过期） |
| tag | `v1.1.7`（指向 HEAD；线上以推送为准） |
| 工作区 | 干净 |
| 版本 | `1.1.7`（`has_pck: true`） |
| 卡/状态/遗物/机制 | 89 / 31 / 8 / 1 |
| 待办 | `cardspec --pending` 为空 |
| `build/probe.pck` | 旧的本地残留（已 gitignore），清理 `build/` 时可删 |

### 已知的收尾/待办

- 出包与推送状态不写进本文：以 `dist/` 与 `git log origin/main..HEAD` 为准（发版流程见 [`release.md`](release.md)）；
- `talulah` 仓库有内容侧未提交改动，与 saria 无关，不要动。

---

## 8. 收尾自检（每个任务）

```powershell
& $py tools\cardspec.py -c saria
& $py tools\design_check.py -c saria
& $py tools\tag_implemented.py -c saria --dry-run
& $py tools\assets_sync.py -c saria --source-only
& $py tools\preflight.py -c saria
```

然后编译/部署（需要时）→ 本地 git 提交 → 汇报版本号 + 提交哈希 + 工作区状态 + 是否已推送。

> 工具问题不要改 `tools/`：写 `D:\STS2\.tmp\toolchain-gaps-saria.md`，按「优先级 / 现象 / 影响 / 建议 / 复现命令 / 期望输出」六栏。
