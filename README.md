# KM Display

> 基于 Parsec Virtual Display Driver（VDD）的 Windows 虚拟显示器管理器，采用 WPF + WinForms 实现。
>
> A Windows virtual display manager built on top of the Parsec Virtual Display Driver.

![version](https://img.shields.io/badge/version-1.0.0-blue)
![license](https://img.shields.io/badge/license-MIT-green)
![platform](https://img.shields.io/badge/platform-Windows%20x64-lightgrey)
![runtime](https://img.shields.io/badge/.NET-10.0-blueviolet)

## 上游与合规申明

- 本项目在 [parsec-vdd](https://github.com/nomi-san/parsec-vdd)（MIT License）基础上二次开发，原版版权归原作者所有。
- 原版控制层（设备 IOCTL、GDI 显示枚举、屏幕截图、电源与恢复逻辑）保持不变；本次重写了图形界面、系统托盘、设置项与安装打包流程。
- 安装包内捆绑 **Parsec Virtual Display Adapter 0.45**（Parsec Cloud, Inc.）。设备节点的创建 / 绑定 / 拆除通过捆绑的 `nefconw.exe`（MIT License，许可证见 `src/tools/LICENSE-nefcon.txt`）完成。
- 原始版权声明与 MIT 许可条款已完整保留在仓库根目录的 `LICENSE` 中。

## 界面截图

### 显示器页

![显示器页](docs/screenshots/displays.png)

### 自定义配置页

![自定义配置](docs/screenshots/custom.png)

### 设置页

![设置页](docs/screenshots/settings.png)

### 预览窗口

![预览窗口](docs/screenshots/preview.png)

## 功能说明

### 显示器页

- 同时列出本机物理显示器与虚拟显示器；支持添加虚拟显示器、移除最后一台、移除全部（界面上限 8 台）。
- 每台显示器可通过下拉框选择分辨率、刷新率、屏幕方向（横向 / 纵向 / 横向翻转 / 纵向翻转）；物理显示器的模式下拉同样开放修改，受显示器自身支持的模式范围限制。
- 支持自由输入宽 × 高 @ 帧率并应用（宽度 1–7680，高度 1–4320，帧率 1–480，非法输入会被拦截）；自定义任意分辨率输入仅对虚拟显示器开放。
- **屏幕截图**：保存到临时目录并自动打开。
- **预览**：在独立窗口实时镜像该显示器画面，可在预览内点击、右键、滚轮滚动并映射键盘输入。
- **设为主显示器**；卡片上以色块区分物理（绿色）/ 虚拟（蓝色）类型，并显示主屏、离线、当前模式等状态徽标。

### 预览与输入映射

- 鼠标进入预览画面仅作预览，不转发输入；在画面内点击后进入捕获状态，鼠标移动、滚轮与键盘才映射到对应显示器。
- 捕获中按 **Ctrl + Alt** 解除捕获，光标自动回到点击捕获前的原位置；标题栏仅在捕获后显示释放提示。
- 预览窗口标题按语言本地化：中文 `KM 预览 - <设备>`，英文 `KM Preview - <设备>`。

### 自定义配置页

- 注册表预设分辨率槽位（最多 5 条，驱动限制），每条为 宽 × 高 @ Hz，默认填入常用预设，可一键恢复默认。
- **主 GPU** 绑定：自动 / NVIDIA / AMD / Intel。
- **镜像帧率**：1–240 FPS。
- 非管理员时通过提权任务写入 HKLM 驱动参数。

### 设置页

- 开机启动、恢复上次关闭的显示器、无屏时启用虚拟显示器（兜底）、保持屏幕开启、跳过驱动状态检查。
- **语言**：默认跟随系统语言（中文系统显示简体中文，其余显示 English），也可手动切换并即时刷新界面文案。
- **主题**：跟随系统 / 浅色 / 深色。
- **驱动**：查看驱动状态与版本、刷新；界面内手动安装 / 卸载自带驱动（卸载将移除设备节点并删除驱动包，需管理员权限）；安装 / 卸载进行中按钮显示对应状态，避免重复点击。

### 托盘与其他

- 系统托盘菜单：应用状态、添加显示器、移除最后一台、选项（开机自启 / 恢复显示器 / 兜底 / 常亮）、语言切换、退出。
- 菜单打开时再次右键托盘图标可关闭菜单，点击菜单外部自动关闭。
- 单实例运行；二次启动仅唤起已运行窗口。
- 睡眠 / 唤醒快照恢复；无头主机兜底虚拟显示器；会话结束或显示变更时保存状态。
- 提供命令行接口（见下文）。

## 目录结构

```
KM-Display/
├─ src/
│  ├─ KmVdd.csproj          项目文件（net10.0-windows，WPF + WinForms）
│  ├─ Program.cs            入口、单实例、CLI / 自定义模式路由
│  ├─ App.xaml(.cs)         WPF 应用、语言 / 主题加载
│  ├─ Tray.cs               托盘图标、右键菜单、电源 / 恢复逻辑
│  ├─ MainWindow.xaml(.cs)  主窗口与三页布局
│  ├─ MirrorWindow.cs       预览窗口与输入映射
│  ├─ Config.cs             注册表配置读写
│  ├─ Cli.cs                命令行接口
│  ├─ Log.cs                诊断日志
│  ├─ Helper.cs             提权、工具方法
│  ├─ PowerEvents.cs        电源广播监听
│  ├─ driver/               捆绑驱动（mm.inf / mm.dll / mm.cat）
│  ├─ tools/                捆绑 nefconw.exe 及其 MIT 许可
│  ├─ Languages/            简体中文 / 英文资源
│  ├─ Themes/               浅色 / 深色 / 通用样式
│  ├─ Ui/                   显示器卡片、自定义页、设置页、对话框
│  ├─ Vdd/                  控制层：Core / Device / Display / Controller / DriverSetup / Errors / Utils
│  ├─ Properties/            应用清单（asInvoker）
│  └─ Resources/            应用图标
├─ installer/               Inno Setup 安装脚本与简体中文语言包
├─ docs/screenshots/        界面截图
├─ publish.ps1               发布脚本
├─ README.md
└─ LICENSE
```

## 环境要求

- Windows 10 21H2 及以上（IddCx 1.5，对应驱动 0.45；Windows Server 2019+ 亦可），x64。
- 驱动由安装包自带（硬件 ID `Root\Parsec\VDA`），首次使用在设置页或命令行提权安装即可。
- 默认发布为**自包含**包，.NET 桌面运行时已随包打包，目标机无需另行安装运行时，可离线运行。

## 构建

需要 [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)。

```powershell
# 自包含（默认，免运行时，离线运行，体积较大）
dotnet publish src\KmVdd.csproj -c Release -r win-x64 --self-contained true -o dist\self-contained

# 框架依赖（体积小，目标机需桌面运行时，可选）
dotnet publish src\KmVdd.csproj -c Release -r win-x64 --no-self-contained -o dist\framework-dependent
```

也可直接运行根目录的 `publish.ps1`（默认 SelfContained）：

```powershell
.\publish.ps1                          # 自包含
.\publish.ps1 -Mode FrameworkDependent # 框架依赖（可选）
```

## 命令行接口

```
KM Display.exe -cli add                   添加一台虚拟显示器
KM Display.exe -cli remove [index|all]    移除最后一台、按索引移除，或移除全部
KM Display.exe -cli list                  列出虚拟显示器与规格
KM Display.exe -cli set <index> <WxH[@Hz]>  应用显示模式
KM Display.exe -cli version               打印驱动状态与版本
KM Display.exe -cli driver-status        打印自带驱动的安装状态与版本
KM Display.exe -cli driver-install         安装自带驱动（需管理员）
KM Display.exe -cli driver-uninstall      卸载设备节点并删除驱动包（需管理员）
```

示例：

```
KM Display.exe -cli list
KM Display.exe -cli set 0 1920x1080@144
KM Display.exe -cli remove all
```

## 配置位置

- 用户配置：注册表 `HKCU\SOFTWARE\KM Display`（语言、主题、恢复开关、兜底、常亮、预览帧率等）。
- 驱动自定义模式：注册表 `HKLM\SOFTWARE\Parsec\vdd`（5 条预设槽位）。
- 开机自启项：`HKCU\SOFTWARE\Microsoft\Windows\CurrentVersion\Run`。

## 已知限制

- 虚拟显示器不支持 HDR（驱动 EDID 固定）。
- 自定义预设分辨率受驱动 5 槽限制，超出需修改驱动 DLL。
- 程序为交互式 GUI 进程，未登录的无头主机需配合自动登录或计划任务。
- 部分会话 / 软件渲染环境下，截图或预览区域可能为黑色，属于驱动与会话限制。

## 许可

MIT License。本作品基于 parsec-vdd 二次开发，原版版权归原作者所有，详见 `LICENSE`。
