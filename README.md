# OMR225 Control

[English](README.en.md) · 繁體中文

為 Acer OMR225 滑鼠重新撰寫的設定工具，用來取代原廠軟體。可調整按鍵、燈光、回報率與板載巨集，目前為 **0.1 預覽版**。

![按鍵配置畫面](OMR225-Control/preview.png)

> 這是獨立開發的專案，並非 Acer、DELUX 或 Logitech 的官方軟體。

## 功能與狀態

| 功能 | Windows | macOS（Apple Silicon） |
|---|---|---|
| 九項按鍵指派 | 有 | 有 |
| 燈光效果、亮度、速度與顏色 | 有 | 有 |
| 回報率 125／250／500／1000 Hz | 有 | 有 |
| 板載巨集錄製與寫入 | 有 | 尚無 |
| 匯入與另存 `.psf` 設定檔 | 有 | 尚無 |
| 用滑鼠按鍵開啟軟體 | 有，程式需保持執行 | 尚無 |
| 繁體中文等九種介面語言 | 有 | 有 |

- 滑鼠須以 USB 線連接，只會辨識 `04F3:026E`。設定軟體不支援藍牙與無線接收器連線。
- 寫入滑鼠的實際效果與斷電保存**尚未完成實機驗證**。
- macOS 版尚未在 Mac 上編譯或執行過。
- 寫入巨集會先清除滑鼠內原有的巨集。

## 資料夾

```text
OMR225-Control/          Windows 版
  Source/                原始碼、測試、翻譯與技術文件
  README.txt             便攜版使用說明
  preview.png            介面預覽圖
OMR225-Control-macOS/    macOS 版原始碼與打包腳本
```

倉庫只保存原始碼。執行檔由原始碼建置，不收錄原廠軟體、韌體與個人設定檔。

## 建置 Windows 版

需要 Windows 10 或 11（64 位元）與 .NET Framework 4.8，不必另外安裝開發工具。

```powershell
cd OMR225-Control\Source
.\build.ps1 -Test
.\dist\OMR225-Control.exe
```

`-Test` 會一併執行離線測試，過程不會存取滑鼠。執行檔需與旁邊的 `.exe.config` 放在一起。

## 建置 macOS 版

需要 Apple Silicon Mac、macOS 13 以上與 Swift 5.9 以上。

```bash
cd OMR225-Control-macOS
/bin/bash build-app.sh
open 'dist/OMR225 Control.app'
```

## 文件

- [Windows 版完整說明](OMR225-Control/Source/README.md)
- [macOS 版完整說明](OMR225-Control-macOS/README.md)
- [程式架構](OMR225-Control/Source/docs/ARCHITECTURE.md)
- [滑鼠通訊協定](OMR225-Control/Source/docs/PROTOCOL.md)
- [測試與已知限制](OMR225-Control/Source/docs/TESTING.md)
- [修改指引](OMR225-Control/Source/docs/CONTRIBUTING.md)

## 授權

[MIT License](LICENSE)
