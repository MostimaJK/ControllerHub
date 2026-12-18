# Changelog

## 1.2.0 · 2026-12-18

- Ship one self-contained EXE with optional first-use driver installation.
- Remove VIIPER, streamline output and expose software timing. See [migration limits](RELEASE_NOTES.md).

## 1.1.0 · 2026-12-17

- Added controller detection, Smooth Tabs, faster USB reconnects and HIDMaestro as the default output.

## 1.0.0 · 2026-11-26

ControllerHub now opens in English on first launch and remembers your language selection. See the [English and Traditional Chinese release notes](RELEASE_NOTES.md).

- 新增 WebView2 主介面、三階段連接狀態、Lucide 圖示和三語設定頁。保留原生 WPF 及 Electron 原始碼入口。


## 0.3.4 Preview — 2026-11-01

- 移除主介面的開發浮水印／進階測試標示，更新三語言說明、README 與最新下載入口。

### 清理結果與重連保護

- 虛擬輸出清理後重新查核本次 USB/IP 連接埠；尚未消失時保留復原記錄並回報失敗，不再吞掉移除錯誤。
- 端點比對限制為 loopback、相同服務埠及精確 bus/device，避免將 1-10 誤當 1-1。
- 實體輸入關閉失敗時保留資源所有權；清理失敗後阻止原引擎自動重連，避免疊加工作階段。
- 新增移除失敗、假成功、暫時失敗恢復、端點隔離及實體關閉失敗的回歸檢查。


## 0.3.3 Preview — .NET 10 與高頻路徑優化

- 主程式、輸入依賴與測試改用 .NET 10 Windows；SDK／便攜 runtime 固定為 10.0.403／10.0.14，修正上游 WPF／WinForms 同名選單類型的編譯衝突。
- 用固定容量環形緩衝取代逐份配置的鏈結節點；生產端槽位與非同步傳送緩衝分開所有，保持鬆鍵順序、期限與取消語義。
- 重用映射狀態與編碼緩衝，移除這兩段的每份封包配置；保留上游輸入快照的獨立所有權。
- 合併喚醒不再反覆拋出 SemaphoreFullException；無輸入時採事件等待，一個重用的計時器負責斷流保護，寫入期限也重用取消來源。
- 最小化時暫停介面數值刷新、延後頁面重建；遊戲配置輪詢保持獨立運作。
- 新增可重跑的離線性能比較與測試記錄；微基準不代表遊戲幀率或端到端延遲。

## 0.3.2 Preview — 輸入延遲修正，待遊戲驗收

- 以即時狀態緩衝取代 256 份封包 FIFO：合併重複按住及搖桿／體感狀態，保留未過期的按下、鬆開順序，避免鬆鍵排在舊狀態後方。
- 不重播超過 40 ms 的舊輸入歷史；150 ms 沒有新輸入時先輸出中立狀態，資料恢復後再接回。持續寫入超過 100 ms 則停止本次輸出，避免無限累積。這些是管理程式門檻，非硬即時或遊戲延遲保證。
- 保留 Switch 2 Windows 通知／原生讀取完成的 QPC 時間，不將延後排出的藍牙資料重新標記為新輸入。
- 診斷加入扳機、輸出佇列、過期略過、保護清空及寫入耗時統計；加入有限的 Xbox 扳機讀回測試。

## 0.3.1 Preview — 本機修正，基本切換已驗收

- 修正 Switch 2 Pro USB 結束時，將可重試的停止震動寫入提前判為釋放失敗；在原本退出期限內完成精確取消／排空與同一份停止封包重試。
- 進階回饋的暫時退役交接由實體生命週期給出最終結果，不再提前把清理標記為失敗；其他錯誤仍保留。
- 增加同一引擎的四種輸出模式反覆連接／斷開實機測試入口，以及持續 USB 錯誤的重新插線提示。
- 使用者已確認同一視窗中的斷開／模式切換／重新連接正常，本次未再出現「釋放未完成」。
- 持續的 USB 輸出停滯與啟動指令逾時仍待定位，詳見 [驗證記錄](docs/development/release-fix.md)。

## 0.3.0 Preview — 2026-10-31

- 發布後補充單 EXE 便攜版：包含 .NET 8.0.33、自動準備並校驗本機快取；新增對應 portable-source 附件，不改寫已發布版本 tag。

- 新增繁體中文／简体中文／English 的即時語言切換與保存，英文內嵌 Google Sans。
- 首頁標題統一為 Controller Hub；語言切換不影響控制器識別與映射。

- 修正 Windows 首次還原上游依賴時的長路徑 checkout 問題。
- 專案對外名稱統一為 ControllerHub；保留既有設定路徑與內部識別。
- Switch 2 Pro／DualSense 輸入，Xbox／PS5／Pro1／Pro2 虛擬輸出。
- 加入連接成功膠囊、電量／充電顯示、GL／GR／C 本機映射。
- 接入 Switch 2 HD、PS5 USB 觸覺與自適應扳機、六軸轉發和靜置校準。
- 加入實驗性音訊轉震動、診斷預覽、配置與恢復選項。
- 修正 UI 執行緒阻塞、輸出過早就緒、四聲道格式、HD 靜音後無法恢復及 USB 退出競態。
- 整理依賴鎖定、整合補丁、重建腳本、文件與發布包；清除過期本機產物。

此為預覽版，尚未完成的藍牙、遊戲與長時間穩定性項目見 [已知問題](docs/known-issues.md)。
