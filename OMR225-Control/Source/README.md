# OMR225 Control

[English](README.en.md) · 繁體中文

介面預設跟隨 Windows 顯示語言。左下角可手動選擇繁體中文、簡體中文、English、한국어、Українська、Español、Русский、日本語或 Français。重開程式後套用。法國、加拿大等法語地區共用法文。尚未收錄的語言使用英文。翻譯收錄於 `locales/`，建置時嵌入執行檔。

Windows 原生滑鼠設定工具的 **0.1 預覽版**。介面參考 Options+ 的裝置設定流程與 G HUB 的功能分頁，為 Acer OMR225 重新整理操作方式。這一版尚未達到原廠軟體的完整功能，專案以容易閱讀、修改及後續移植為目標。

這是獨立開發專案，並非 Acer、DELUX 或 Logitech 的官方軟體。原始碼採 MIT 授權。

## 目前範圍

- Windows 10／11 原生 WPF 深色介面，使用 .NET Framework 4.8。
- `.psf` 匯入、另存副本、重新載入與重新命名，保留未知欄位、原始編碼、混合換行及巨集資料。
- 開啟時建立原廠九項預設指派的草稿。可直接編輯、另存設定檔或套用完整按鍵配置。
- 燈光亮度與速度採四檔滑桿。回報率可選 125／250／500／1000 Hz。
- 有線燈光頁收錄原版選單的八項。混彩流光、呼吸、單色常亮與關燈有內嵌韌體對應。霓虹、跑馬、混彩常亮、七彩波浪沿用原版選單的指令，實機效果待驗證。
- 呼吸與單色常亮沿用目前 DPI 檔位的指示色。點選色格後，套用時會統一全部 DPI 檔位的指示色。也可輸入自訂色碼。
- 嚴格辨識有線 OMR225 的 USB `04f3:026e`；不把第一支滑鼠或 Logitech G502 當作目標。
- 裝置診斷會呈現存取失敗，不能把「沒有權限」當成「裝置不存在」。
- 已實作受身分與報告能力檢查保護的連線狀態查詢及硬體回報率設定路徑；套用前要求有效即時狀態，套用後以即時狀態核對，不能只憑傳送成功或 ACK 宣稱生效。
- 接收器配對、韌體更新及新的手勢／自動化功能不在這版範圍內。Apple Silicon 版的 SwiftUI 原始碼與打包腳本另放在 `OMR225-Control-macOS`，尚待 Mac 實機建置與驗證。

| 項目 | 0.1 狀態 |
|---|---|
| 按鍵指派 | 九項控制可編輯、另存或經 USB 傳送完整按鍵表。支援錄入組合鍵、媒體控制、Home／End、剪取工具與啟動本機程式。保留實體左鍵。實機寫入待驗證 |
| 燈光 | 八種選單模式。單色常亮與呼吸可選色或輸入 HEX，實際燈色與動畫待實機確認 |
| 回報率 | 可編輯設定檔；具防護的硬體套用程式路徑已完成，實機寫入尚未驗證 |
| DPI 槽位 | 可檢視與保留來源資料；感測器數值轉換未完成驗證，因此不編輯實體 DPI 值 |
| 巨集 | 可錄入、排序與編輯步驟延遲，另存草稿，或透過 USB 明確上傳到板載槽位 0。實際播放與斷電保存待驗證 |
| 電源等其他原廠功能 | 尚未提供完整編輯，未知欄位會保留 |
| BT1／BT2／BT3 記住的主機名稱自動顯示 | 調查中，尚無已驗證的主機對應查詢；不以本機名稱或人工別名冒充自動讀取 |

**設定檔可編輯，不代表設定已寫入滑鼠。** 原生互動介面已成功取得 OMR225 的裝置中繼資料並核對 `04f3:026e`，未將同時連接的 G502 納入目標。命令列受限環境曾回報 HID 存取被拒，不能把該結果延伸為原生 App 一律不可存取。目前尚無 feature 設定寫入成功或斷電保存的實機結果；未確認的回應不顯示套用成功。

完整驗證狀態與手動測試方式見 [TESTING.md](docs/TESTING.md)，模組責任與裝置通訊邊界見 [ARCHITECTURE.md](docs/ARCHITECTURE.md)。

開發期間新增的低電量雙階段警示、DPI 提示及通知閃燈需求，見 [LIGHTING-FEATURES.md](docs/LIGHTING-FEATURES.md)。這些尚未接上硬體；通知功能會預設關閉，休眠狀態不明時不喚醒滑鼠。

## 介面操作

- **按鍵配置**可點滑鼠圖上的編號，也可切到「九鍵總覽」查看草稿的全部指派。點選其中一列，在右側修改動作，總覽會同步更新。將游標停在該列可查看完整名稱。
- **燈光效果**提供 18 個色格及六位 HEX 色碼。單色常亮與呼吸模式會在滑鼠圖上靜態預覽自訂燈色。勾選統一顏色並套用會覆蓋全部 DPI 檔位的指示色。切換分頁會保留選擇，載入設定檔或重開程式會重設預覽。這些預覽值不會隨「另存設定」保存。
- **巨集**頁在空白時提示如何錄入第一步。選取步驟後才可修改延遲或刪除，移動按鈕會依位置啟用。再按一次錄入按鈕即可取消等待輸入。
- **套用與另存**分開操作。帶滑鼠圖示的綠色按鈕會向裝置傳送設定。套用按鍵配置前會再次確認，因為會覆蓋全部九項指派。右下角「另存設定」只會匯出 `.psf` 副本。

## 技術架構

- **語言與執行環境**：以 C# 5 撰寫，目標為 Windows x64 上的 .NET Framework 4.8。
- **Windows 介面**：使用 WPF。主視窗版面以 `src/Omr225.App/Shell.xaml` 定義，互動邏輯及各設定頁由 C# 建立。
- **滑鼠通訊**：C# 透過 P/Invoke 呼叫 Windows 原生 API。SetupAPI 用來列舉 HID 裝置，Windows HID API 用來查詢裝置能力及讀寫 HID 報告。
- **建置**：PowerShell 腳本 `build.ps1` 呼叫 .NET Framework 隨附的 C# 編譯器，無需還原 NuGet 套件。

## 建置與測試

```powershell
# 在專案資料夾開啟 PowerShell
.\build.ps1

# 執行不存取實體硬體的回歸測試
.\build.ps1 -Test

# 在新的 STA PowerShell 工作階段離線檢查 WPF 操作
.\tests\InterfaceTests.ps1 -Locale zh-TW
```

輸出在 `dist\OMR225-Control.exe`，執行時保留旁邊的 `.exe.config`。若系統原則不允許執行本機 PowerShell 腳本，先檢查自己的執行原則與組織規範，不需要全域降低執行原則。

```powershell
# 一般啟動
.\dist\OMR225-Control.exe

# 預先載入自己的設定檔
.\dist\OMR225-Control.exe --profile 'C:\path\my-profile.psf'

# 只匯出目標裝置中繼資料；不傳送設定
.\dist\OMR225-Control.exe --diagnose 'C:\path\diagnostics.txt'

# 離線繪製自身介面，不開啟可見視窗、不偵測硬體
.\dist\OMR225-Control.exe --profile 'C:\path\my-profile.psf' --render-preview '.\preview.png' --page Buttons
```

## 設定檔使用原則

1. 從原 Acer 軟體匯出或選取自己的 `.psf`，保留原件。
2. 在新介面載入與修改支援的項目。
3. 另存新檔；工具不覆寫載入來源，匯出前要求至少保留一個左鍵指派。
4. 由原軟體匯入副本並確認原廠欄位。可編輯巨集草稿使用 OMR225 Control 的 `Omr225ControlMacroV1` 欄位，應在 OMR225 Control 開啟。
5. 按鍵、燈光、回報率與巨集有各自的硬體套用操作。

## 指派按鍵與巨集

滑鼠無法回報目前的按鍵配置。每次套用後，程式會把送出的九項配置與巨集草稿記在 `%LOCALAPPDATA%\OMR225-Control\last-applied.psf`，下次直接開啟時從這份配置繼續編輯。刪除該檔案即可回到原廠預設。原廠舊設定檔只包含六項按鍵，缺少的項目會以原廠預設補上並顯示名稱，匯入本身不改動檔案內容。

在「按鍵配置」選取控制項後，可選擇預設動作，或使用「錄入鍵盤按鍵」錄入一個按鍵或組合鍵。預設動作包括音量、靜音、播放／暫停、上一首、下一首、停止播放、Home／End、剪下／複製／貼上（`Ctrl+X/C/V`）與 Windows 剪取工具（`Win+Shift+S`）。「套用按鍵配置至滑鼠」會傳送完整九項配置，實體左鍵須維持左鍵。

Mac 版的對應預設使用 `⌘X/C/V` 和 `⌘⇧5`。板載按鍵保存的是實際 HID 鍵碼，換作業系統後會繼續送出同一組合鍵。要切換成另一套預設，請在目標平台重新套用按鍵表。手動錄入的組合鍵會保留原鍵值。

使用「選擇要開啟的軟體」指定本機 `.exe`，再套用按鍵配置。滑鼠依控制項送出 Ctrl+Alt+Shift+F2 至 F9，執行中的 OMR225 Control 收到後啟動程式。鍵盤按同一組合鍵也會啟動。程式路徑保留在本次執行的記憶體中，重開 App 或載入設定檔後需重新選擇。

在「巨集」逐步錄入按鍵或組合鍵，調整順序、刪除步驟及設定每步完成後的延遲（0–4095 ms）。每個草稿最多 24 步，板載編碼最多 125 個按下與放開事件。頁面會顯示目前用量，超過時無法再加入步驟。匯出 `.psf` 時，草稿會保存至 OMR225 Control 專用欄位，原廠巨集區塊會保留在檔案中。

「寫入並指派巨集」須透過 USB，選擇實體左鍵以外的控制項並確認。**上傳會先清除滑鼠的板載巨集區域**，將新巨集寫入槽位 0，最後傳送目前的九項按鍵配置。原本指向槽位 0 的按鍵會執行新巨集。若傳輸在清除後中斷，先前的板載巨集可能已被清除。韌體有寫入快閃記憶體的路徑，仍需實機確認播放與斷電保存。

程式不附帶原廠 EXE、DLL、皮膚、韌體映像或使用者巨集。原廠檔案僅作本機研究參照，不是專案的再散布內容。

## 原始碼導覽

```text
src/
  Omr225.Core/       設定檔格式與協定資料模型，不依賴 WPF
  Omr225.Windows/    Windows HID 列舉、身分驗證、原生通訊
  Omr225.App/        WPF 介面與使用者操作流程
tests/
  CoreTests.cs      無測試框架相依的回歸測試入口
  InterfaceTests.ps1  離線操作 WPF，檢查按鍵、燈光、巨集與回報率
docs/
  ARCHITECTURE.md   模組與資料流
  CONTRIBUTING.md   修改方式與審查重點
  TESTING.md        自動與手動驗證、已知限制
```

For contributors: identifiers and API comments use English where it improves code searchability. User-facing strings and primary documentation use Traditional Chinese. Keep profile serialization, USB framing, and UI code separate; never add a generic HID sender or broaden device matching to make a test pass. See [CONTRIBUTING.md](docs/CONTRIBUTING.md).

## 技術參考

- [Microsoft：使用者空間 HID collection](https://learn.microsoft.com/windows-hardware/drivers/hid/opening-hid-collections)
- [Microsoft：HidD_GetAttributes](https://learn.microsoft.com/windows-hardware/drivers/ddi/hidsdi/nf-hidsdi-hidd_getattributes)
- [Microsoft：HID 報告傳送](https://learn.microsoft.com/windows-hardware/drivers/hid/sending-hid-reports)

其他滑鼠或晶片家族的公開協定只能作比較材料。相同 VID、晶片或公版介面不代表相同的設定封包。
