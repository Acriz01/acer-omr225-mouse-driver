param([switch]$Test)
$ErrorActionPreference = 'Stop'
$projectRoot = $PSScriptRoot
$frameworkRoot = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$compiler = Join-Path $frameworkRoot 'csc.exe'
if (-not (Test-Path -LiteralPath $compiler)) { throw '.NET Framework 4.x C# compiler not found. Build on x64 Windows with .NET Framework 4.8.' }
$dist = Join-Path $projectRoot 'dist'
$scratch = Join-Path $projectRoot '.build'
New-Item -ItemType Directory -Force -Path $dist,$scratch | Out-Null
$core = @(Get-ChildItem -LiteralPath (Join-Path $projectRoot 'src\Omr225.Core') -Filter '*.cs' | Select-Object -ExpandProperty FullName)
$windows = @(Get-ChildItem -LiteralPath (Join-Path $projectRoot 'src\Omr225.Windows') -Filter '*.cs' | Select-Object -ExpandProperty FullName)
$appSources = @(Get-ChildItem -LiteralPath (Join-Path $projectRoot 'src\Omr225.App') -Filter '*.cs' | Select-Object -ExpandProperty FullName)
$references = @('System.dll','System.Core.dll','System.Xaml.dll','WPF\WindowsBase.dll','WPF\PresentationCore.dll','WPF\PresentationFramework.dll') | ForEach-Object { '/reference:' + (Join-Path $frameworkRoot $_) }
$output = Join-Path $dist 'OMR225-Control.exe'
$xaml = Join-Path $projectRoot 'src\Omr225.App\Shell.xaml'
$manifest = Join-Path $projectRoot 'app.manifest'
$icon = Join-Path $projectRoot 'src\Omr225.App\Omr225.ico'
$arguments = @('/nologo','/codepage:65001','/warn:4','/target:winexe','/platform:x64','/optimize+',('/out:' + $output), ('/resource:' + $xaml + ',Omr225.Shell.xaml'), ('/win32manifest:' + $manifest)) + $references + $core + $windows + $appSources
$arguments += @(('/win32icon:' + $icon), ('/resource:' + $icon + ',Omr225.ico'))
$arguments += @(Get-ChildItem -LiteralPath (Join-Path $projectRoot 'locales') -Filter '*.tsv' |
    ForEach-Object { '/resource:' + $_.FullName + ',Omr225.Locale.' + $_.BaseName })
& $compiler @arguments
if ($LASTEXITCODE -ne 0) { throw 'Application build failed.' }
Copy-Item -LiteralPath (Join-Path $projectRoot 'app.config') -Destination ($output + '.config') -Force
Write-Host "Built $output"
if ($Test) {
    $testsExe = Join-Path $scratch 'Omr225.Tests.exe'
    $testSources = @(Get-ChildItem -LiteralPath (Join-Path $projectRoot 'tests') -Filter '*.cs' | Select-Object -ExpandProperty FullName)
    & $compiler /nologo /codepage:65001 /warn:4 /target:exe /platform:x64 ('/out:' + $testsExe) /reference:System.dll /reference:System.Core.dll @core @windows @testSources
    if ($LASTEXITCODE -ne 0) { throw 'Test compilation failed.' }
    & $testsExe $scratch
    if ($LASTEXITCODE -ne 0) { throw 'Tests failed.' }
}
