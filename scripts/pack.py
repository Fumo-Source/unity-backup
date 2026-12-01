#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""
Unity 工程 / 自写工具 → GitHub-ready 仓库 打包器

作用：
  1. 复制两个 Unity 游戏工程的「不可再生成」部分（Assets / Packages / ProjectSettings / UserSettings / .vsconfig）
     —— 资产（含 .meta GUID）完整保留，Library / Temp / obj / Logs / .vs / *.csproj 全部排除。
  2. 提取两个自写代码软件的便携安装包（目录 + zip）。
  3. 扫描本机真实数据，整理 Unity 官方插件清单（已下载缓存 / 编辑器内置 / 工程依赖 / 平台模块），
     并标注 2D / 3D / 2.5D / 通用 归属。
  4. 生成 SHA256SUMS.txt 与 MANIFEST.md，用于验证「没有缺漏」。

可重复运行：在任意一台机器上，用环境变量指向新的源路径即可重新打包。
  UNITY_PROJECTS_DIR   默认 F:\\feiniao_Unity files
  TOOLS_DIR            默认 F:\\Tools
  UNITY_CACHE_DIR      默认 %LOCALAPPDATA%\\Unity\\cache\\packages\\packages.unity.cn
  UNITY_MODULES_JSON   默认 D:\\Unity\\2022.3.62f1c1\\modules.json

用法：
  python scripts/pack.py
"""

import os
import re
import sys
import json
import shutil
import hashlib
import zipfile
from pathlib import Path
from datetime import datetime

if hasattr(sys.stdout, "reconfigure"):
    sys.stdout.reconfigure(encoding="utf-8")

ROOT = Path(__file__).resolve().parents[1]          # Unity-GitHub-Bundle/
APPDATA = Path(os.environ.get("LOCALAPPDATA", Path.home() / "AppData" / "Local"))

PROJECTS_SRC = Path(os.environ.get("UNITY_PROJECTS_DIR", r"F:\feiniao_Unity files"))
TOOLS_SRC = Path(os.environ.get("TOOLS_DIR", r"F:\Tools"))
UNITY_CACHE = Path(os.environ.get(
    "UNITY_CACHE_DIR", str(APPDATA / "Unity" / "cache" / "packages" / "packages.unity.cn")))
MODULES_JSON = Path(os.environ.get(
    "UNITY_MODULES_JSON", r"D:\Unity\2022.3.62f1c1\modules.json"))

PROJECTS = ["Dog Knight_001", "G-FlabyBirds"]
TOOLS = [("SnipLite", "1.0"), ("KeyCastLite", "1.0")]
EDITOR_VERSION = "2022.3.62f1c1"

# Unity 工程：只保留这些目录/文件即可 100% 还原（Library 会由编辑器重建）
KEEP_DIRS = ("Assets", "Packages", "ProjectSettings", "UserSettings")
KEEP_FILES = (".vsconfig",)
# 明确排除的可再生成 / 本机缓存目录
EXCLUDE_DIRS = {"Library", "Temp", "obj", "Logs", ".vs", ".git", "Build", "Builds", "MemoryCaptures"}
EXCLUDE_FILES = re.compile(r"^(.+\.csproj|.+\.sln|.+\.suo|.+\.user|.*\.tmp|.*\.log)$", re.I)

# ---------------------------------------------------------------- 插件分类知识库
# primary: 2D / 3D / 2.5D / 通用     tags: 可多归属
META = {
    "com.unity.2d.animation":        ("2D 骨骼动画",        "2D",   ["2D"],            "Sprite 骨骼绑定与蒙皮动画"),
    "com.unity.2d.aseprite":         ("Aseprite 导入器",    "2D",   ["2D"],            "导入 Aseprite 像素动画工程"),
    "com.unity.2d.common":           ("2D 通用运行时",      "2D",   ["2D"],            "2D 工具集共享运行时"),
    "com.unity.2d.path":             ("2D 路径编辑",        "2D",   ["2D"],            "Spline 路径编辑基础"),
    "com.unity.2d.pixel-perfect":    ("像素完美相机",       "2D",   ["2D", "2.5D"],     "像素对齐渲染，避免抖动"),
    "com.unity.2d.psdimporter":      ("PSD 导入器",         "2D",   ["2D"],            "Photoshop 分层文件导入"),
    "com.unity.2d.sprite":           ("2D Sprite",          "2D",   ["2D"],            "编辑器内置 Sprite 支持"),
    "com.unity.2d.spriteshape":      ("2D 精灵形变",        "2D",   ["2D", "2.5D"],     "沿路径生成可变形状地形/精灵"),
    "com.unity.2d.tilemap":          ("2D Tilemap",         "2D",   ["2D"],            "编辑器内置瓦片地图"),
    "com.unity.2d.tilemap.extras":   ("Tilemap 扩展",       "2D",   ["2D"],            "规则瓦片、随机瓦片等扩展"),
    "com.unity.feature.2d":          ("2D 功能特性集",      "2D",   ["2D"],            "2D 模板一键依赖集合"),
    "com.unity.ugui":                ("Unity UI (uGUI)",    "通用", ["2D", "3D", "2.5D"], "传统 Canvas UI 系统"),
    "com.unity.textmeshpro":         ("TextMeshPro",        "通用", ["2D", "3D", "2.5D"], "高质量文本渲染"),
    "com.unity.timeline":            ("Timeline",           "2.5D", ["2D", "3D", "2.5D"], "过场动画 / 序列编排"),
    "com.unity.visualscripting":     ("Visual Scripting",   "通用", ["2D", "3D"],      "可视化脚本"),
    "com.unity.cinemachine":         ("Cinemachine",        "2.5D", ["2D", "3D", "2.5D"], "智能相机系统（官方目录，本机未缓存）"),
    "com.unity.render-pipelines.universal": ("URP 通用渲染管线", "2.5D", ["2D", "3D", "2.5D"], "支持 2D 光照与 3D 渲染的通用管线（官方目录）"),
    "com.unity.render-pipelines.high-definition": ("HDRP 高清管线", "3D", ["3D"], "高保真 3D 渲染管线（官方目录）"),
    "com.unity.shadergraph":         ("Shader Graph",       "2.5D", ["2D", "3D", "2.5D"], "可视化着色器编辑（官方目录）"),
    "com.unity.inputsystem":         ("Input System",       "通用", ["2D", "3D", "2.5D"], "新版输入系统（官方目录）"),
    "com.unity.addressables":        ("Addressables",       "通用", ["2D", "3D", "2.5D"], "资产寻址与热更新（官方目录）"),
    "com.unity.localization":        ("Localization",       "通用", ["2D", "3D", "2.5D"], "多语言本地化（官方目录）"),
    "com.unity.animation-rigging":   ("Animation Rigging",  "3D",   ["3D"],            "运行时骨骼约束（官方目录）"),
    "com.unity.probuilder":          ("ProBuilder",         "3D",   ["3D"],            "编辑器内建模（官方目录）"),
    "com.unity.terrain-tools":       ("Terrain Tools",      "3D",   ["3D"],            "地形雕刻工具（官方目录）"),
    "com.unity.netcode.gameobjects": ("Netcode for GameObjects", "通用", ["2D", "3D"], "多人联网（官方目录）"),
    "com.unity.multiplayer.center":  ("Multiplayer Center", "通用", ["2D", "3D"],     "多人开发导航（官方目录）"),
    "com.unity.recorder":            ("Recorder",           "通用", ["2D", "3D"],     "录屏 / 序列帧导出（官方目录）"),
    "com.unity.ai.navigation":       ("AI Navigation",      "3D",   ["3D", "2.5D"],   "NavMesh 寻路"),
    "com.unity.xr.legacyinputhelpers": ("XR 旧输入兼容",    "3D",   ["3D"],            "XR 输入兼容层"),
    "com.unity.xr.management":       ("XR Management",      "3D",   ["3D"],            "XR 插件管理（官方目录）"),
    "com.unity.burst":               ("Burst 编译器",       "3D",   ["3D", "通用"],    "高性能 C# 编译"),
    "com.unity.collections":         ("Collections",        "3D",   ["3D", "通用"],    "非托管集合类型"),
    "com.unity.mathematics":         ("Mathematics",        "3D",   ["3D", "通用"],    "SIMD 数学库"),
    "com.unity.analytics":           ("Legacy Analytics",   "通用", ["通用"],          "旧版数据分析"),
    "com.unity.services.analytics":  ("Unity Analytics",    "通用", ["通用"],          "新版数据分析服务"),
    "com.unity.services.core":       ("Services Core",      "通用", ["通用"],          "Unity 服务基础"),
    "com.unity.ads":                 ("Unity Ads",          "通用", ["通用"],          "广告变现"),
    "com.unity.purchasing":          ("In-App Purchasing",  "通用", ["通用"],          "应用内购买"),
    "com.unity.collab-proxy":        ("Version Control",    "通用", ["通用"],          "Plastic SCM / 版本控制"),
    "com.unity.ide.rider":           ("Rider 集成",         "通用", ["通用"],          "JetBrains Rider 编辑器集成"),
    "com.unity.ide.visualstudio":    ("Visual Studio 集成", "通用", ["通用"],          "VS 编辑器集成"),
    "com.unity.ide.vscode":          ("VS Code 集成",       "通用", ["通用"],          "VS Code 编辑器集成"),
    "com.unity.test-framework":      ("Test Framework",     "通用", ["通用"],          "单元测试框架"),
    "com.unity.testtools.codecoverage": ("Code Coverage",   "通用", ["通用"],          "代码覆盖率"),
    "com.unity.ext.nunit":           ("NUnit",              "通用", ["通用"],          "测试断言库"),
    "com.unity.editorcoroutines":    ("Editor Coroutines",  "通用", ["通用"],          "编辑器协程"),
    "com.unity.nuget.newtonsoft-json": ("Newtonsoft Json",  "通用", ["通用"],          "JSON 序列化"),
    "com.unity.settings-manager":    ("Settings Manager",   "通用", ["通用"],          "设置持久化"),
    "com.unity.performance.profile-analyzer": ("Profile Analyzer", "通用", ["通用"],   "性能采样分析"),
    "com.unity.searcher":            ("Searcher",           "通用", ["通用"],          "快速搜索组件"),
    "com.unity.sysroot":             ("Linux Sysroot",      "通用", ["通用"],          "Linux 交叉编译系统根"),
    "com.unity.sysroot.linux-x86_64": ("Linux Sysroot x64", "通用", ["通用"],          "Linux x64 系统根"),
    "com.unity.toolchain.win-x86_64-linux-x86_64": ("Win→Linux 工具链", "通用", ["通用"], "Windows 上交叉编译 Linux"),
    "com.unity.feature.development": ("开发特性集",         "通用", ["通用"],          "开发模板依赖集合"),
    "com.unity.modules.physics2d":   ("Physics 2D 模块",    "2D",   ["2D"],            "编辑器内置 2D 物理"),
    "com.unity.modules.tilemap":     ("Tilemap 模块",       "2D",   ["2D"],            "编辑器内置瓦片地图模块"),
    "com.unity.modules.physics":     ("Physics 模块",       "3D",   ["3D"],            "编辑器内置 3D 物理"),
    "com.unity.modules.terrain":     ("Terrain 模块",       "3D",   ["3D"],            "编辑器内置地形"),
    "com.unity.modules.terrainphysics": ("Terrain Physics", "3D",   ["3D"],            "地形物理"),
    "com.unity.modules.cloth":       ("Cloth 模块",         "3D",   ["3D"],            "布料模拟"),
    "com.unity.modules.particlesystem": ("Particle System", "3D",   ["3D", "2D"],      "粒子系统"),
    "com.unity.modules.animation":   ("Animation 模块",     "2.5D", ["2D", "3D", "2.5D"], "动画系统"),
    "com.unity.modules.director":    ("Director 模块",      "2.5D", ["2D", "3D", "2.5D"], "Playable Director"),
    "com.unity.modules.audio":       ("Audio 模块",         "通用", ["2D", "3D", "2.5D"], "音频"),
    "com.unity.modules.vr":          ("VR 模块",            "3D",   ["3D"],            "旧版 VR"),
    "com.unity.modules.xr":          ("XR 模块",            "3D",   ["3D"],            "XR 基础"),
    "com.unity.modules.vehicles":    ("Vehicles 模块",      "3D",   ["3D"],            "载具物理"),
}

# 官方目录中常见但本机未缓存的包 —— 供「查找层」归纳使用
REGISTRY_EXTRA = [
    ("com.unity.cinemachine", "3.0.1"),
    ("com.unity.render-pipelines.universal", "14.0.11"),
    ("com.unity.render-pipelines.high-definition", "14.0.11"),
    ("com.unity.shadergraph", "14.0.11"),
    ("com.unity.inputsystem", "1.7.0"),
    ("com.unity.addressables", "1.21.21"),
    ("com.unity.localization", "1.4.5"),
    ("com.unity.animation-rigging", "1.2.1"),
    ("com.unity.probuilder", "5.2.2"),
    ("com.unity.terrain-tools", "4.0.5"),
    ("com.unity.netcode.gameobjects", "1.8.1"),
    ("com.unity.multiplayer.center", "1.0.0"),
    ("com.unity.recorder", "4.0.2"),
    ("com.unity.xr.management", "4.4.0"),
]


def classify(pkg_id):
    if pkg_id in META:
        cn, primary, tags, desc = META[pkg_id]
        return cn, primary, tags, desc
    if ".2d." in pkg_id or pkg_id.endswith("feature.2d"):
        return pkg_id.split(".")[-1], "2D", ["2D"], "2D 相关包"
    if "modules." in pkg_id:
        n = pkg_id.split(".")[-1]
        return n, "通用", ["2D", "3D", "2.5D"], "编辑器内置模块"
    return pkg_id, "通用", ["通用"], "Unity 官方包"


def dir_size(p):
    total = 0
    for f in p.rglob("*"):
        try:
            if f.is_file():
                total += f.stat().st_size
        except OSError:
            pass
    return total


def mb(n):
    return round(n / (1024 * 1024), 2)


# ---------------------------------------------------------------- 1. 复制工程
def copy_projects():
    stats = {}
    for name in PROJECTS:
        src = PROJECTS_SRC / name
        dst = ROOT / "projects" / name
        if not src.exists():
            print(f"  [跳过] 工程不存在: {src}")
            continue
        if dst.exists():
            shutil.rmtree(dst)
        dst.mkdir(parents=True)
        for d in KEEP_DIRS:
            s = src / d
            if s.exists():
                shutil.copytree(s, dst / d, ignore=shutil.ignore_patterns("*.tmp", "*.log", ".DS_Store"))
        for f in KEEP_FILES:
            s = src / f
            if s.exists():
                shutil.copy2(s, dst / f)
        assets = dst / "Assets"
        n_assets = sum(1 for x in assets.rglob("*") if x.is_file()) if assets.exists() else 0
        meta = sum(1 for x in assets.rglob("*.meta")) if assets.exists() else 0
        stats[name] = {
            "files": sum(1 for x in dst.rglob("*") if x.is_file()),
            "bytes": dir_size(dst),
            "asset_files": n_assets,
            "meta_files": meta,
            "editor_version": "",
        }
        pv = dst / "ProjectSettings" / "ProjectVersion.txt"
        if pv.exists():
            m = re.search(r"m_EditorVersion:\s*(\S+)", pv.read_text(encoding="utf-8", errors="ignore"))
            if m:
                stats[name]["editor_version"] = m.group(1)
        print(f"  [工程] {name}: {stats[name]['files']} 文件 / {mb(stats[name]['bytes'])} MB / Assets {n_assets} 文件 (含 {meta} 个 .meta)")
    return stats


# ---------------------------------------------------------------- 2. 提取软件安装包
def pack_tools():
    stats = {}
    for name, ver in TOOLS:
        src = TOOLS_SRC / name
        if not src.exists():
            print(f"  [跳过] 软件不存在: {src}")
            continue
        stage = ROOT / "tools" / name
        if stage.exists():
            shutil.rmtree(stage)
        stage.mkdir(parents=True)
        for f in src.rglob("*"):
            if f.is_dir():
                continue
            rel = f.relative_to(src)
            if EXCLUDE_FILES.match(f.name) and f.suffix.lower() == ".log":
                continue
            out = stage / rel
            out.parent.mkdir(parents=True, exist_ok=True)
            shutil.copy2(f, out)
        zip_path = ROOT / "tools" / f"{name}_v{ver}_portable.zip"
        if zip_path.exists():
            zip_path.unlink()
        with zipfile.ZipFile(zip_path, "w", zipfile.ZIP_DEFLATED, compresslevel=9) as z:
            for f in sorted(stage.rglob("*")):
                if f.is_file():
                    z.write(f, f"{name}/{f.relative_to(stage)}")
        stats[name] = {
            "version": ver,
            "files": [str(f.relative_to(stage)) for f in sorted(stage.rglob("*")) if f.is_file()],
            "dir_bytes": dir_size(stage),
            "zip_bytes": zip_path.stat().st_size,
            "zip": zip_path.name,
        }
        print(f"  [软件] {name}: {len(stats[name]['files'])} 文件 → {zip_path.name} ({mb(zip_path.stat().st_size)} MB)")
    return stats


# ---------------------------------------------------------------- 3. 扫描插件
def scan_plugins():
    packages = {}

    def add(pkg_id, version, size_mb, kind, installed=True):
        cn, primary, tags, desc = classify(pkg_id)
        e = packages.setdefault(pkg_id, {
            "id": pkg_id, "cn": cn, "desc": desc, "primary": primary,
            "tags": tags, "kind": kind, "installed": installed,
            "versions": [], "sizeMB": size_mb,
        })
        if version and version not in e["versions"]:
            e["versions"].append(version)
        if size_mb > e["sizeMB"]:
            e["sizeMB"] = size_mb
        if installed:
            e["installed"] = True

    # a) 本机真实下载缓存
    cached_count = 0
    if UNITY_CACHE.exists():
        for d in sorted(UNITY_CACHE.iterdir()):
            if not d.is_dir() or d.name.startswith(".tmp"):
                continue
            m = re.match(r"^(.+)@(.+)$", d.name)
            if not m:
                continue
            pkg_id, ver = m.group(1), m.group(2)
            add(pkg_id, ver, mb(dir_size(d)), "cached")
            cached_count += 1
    print(f"  [插件] 缓存目录扫描: {cached_count} 个已下载包版本")

    # b) 两个工程实际依赖（含内置模块）
    deps = {}
    for name in PROJECTS:
        mf = ROOT / "projects" / name / "Packages" / "manifest.json"
        if not mf.exists():
            continue
        data = json.loads(mf.read_text(encoding="utf-8"))
        deps[name] = data.get("dependencies", {})
        for pkg_id, ver in deps[name].items():
            kind = "builtin" if pkg_id.startswith("com.unity.modules.") or pkg_id in (
                "com.unity.ugui", "com.unity.feature.2d", "com.unity.feature.development") else "cached"
            add(pkg_id, ver, 0, kind, installed=False)
    print(f"  [插件] 工程依赖解析: {[len(v) for v in deps.values()]} 项")

    # c) 官方目录补充（未下载，供查找归纳）
    for pkg_id, ver in REGISTRY_EXTRA:
        add(pkg_id, ver, 0, "registry", installed=False)

    # d) Hub 已安装平台模块
    modules = []
    if MODULES_JSON.exists():
        data = json.loads(MODULES_JSON.read_text(encoding="utf-8"))
        for m in data:
            modules.append({
                "id": m["id"], "name": m["name"], "category": m.get("category", ""),
                "selected": bool(m.get("selected")),
                "sizeMB": round(m.get("installedSize", 0) / (1024 * 1024), 2),
                "downloadUrl": m.get("downloadUrl", ""),
            })
        print(f"  [模块] 编辑器模块: {sum(1 for m in modules if m['selected'])} / {len(modules)} 已安装")

    plist = sorted(packages.values(), key=lambda x: (x["kind"] != "cached", x["id"]))
    return {"packages": plist, "modules": modules, "projectDependencies": deps}


# ---------------------------------------------------------------- 4. 输出清单文件
def write_plugin_files(db):
    mdir = ROOT / "manifest"
    mdir.mkdir(exist_ok=True)
    payload = {
        "generatedAt": datetime.now().isoformat(timespec="seconds"),
        "editorVersion": EDITOR_VERSION,
        "projectRoot": str(PROJECTS_SRC),
        "cacheDir": str(UNITY_CACHE),
        "packages": db["packages"],
        "modules": db["modules"],
        "projectDependencies": db["projectDependencies"],
    }
    (mdir / "unity-plugins.json").write_text(
        json.dumps(payload, ensure_ascii=False, indent=2), encoding="utf-8")
    (mdir / "editor-modules.json").write_text(
        json.dumps(db["modules"], ensure_ascii=False, indent=2), encoding="utf-8")

    # 供管理软件使用的精简库
    sw = ROOT.parent / "UnityPluginManager" / "data" / "plugins.json"
    sw.parent.mkdir(parents=True, exist_ok=True)
    slim = [{
        "id": p["id"], "cn": p["cn"], "v": (p["versions"][-1] if p["versions"] else ""),
        "s": p["sizeMB"], "p": p["primary"], "t": p["tags"],
        "k": {"cached": 0, "builtin": 1, "registry": 2}[p["kind"]],
        "i": 1 if p["installed"] else 0, "d": p["desc"],
    } for p in db["packages"]]
    slim += [{
        "id": m["id"], "cn": m["name"], "v": "", "s": m["sizeMB"], "p": "通用",
        "t": ["通用"], "k": 3, "i": 1 if m["selected"] else 0, "d": "平台构建模块",
    } for m in db["modules"] if m["selected"]]
    sw.write_text(json.dumps(slim, ensure_ascii=False, indent=1), encoding="utf-8")
    (sw.parent / "plugins.js").write_text(
        "window.PLUGIN_DB = " + json.dumps(slim, ensure_ascii=False) + ";", encoding="utf-8")

    # Markdown 人读清单
    lines = [
        "# Unity 官方插件 / 模块清单",
        "",
        f"> 采集时间：{datetime.now().strftime('%Y-%m-%d %H:%M')}　编辑器：Unity {EDITOR_VERSION}",
        f"> 工程根目录：`{PROJECTS_SRC}`　包缓存：`{UNITY_CACHE}`",
        "",
        "## 采集口径",
        "",
        "| 来源 | 含义 | 数量 |",
        "| --- | --- | --- |",
        f"| 已下载缓存 | `packages.unity.cn` 中实际下载过的包（含多版本） | {sum(1 for d in (UNITY_CACHE.iterdir() if UNITY_CACHE.exists() else []) if d.is_dir() and not d.name.startswith('.tmp'))} 个目录 / {sum(1 for p in db['packages'] if p['kind']=='cached')} 个包 ID |",
        f"| 编辑器内置 | 随编辑器安装、无需下载的 `modules.*` / feature 包 | {sum(1 for p in db['packages'] if p['kind']=='builtin')} |",
        f"| 官方目录 | 官方仓库中常见但本机未缓存，供查找归纳 | {sum(1 for p in db['packages'] if p['kind']=='registry')} |",
        f"| 平台模块 | Unity Hub 安装的构建支持 | {sum(1 for m in db['modules'] if m['selected'])} / {len(db['modules'])} |",
        "",
        "## 一、本机已下载的官方插件（真实缓存）",
        "",
        "| 包 ID | 名称 | 版本 | 体积 | 归属 |",
        "| --- | --- | --- | --- | --- |",
    ]
    for p in db["packages"]:
        if p["kind"] != "cached":
            continue
        lines.append(f"| `{p['id']}` | {p['cn']} | {', '.join(p['versions'])} | "
                     f"{p['sizeMB']} MB | {p['primary']} |")
    lines += ["", "## 二、编辑器内置包 / 工程依赖", "",
              "| 包 ID | 名称 | 归属 | 说明 |", "| --- | --- | --- | --- |"]
    for p in db["packages"]:
        if p["kind"] != "builtin":
            continue
        lines.append(f"| `{p['id']}` | {p['cn']} | {p['primary']} | {p['desc']} |")
    lines += ["", "## 三、官方目录常见包（未下载，用于归纳）", "",
              "| 包 ID | 名称 | 归属 |", "| --- | --- | --- |"]
    for p in db["packages"]:
        if p["kind"] != "registry":
            continue
        lines.append(f"| `{p['id']}` | {p['cn']} | {p['primary']} |")
    lines += ["", "## 四、Unity Hub 已安装平台模块", "",
              "| 模块 | 名称 | 类别 | 占用 |", "| --- | --- | --- | --- |"]
    for m in db["modules"]:
        if m["selected"]:
            lines.append(f"| `{m['id']}` | {m['name']} | {m['category']} | {m['sizeMB']} MB |")
    lines += [
        "",
        "## 五、两个工程的插件依赖差异",
        "",
        "| 包 ID | Dog Knight_001 | G-FlabyBirds |",
        "| --- | --- | --- |",
    ]
    a, b = db["projectDependencies"].get(PROJECTS[0], {}), db["projectDependencies"].get(PROJECTS[1], {})
    for k in sorted(set(a) | set(b)):
        lines.append(f"| `{k}` | {a.get(k, '—')} | {b.get(k, '—')} |")
    lines += [
        "",
        "> 关键差异：`G-FlabyBirds` 使用 `com.unity.feature.2d`（2D 特性集）与 Rider / VS 集成，"
        "属 **2D 工程**；`Dog Knight_001` 使用 `com.unity.feature.development` 与全套 2D/3D 模块，"
        "属 **2.5D / 3D 动作工程**。这正是管理软件自动识别归属的依据。",
        "",
    ]
    (mdir / "UNITY_PLUGINS.md").write_text("\n".join(lines), encoding="utf-8")
    (mdir / "project-dependencies.md").write_text(
        "# 工程依赖快照\n\n" + "\n".join(
            f"## {k}\n\n```json\n{json.dumps(v, ensure_ascii=False, indent=2)}\n```\n"
            for k, v in db["projectDependencies"].items()), encoding="utf-8")
    return len(slim)


# ---------------------------------------------------------------- 5. 校验和 & 清单
def write_checksums(proj_stats, tool_stats, db_count):
    # 顺序很重要：MANIFEST.md 含生成时间，必须【先写入最终内容】再计算全量哈希，
    # 否则校验时会因为时间戳变化而出现 1 个文件不符（自引用问题）。
    lines = [
        "# 打包清单（MANIFEST）",
        "",
        f"生成时间：{datetime.now().strftime('%Y-%m-%d %H:%M:%S')}　"
        f"Unity 编辑器：{EDITOR_VERSION}　（文件总数与体积以 SHA256SUMS.txt 为准）",
        "",
        "## 入库内容",
        "",
        "### Unity 游戏工程（资产完整）",
        "",
        "| 工程 | Unity 版本 | 文件数 | 体积 | Assets 文件 | .meta |",
        "| --- | --- | --- | --- | --- | --- |",
    ]
    for k, v in proj_stats.items():
        lines.append(f"| `{k}` | {v['editor_version']} | {v['files']} | {mb(v['bytes'])} MB | "
                     f"{v['asset_files']} | {v['meta_files']} |")
    lines += [
        "",
        "保留：`Assets/`（含全部 `.meta` GUID）、`Packages/`（manifest + lock）、"
        "`ProjectSettings/`、`UserSettings/`、`.vsconfig`。",
        "排除：`Library/`、`Temp/`、`obj/`、`Logs/`、`.vs/`、`*.csproj`、`*.sln` —— "
        "这些由 Unity 首次打开时自动重建，入库只会污染仓库。",
        "",
        "### 自写代码软件（便携安装包）",
        "",
        "| 软件 | 版本 | 便携目录 | 安装包 | 内容 |",
        "| --- | --- | --- | --- | --- |",
    ]
    for k, v in tool_stats.items():
        lines.append(f"| {k} | {v['version']} | `tools/{k}/` | `{v['zip']}` | "
                     + ", ".join(f"`{x}`" for x in v["files"]) + " |")
    lines += [
        "",
        "### 插件与元数据",
        "",
        f"- `manifest/unity-plugins.json` — 完整插件数据库（{db_count} 条，含 2D/3D/2.5D 归属）",
        "- `manifest/UNITY_PLUGINS.md` — 人读清单（已下载 / 内置 / 官方目录 / 平台模块 / 工程差异）",
        "- `manifest/editor-modules.json` — Unity Hub 模块安装状态",
        "- `manifest/project-dependencies.json`（见 project-dependencies.md）— 两个工程依赖快照",
        "- `SHA256SUMS.txt` — 全量校验和，用于验证上传/下载后无缺漏",
        "",
        "## 完整性验证",
        "",
        "```bash",
        "# Windows (Git Bash) —— 在仓库根目录执行",
        "python scripts/verify.py",
        "```",
        "",
        "校验脚本会逐文件比对 SHA256；任何缺失或改动都会明确列出，"
        "确保从 GitHub 拉下来后 Unity 工程「没有缺漏」。",
        "",
    ]
    (ROOT / "MANIFEST.md").write_text("\n".join(lines), encoding="utf-8")

    skip = {"SHA256SUMS.txt"}
    rows = []
    for f in sorted(ROOT.rglob("*")):
        if not f.is_file():
            continue
        rel = f.relative_to(ROOT).as_posix()
        if rel in skip or rel.startswith(".git/"):
            continue
        h = hashlib.sha256(f.read_bytes()).hexdigest()
        rows.append((rel, f.stat().st_size, h))
    (ROOT / "SHA256SUMS.txt").write_text(
        "".join(f"{h}  {r}\n" for r, _, h in rows), encoding="utf-8")
    total = sum(s for _, s, _ in rows)
    print(f"  [校验] SHA256SUMS.txt: {len(rows)} 条 / {round(total/1024/1024,2)} MB")
    return len(rows), total


def main():
    print("=" * 62)
    print("Unity 工程 / 工具 → GitHub-ready 打包器")
    print("=" * 62)
    print(f"仓库输出: {ROOT}")
    print(f"工程源  : {PROJECTS_SRC}")
    print(f"工具源  : {TOOLS_SRC}")
    print(f"包缓存  : {UNITY_CACHE}")
    print("-" * 62)
    p = copy_projects()
    t = pack_tools()
    db = scan_plugins()
    n = write_plugin_files(db)
    nf, total = write_checksums(p, t, n)
    print("-" * 62)
    print(f"完成：{nf} 文件 / {round(total/1024/1024,2)} MB / {n} 条插件记录")
    print("下一步：git init → git add . → git commit → git push（见 docs/GITHUB_UPLOAD.md）")


if __name__ == "__main__":
    main()
