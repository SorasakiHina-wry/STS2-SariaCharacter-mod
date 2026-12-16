# 塞雷娅（Saria Character）— 《杀戮尖塔 2》自定义角色 Mod

一个**原创机制 + 原创卡池**的《杀戮尖塔 2》角色 Mod：新角色「塞雷娅」、一套以**钙铠**为核心的
89 张卡牌、8 件遗物、31 个自定义状态，以及自制卡图、状态图标、能量球、先古之民对话与 Spine 立绘。

> ⚠️ **非官方同人作品**。与 Mega Crit、鹰角网络均无关联。
> 角色形象源自《明日方舟》的「塞雷娅」，仅作个人练习与非商业同人用途。
> 大部分代码与工程工作由 DeepSeek Harness:DeepSeek-V4.1-Flash 完成。

> 🧰 构建、打包、设计表校验等**共享工具与通用文档**在独立仓库：
> [https://github.com/SorasakiHina-wry/STS2-Modding-Tools](https://github.com/SorasakiHina-wry/STS2-Modding-Tools)

---

当前版本：**1.1.2**（版本号在 `mods-src/saria/mod_manifest.json`）。

## 现在有什么

| 内容 | 数量 / 说明 |
|---|---|
| 角色 | 塞雷娅（Mod ID `saria`，角色 ID `SARIA-SARIA`），HP 75，起手遗物「钙质技艺」 |
| 卡牌 | **89 张**（含基础牌、普通/罕见/稀有、先古牌、无色 token） |
| 遗物 | **8 件**：初始 1、普通 1、罕见 2、稀有 2、商店 1、先古 1 |
| 状态（power） | **31 个**，核心机制 **钙铠**：回合开始转化格挡、可被卡牌消耗以换取效果 |
| 先古对话 | 9 位先古、54 行对话 |
| 战斗立绘 | 自制 Spine（待机/受击/攻击/能力/死亡） |
| 选人界面 | 背景大图、选择栏头像、顶栏头像、选中音效 |
| 卡图 | **89 张**自制卡图（含 2 张先古竖幅），牌库/检视大图均已替换 |
| 图标 | **31 个**状态图标 + 能量图标（卡面/提示/正文内联） |
| 能量球 | 自制 5 层图层，粒子染色 `#f5f98e` |

**美术已全部换成自制资源**：卡图 89、状态图标 31、能量球 + 能量图标、获得能量特效、
地图标记、猜拳手部、转场遮罩、选人三图、遗物图标（8 大 + 8 小 + 8 剪影）、Spine、选中音效。

---

## 许可证

代码以 [MIT](LICENSE) 许可发布。仓库只包含**自制**的卡图压缩版与状态图标；其余美术/Spine 源文件仍不入库（见下方版权声明）。

## 目录结构

```
.
├─ mods-src/saria/            ★ Mod 源码与设计表
│  ├─ src/                     C# 源码（Cards / Powers / Relics / Patches / Characters）
│  ├─ assets/                  PCK 源：spine 与本地化 JSON
│  ├─ design/                  ★ 设计表（卡牌/状态/遗物/文案），开发以此为准
│  ├─ mod_manifest.json        Mod 清单（id=saria，依赖 BaseLib）
│  └─ README.md                开发细节：踩过的坑、必须满足的约束
├─ docs/                       本角色专属文档（补丁、改数值、发版、美术索引）
├─ resources/                  美术与 Spine 源文件（只入库自制派生素材；原图/PSD/Spine 仅本地）
└─ .gitignore

> 通用协作/格式/踩坑文档在仓库外的 `../docs/`（不随本仓库发布）。
```

`design/` 是整套内容的**唯一事实来源**：卡牌数值、文案、稀有度、状态效果都先在表里写，
再由代码实现，`..\\..\\..\\tools\\cardspec.py -c saria` 负责交叉校验。

---

## 构建 / 安装 / 打包

环境要求：**.NET 9 SDK**、游戏 **最低 0.111.0**（实测 0.113.x）、Steam 工坊订阅 **BaseLib ≥ 3.4.5**（必需依赖）。

```powershell
# 编译
cd mods-src\saria
dotnet build -c Release

# 部署到本机游戏（会先关掉游戏进程）
powershell -ExecutionPolicy Bypass -File ..\..\..\tools\apply.ps1 -Character saria

# 打包给测试者：产出 dist\saria\ 与 dist\saria-<version>.zip
powershell -ExecutionPolicy Bypass -File ..\..\..\tools\package.ps1 -Character saria
```

**测试者安装**：解压 zip，把其中的 `saria` 文件夹整体放进 `<游戏目录>\mods\`，
确认已订阅 BaseLib，启动游戏后在角色选择界面选「塞雷娅」。

> 发版（版本号、打包、推送、Release）见 [docs/release.md](docs/release.md)。
> 已完成的素材在哪个目录、怎么命名、打包去哪见 [docs/art-assets.md](docs/art-assets.md)。
> 所有 Harmony 补丁的目标与调试方法见 [docs/patches.md](docs/patches.md)。
> 改数值/改牌效的操作流程见 [docs/card-code-guide.md](docs/card-code-guide.md)、[docs/how-to-adjust.md](docs/how-to-adjust.md)。
> 踩过的坑与开发小贴士（标签、内联、虚拟路径、工坊等）见 [`../docs/pitfalls.md`](../docs/pitfalls.md)。
>
> 注意：`saria.pck` 只装 Spine 与本地化 JSON；图片走散文件（`images/`），
> 详见 `mods-src/saria/README.md` 的「已知的坑」。

---

## 开发工作流

内容以设计表驱动，状态标记写在每条条目的 `备注` 里：

| 标记 | 含义 |
|---|---|
| `待实装` | 写代码 |
| `待修改` | 按备注改 |
| `待删除` | 删代码并删掉表里这一条 |
| `已实装` | 不再改动 |

日常检查：`python ..\\..\\..\\tools\\cardspec.py -c saria --changed` / `--pending`；
全量校验：`python ..\\..\\..\\tools\\cardspec.py -c saria`；
呈现层检查：`python ..\\..\\..\\tools\\preflight.py -c saria`（换行/高亮词条/悬停链接/配比表/卡牌排序/power 排序 6 项）。
协作细节见 [`../docs/agent-workflow.md`](../docs/agent-workflow.md)。

---

## 版权与分发声明

- 本仓库**只托管自制资源**：`resources/` 整体被 `.gitignore` 排除，只保留压缩卡图、状态图标、猜拳手部、能量球、特效、遗物派生图、`png/sundry/`（角色图与转场）这些例外；原图、PSD、Spine 源、参考图仅在本地；
  `mods-src/saria/assets/` 仅含 Spine 骨骼与本地化 JSON（本地构建用）
  部分取自游戏或为同人创作，**仅供本地构建使用，请勿二次分发**。
- 正式发行包（Release 附件 `saria-<version>.zip`）里含立绘与 Spine，属于同人再分发，请勿转售；
  本地若要自己打完整包，需要自备 `resources/` 目录（见 [`docs/release.md`](docs/release.md)）。
- 代码部分可自由参考，但不附带任何担保。
