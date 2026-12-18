# 單 EXE 便攜版

從 Release 下載對應版本的 **ControllerHub-v<版本>-portable-win-x64.exe** 後即可執行，不需要手動解壓，也不需要另外安裝 .NET 10 Desktop Runtime。目標系統仍為 Windows 11 x64；小型解壓啟動器使用 Windows 內建的 .NET Framework 4.x 及支援 XZ 的系統 tar.exe。

## 啟動與設定

第一次開啟會顯示準備視窗，將完整應用程式、.NET 10.0.14、後端與授權解壓到：

```text
%LOCALAPPDATA%/ControllerHub/Portable/<payload-hash>/
```

之後會校驗並重用該版本快取。準備完成後啟動器立即退出，日常使用時不會多保留一個啟動器程序。不同內容使用不同快取，避免覆寫使用中的檔案。

既有偏好與遊戲配置仍在 `%LOCALAPPDATA%/ControllerFusion`。此處的「便攜」表示應用程式免安裝，並不表示設定會跟著 EXE 在不同電腦間搬移。

## 驅動與體積

HIDMaestro 系統驅動仍需首次安裝；有線與藍牙來源都可能使用虛擬 USB 輸出。驅動隨 EXE 提供，首次連接時確認安裝，詳見[安裝指南](install.md)。HidHide 維持可選。

便攜版以 XZ 整包壓縮，保留應用所需 .NET 程式庫。可選的 HidHide 安裝程式另外提供，已安裝的 HidHide 仍可直接使用。

完整退出程式後，可手動清理對應版本快取；下次啟動會重新準備。若偵測到檔案損壞，啟動器會在沒有該版本主程式執行時重新解壓，舊快取保留為 `.previous-*`，不直接刪除其中檔案。

## 原始碼與重建

建置另需 Python 3.10+（含標準庫 lzma），使用者無需安裝 Python。請取得與 EXE 相同版本的原始碼。既有 v0.3.0 portable-source 附件對應舊 .NET 8 版；v1.2.0 使用同一 Release 的對應原始碼與 .NET 10.0.14。

在 Windows、PowerShell 7、Git、.NET 10 SDK 環境執行：

```powershell
./scripts/bootstrap.ps1
./scripts/build-portable.ps1
```

腳本會還原 lock 中固定的 .NET runtime，發佈完整自包含 payload，保留其授權，再用 Windows 內建 .NET Framework 編譯器產生單 EXE 及 `.sha256`。`Directory.Build.targets` 僅在便攜打包參數存在時釘選 runtime；開發建置不受影響。

## 驗證範圍

已驗證路徑越界與重複項拒絕、檔案／整包雜湊、快取修復、並行啟動、中文／空格／引號參數、首次／再次啟動。單 EXE 內可執行離線檢查與介面驗證，並確認 coreclr／hostfxr 從解壓目錄載入。這些不代表新增的實體手柄、遊戲或驅動驗收。
