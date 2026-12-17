# ControllerHub 1.1.0 本机性能记录

2026-12-18，Windows x64，.NET 10.0.14，Release。基线为本轮优化前的工作区版本，使用相同测量代码。速度倍数按旧耗时除以新耗时计算。

## Switch 2 Pro USB → HIDMaestro Xbox

手柄已插入。从调用 ControllerEngine.Run 开始，直到新 XInput 槽位可读且输出就绪。保持 350 ms 检查输入，取消并等待清理成功，再间隔 500 ms 连接。关闭自动切换、配置联动、自动重连、隐藏及音频震动。未计入打开主窗口、插线或游戏渲染。

| 同组对照 | 优化前 | 优化后 | 速度倍数 |
|---|---:|---:|---:|
| 每个进程第 1 次 | 4757 ms | 2627 ms | 1.81× |
| 第 2～5 次中位数 | 3159 ms | 851 ms | 3.71× |

首次连接只有一对数据，包含辅助进程启动，可能受系统授权耗时影响。最终版分两组运行 12 和 15 次，共 27 次成功并通过引擎清理检查。去掉两组各自首次后，25 次中位数 847 ms，范围 709～2934 ms。第二组第 12 次 USB 初始化命令超时，确认命令结束及输入静止后释放复合设备，重新发现成功，计入统计。旧实现曾在同类超时后等满 35 秒。此修复限定在校准前命令超时，其他无法确认安全释放的情形仍保留保护。未实测蓝牙端到端耗时。

## 映射与编码

每项预热 1 万次，再测 7 组，每组 20 万次。新旧各 3 个进程交替执行，取各进程中位数的中位数。仅基准进程设置 DOTNET_TieredCompilation=0。单位为纳秒/次。

| 路径 | 优化前 | 优化后 | 吞吐倍数 |
|---|---:|---:|---:|
| Xbox | 40.53 | 15.35 | 2.64× |
| PS5 | 39.00 | 15.46 | 2.52× |
| Steam / Pro2 | 43.33 | 17.12 | 2.53× |
| Xbox 自定义映射及背键 | 236.25 | 49.39 | 4.78× |
| 帧缓冲往返 | 71.50 | 70.49 | 1.01× |
| 输入快照复制 | 91.01 | 117.21 | 0.78× |

自定义映射样例分配从 232 降至 0 字节/次。快照复制本轮测得变慢，默认映射已跳过不必要的复制。微基准不代表整机 CPU、无线链路或按键到画面延迟。

## 本地复测

在项目根目录执行。硬件测试需要已接入的 Switch 2 Pro USB 和 HIDMaestro 驱动，会创建并断开虚拟手柄。每次使用新的日志目录。

```powershell
$sdk = & ./scripts/resolve-dotnet.ps1
& $sdk build src/ControllerFusion.App -c Release -p:Platform=x64
$app = (Resolve-Path src/ControllerFusion.App/bin/x64/Release/net10.0-windows10.0.19041.0).Path
& $sdk build tests/ConnectionBench -c Release
Copy-Item tests/ConnectionBench/bin/Release/net10.0-windows10.0.19041.0/ConnectionBench.dll $app -Force
$out = New-Item -ItemType Directory "artifacts/run-$([guid]::NewGuid())"
& $sdk exec --runtimeconfig "$app/ControllerHub.runtimeconfig.json" --depsfile "$app/ControllerHub.deps.json" "$app/ConnectionBench.dll" $out.FullName 5 | Tee-Object "$out/physical.csv"
& {
    $previous = $env:DOTNET_TieredCompilation
    try {
        $env:DOTNET_TieredCompilation = '0'
        & $sdk "$app/ControllerHub.dll" --performance-check "$out/timing.json"
    } finally { $env:DOTNET_TieredCompilation = $previous }
}
```
