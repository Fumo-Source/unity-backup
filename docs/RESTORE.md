# 网吧 / 新机器恢复手册

> 场景：每次下机环境被还原，需要重新装 Unity、重新配插件、重新找工具。
> 这份手册把整个过程压缩成固定几步，配合 `../UnityPluginManager/` 使用。

---

## 总流程

```
GitHub 克隆仓库 ──→ 装 Unity 2022.3.62f1c1 ──→ 打开两个工程（自动重建）
       │                                              │
       ├──→ 解压两个便携软件，直接运行                  └──→ 管理软件弹出个性搭配 → 一键安装
       └──→ 校验 SHA256，确认无缺漏
```

---

## 第 1 步 · 取回文件

```bash
git clone https://github.com/<你的账号>/unity-backup.git
cd unity-backup
python scripts/verify.py
```

看到「结论: 完整」再继续。校验不通过就重新克隆，别硬开 Unity。

> 如果网吧机器上没有 Python，跳过校验，直接看文件数是否约为 551 个即可。

## 第 2 步 · 安装 Unity

Unity Hub 里安装 **2022.3.62f1c1**（两个工程的 `ProjectSettings/ProjectVersion.txt`
都锁定在这个版本，装错版本会触发工程升级、可能改动资产）。

需要平台构建支持时，对照 `manifest/editor-modules.json` 里 `selected: true` 的
16 个模块勾选（Android / iOS / WebGL / Linux / 文档等）。

## 第 3 步 · 打开工程

Unity Hub → **Add project from disk** → 分别选择：

- `projects/Dog Knight_001`
- `projects/G-FlabyBirds`

首次打开会：

1. 自动重建 `Library/`（这一步较慢，属正常现象）
2. 按 `Packages/manifest.json` + `packages-lock.json` 还原锁定版本的插件
3. 按 `Assets/*.meta` 里的 GUID 恢复全部资源引用

**不需要**手动搬 `Library`，也**不需要**重新导入资产。

## 第 4 步 · 两个自写软件

```
tools/SnipLite_v1.0_portable.zip      → 解压 → 双击 SnipLite.exe
tools/KeyCastLite_v1.0_portable.zip   → 解压 → 双击 KeyCastLite.exe
```

绿色免安装，配置写在同目录的 `*.ini`。想保留个人设置，把 ini 一起放进网盘同步即可。

## 第 5 步 · 插件搭配（配合管理软件）

打开 `../UnityPluginManager/UnityPluginManager.html`（或运行 `启动.bat` 启动带接口的完整模式）：

1. **导入快照**：把上次下机前导出的 `unity-plugin-manager-snapshot.json`
   （建议存在网盘/U盘）拖进软件，个性组合包、插件记忆、报错记录全部恢复。
2. 进入 Unity 后软件会**弹出固定个性搭配**供选择（2D / 3D / 2.5D）。
3. 选中后点**一键安装**，软件会把该组合包内已加入的插件写入工程
   `Packages/manifest.json`（或直连本地接口完成），Unity 随即加载。
4. 收工前点**导出快照**，覆盖回网盘 —— 下次上机就有完整状态。

> 离线/无网时：对照 `manifest/UNITY_PLUGINS.md` 中「已下载缓存」一节的版本号，
> 把对应包放进 Unity 的全局包缓存目录即可被识别，无需联网重新拉取。

## 第 6 步 · 收工 checklist

- [ ] 工程改动已 `git commit && git push`
- [ ] 管理软件已**导出快照**到网盘/U盘
- [ ] 本次新装插件已被「关闭时自动推荐」归入对应 2D/3D/2.5D 个性包
- [ ] 报错层里的问题已保存，方便后续改代码

---

## 常见坑

| 坑 | 说明 |
| --- | --- |
| 版本号不一致 | 一定装 `2022.3.62f1c1`；其它版本会升级工程 |
| `.meta` 丢失 | 资源引用会全断（粉色 Missing）。本仓库已完整保留，别手动删 `.meta` |
| 中文/空格路径 | `Dog Knight_001` 含空格，Unity Hub 选目录时正常；命令行操作记得加引号 |
| Library 别入库 | 本机生成的 2.4 GB Library 不上传，重建即可 |
| 插件版本漂移 | 用 `packages-lock.json` 锁定；管理软件的一键安装也按锁定版本写入 |
