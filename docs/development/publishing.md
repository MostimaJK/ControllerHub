# GitHub 發布準備

建議倉庫名稱：`ControllerHub`。簡介可用：

> Windows controller workspace for Switch 2 Pro and DualSense, with USB/Bluetooth input, virtual gamepads, motion and haptics.

建議 topics：`controller`、`switch-2`、`dualsense`、`windows`、`wpf`、`xinput`、`haptics`。

## 原始碼

提交桌面入口 BAT、`desktop`、`src`、`docs`、`scripts`、`patches`、`licenses`、README、COPYING、CHANGELOG、THIRD_PARTY_NOTICES、DEPENDENCIES.lock.json 及 Git 設定檔。`.gitignore` 排除上游 checkout、編譯快取、發布包和本機診斷。歷史成品已移出主專案，不需要上傳。

先檢查 `git status --short`，再建立提交。公開前檢查暫存差異與截圖，確認沒有裝置識別、個人設定或機密。使用本機 GitHub CLI 核對發布帳號為 MostimaJK；本專案的倉庫為 `MostimaJK/ControllerHub`。

## 1.2.0

```powershell
./scripts/bootstrap.ps1
./build.ps1 -Check
./scripts/build-portable.ps1
```

核對版本、SHA-256、三語說明與自檢結果。標記 v1.2.0，僅上傳便攜版 EXE 和對應的 .sha256。
