# ControllerHub 1.2.0 · Windows 11 x64

[English](README.md) · [简体中文](README.zh-Hans.md) · [繁體中文](README.zh-Hant.md)

通过 USB 或蓝牙连接 Switch 2 Pro 或 DualSense，调整按键映射、震动和体感校准。Switch 2 Pro 可自定义 GL、GR 和 C 键。

## 快速开始

1. [下载 Windows x64 便携版](https://github.com/MostimaJK/ControllerHub/releases/download/v1.2.0/ControllerHub-v1.2.0-portable-win-x64.exe)，打开后选择手柄和连接方式。
2. 选择 Xbox、PS5、Pro1 或 Steam / Pro2。建议先用 Xbox 测试，连接成功后再打开游戏。
3. 默认显示英文。前往 **Settings & logs → Language** 切换语言，程序会记住选择。

## 版本说明

下载单个 EXE 即可运行，内置 .NET 10。首次启动使用 Windows 自带的 tar.exe 解压到本地缓存。

四种输出均使用 HIDMaestro 2.4.2，已移除 VIIPER。保留已有映射，低延迟输出始终开启。仅测试实体输入无需安装驱动。每台尚未安装驱动的电脑首次使用虚拟输出时，程序会询问是否安装。确认后需管理员授权，驱动会将本机生成的签名证书加入系统的受信任根证书和受信任发布者。HidHide 可选，需另行下载。

暂不支持虚拟 PS5 USB 音频触觉和 Pro1／Pro2 体感。延迟统计仅覆盖软件处理过程，蓝牙回报率未提升。

[Release notes](RELEASE_NOTES.md) · [FAQ](docs/troubleshooting.md) · [兼容性](docs/features.md)

## 界面预览

### 背键与 C 键

![Switch 2 Pro 的 GL、GR 与 C 键映射界面](docs/screenshots/mapping.png)

### 体感与进阶回馈

![体感校准、原生触觉、自适应扳机与音讯转震动设置](docs/screenshots/advanced.png)

### DualSense

![DualSense 手柄页面与图示](docs/screenshots/dualsense.png)

*以上三张是由程序离线渲染的界面示范，展示版面与控制项，不代表图中功能已完成实机连接。实测范围请以功能表为准。*

## 从源码构建

Windows x64 · Git · .NET 10 SDK · Python 3.10+

```powershell
./scripts/bootstrap.ps1
./build.ps1 -Check
./scripts/build-portable.ps1
```

## 授权与致谢

ControllerHub 整合源代码使用 **GPL-3.0-or-later**，完整授权见 [COPYING](COPYING)。本项目建立在以下开源工作之上：

- [HIDMaestro](https://github.com/hifihedgehog/HIDMaestro) 2.4.2
- [DS4Windows](https://github.com/hbashton/DS4Windows)：手柄输入、装置生命周期与回馈基础。
- [PRO2 Bridge](https://github.com/LeonChrome/XinHeLianSheng-Pro2-Bridge)：早期协议参考。
- [NS2ProCon](https://github.com/ErenYaeger999/NS2ProCon)：Switch 2 Pro 手柄图例的来源。
- [Gamepad Asset Pack](https://github.com/AL2009man/Gamepad-Asset-Pack)：DualSense 图片，Al. Lopez。
- [HidHide](https://github.com/nefarius/HidHide)：可选的实体 HID 隐藏功能。

各元件保留自己的授权；版本、哈希、对应源代码与图片声明见 [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md)、[DEPENDENCIES.lock.json](DEPENDENCIES.lock.json) 与 [图片授权](docs/artwork.md)。这是独立社群专案，并非 Nintendo、Sony 或 Microsoft 的官方软件。
