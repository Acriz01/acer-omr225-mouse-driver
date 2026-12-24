# 修改與貢獻指南

本專案預留未來公開及由其他使用者修改的可能性。原始碼採 MIT 授權。公開再散布前，仍應由專案擁有者確認來源素材與第三方條款。

## 開發原則

- 先看 `ARCHITECTURE.md`，再修改對應模組。
- 保持 C# 5／.NET Framework 4.8 相容，新增外部套件前說明其必要性與授權。
- 命名應表達資料是設定檔、原始報告、已驗證硬體值，還是畫面暫存值。
- 註解解釋原因與協定證據，例如為何必須保留重複巨集區塊、何時需要驗證 handle 身分；避免逐行翻譯程式。
- 不將硬體位元組散落在按鈕事件中。新增設定必須同時有資料模型、編解碼與錯誤處理。
- UI 文案以繁體中文為主，保持一致。技術名稱與搜尋導向的 API 註解可用英文。

## 增加或調整功能

對既有功能先確認原程式行為，再提供獨立證據：裝置型號、連線模式、VID/PID、報告能力、讀寫格式與驗證方式。不能只因語言檔中有開關名稱就宣稱硬體支援。

對設定檔變更，確認未知欄位、BOM、巨集陣列和其他區段不被修改。對裝置通訊變更，確認錯誤路徑會停止，而不是改寫另一個端點。

第一版不包含新手勢、雲端服務、額外自動化、接收器配對或韌體更新。擴充這些範圍時應另行討論架構與驗證。

## 提交前檢查

1. 執行 `build.ps1 -Test`，確認離線回歸測試通過。
2. 手動檢查修改頁面的文字、焦點、縮放、空狀態及失敗狀態。
3. 若變更裝置協定，清楚記錄哪些部分僅靜態確認、哪些已在實體 OMR225 驗證。
4. 文件說明新增行為與限制；不要讓 README 宣稱超過測試範圍。
5. 確認提交內容沒有原廠 EXE／DLL／韌體、個人巨集、序號或不必要的裝置 instance path。

## 協定程式的特別要求

- 裝置路徑與 handle 屬性的雙重身分檢查不可移除。
- 不能以「抓不到目標」為由改成第一個 HID、第一支滑鼠或放寬 VID/PID。
- 不提供任意 report 傳送 UI。
- 長度、Report ID、命令與 checksum 必須有對應證據與失敗測試。
- 自動測試不寫入真實硬體。硬體測試要與離線測試分開，記錄裝置與原始設定。

## For external contributors

Please describe the concrete behavior change, the device/transport you tested, and the evidence for any protocol constants. Preserve opaque profile data and device identity checks. This repository does not bundle vendor software or firmware. The source code is available under the MIT License. A public contribution workflow will be added if the owner chooses to publish the project.
