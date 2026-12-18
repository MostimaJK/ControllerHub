# ControllerHub 1.2.0 本地延迟对照

2026-12-18，Windows x64，HIDMaestro Xbox。优化前后均使用 1.2.0 监测代码，同机先旧后新，再新后旧，各 6 轮。每行取各轮分位数的中位数，单位 ms。

| 计时终点 | 版本 | P50 | P95 | P99 |
|---|---|---:|---:|---:|
| 管道提交完成 | 原版 | 0.15235 | 0.36535 | 0.60995 |
| 管道提交完成 | 优化 | 0.05310 | 0.10730 | 0.17905 |
| XInput 读回 | 原版 | 0.41330 | 0.88325 | 1.14805 |
| XInput 读回 | 优化 | 0.39615 | 0.71270 | 0.90255 |

使用 scripts/test-hidmaestro.ps1 -Bridge。合成 Xbox 报告进入生产输出队列，经过真实辅助进程与驱动。提交计时从入队开始，包含每轮全部 112 帧。XInput 从调用 Submit 前开始，交替发送按下与松开，预热 10 次后记录 100 次，读回后 Sleep(4)，超时不补发。每版 600 次计入读回统计，全部观察到预期状态。每轮释放槽位，无过期丢弃或队列溢出。测试轮数有限，首轮和系统负载会影响尾延迟。

空闲写入器直接接收唤醒，管道同步完成时跳过额外的完成端口调度。挂起的写入仍等完成或取消后才能复用内存。仅 HIDMaestro 启用。

这些测量不包含实体手柄、USB 或蓝牙传输、映射前处理、游戏及屏幕响应。监测页面在有实体输入时从更早的接收时间戳计时，不能直接与表内提交耗时比较。

## 性能模式与蓝牙

输出固定使用直接唤醒和重叠管道写入，保留超时和松键保护。

Windows 11 原生 BLE 的高吞吐预设在本机返回最小和最大连接间隔均为 12 个单位，即 15 ms。Windows 还提供均衡预设，本机返回 30～60 ms。软件请求高吞吐，避免强制放慢无线连接。性能页显示已连接的 Switch 2 Pro 的协商值和实际报告间隔。无法读取时显示横线。连接事件频率与新报告频率应分开看。

- [Windows 高吞吐参数](https://learn.microsoft.com/en-us/uwp/api/windows.devices.bluetooth.bluetoothlepreferredconnectionparameters.throughputoptimized)
- [读取当前连接参数](https://learn.microsoft.com/en-us/uwp/api/windows.devices.bluetooth.bluetoothledevice.getconnectionparameters)
- [间隔单位](https://learn.microsoft.com/en-us/uwp/api/windows.devices.bluetooth.bluetoothleconnectionparameters.connectioninterval)
2026-12-18 实机只读输入测试。Switch 2 Pro 使用原生蓝牙，高吞吐请求被接受，协商间隔 15 ms。预热 2 秒后测 10 秒，66.63 Hz，666 个间隔，平均 15.0002 ms，P50 14.9921 ms，P95 15.4301 ms，P99 15.9407 ms，标准差 0.4996 ms。未测到超过两倍中位间隔的样本。
