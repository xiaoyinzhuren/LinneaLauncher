$ErrorActionPreference = 'Stop'
# Restart-persistence test: change preset + a plugin toggle, close the app,
# relaunch and verify both came back from saved settings / config.ini.

$exe = Join-Path $PSScriptRoot '..\src\LinneaLauncher\bin\x64\Debug\net8.0-windows10.0.26100.0\LinneaLauncher.exe'

# Snapshot the plugin INIs so a test run leaves them byte-identical (never leak test edits into configs).
$script:cfgSnapshots = @()
foreach ($rel in @('Plugins\FuFuPlugin\config.ini', 'Plugins\FPS\config.ini')) {
    $p = Join-Path (Split-Path $exe) $rel
    if (Test-Path -LiteralPath $p) { $script:cfgSnapshots += @{ Path = $p; Bytes = [IO.File]::ReadAllBytes($p) } }
}
Add-Type -AssemblyName UIAutomationClient
Add-Type -AssemblyName UIAutomationTypes
Add-Type @"
using System;
using System.Runtime.InteropServices;
public static class PersistWin32 {
    [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr hWnd);
    [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);
}
"@

$script:failures = 0
function Check([bool]$condition, [string]$message) {
    if ($condition) { Write-Output "PASS  $message" }
    else { Write-Output "FAIL  $message"; $script:failures++ }
}
function Start-App {
    Start-Sleep -Milliseconds 700
    Start-Process -FilePath $exe | Out-Null
    Start-Sleep -Seconds 6
}
function Get-AppRoot {
    $proc = Get-Process -Name 'LinneaLauncher' -ErrorAction SilentlyContinue | Sort-Object StartTime -Descending | Select-Object -First 1
    if (-not $proc) { throw 'LinneaLauncher is not running.' }
    return [System.Windows.Automation.AutomationElement]::FromHandle($proc.MainWindowHandle)
}
function Find-El($root, [string]$name, $controlType = $null) {
    $conds = New-Object System.Collections.Generic.List[System.Windows.Automation.Condition]
    $conds.Add((New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::NameProperty, $name)))
    if ($controlType) { $conds.Add((New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ControlTypeProperty, $controlType))) }
    $cond = if ($conds.Count -eq 1) { $conds[0] } else { New-Object System.Windows.Automation.AndCondition($conds.ToArray()) }
    return $root.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $cond)
}
function Find-ById($root, [string]$id) {
    $cond = New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::AutomationIdProperty, $id)
    return $root.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $cond)
}
function Get-Texts($root) {
    $values = New-Object System.Collections.Generic.List[string]
    $all = $root.FindAll([System.Windows.Automation.TreeScope]::Descendants, [System.Windows.Automation.Condition]::TrueCondition)
    foreach ($el in $all) { try { if ($el.Current.ControlType.ProgrammaticName -eq 'ControlType.Text') { $values.Add([string]$el.Current.Name) } } catch {} }
    return $values
}
function Get-ArgsValue($root) {
    $all = $root.FindAll([System.Windows.Automation.TreeScope]::Descendants, [System.Windows.Automation.Condition]::TrueCondition)
    foreach ($el in $all) {
        try {
            if ($el.Current.ControlType.ProgrammaticName -eq 'ControlType.Edit' -and $el.Current.AutomationId -ne 'FpsBox') {
                $v = [string]$el.GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).Current.Value
                if ($v -like '-*' -or $v -eq '') { return $v }
            }
        } catch {}
    }
    return '<none>'
}
function Invoke-El($el) { $el.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke(); Start-Sleep -Milliseconds 400 }
function Toggle-El($el) { $el.GetCurrentPattern([System.Windows.Automation.TogglePattern]::Pattern).Toggle(); Start-Sleep -Milliseconds 500 }
function Toggle-State($el) { [string]$el.GetCurrentPattern([System.Windows.Automation.TogglePattern]::Pattern).Current.ToggleState }

$cfg = Join-Path $PSScriptRoot '..\src\LinneaLauncher\bin\x64\Debug\net8.0-windows10.0.26100.0\Plugins\FuFuPlugin\config.ini'

# --- Run 1: make changes and close through the app's close button ---
Get-Process LinneaLauncher -ErrorAction SilentlyContinue | Stop-Process -Force
Start-App
$root = Get-AppRoot
$chip1280 = Find-ById $root 'Chip1280'
Check ($null -ne $chip1280) '找到 1280×720 预设胶囊'
Toggle-El $chip1280
$args1 = Get-ArgsValue $root
Check ($args1 -eq '-screen-fullscreen 0 -screen-width 1280 -screen-height 720') "选择 1280×720 后参数已更新（$args1）"

$navPlugin = Find-El $root '插件' ([System.Windows.Automation.ControlType]::ListItem)
Invoke-El $navPlugin
Start-Sleep -Milliseconds 900
$grass = Find-El $root '隐藏草地' ([System.Windows.Automation.ControlType]::CheckBox)
$before = Toggle-State $grass
if ($before -eq 'On') { Toggle-El $grass }
$target = if ($before -eq 'On') { 'Off' } else { 'On' }
Toggle-El $grass
Check ((Toggle-State (Find-El $root '隐藏草地' ([System.Windows.Automation.ControlType]::CheckBox))) -eq $target) '切换 隐藏草地 到相反状态'

$close = Find-El $root '关闭' ([System.Windows.Automation.ControlType]::Button)
Invoke-El $close
Start-Sleep -Milliseconds 1200
Check ($null -eq (Get-Process -Name LinneaLauncher -ErrorAction SilentlyContinue)) '关闭按钮退出应用'

# --- Run 2: relaunch and verify persisted state ---
Start-App
$root = Get-AppRoot
$args2 = Get-ArgsValue $root
Check ($args2 -eq $args1) "重启后启动参数保持（$args2）"
$chip = Find-ById $root 'Chip1280'
Check ((Toggle-State $chip) -eq 'On') '重启后 1280×720 胶囊仍为选中'
$chipFull = Find-ById $root 'ChipFullscreen'
Check ((Toggle-State $chipFull) -eq 'Off') '重启后 全屏 胶囊未被强制选中'

$navPlugin = Find-El $root '插件' ([System.Windows.Automation.ControlType]::ListItem)
Invoke-El $navPlugin
Start-Sleep -Milliseconds 1200
$grass2 = Find-El $root '隐藏草地' ([System.Windows.Automation.ControlType]::CheckBox)
Check ((Toggle-State $grass2) -eq $target) "重启后 隐藏草地 仍为 $target（插件配置持久化）"
$iniText = Get-Content $cfg -Raw
$m = [regex]::Match($iniText, '\[HideGrass\][^\[]*?Value\s*=\s*([^\r\n]+)')
$expectedGrass = if ($target -eq 'On') { '1' } else { '0' }
Check ($m.Groups[1].Value.Trim() -eq $expectedGrass) 'config.ini 中 HideGrass 与界面一致'

# restore defaults & original arguments for the next test run
$restore = Find-El $root '恢复默认插件配置' ([System.Windows.Automation.ControlType]::Button)
Invoke-El $restore
Start-Sleep -Milliseconds 800
$navLaunch = Find-El $root '启动' ([System.Windows.Automation.ControlType]::ListItem)
Invoke-El $navLaunch
Start-Sleep -Milliseconds 800
$root = Get-AppRoot
$chipFull = Find-ById $root 'ChipFullscreen'
Toggle-El $chipFull
$close = Find-El $root '关闭' ([System.Windows.Automation.ControlType]::Button)
Invoke-El $close
Start-Sleep -Milliseconds 800

foreach ($s in $script:cfgSnapshots) { [IO.File]::WriteAllBytes($s.Path, $s.Bytes) }

Write-Output ("RESULT failures={0}" -f $script:failures)
if ($script:failures -gt 0) { exit 1 }
