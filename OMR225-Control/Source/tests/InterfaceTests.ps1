param([ValidateSet('zh-TW','zh-CN','en','ko','uk','es','ru','ja','fr')][string]$Locale='zh-TW',[int]$Width=1240,[int]$Height=780,[string]$ScreenshotDirectory)
$ErrorActionPreference='Stop'
# Exercise WPF controls in an STA process without showing a window or running the USB scan.
# Only the optional screenshot directory receives files. No device commands are invoked.
if ([Threading.Thread]::CurrentThread.GetApartmentState() -ne 'STA') {throw 'Run in a fresh PowerShell process with -STA.'}
if ($ScreenshotDirectory -and !(Test-Path -LiteralPath $ScreenshotDirectory -PathType Container)) {throw 'Choose an existing directory for screenshots.'}
Add-Type -AssemblyName PresentationFramework,PresentationCore,WindowsBase
$exe = (Resolve-Path (Join-Path $PSScriptRoot '../dist/OMR225-Control.exe')).Path
$assembly = [Reflection.Assembly]::LoadFrom($exe)
[void][System.Windows.Application]::new()
$flags = [Reflection.BindingFlags]'Static,NonPublic'
$translation = $assembly.GetType('Omr225.App.UiLanguage')
[void]$translation.GetMethod('Initialize', $flags).Invoke($null, @($Locale))
$translate = $translation.GetMethod('T', $flags)
function Get-Translation([string]$Source) { $translate.Invoke($null,@($Source)) }
$type = $assembly.GetType('Omr225.App.MainWindow')
$main = [Activator]::CreateInstance($type, [object[]]@([string]::Empty))
$window = $type.GetProperty('Window').GetValue($main)
$root = $window.FindName('PageContent')
$window.FindName('ConnectionTitle').Text = Get-Translation '介面預覽 · 未執行裝置偵測'
$window.FindName('ConnectionDetail').Text = Get-Translation '畫面數值來自指定設定檔，不代表滑鼠目前狀態。'
$panel = $window.Content
function Find-Controls($element, [Type]$controlType) {
    if ($controlType.IsInstanceOfType($element)) { $element }
    if ($element -is [System.Windows.DependencyObject]) {
        foreach ($child in [System.Windows.LogicalTreeHelper]::GetChildren($element)) {
            Find-Controls $child $controlType
        }
    }
}
function Invoke-Button($control) {
    if ($null -eq $control -or !$control.IsEnabled) { throw 'Control disabled or missing' }
    $control.RaiseEvent([System.Windows.RoutedEventArgs]::new([System.Windows.Controls.Button]::ClickEvent))
}
function Get-Button([string]$label) {
    Find-Controls $root ([System.Windows.Controls.Button]) | Where-Object Content -eq (Get-Translation $label) | Select-Object -First 1
}
function Show-Screen([string]$page) {
    Invoke-Button $window.FindName("Nav$page")
}
function Test-Layout([string]$name) {
    $panel.Measure([Windows.Size]::new($Width,$Height))
    $panel.Arrange([Windows.Rect]::new(0,0,$Width,$Height))
    $panel.UpdateLayout()
    if (!$ScreenshotDirectory) { return }
    $bitmap = [Windows.Media.Imaging.RenderTargetBitmap]::new($Width,$Height,96,96,[Windows.Media.PixelFormats]::Pbgra32)
    $bitmap.Render($panel)
    $encoder = [Windows.Media.Imaging.PngBitmapEncoder]::new()
    $encoder.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($bitmap))
    $file = [IO.File]::Create((Join-Path $ScreenshotDirectory "$Locale-$Width-$name.png"))
    try { $encoder.Save($file) } finally { $file.Dispose() }
}
Test-Layout 'buttons'
Invoke-Button (Get-Button '九鍵總覽')
$rows = @(Find-Controls $root ([System.Windows.Controls.Button]) | Where-Object Content -is [System.Windows.Controls.Grid])
if ($rows.Count -ne 9) { throw "Overview has $($rows.Count) rows" }
Invoke-Button $rows[7]
$assignment = Find-Controls $root ([System.Windows.Controls.ComboBox]) | Select-Object -First 1
$assignment.SelectedIndex = 13
$rows = @(Find-Controls $root ([System.Windows.Controls.Button]) | Where-Object Content -is [System.Windows.Controls.Grid])
if ($rows[7].Content.Children[1].Text -ne (Get-Translation '提高音量')) { throw 'Overview did not update' }
Test-Layout 'overview'
Invoke-Button $rows[0]
$left = Find-Controls $root ([System.Windows.Controls.ComboBox]) | Select-Object -First 1
if ($left.IsEnabled) { throw 'Primary button unlocked' }
Invoke-Button (Get-Button '滑鼠示意圖')
Show-Screen 'Lighting'
$swatch = Find-Controls $root ([System.Windows.Controls.Button]) | Where-Object ToolTip -eq '#00FFFF' | Select-Object -First 1
Invoke-Button $swatch
$sliders = @(Find-Controls $root ([System.Windows.Controls.Slider]))
$sliders[0].Value = 4
if ($sliders[1].IsEnabled -or $swatch.Content -ne '✓') {throw 'Steady selection state wrong'}
Test-Layout 'color'
$colorInput = Find-Controls $root ([System.Windows.Controls.TextBox]) | Select-Object -First 1
$colorApply = Get-Button '套用燈效至滑鼠'
$colorInput.Text = "#xx"
if ($colorApply.IsEnabled -or $swatch.Content -ne '') { throw 'Invalid HEX did not disable Apply' }
$colorInput.Text = "00ffff"
if (!$colorApply.IsEnabled -or $swatch.Content -ne '✓') { throw 'Lower-case HEX did not restore selection' }
$picker = Find-Controls $root ([System.Windows.Controls.ComboBox]) | Select-Object -First 1
$picker.SelectedIndex = 7
if ($sliders[0].IsEnabled -or $sliders[1].IsEnabled) { throw 'Off should disable both sliders' }
$picker.SelectedIndex = 1
if (!$sliders[1].IsEnabled -or $sliders[0].IsEnabled) {throw 'Breathing slider state wrong'}
Show-Screen 'Macros'
if ((Get-Button '上移').IsEnabled -or (Get-Button '寫入並指派巨集').IsEnabled) {throw 'Macro empty state wrong'}
Test-Layout 'macros'
Show-Screen 'Lighting'
$current = Find-Controls $root ([System.Windows.Controls.ComboBox]) | Select-Object -First 1
if ($current.SelectedIndex -ne 1 -or $sliders[0].Value -ne 4 -or $swatch.Content -ne '✓') {throw 'Lighting state lost'}
Show-Screen 'Dpi'
if ((Get-Button '套用回報率至滑鼠').IsEnabled) {throw 'Empty polling rate enabled'}
$dropdown = Find-Controls $root ([System.Windows.Controls.ComboBox]) | Select-Object -First 1
$dropdown.SelectedIndex = 2
if (!(Get-Button '套用回報率至滑鼠').IsEnabled) {throw 'Selected polling rate disabled'}
Test-Layout 'polling'
Show-Screen 'Profiles'
$profileName = Find-Controls $root ([System.Windows.Controls.TextBox]) | Select-Object -First 1
if ($profileName.Text -ne (Get-Translation '新設定檔')) {throw 'New profile name not localized'}
Test-Layout 'profiles'
Show-Screen 'Device'
Test-Layout 'device'
Write-Output "PASS $Locale at $Width x $Height"
