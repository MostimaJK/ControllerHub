# ControllerHub 1.2.0 · Windows 11 x64

[ControllerHub-v1.2.0-portable-win-x64.exe](https://github.com/MostimaJK/ControllerHub/releases/download/v1.2.0/ControllerHub-v1.2.0-portable-win-x64.exe) · [SHA-256](https://github.com/MostimaJK/ControllerHub/releases/download/v1.2.0/ControllerHub-v1.2.0-portable-win-x64.exe.sha256)

## English

- Run the single EXE. It includes .NET 10 and uses Windows tar.exe to prepare a local cache on first launch.
- HIDMaestro 2.4.2 replaces VIIPER for Xbox, PS5, Pro1 and Steam / Pro2. Saved mappings are retained. Low-latency output is always active.
- Physical input testing needs no driver. On each PC without HIDMaestro, the first virtual connection offers to install it. Approval requires administrator rights and adds a locally generated signing certificate to the machine’s Trusted Root and Trusted Publishers stores. HidHide is optional and separate.
- Virtual PS5 USB audio haptics and Pro1/Pro2 motion are unavailable. Timing data measures software processing. Bluetooth report rate has not been increased.

## 简体中文

下载单个 EXE 即可运行，内置 .NET 10。首次启动使用 Windows 自带的 tar.exe 解压到本地缓存。

四种输出均使用 HIDMaestro 2.4.2，已移除 VIIPER。保留已有映射，低延迟输出始终开启。仅测试实体输入无需安装驱动。每台尚未安装驱动的电脑首次使用虚拟输出时，程序会询问是否安装。确认后需管理员授权，驱动会将本机生成的签名证书加入系统的受信任根证书和受信任发布者。HidHide 可选，需另行下载。

暂不支持虚拟 PS5 USB 音频触觉和 Pro1／Pro2 体感。延迟统计仅覆盖软件处理过程，蓝牙回报率未提升。

## 繁體中文

下載單一 EXE 即可執行，內建 .NET 10。首次啟動使用 Windows 內建的 tar.exe 解壓至本機快取。

四種輸出均使用 HIDMaestro 2.4.2，已移除 VIIPER。保留既有映射，低延遲輸出持續啟用。僅測試實體輸入無需安裝驅動程式。每台尚未安裝驅動程式的電腦首次使用虛擬輸出時，程式會詢問是否安裝。確認後需管理員授權，驅動程式會將本機產生的簽署憑證加入系統的受信任根憑證和受信任發行者。HidHide 為選用功能，需另行下載。

暫不支援虛擬 PS5 USB 音訊觸覺和 Pro1／Pro2 體感。延遲統計僅涵蓋軟體處理過程，藍牙回報率未提高。

## Earlier releases

# ControllerHub 1.1.0 · Windows 11 x64

- Automatic controller detection, expanded gamepad support and Smooth Tabs for output selection.
- Faster USB reconnection and mapping. Fixed a Switch 2 Pro startup timeout that could leave the USB interface occupied.
- Xbox, PS5, Pro1 and Steam / Pro2 now default to HIDMaestro. Existing explicit VIIPER preferences are preserved.

**Downloads** — Choose ControllerHub-v1.1.0-portable-win-x64.exe for a single file with .NET included. The smaller win-x64.zip requires .NET 10 Desktop Runtime x64. Extract it before launching.

**Drivers** — Install [HIDMaestro 2.4.2](https://github.com/hifihedgehog/HIDMaestro/releases/tag/v2.4.2) separately on each PC for default virtual output. The first connection may prompt for elevation. VIIPER fallback requires usbip-win2 Client. Use VIIPER for Pro1/Pro2 motion or PS5 USB audio haptics. Hardware and game compatibility varies.

## 中文说明

新增手柄自动识别、更多手柄类型及滑动输出选择器。优化映射和 USB 重连，修复 Switch 2 Pro 初始化超时后接口可能持续被占用的问题。

便携 EXE 自带 .NET。新电脑使用默认虚拟输出需另装上方 HIDMaestro 驱动。VIIPER 需安装 usbip-win2 Client，适用于 Pro1/Pro2 体感和 PS5 USB 音频触觉。首次连接可能需要管理员确认。

---

# ControllerHub 1.0.0

Connect a Switch 2 Pro Controller or DualSense to Windows 11 x64. The new WebView2 interface shows the progress of device discovery, connection and input initialization. A green check confirms when game output is ready. First launch uses English. Choose Simplified or Traditional Chinese in **Settings & logs → Language**. Existing language preferences are respected.

### Downloads

- **ControllerHub-v1.0.0-portable-win-x64.exe** includes the .NET runtime. Run the EXE directly.
- **ControllerHub-v1.0.0-win-x64.zip** requires the .NET 10 Desktop Runtime x64. Extract the whole ZIP, then run ControllerHub.exe.
- Each download has a matching SHA-256 checksum. Virtual gamepad output requires the usbip-win2 Client driver, installed separately.

Xbox, PS5, Pro1 and Steam / Pro2 output modes are available. Advanced feedback depends on the game and connection method. DualSense Bluetooth, long-running audio and performance, and HidHide still need further hardware validation.

---

## ControllerHub 1.0.0 發布說明

在 Windows 11 x64 上連接 Switch 2 Pro 或 DualSense 手柄。新版 WebView2 介面依序顯示搜尋裝置、建立連線及初始化輸入的進度。綠色勾號表示遊戲輸出已就緒。首次啟動預設使用英文，可在 **Settings & logs → Language** 切換為繁體中文或簡體中文。更新後會沿用已儲存的語言。

### 下載

- **ControllerHub-v1.0.0-portable-win-x64.exe** 已包含 .NET 執行階段，可直接執行。
- **ControllerHub-v1.0.0-win-x64.zip** 需要 .NET 10 Desktop Runtime x64。請完整解壓縮後執行 ControllerHub.exe。
- 各下載檔案均附 SHA-256 校驗碼。使用虛擬手柄輸出時，請另行安裝 usbip-win2 Client 驅動程式。

提供 Xbox、PS5、Pro1 及 Steam / Pro2 四種輸出模式。進階回饋功能取決於遊戲與連線方式。DualSense 藍牙、長時間音訊與效能，以及 HidHide 仍待進一步實機驗證。
