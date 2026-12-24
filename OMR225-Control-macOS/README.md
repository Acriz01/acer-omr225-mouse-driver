# OMR225 Control for macOS

[English](README.en.md) · 繁體中文

Apple Silicon 的 SwiftUI 預覽版，透過 IOKit 操作 Acer OMR225 有線滑鼠。這次在 Windows 製作原始碼及打包腳本。首次編譯、啟動與硬體驗證需在 Apple Silicon Mac 上完成。

## 目前範圍

- macOS 13 以上，目標架構 `arm64`。
- 透過 USB 資料線辨識 `04F3:026E` 的 OMR225。
- 提供九項控制的按鍵配置、macOS 快捷鍵、燈光及 125／250／500／1,000 Hz 回報率設定。
- 實機套用結果及斷電保存待驗證。Windows `.psf` 匯入、板載巨集編輯及無線設定留待後續版本。

## 介面操作

側欄用圖示搭配文字標示各頁。按鍵配置一次列出九項指派，左鍵旁的鎖頭表示保留原功能。其餘各列都可直接選動作。草稿保存在這台 Mac，確認套用後才會向滑鼠傳送完整按鍵表。

燈光頁會依效果停用無法使用的亮度或速度控制。單色常亮與呼吸可選擇統一 DPI 指示色，套用後會覆蓋全部檔位的顏色。視窗底部會顯示通訊進度及錯誤提示。打包腳本會將多尺寸圖示 `Omr225.icns` 放入應用程式。

## 語言與快捷鍵

介面預設採 macOS 的首選語言。可切換繁體中文、簡體中文、英文、韓文、烏克蘭文、西班牙文、俄文、日文及法文。其他語言回退英文。

剪下、複製、貼上分別為 `⌘X`、`⌘C`、`⌘V`，截圖預設為 `⌘⇧5`。Windows 和 macOS 的按鍵預設使用各自的鍵碼。滑鼠會繼續送出已寫入的組合鍵，換系統時需在對應版本重新套用。 [Apple 鍵盤快速鍵](https://support.apple.com/guide/mac-help/keyboard-shortcuts-mchlgtd_kbd01/mac) · [Apple 截圖說明](https://support.apple.com/en-euro/guide/mac-help/mh26782/mac)

## 在 Apple Silicon Mac 建置

1. 把整個 `OMR225-Control-macOS` 資料夾複製到 Mac。
2. 使用 Swift 5.9 或更新的工具鏈。若尚未安裝 Xcode 或相容的 Command Line Tools，在原生 Terminal 執行 `xcode-select --install`。 [Apple 安裝說明](https://developer.apple.com/documentation/xcode/installing-the-command-line-tools/)
3. 在專案資料夾執行下列指令。

```bash
/bin/bash build-app.sh
open 'dist/OMR225 Control.app'
```

腳本建置 `arm64` 執行檔，將語系資源打包到 `Contents/Resources/Locales`，並完成 ad hoc 簽章與驗證。重建時，腳本先準備新 bundle，再替換輸出，上一個版本保存在 `dist` 內的 `.omr225-previous.*` 資料夾。

可在專案資料夾執行 `swift test`，離線檢查 macOS 快捷鍵、設定封包 checksum 及系統語言選擇。

建置完成後，可以將整個 `dist/OMR225 Control.app` 複製到「應用程式」或另一台相容的 Apple Silicon Mac。`.app` 本身包含執行檔和語系資源。ad hoc 簽章用於本機開發。若要對外發佈，請使用 Developer ID 簽章與 Apple 公證流程。 [Apple 發佈說明](https://developer.apple.com/developer-id/)

## 專案來源

程式使用獨立撰寫的 SwiftUI 介面與 IOKit 通訊。原廠執行檔、韌體及參考專案的原始碼皆未收錄。 [IOKit HID 報告 API](https://developer.apple.com/documentation/iokit/1588656-iohiddevicesetreport) · [同型號的公開協定筆記](https://github.com/totoanew/acer-omr225-pro-macos/blob/main/docs/PROTOCOL.md)
