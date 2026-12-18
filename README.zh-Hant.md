# ControllerHub 1.2.0 · Windows 11 x64

[English](README.md) · [简体中文](README.zh-Hans.md) · [繁體中文](README.zh-Hant.md)

透過 USB 或藍牙連接 Switch 2 Pro 或 DualSense，調整按鍵映射、震動和體感校準。Switch 2 Pro 可自訂 GL、GR 和 C 鍵。

## 快速開始

1. [下載 Windows x64 便攜版](https://github.com/MostimaJK/ControllerHub/releases/download/v1.2.0/ControllerHub-v1.2.0-portable-win-x64.exe)，開啟後選擇手柄與連接方式。
2. 選擇 Xbox、PS5、Pro1 或 Steam / Pro2。建議先用 Xbox 測試，連接成功後再開啟遊戲。
3. 預設顯示英文。前往 **Settings & logs → Language** 切換語言，程式會記住選擇。

## 版本說明

下載單一 EXE 即可執行，內建 .NET 10。首次啟動使用 Windows 內建的 tar.exe 解壓至本機快取。

四種輸出均使用 HIDMaestro 2.4.2，已移除 VIIPER。保留既有映射，低延遲輸出持續啟用。僅測試實體輸入無需安裝驅動程式。每台尚未安裝驅動程式的電腦首次使用虛擬輸出時，程式會詢問是否安裝。確認後需管理員授權，驅動程式會將本機產生的簽署憑證加入系統的受信任根憑證和受信任發行者。HidHide 為選用功能，需另行下載。

暫不支援虛擬 PS5 USB 音訊觸覺和 Pro1／Pro2 體感。延遲統計僅涵蓋軟體處理過程，藍牙回報率未提高。

[Release notes](RELEASE_NOTES.md) · [FAQ](docs/troubleshooting.md) · [相容性](docs/features.md)

## 介面預覽

### 背鍵與 C 鍵

![Switch 2 Pro 的 GL、GR 與 C 鍵映射介面](docs/screenshots/mapping.png)

### 體感與進階回饋

![體感校準、原生觸覺、自適應扳機與音訊轉震動設定](docs/screenshots/advanced.png)

### DualSense

![DualSense 手柄頁面與圖示](docs/screenshots/dualsense.png)

*以上三張是由程式離線渲染的介面示範，展示版面與控制項，不代表圖中功能已完成實機連接。實測範圍請以功能表為準。*

## 從原始碼建置

Windows x64 · Git · .NET 10 SDK · Python 3.10+

```powershell
./scripts/bootstrap.ps1
./build.ps1 -Check
./scripts/build-portable.ps1
```

## 授權與致謝

ControllerHub 整合原始碼使用 **GPL-3.0-or-later**，完整授權見 [COPYING](COPYING)。本專案建立在以下開源工作之上：

- [HIDMaestro](https://github.com/hifihedgehog/HIDMaestro) 2.4.2
- [DS4Windows](https://github.com/hbashton/DS4Windows)：手柄輸入、裝置生命週期與回饋基礎。
- [PRO2 Bridge](https://github.com/LeonChrome/XinHeLianSheng-Pro2-Bridge)：早期協定參考。
- [NS2ProCon](https://github.com/ErenYaeger999/NS2ProCon)：Switch 2 Pro 手柄圖例的來源。
- [Gamepad Asset Pack](https://github.com/AL2009man/Gamepad-Asset-Pack)：DualSense 圖片，Al. Lopez。
- [HidHide](https://github.com/nefarius/HidHide)：可選的實體 HID 隱藏功能。

各元件保留自己的授權；版本、雜湊、對應原始碼與圖片聲明見 [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md)、[DEPENDENCIES.lock.json](DEPENDENCIES.lock.json) 與 [圖片授權](docs/artwork.md)。這是獨立社群專案，並非 Nintendo、Sony 或 Microsoft 的官方軟體。
