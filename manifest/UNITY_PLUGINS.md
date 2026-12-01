# Unity 官方插件 / 模块清单

> 采集时间：2026-12-01 22:04　编辑器：Unity 2022.3.62f1c1
> 工程根目录：`F:\feiniao_Unity files`　包缓存：`C:\Users\高梵\AppData\Local\Unity\cache\packages\packages.unity.cn`

## 采集口径

| 来源 | 含义 | 数量 |
| --- | --- | --- |
| 已下载缓存 | `packages.unity.cn` 中实际下载过的包（含多版本） | 53 个目录 / 36 个包 ID |
| 编辑器内置 | 随编辑器安装、无需下载的 `modules.*` / feature 包 | 34 |
| 官方目录 | 官方仓库中常见但本机未缓存，供查找归纳 | 14 |
| 平台模块 | Unity Hub 安装的构建支持 | 16 / 30 |

## 一、本机已下载的官方插件（真实缓存）

| 包 ID | 名称 | 版本 | 体积 | 归属 |
| --- | --- | --- | --- | --- |
| `com.unity.2d.animation` | 2D 骨骼动画 | 5.2.7, 9.2.0 | 49.85 MB | 2D |
| `com.unity.2d.aseprite` | Aseprite 导入器 | 1.1.9 | 2.22 MB | 2D |
| `com.unity.2d.common` | 2D 通用运行时 | 4.2.1, 8.1.0 | 0.44 MB | 2D |
| `com.unity.2d.path` | 2D 路径编辑 | 4.0.2 | 0.21 MB | 2D |
| `com.unity.2d.pixel-perfect` | 像素完美相机 | 4.0.1, 5.1.0 | 0.93 MB | 2D |
| `com.unity.2d.psdimporter` | PSD 导入器 | 4.3.1, 8.1.0 | 3.08 MB | 2D |
| `com.unity.2d.spriteshape` | 2D 精灵形变 | 5.3.0, 9.1.0 | 11.52 MB | 2D |
| `com.unity.2d.tilemap.extras` | Tilemap 扩展 | 3.1.3 | 1.93 MB | 2D |
| `com.unity.ads` | Unity Ads | 4.4.2 | 44.82 MB | 通用 |
| `com.unity.ai.navigation` | AI Navigation | 1.1.6 | 12.72 MB | 3D |
| `com.unity.analytics` | Legacy Analytics | 3.8.1 | 0.37 MB | 通用 |
| `com.unity.burst` | Burst 编译器 | 1.8.21 | 1127.53 MB | 3D |
| `com.unity.collab-proxy` | Version Control | 2.0.4, 2.10.1, 2.10.2, 2.11.3, 2.11.4, 2.12.4, 2.7.1, 2.9.3 | 34.21 MB | 通用 |
| `com.unity.collections` | Collections | 1.2.4 | 3.32 MB | 3D |
| `com.unity.editorcoroutines` | Editor Coroutines | 1.0.0 | 0.02 MB | 通用 |
| `com.unity.ext.nunit` | NUnit | 1.0.6 | 0.32 MB | 通用 |
| `com.unity.ide.rider` | Rider 集成 | 3.0.21, 3.0.36 | 0.27 MB | 通用 |
| `com.unity.ide.visualstudio` | Visual Studio 集成 | 2.0.18, 2.0.22 | 1.5 MB | 通用 |
| `com.unity.ide.vscode` | VS Code 集成 | 1.2.5 | 0.07 MB | 通用 |
| `com.unity.mathematics` | Mathematics | 1.1.0, 1.2.6 | 8.65 MB | 3D |
| `com.unity.nuget.newtonsoft-json` | Newtonsoft Json | 3.2.1 | 6.84 MB | 通用 |
| `com.unity.performance.profile-analyzer` | Profile Analyzer | 1.2.3 | 3.31 MB | 通用 |
| `com.unity.purchasing` | In-App Purchasing | 4.11.0 | 7.36 MB | 通用 |
| `com.unity.searcher` | Searcher | 4.9.2 | 1.97 MB | 通用 |
| `com.unity.services.analytics` | Unity Analytics | 6.0.3 | 0.43 MB | 通用 |
| `com.unity.services.core` | Services Core | 1.14.0 | 1.07 MB | 通用 |
| `com.unity.settings-manager` | Settings Manager | 2.1.0 | 0.78 MB | 通用 |
| `com.unity.sysroot` | Linux Sysroot | 2.0.10 | 0.59 MB | 通用 |
| `com.unity.sysroot.linux-x86_64` | Linux Sysroot x64 | 2.0.9 | 78.58 MB | 通用 |
| `com.unity.test-framework` | Test Framework | 1.1.33 | 2.45 MB | 通用 |
| `com.unity.testtools.codecoverage` | Code Coverage | 1.2.6 | 9.86 MB | 通用 |
| `com.unity.textmeshpro` | TextMeshPro | 3.0.6, 3.0.7 | 7.04 MB | 通用 |
| `com.unity.timeline` | Timeline | 1.4.8, 1.7.7 | 32.02 MB | 2.5D |
| `com.unity.toolchain.win-x86_64-linux-x86_64` | Win→Linux 工具链 | 2.0.11 | 130.27 MB | 通用 |
| `com.unity.visualscripting` | Visual Scripting | 1.9.4 | 23.57 MB | 通用 |
| `com.unity.xr.legacyinputhelpers` | XR 旧输入兼容 | 2.1.12 | 0.64 MB | 3D |

## 二、编辑器内置包 / 工程依赖

| 包 ID | 名称 | 归属 | 说明 |
| --- | --- | --- | --- |
| `com.unity.feature.2d` | 2D 功能特性集 | 2D | 2D 模板一键依赖集合 |
| `com.unity.feature.development` | 开发特性集 | 通用 | 开发模板依赖集合 |
| `com.unity.modules.ai` | ai | 通用 | 编辑器内置模块 |
| `com.unity.modules.androidjni` | androidjni | 通用 | 编辑器内置模块 |
| `com.unity.modules.animation` | Animation 模块 | 2.5D | 动画系统 |
| `com.unity.modules.assetbundle` | assetbundle | 通用 | 编辑器内置模块 |
| `com.unity.modules.audio` | Audio 模块 | 通用 | 音频 |
| `com.unity.modules.cloth` | Cloth 模块 | 3D | 布料模拟 |
| `com.unity.modules.director` | Director 模块 | 2.5D | Playable Director |
| `com.unity.modules.imageconversion` | imageconversion | 通用 | 编辑器内置模块 |
| `com.unity.modules.imgui` | imgui | 通用 | 编辑器内置模块 |
| `com.unity.modules.jsonserialize` | jsonserialize | 通用 | 编辑器内置模块 |
| `com.unity.modules.particlesystem` | Particle System | 3D | 粒子系统 |
| `com.unity.modules.physics` | Physics 模块 | 3D | 编辑器内置 3D 物理 |
| `com.unity.modules.physics2d` | Physics 2D 模块 | 2D | 编辑器内置 2D 物理 |
| `com.unity.modules.screencapture` | screencapture | 通用 | 编辑器内置模块 |
| `com.unity.modules.terrain` | Terrain 模块 | 3D | 编辑器内置地形 |
| `com.unity.modules.terrainphysics` | Terrain Physics | 3D | 地形物理 |
| `com.unity.modules.tilemap` | Tilemap 模块 | 2D | 编辑器内置瓦片地图模块 |
| `com.unity.modules.ui` | ui | 通用 | 编辑器内置模块 |
| `com.unity.modules.uielements` | uielements | 通用 | 编辑器内置模块 |
| `com.unity.modules.umbra` | umbra | 通用 | 编辑器内置模块 |
| `com.unity.modules.unityanalytics` | unityanalytics | 通用 | 编辑器内置模块 |
| `com.unity.modules.unitywebrequest` | unitywebrequest | 通用 | 编辑器内置模块 |
| `com.unity.modules.unitywebrequestassetbundle` | unitywebrequestassetbundle | 通用 | 编辑器内置模块 |
| `com.unity.modules.unitywebrequestaudio` | unitywebrequestaudio | 通用 | 编辑器内置模块 |
| `com.unity.modules.unitywebrequesttexture` | unitywebrequesttexture | 通用 | 编辑器内置模块 |
| `com.unity.modules.unitywebrequestwww` | unitywebrequestwww | 通用 | 编辑器内置模块 |
| `com.unity.modules.vehicles` | Vehicles 模块 | 3D | 载具物理 |
| `com.unity.modules.video` | video | 通用 | 编辑器内置模块 |
| `com.unity.modules.vr` | VR 模块 | 3D | 旧版 VR |
| `com.unity.modules.wind` | wind | 通用 | 编辑器内置模块 |
| `com.unity.modules.xr` | XR 模块 | 3D | XR 基础 |
| `com.unity.ugui` | Unity UI (uGUI) | 通用 | 传统 Canvas UI 系统 |

## 三、官方目录常见包（未下载，用于归纳）

| 包 ID | 名称 | 归属 |
| --- | --- | --- |
| `com.unity.addressables` | Addressables | 通用 |
| `com.unity.animation-rigging` | Animation Rigging | 3D |
| `com.unity.cinemachine` | Cinemachine | 2.5D |
| `com.unity.inputsystem` | Input System | 通用 |
| `com.unity.localization` | Localization | 通用 |
| `com.unity.multiplayer.center` | Multiplayer Center | 通用 |
| `com.unity.netcode.gameobjects` | Netcode for GameObjects | 通用 |
| `com.unity.probuilder` | ProBuilder | 3D |
| `com.unity.recorder` | Recorder | 通用 |
| `com.unity.render-pipelines.high-definition` | HDRP 高清管线 | 3D |
| `com.unity.render-pipelines.universal` | URP 通用渲染管线 | 2.5D |
| `com.unity.shadergraph` | Shader Graph | 2.5D |
| `com.unity.terrain-tools` | Terrain Tools | 3D |
| `com.unity.xr.management` | XR Management | 3D |

## 四、Unity Hub 已安装平台模块

| 模块 | 名称 | 类别 | 占用 |
| --- | --- | --- | --- |
| `android` | Android Build Support | Platforms | 2091.05 MB |
| `ios` | iOS Build Support | Platforms | 2009.32 MB |
| `appletv` | tvOS Build Support | Platforms | 1989.92 MB |
| `linux-il2cpp` | Linux Build Support (IL2CPP) | Platforms | 214.33 MB |
| `linux-mono` | Linux Build Support (Mono) | Platforms | 211.25 MB |
| `linux-server` | Linux Dedicated Server Build Support | Platforms | 391.26 MB |
| `webgl` | WebGL Build Support | Platforms | 2582.73 MB |
| `documentation` | Documentation | Documentation | 670.72 MB |
| `android-sdk-ndk-tools` | Android SDK & NDK Tools | Platforms | 165.94 MB |
| `android-sdk-platform-tools` | Android SDK Platform Tools | Platforms | 26.89 MB |
| `android-sdk-build-tools` | Android SDK Build Tools | Platforms | 137.33 MB |
| `android-sdk-platforms-33` | Android SDK Platforms 33 | Platforms | 100.14 MB |
| `android-sdk-platforms-34` | Android SDK Platforms 34 | Platforms | 95.37 MB |
| `android-sdk-platforms-35` | Android SDK Platforms 35 | Platforms | 97.94 MB |
| `android-sdk-command-line-tools` | Android SDK Command-Line Tools | Platforms | 114.06 MB |
| `android-open-jdk` | OpenJDK | Platforms | 222.87 MB |

## 五、两个工程的插件依赖差异

| 包 ID | Dog Knight_001 | G-FlabyBirds |
| --- | --- | --- |
| `com.unity.collab-proxy` | 2.7.1 | 2.12.4 |
| `com.unity.feature.2d` | — | 2.0.1 |
| `com.unity.feature.development` | 1.0.1 | — |
| `com.unity.ide.rider` | — | 3.0.36 |
| `com.unity.ide.visualstudio` | — | 2.0.22 |
| `com.unity.modules.ai` | 1.0.0 | 1.0.0 |
| `com.unity.modules.androidjni` | 1.0.0 | 1.0.0 |
| `com.unity.modules.animation` | 1.0.0 | 1.0.0 |
| `com.unity.modules.assetbundle` | 1.0.0 | 1.0.0 |
| `com.unity.modules.audio` | 1.0.0 | 1.0.0 |
| `com.unity.modules.cloth` | 1.0.0 | 1.0.0 |
| `com.unity.modules.director` | 1.0.0 | 1.0.0 |
| `com.unity.modules.imageconversion` | 1.0.0 | 1.0.0 |
| `com.unity.modules.imgui` | 1.0.0 | 1.0.0 |
| `com.unity.modules.jsonserialize` | 1.0.0 | 1.0.0 |
| `com.unity.modules.particlesystem` | 1.0.0 | 1.0.0 |
| `com.unity.modules.physics` | 1.0.0 | 1.0.0 |
| `com.unity.modules.physics2d` | 1.0.0 | 1.0.0 |
| `com.unity.modules.screencapture` | 1.0.0 | 1.0.0 |
| `com.unity.modules.terrain` | 1.0.0 | 1.0.0 |
| `com.unity.modules.terrainphysics` | 1.0.0 | 1.0.0 |
| `com.unity.modules.tilemap` | 1.0.0 | 1.0.0 |
| `com.unity.modules.ui` | 1.0.0 | 1.0.0 |
| `com.unity.modules.uielements` | 1.0.0 | 1.0.0 |
| `com.unity.modules.umbra` | 1.0.0 | 1.0.0 |
| `com.unity.modules.unityanalytics` | 1.0.0 | 1.0.0 |
| `com.unity.modules.unitywebrequest` | 1.0.0 | 1.0.0 |
| `com.unity.modules.unitywebrequestassetbundle` | 1.0.0 | 1.0.0 |
| `com.unity.modules.unitywebrequestaudio` | 1.0.0 | 1.0.0 |
| `com.unity.modules.unitywebrequesttexture` | 1.0.0 | 1.0.0 |
| `com.unity.modules.unitywebrequestwww` | 1.0.0 | 1.0.0 |
| `com.unity.modules.vehicles` | 1.0.0 | 1.0.0 |
| `com.unity.modules.video` | 1.0.0 | 1.0.0 |
| `com.unity.modules.vr` | 1.0.0 | 1.0.0 |
| `com.unity.modules.wind` | 1.0.0 | 1.0.0 |
| `com.unity.modules.xr` | 1.0.0 | 1.0.0 |
| `com.unity.test-framework` | — | 1.1.33 |
| `com.unity.textmeshpro` | 3.0.7 | 3.0.7 |
| `com.unity.timeline` | 1.7.7 | 1.7.7 |
| `com.unity.toolchain.win-x86_64-linux-x86_64` | 2.0.11 | 2.0.11 |
| `com.unity.ugui` | 1.0.0 | 1.0.0 |
| `com.unity.visualscripting` | 1.9.4 | 1.9.4 |

> 关键差异：`G-FlabyBirds` 使用 `com.unity.feature.2d`（2D 特性集）与 Rider / VS 集成，属 **2D 工程**；`Dog Knight_001` 使用 `com.unity.feature.development` 与全套 2D/3D 模块，属 **2.5D / 3D 动作工程**。这正是管理软件自动识别归属的依据。
