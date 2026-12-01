# 上传到 GitHub（你来做这一步）

打包已经完成：仓库结构、`.gitignore`、`.gitattributes`、`SHA256SUMS.txt` 全部就绪，
合计约 **96 MB / 500+ 个文件**（准确数量见 `MANIFEST.md` 与 `SHA256SUMS.txt`），
最大单文件 16.02 MB —— 低于 GitHub 单文件 100 MB 上限，
**不需要 Git LFS，直接 push 就行**。

---

## 前置

- 已安装 Git（桌面上的 `Git-2.55.0.3-64-bit.exe` 或任意版本）
- 一个 GitHub 账号；建议建**私有仓库**（游戏资产与自写软件不宜公开）

## 标准流程（Git Bash 里执行）

```bash
# 1. 进入仓库目录（路径含空格和括号，务必加引号）
cd "F:/新建文件夹 (3)/2026-12-01-20-09-35/Unity-GitHub-Bundle"

# 2. 先验证打包完整性
python scripts/verify.py
# 看到「结论: 完整」再继续

# 3. 初始化仓库
git init
git branch -M main

# 4. 检查将要提交的内容（应不含 Library/ Temp/ obj/ Logs/ .vs/）
git status
git add .
git status --short | head -30

# 5. 提交
git commit -m "备份：两个 Unity 游戏工程 + 两个自写软件 + 官方插件清单"

# 6. 关联远端（二选一）
#    6a. 用 GitHub CLI，自动建私有仓库并推送
gh repo create unity-backup --private --source=. --remote=origin --push

#    6b. 或先在 GitHub 网页上新建空仓库，再手动关联
git remote add origin https://github.com/<你的账号>/unity-backup.git
git push -u origin main
```

> 若用 HTTPS 遇到认证问题，用 `gh auth login` 或配置 Personal Access Token；
> 也可以改用 SSH：`git@github.com:<账号>/unity-backup.git`。

## 上传后验证「没有缺漏」

换一台机器（或另一个目录）克隆下来，跑校验：

```bash
git clone https://github.com/<你的账号>/unity-backup.git
cd unity-backup
python scripts/verify.py
```

看到 `缺失 0 / 内容不符 0`，且「通过」数等于校验文件总数，即说明资产完整，可以直接用 Unity Hub 打开工程。

## 可选：以后仓库变大再启用 Git LFS

目前用不上。若日后加入大量贴图 / 音频 / 视频导致仓库超过 1 GB，再执行：

```bash
git lfs install
git lfs track "*.png" "*.psd" "*.fbx" "*.wav" "*.mp3" "*.mp4" "*.unitypackage" "*.zip"
git add .gitattributes
git commit -m "启用 Git LFS"
git push
```

`.gitattributes` 里已经写好了文本 / 二进制的归并规则，启用 LFS 时只需把对应行改成
`*.png filter=lfs diff=lfs merge=lfs -text` 之类即可。

## 注意事项

| 事项 | 说明 |
| --- | --- |
| 路径含空格 / 中文 | 所有命令里的路径都要加引号；`git add .` 在仓库目录内执行不受影响 |
| `.meta` 必须入库 | `.gitignore` 不会排除 `.meta`；它们保存 Unity 的 GUID，丢了资源引用全断 |
| `Library/` 不入库 | 本机 458 MB + 2.0 GB 缓存已排除，Unity 首次打开会自动重建 |
| `*.exe` / `*.zip` 要入库 | 两个自写软件的便携安装包必须上传，`.gitignore` 已放行 |
| 私密信息 | `tools/*/sniplite.ini`、`keycast.ini` 若含个人路径或快捷键，上传前可自行检查 |
| 大文件 | 单文件上限 100 MB；目前最大 16.02 MB（四张 PBR 贴图），安全 |

## 后续更新

改动工程后，重新打包并推送：

```bash
cd "F:/新建文件夹 (3)/2026-12-01-20-09-35/Unity-GitHub-Bundle"
python scripts/pack.py      # 重新采集 + 刷新 SHA256SUMS
git add . && git commit -m "更新工程" && git push
```
