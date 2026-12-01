# 打包清单（MANIFEST）

生成时间：2026-12-01 22:04:34　Unity 编辑器：2022.3.62f1c1　（文件总数与体积以 SHA256SUMS.txt 为准）

## 入库内容

### Unity 游戏工程（资产完整）

| 工程 | Unity 版本 | 文件数 | 体积 | Assets 文件 | .meta |
| --- | --- | --- | --- | --- | --- |
| `Dog Knight_001` | 2022.3.62f1c1 | 141 | 73.99 MB | 112 | 65 |
| `G-FlabyBirds` | 2022.3.62f1c1 | 394 | 20.16 MB | 364 | 194 |

保留：`Assets/`（含全部 `.meta` GUID）、`Packages/`（manifest + lock）、`ProjectSettings/`、`UserSettings/`、`.vsconfig`。
排除：`Library/`、`Temp/`、`obj/`、`Logs/`、`.vs/`、`*.csproj`、`*.sln` —— 这些由 Unity 首次打开时自动重建，入库只会污染仓库。

### 自写代码软件（便携安装包）

| 软件 | 版本 | 便携目录 | 安装包 | 内容 |
| --- | --- | --- | --- | --- |
| SnipLite | 1.0 | `tools/SnipLite/` | `SnipLite_v1.0_portable.zip` | `app.ico`, `SnipLite.exe`, `sniplite.ini`, `使用说明.md` |
| KeyCastLite | 1.0 | `tools/KeyCastLite/` | `KeyCastLite_v1.0_portable.zip` | `app.ico`, `keycast.ini`, `KeyCastLite.exe`, `使用说明.md` |

### 插件与元数据

- `manifest/unity-plugins.json` — 完整插件数据库（100 条，含 2D/3D/2.5D 归属）
- `manifest/UNITY_PLUGINS.md` — 人读清单（已下载 / 内置 / 官方目录 / 平台模块 / 工程差异）
- `manifest/editor-modules.json` — Unity Hub 模块安装状态
- `manifest/project-dependencies.json`（见 project-dependencies.md）— 两个工程依赖快照
- `SHA256SUMS.txt` — 全量校验和，用于验证上传/下载后无缺漏

## 完整性验证

```bash
# Windows (Git Bash) —— 在仓库根目录执行
python scripts/verify.py
```

校验脚本会逐文件比对 SHA256；任何缺失或改动都会明确列出，确保从 GitHub 拉下来后 Unity 工程「没有缺漏」。
