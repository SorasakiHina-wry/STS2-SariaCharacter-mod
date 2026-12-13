# 发版流程（维护者）

面向仓库维护者：**改完内容 → 打包 → 推送 → 发 Release** 的固定步骤。
其他文档：[README](../README.md)（项目总览）、[`agent-workflow.md`](../../docs/agent-workflow.md)（协作约定）、
[`../mods-src/saria/README.md`](../mods-src/saria/README.md)（实现细节与踩坑记录）、
[`onboarding-saria.md`](onboarding-saria.md)（日常开发入口）。

---

## 0. 仓库里有什么、没有什么

| 入库 | 不入库（`.gitignore`） |
|---|---|
| `mods-src/saria/`：C# 源码、设计表、`mod_manifest.json` | `resources/`：立绘与 Spine **源文件**（版权素材，仅本地构建用） |
| | `build/`：PCK 与 `.inputs.json`（构建产物，已 gitignore） |
| `docs/`、根 `README.md`、`LICENSE` | `dist/`：打包产物 |
| | `vendor/`、`.cache/`、`.tools/`、`.nuget/`、`GDRE_tools*/` 等工具链目录 |

> 因为 `resources/` 不入库，**别人克隆后能编译出 `saria.dll`，但打不出带立绘的完整 zip**。
> 这是有意的：发行包里包含同人美术，但源文件不进公开仓库。

---

## 1. 改版本号

`mods-src/saria/mod_manifest.json`：

```json
"version": "X.Y.Z"     ← 改成新版本，游戏内与 Release 标题都用它
```

命名习惯：`v` + 语义化版本。**每次任务把最后一位 +1**（`0.10.1` → `0.10.2`）；
只有明确要求升大版本时才动前两位（`0.10.x` → `0.11.0`）。

---

## 2. 打包

```powershell
cd D:\STS2
powershell -ExecutionPolicy Bypass -File tools\package.ps1 -Character saria
```

产出：

```
dist\saria\                 ← 解压后直接放进 <游戏>\mods\ 的文件夹
dist\saria-<version>.zip    ← Release 上传用
```

脚本会：素材门禁（`assets_sync --source-only`）→ 编译 Release → 按内容哈希检查/重建 PCK
→ 组 staging → 出 zip → 校验 zip 内 PCK 哈希与 `build/saria.pck` 一致。
PCK 由 `tools/build_pck.py -c saria` 生成（输出 `mods-src/saria/build/saria.pck`，前缀 `saria/`）；
`apply.ps1` / `package.ps1` 会自动判断是否需要重建。

### 打包前自检（推荐）

```powershell
cd mods-src\saria
$env:PYTHONUTF8='1'
D:\STS2\.python312\python.exe ..\..\..\tools\cardspec.py -c saria            # 全量校验，必须「校验通过 ✅」
D:\STS2\.python312\python.exe ..\..\..\tools\cardspec.py -c saria --pending  # 应显示「没有待处理的条目」
```

---

## 3. 推送

```powershell
cd D:\STS2\saria
git add -A
git commit -m "vX.Y.Z: <一句话说明>"
git tag -f -a vX.Y.Z -m 'vX.Y.Z'      # annotated tag 必须指向 HEAD
git push origin main
git push origin vX.Y.Z
```

> 联网（push / GitHub API）前先按 [`agent-workflow.md`](../../docs/agent-workflow.md) §12 设代理，
> 端口以工作区 `.dsh/proxy.json` 为准（当前 `127.0.0.1:6696`）。

首次配置（本机已配好，换机器时才需要）：

```powershell
git remote add origin https://github.com/SorasakiHina-wry/STS2-SariaCharacter-mod.git
git branch -M main
```

### 临时令牌：`.local/repo.json`

`.dsh/` 只管 DSH 自己的东西（MCP、代理）；**令牌这类运维数据放在 `.local/`**，同样已被 `.gitignore` 排除：

```json
{
  "token_name": "dsh-push-temp",
  "token": null
}
```

- 仓库地址不用写：git remote 就是 `origin`（URL 里不带凭据，已验证）；
- 需要推送时，你把 fine-grained PAT 写进 `token`（只授权本仓库，Contents: Read and write，7 天有效），然后告诉 agent「token 已写入」；
- agent 推送 / 发 Release 完，立刻把 `token` 改回 `null`；
- 你再顺手到 GitHub 撤销该令牌。

> 不需要额外的推送脚本：读一个 JSON 加一条 `git push origin main` 就是全部；包一层脚本反而让令牌多经过参数与日志。
> 别 `git add -f .local/`，这个目录只在本机存在。

### 用令牌推送（一次性的做法）

不要把令牌写进 `.git/config`。用带凭据的 URL 推一次即可：

```powershell
git push "https://x-access-token:<TOKEN>@github.com/SorasakiHina-wry/STS2-SariaCharacter-mod.git" main
```

推完**立即去 https://github.com/settings/personal-access-tokens 撤销令牌**。

令牌权限（Fine-grained PAT，只授权本仓库）：**Contents: Read and write** + **Metadata: Read**，
有效期选最短（7 天）。

---

## 4. 发 Release

### 方式 A：网页（推荐，最省事）

1. 仓库 → **Releases** → **Draft a new release**
2. **Choose a tag** 输入 `vX.Y.Z` → Create new tag on publish（目标分支 `main`）
3. **Release title**：`vX.Y.Z — Saria Character (塞雷娅)`
4. 描述：贴下面的模板
5. **Attach binaries**：上传 `dist\saria-X.Y.Z.zip`
6. Publish release

GitHub 会自动附带 **Source code (zip / tar.gz)**，不用手动传。

### 方式 B：命令行（有令牌时）

```powershell
$token = '<TOKEN>'
$h = @{ Authorization = "Bearer $token"; Accept = 'application/vnd.github+json'; 'User-Agent' = 'dsh-agent' }
# 1) 建 release
$body = @{ tag_name='vX.Y.Z'; target_commitish='main'; name='vX.Y.Z — Saria Character (塞雷娅)'; body='见模板'; draft=$false; prerelease=$false } | ConvertTo-Json
$rel = Invoke-RestMethod -Method Post -Uri 'https://api.github.com/repos/SorasakiHina-wry/STS2-SariaCharacter-mod/releases' -Headers $h -Body ([Text.Encoding]::UTF8.GetBytes($body)) -ContentType 'application/json; charset=utf-8'
# 2) 传附件
$zip = [IO.File]::ReadAllBytes('D:\STS2\dist\saria-X.Y.Z.zip')
Invoke-RestMethod -Method Post -Uri "$($rel.upload_url -replace '\{\?name,label\}','')?name=saria-X.Y.Z.zip" -Headers $h -Body $zip -ContentType 'application/zip'
```

### Release 描述模板

```markdown
<一句话概述本次改动>

- 新增 / 调整内容 1
- 新增 / 调整内容 2

**安装**
1. 订阅 Steam 工坊的 BaseLib（必需依赖）
2. 解压 `saria-<version>.zip`，把里面的 `saria` 文件夹整体放进 `<游戏目录>\mods\`
3. 启动游戏，角色选择界面最右侧多出的「塞雷娅」即为本 mod

游戏版本：v0.115.x（最低 0.111.0）
```

---

## 5. 发版后检查

- [ ] Release 页面能下到 zip，大小合理（约 11.8 MB）
- [ ] 解压后是 `saria\` 目录，内含 `saria.dll`、`saria.pck`、`mod_manifest.json`、`images\`、`spine\`
- [ ] 把该目录放进 `mods\` 启动游戏：日志里出现
      `Loading assembly DLL ...\mods\saria\saria.dll` 与 `[saria] harmony patches: N applied`
      （N 随补丁数变化，见 [`patches.md`](patches.md)）
- [ ] 角色选择界面能看到并用「塞雷娅」开一局
- [ ] 撤销临时令牌

---

## 5.5 工坊 content（本地同步，**上传必须点名**）

`dist/workshop/saria/content/` 是工坊条目实际会上传的目录，`package.ps1` **不会**自动刷新它。
发版前后各跑一次：

```powershell
python tools\sync_workshop.py -c saria --content      # 把 dist\saria\ 同步进工坊 content/
python tools\release_check.py -c saria --expect vX.Y.Z # 这项警告应消失
```

- 只同步本地产物；**上传 / 改 visibility / 改线上文案必须等用户明确指令**（见 `agent-workflow.md` §14）；
- 工坊条目的封面、预览图与多语言文案在 `dist/workshop/saria/steam/`，由
  `python tools\sync_workshop.py -c saria`（不带 `--content`）从 `steam/<lang>/` 重建 `workshop.json`。

---

## 6. 版本与内容速查

| 项目 | 值 |
|---|---|
| Mod ID | `saria` |
| 角色 entry | `SARIA-SARIA` |
| 游戏内 DLL / PCK | `saria.dll` / `saria.pck` |
| PCK 内路径前缀 | `saria/`（`res://saria/localization/...`） |
| 模型 ID 前缀 | 取自**根命名空间** `Saria` → `SARIA-`（见 `mods-src/saria/README.md` 已知的坑） |
| 依赖 | BaseLib ≥ 3.4.5（Steam 工坊） |
| 最低游戏版本 | 0.111.0（实测 0.113.x） |
