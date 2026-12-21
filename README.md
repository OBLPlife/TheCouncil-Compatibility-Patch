# 《议会》兼容补丁 v1.0.0 源码

本目录包含单文件安装器、游戏内模块、构建脚本和隔离测试。构建只使用本目录的文件和本机工具链，无需游戏、汉化工程或网络下载。

## 构建

在 Windows x64 上安装 64 位 Python 3.9 或更高版本、Visual Studio 或 Build Tools，包含 MSVC x64 编译器、Windows SDK、MSBuild 与 Roslyn C# 编译器。安装器使用系统 .NET Framework 4.x。Python 脚本只使用标准库。

解压后在包含 build.py 的目录运行

~~~powershell
python -B build.py
~~~

产物为 dist/议会兼容补丁_v1.0.0.exe。构建结束时打印原生 DLL、合并脚本和最终 EXE 的 SHA-256。优先使用 MSVC 14.44.35207、Windows SDK 10.0.26100.0，缺少时尝试已安装的其他版本。脚本使用 vswhere 和 Windows SDK 安装记录查找编译工具。自定义安装可在开发者命令行中提供 VSINSTALLDIR 和 WindowsSdkDir。这些路径仅在编译阶段使用。

本次发布使用 Python 3.13、上述 MSVC 及 SDK、Roslyn 5.9.0。编译器、系统程序集、文件内容和换行差异都可能影响签名摘要。需要逐字节比对时请保留压缩包内的文件编码与换行。

## 隔离验证

构建完成后依次运行

~~~powershell
python -B verify.py
python -B verify_window.py
~~~

第一项用临时目录和合成资源测试安装、重复安装、还原、错误目录、多副本及文件冲突保护。第二项实际启动新编译的安装器，检查错误位置的两个按钮、错误提示和主窗口状态，需要 Windows 交互式桌面。两项均不需要真实游戏文件，也不会启动游戏。

## 文件说明

| 文件 | 用途 |
|---|---|
| Shell.cs、PatchWindow.cs、app.manifest | 版本与标题、界面、目录校验、进度、事务及回滚 |
| Installer.cs、CouncilArchive.cs | 解析玩家本地的 CPK，生成单成员叠加包，核对安装记录 |
| timing.c、keyboard.c | 编译为 CouncilTiming.dll，实现计时精度请求和游戏前台键盘切换 |
| timing.lua、input.lua、keyboard.lua | 按此顺序合并，负责模块加载、手柄查询和输入布局监听的生命周期 |
| build.py、verify.py、verify_window.py | 构建与隔离验证 |
| LICENSE | 安装器模板的许可全文，也作为资源嵌入 EXE |

安装器模板及其适配部分沿用 GLM Windows 模板的 PolyForm Noncommercial 1.0.0 许可。Shell.cs 包含本项目实际使用的模板代码，无需额外生成。源码包不含游戏原始资源、存档、玩家配置或诊断记录。
