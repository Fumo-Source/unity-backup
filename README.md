# Unity 工程与工具 · GitHub 云端备份仓库

把两个 Unity 游戏工程、两个自写代码的桌面软件、以及本机 Unity 官方插件清单，
整理成**可以直接 `git push` 到 GitHub** 的仓库结构。上传动作由你完成，见
[`docs/GITHUB_UPLOAD.md`](docs/GITHUB_UPLOAD.md)。

生成时间：2026-12-01　Unity 编辑器版本：`2022.3.62f1c1`

---

## 一、里面有什么

| 类别 | 内容 | 体积 | 说明 |
| --- | --- | --- | --- |
| 游戏工程 1 | `projects/Dog Knight_001/` | 73.99 MB | 动作游戏，141 个文件，Assets 112 文件（含 65 个 `.meta`） |
| 游戏工程 2 | `projects/G-FlabyBirds/` | 20.16 MB | 2D 像素游戏，394 个文件，Assets 364 文件（含 194 个 `.meta`） |
| 自写软件 1 | `tools/SnipLite_v1.0_portable.zip` | 0.06 MB | 截图工具，免安装便携包 |
| 自写软件 2 | `tools/KeyCastLite_v1.0_portable.zip` | 0.05 MB | 按键显示工具，免安装便携包 |
| 插件清单 | `manifest/UNITY_PLUGINS.md` | — | 已下载 / 内置 / 官方目录 / 平台模块，含 2D·3D·2.5D 归属 |
| 插件数据库 | `manifest/unity-plugins.json` | — | 100 条结构化记录，供管理软件读取 |
| 校验和 | `SHA256SUMS.txt` | — | 全量文件逐条校验，保证「无缺漏」 |

合计约 **96 MB / 500+ 个文件**（准确数量见 `MANIFEST.md` 与 `SHA256SUMS.txt`），
最大单文件 16 MB（低于 GitHub 100 MB 上限）。

## 二、为什么这样打包就能「没有缺漏」

Unity 工程只需要四样东西就能 100% 还原，其余全部可由编辑器重新生成：

```
Assets/            ← 全部游戏资产 + .meta（GUID，决定引用关系，绝不能丢）
Packages/          ← manifest.json + packages-lock.json（插件版本锁定）
ProjectSettings/   ← 版本、输入、层、标签、物理、画质等全部设置
UserSettings/      ← 编辑器窗口布局（可选，体积很小）
```

因此本仓库**排除**了 `Library/`(458 MB + 2.0 GB)、`Temp/`、`obj/`、`Logs/`、`.vs/`、
`*.csproj`、`*.sln`。这些是本机缓存或自动生成物，入库只会让仓库膨胀、产生无意义冲突。
首次用 Unity Hub 打开工程时，Library 会自动重建，`Packages/manifest.json` 会按锁定的
版本自动还原插件 —— 这正是「下载下来就能继续开发」的关键。

> 资产已按要求**完整打进文件里**：美术贴图、模型、字体、Shader、场景、动画、脚本、
> 预制体、`.meta` 全部在内，未做任何裁剪。

## 三、目录结构

```
Unity-GitHub-Bundle/
├── .gitignore                 # Unity 官方风格忽略规则
├── .gitattributes             # 文本/二进制归并规则（默认不启用 LFS）
├── README.md                  # 本文件
├── MANIFEST.md                # 打包清单与完整性说明（自动生成）
├── SHA256SUMS.txt             # 全量校验和（自动生成）
├── projects/
│   ├── Dog Knight_001/        # Assets / Packages / ProjectSettings / UserSettings
│   └── G-FlabyBirds/
├── tools/
│   ├── SnipLite_v1.0_portable.zip      # 安装包
│   ├── KeyCastLite_v1.0_portable.zip
│   ├── SnipLite/                       # 解压后的便携目录
│   └── KeyCastLite/
├── manifest/
│   ├── UNITY_PLUGINS.md               # 人读插件清单
│   ├── unity-plugins.json             # 完整插件数据库
│   ├── editor-modules.json            # Unity Hub 模块安装状态
│   └── project-dependencies.md        # 两个工程依赖快照
├── scripts/
│   ├── pack.py                        # 一键重新打包（可重复运行）
│   └── verify.py                      # 校验完整性
└── docs/
    ├── GITHUB_UPLOAD.md               # 上传步骤
    └── RESTORE.md                     # 网吧 / 新机器恢复步骤
```

## 四、快速开始

```bash
# 1. 校验打包完整性（本地）
python scripts/verify.py

# 2. 初始化并推送到 GitHub（详见 docs/GITHUB_UPLOAD.md）
git init
git add .
git commit -m "Unity 工程 + 工具 + 插件清单备份"
git remote add origin https://github.com/<你的账号>/<仓库名>.git
git push -u origin main
```

## 五、两个自写软件

| 软件 | 原始位置 | 快捷方式 | 便携包内容 |
| --- | --- | --- | --- |
| SnipLite 截图 | `F:\Tools\SnipLite\` | `SnipLite 截图.lnk` | `SnipLite.exe`、`app.ico`、`sniplite.ini`、`使用说明.md` |
| KeyCastLite 按键显示 | `F:\Tools\KeyCastLite\` | `KeyCastLite 按键显示.lnk` | `KeyCastLite.exe`、`app.ico`、`keycast.ini`、`使用说明.md` |

两者均为**免安装绿色软件**：解压 zip 后直接运行 exe 即可。
运行日志 `*.log` 已从安装包中剔除（属于本机临时数据）。

## 六、配套软件

同目录下的 `../UnityPluginManager/` 是本次一并开发的**外设 Unity 插件管理软件**，
独立于 Unity 运行，读取 `manifest/unity-plugins.json` 作为插件库，用于在网吧环境里
快速恢复插件搭配。详见其 README。

## 七、重新打包

在任何一台机器上，把源路径指向新位置即可重建本仓库：

```bash
set UNITY_PROJECTS_DIR=D:\MyUnityProjects
set TOOLS_DIR=D:\MyTools
python scripts/pack.py
```

脚本会自动重扫插件缓存、重新生成清单与校验和。
