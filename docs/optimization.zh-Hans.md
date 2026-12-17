# ControllerHub 技术栈与优化顺序

## 当前结构

| 层 | 实现 | 主要入口 |
|---|---|---|
| 桌面 | Windows x64、C#、.NET 10、WPF，主界面使用 WebView2，另有 Electron 45.4.1 | Program.cs、WebViewHost.cs、desktop/shell.js |
| 输入 | 修改过的 DS4Windows、USB、蓝牙、HidHide 隐藏与恢复 | FusionInput.cs、FusionHidingJournal.cs、patches |
| 会话 | 异步任务、取消令牌、信号量、输入就绪检查 | ControllerEngine.cs |
| 输出 | VIIPER、TCP、USB/IP、XInput 检查、端口恢复记录 | VirtualOutput.cs、OutputLease.cs |
| 配置与交付 | JSON 配置与三语资源、PowerShell 构建、便携启动器 | ProfileStore.cs、Localization、scripts、ControllerHub.Portable |

## 日常使用

双击根目录 Start-ControllerHub-Fast.bat 复用本机上次 Release 构建。缺少 DLL 或项目内运行时则走原 WebView2 启动脚本。修改代码后先运行 Start-ControllerHub-WebView2.bat 重新编译。便携版有独立的启动路径。

释放失败后，若能重试，连接页主按钮变为“重试释放”。只处理本次会话未完成的实体停止和虚拟端口清理。端口仍在时保留恢复记录并阻止重连。其他清理异常仍需重启。

## 建议的下一轮工作

1. 先做可复现的计时。在 Program、WebViewHost 和 ControllerEngine 用同一单调时钟记录进程启动、界面可操作、点击连接、输入服务启动、首次有效帧、输入就绪、虚拟输出可用及释放完成。区分源码构建、快速启动和便携版。USB、蓝牙已配对、首次配对分别统计中位数、P95、失败率和重试成功率。
2. 优先验证释放。两种手柄分别做连续连接与断开、搜索中取消、拔线、休眠唤醒、重试时退出。核对虚拟设备是否消失、实体设备是否恢复可见、其他设备是否保持连接。诊断页应保留失败阶段、耗时与底层错误，并提供复制入口。
3. 连接优化。当前找到唯一匹配设备后以 25 ms 间隔检查就绪，搜索仍为 100 ms。测试枚举开销后可改为由有效帧通知就绪，保留超时和断流保护。单独测量 USB/IP 命令与后台服务启动耗时，避免盲目降低超时。
4. 界面优化。Program.cs 的状态变化会调用 Draw。先测连续状态变化时的渲染耗时和焦点丢失，再将连接卡片改为局部更新。把“已收到输入”和“游戏输出可用”分开显示，输入测试模式明确标注无需虚拟输出。释放失败时进一步区分实体输入、虚拟端口和回馈服务。
5. 架构优化。优先抽出会话状态和清理结果，统一三个界面的按钮可用条件。保留现有 C# 引擎。若跟踪表明音频重采样或数据包编码持续占用大量 CPU，再比较 .NET 优化与 Rust 原型的尾延迟、跨语言调用成本和发布复杂度。若问题集中在驱动阻塞，优先评估独立输入进程及其退出恢复机制。
