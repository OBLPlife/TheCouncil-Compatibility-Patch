[中文](README.md) | [English](README.en.md)

# 议会（The Council）｜兼容补丁

适用于 PC 版《The Council（议会）》，改善游戏帧率表现、操作跟手性及中文输入法干扰游戏操作的问题。

**汉化补丁请移步：** [TheCouncil-Chinese](https://github.com/OBLPlife/TheCouncil-Chinese)

## 安装与还原

1. 退出游戏，从 [Releases](https://github.com/OBLPlife/TheCouncil-Compatibility-Patch/releases/latest) 下载 `TheCouncil_compatibility_patch_v1.0.0.exe`，放到游戏根目录（与 `The Council.exe` 同级）。
2. 双击 EXE，点击 **「安装」**。
3. 安装完成后正常启动游戏。

还原时退出游戏，再次双击 EXE，点击 **「还原」**。

请保留补丁 EXE 及安装后生成的 `CouncilTiming.state` 文件，以便还原。

## 功能

- **帧率优化**：请求 1ms Windows 计时精度，改善游戏运行流畅度。
- **手柄轮询优化**：键鼠模式下自适应降低未连接手柄的查询频率，减少冗余输入处理开销；保留已连接手柄的持续检测。
- **操作响应优化**：减少输入迟滞感，改善游戏操作跟手性，不修改原有按键阈值、镜头计算及手柄映射。
- **自动切换英语键盘**：游戏获得前台焦点时，将中文键盘布局自动切换至 Windows 已安装的英语键盘布局，避免中文输入法干扰游戏操作。采用事件监听，无需持续轮询窗口状态。
- **非破坏性安装**：通过独立 CPK 叠加包加载原生 x64 DLL，不修改游戏 EXE、原始资源包及 `packagelist`。
- **一键安装与还原**：支持重复安装、SHA-256 文件完整性校验、模组冲突检测及安装失败回滚。

## 注意事项

- 自动切换英语键盘需要在 Windows 语言设置中预先添加英语键盘（ENG），未安装英语键盘不影响其他优化功能。
- 实际性能提升幅度因硬件、系统环境及游戏场景而异。
- 如果其他模组修改了相同的控制管理脚本，安装器会停止安装以避免冲突。
- 如果安装本补丁后又安装了其他数据库叠加模组，还原时可能需要先移除后安装的模组。

## 从源码构建

环境：Windows x64、Python 3.9+（64 位）、Visual Studio 或 Build Tools（MSVC x64、Windows SDK、MSBuild 与 Roslyn C# 编译器）、.NET Framework 4.x。

```powershell
python -B build.py
```

输出为 `dist/TheCouncil_compatibility_patch_v1.0.0.exe`。构建过程会输出原生 DLL、合并脚本和安装器的 SHA-256 摘要。

编译工具链优先使用 MSVC 14.44.35207 和 Windows SDK 10.0.26100.0，也可使用其他已安装的兼容版本。

运行隔离测试：

```powershell
python -B verify.py
python -B verify_window.py
```

测试覆盖安装、重复安装、还原、错误目录、多副本、文件冲突保护及安装器窗口行为。窗口测试需要 Windows 交互式桌面。

构建和测试均无需游戏原始资源或网络下载。

## 文件

- `timing.c`、`timing.lua`：Windows 计时精度优化及模块生命周期管理。
- `input.lua`：自适应手柄查询优化。
- `keyboard.c`、`keyboard.lua`：前台焦点监听与键盘布局切换。
- `Installer.cs`、`CouncilArchive.cs`：本地游戏资源解析、CPK 叠加包构建及安装记录校验。
- `Shell.cs`、`PatchWindow.cs`、`app.manifest`：单文件安装器、目录校验、文件事务及回滚。
- `build.py`：原生 DLL、Lua 脚本及安装器构建。
- `verify.py`、`verify_window.py`：安装器隔离测试。

源码不包含游戏原始资源、存档或玩家配置。

## 许可证

安装器模板及其适配部分沿用 [PolyForm Noncommercial License 1.0.0](LICENSE)，允许非商业使用、修改和分发；**禁止未经授权的商业使用及收费倒卖**。
