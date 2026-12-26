# Plugin page end-to-end test: UIA toggles/edit/restore/filter + verify config.ini bytes.
# Requires LinneaLauncher running on the launch page; uses the plugin config in the
# Debug build output directory by default (override with -ConfigPath).

param(
    [string]$ConfigPath = (Join-Path $PSScriptRoot '..\src\LinneaLauncher\bin\x64\Debug\net8.0-windows10.0.26100.0\Plugins\FuFuPlugin\config.ini'),
    [string]$FpsConfigPath = (Join-Path $PSScriptRoot '..\src\LinneaLauncher\bin\x64\Debug\net8.0-windows10.0.26100.0\Plugins\FPS\config.ini')
)

$ErrorActionPreference = 'Stop'

# Snapshot the plugin INIs so a test run leaves them byte-identical (never leak test edits into configs).
$script:cfgSnapshots = @()
foreach ($p in @($ConfigPath, $FpsConfigPath)) {
    if (Test-Path -LiteralPath $p) { $script:cfgSnapshots += @{ Path = $p; Bytes = [IO.File]::ReadAllBytes($p) } }
}

Add-Type -AssemblyName UIAutomationClient
Add-Type -AssemblyName UIAutomationTypes

$script:failures = 0
function Check([bool]$condition, [string]$message) {
    if ($condition) { Write-Output "PASS  $message" }
    else { Write-Output "FAIL  $message"; $script:failures++ }
}

$proc = Get-Process -Name 'LinneaLauncher' -ErrorAction SilentlyContinue | Sort-Object StartTime -Descending | Select-Object -First 1
if (-not $proc) { throw 'LinneaLauncher is not running.' }
$root = [System.Windows.Automation.AutomationElement]::FromHandle($proc.MainWindowHandle)
Start-Sleep -Milliseconds 600

function Find-By([string]$name, $controlType) {
    $c1 = New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::NameProperty, $name)
    $c2 = New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ControlTypeProperty, $controlType)
    $cond = New-Object System.Windows.Automation.AndCondition($c1, $c2)
    return $root.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $cond)
}
function Find-Button([string]$name, [bool]$preferToggle = $false) {
    $c1 = New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::NameProperty, $name)
    $c2 = New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ControlTypeProperty, [System.Windows.Automation.ControlType]::Button)
    $el = $root.FindFirst([System.Windows.Automation.TreeScope]::Descendants, (New-Object System.Windows.Automation.AndCondition($c1, $c2)))
    if ($el -and $preferToggle) {
        $pats = ($el.GetSupportedPatterns() | ForEach-Object { $_.ProgrammaticName }) -join ','
        if ($pats -notmatch 'Toggle') { return $null }
    }
    return $el
}
function Invoke-It($el) { $el.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke(); Start-Sleep -Milliseconds 450 }
function Toggle-State($el) { [string]$el.GetCurrentPattern([System.Windows.Automation.TogglePattern]::Pattern).Current.ToggleState }
function Toggle-It($el) { $el.GetCurrentPattern([System.Windows.Automation.TogglePattern]::Pattern).Toggle(); Start-Sleep -Milliseconds 450 }
function Set-Value($el, [string]$v) { $el.GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).SetValue($v) }
function Read-IniValue([string]$section, [string]$path = $ConfigPath) {
    $text = Get-Content $path -Raw
    $m = [regex]::Match($text, ('\[' + $section + '\][^\[]*?Value\s*=\s*([^\r\n]+)'))
    if ($m.Success) { $m.Groups[1].Value.Trim() } else { '<missing>' }
}
function Get-TextValues {
    $values = New-Object System.Collections.Generic.List[string]
    $all = $root.FindAll([System.Windows.Automation.TreeScope]::Descendants, [System.Windows.Automation.Condition]::TrueCondition)
    foreach ($el in $all) {
        try {
            if ($el.Current.ControlType.ProgrammaticName -eq 'ControlType.Text') { $values.Add([string]$el.Current.Name) }
        } catch {}
    }
    return $values
}
function Wait-Until([scriptblock]$condition, [int]$timeoutMs = 5000) {
    $deadline = (Get-Date).AddMilliseconds($timeoutMs)
    while ((Get-Date) -lt $deadline) { if (& $condition) { return $true }; Start-Sleep -Milliseconds 200 }
    return $false
}
function Count-Controls {
    $all = $root.FindAll([System.Windows.Automation.TreeScope]::Descendants, [System.Windows.Automation.Condition]::TrueCondition)
    $r = @{ Check = 0; Combo = 0; Edit = 0 }
    foreach ($el in $all) {
        try {
            $n = $el.Current.ControlType.ProgrammaticName
            if ($n -eq 'ControlType.CheckBox') { $r.Check++ }
            if ($n -eq 'ControlType.ComboBox') { $r.Combo++ }
            if ($n -eq 'ControlType.Edit') { $r.Edit++ }
        } catch {}
    }
    return $r
}

if (-not (Test-Path -LiteralPath $ConfigPath)) { throw "plugin config not found: $ConfigPath" }
Write-Output ("ini before: FpsUnlock={0} HideGrass={1} CustomTitleText={2}" -f (Read-IniValue 'FpsUnlock'), (Read-IniValue 'HideGrass'), (Read-IniValue 'CustomTitleText'))

# 1. Open plugin page
$navPlugin = Find-By '插件' ([System.Windows.Automation.ControlType]::ListItem)
Invoke-It $navPlugin
Start-Sleep -Milliseconds 900

# 2. Toggle 隐藏草地 and verify the INI; restore afterwards
$grass = Find-By '隐藏草地' ([System.Windows.Automation.ControlType]::CheckBox)
$before = Toggle-State $grass
Toggle-It $grass
$after = Toggle-State $grass
Check ($before -ne $after) "隐藏草地 开关可切换（$before -> $after）"
$expected = if ($after -eq 'On') { '1' } else { '0' }
Check ((Read-IniValue 'HideGrass') -eq $expected) "开关状态已写入 config.ini（HideGrass=$expected）"
Toggle-It (Find-By '隐藏草地' ([System.Windows.Automation.ControlType]::CheckBox))
$beforeValue = if ($before -eq 'On') { '1' } else { '0' }
Check ((Read-IniValue 'HideGrass') -eq $beforeValue) '隐藏草地 恢复后写回原值'

# 3. Edit 自定义标题内容 (string option) -> save; then 恢复默认
$box = Find-By '自定义标题内容' ([System.Windows.Automation.ControlType]::Edit)
Set-Value $box 'LinneaTest'
$search = Find-By '搜索插件选项' ([System.Windows.Automation.ControlType]::Edit)
$search.SetFocus()
Check (Wait-Until { (Read-IniValue 'CustomTitleText') -eq 'LinneaTest' }) '文本选项改动已写回 config.ini（CustomTitleText）'

$restore = Find-By '恢复默认插件配置' ([System.Windows.Automation.ControlType]::Button)
Invoke-It $restore
Check (Wait-Until { (Read-IniValue 'CustomTitleText') -eq 'FufuLauncher' }) '恢复默认后 CustomTitleText 回到默认值'
Check ((Read-IniValue 'HideGrass') -eq '0') '恢复默认后 HideGrass 回到默认值'

# 4. Back to launch page: quick toggle writes the same INI
$navLaunch = Find-By '启动' ([System.Windows.Automation.ControlType]::ListItem)
Invoke-It $navLaunch
Start-Sleep -Milliseconds 800
$quick = Find-By '解锁帧率限制' ([System.Windows.Automation.ControlType]::CheckBox)
$qBefore = Toggle-State $quick
Toggle-It $quick
$qAfter = Toggle-State $quick
Check ($qBefore -ne $qAfter) "启动页快捷开关可切换（$qBefore -> $qAfter）"
$qExpected = if ($qAfter -eq 'On') { '1' } else { '0' }
Check ((Read-IniValue 'FpsUnlock') -eq $qExpected) "启动页快捷开关写回同一份 config.ini（FpsUnlock=$qExpected）"
Toggle-It (Find-By '解锁帧率限制' ([System.Windows.Automation.ControlType]::CheckBox))

# 4b. Cross-page stale check: a quick-toggle change on 启动 must survive a later
#     edit made on 插件 page (which reloads the INI on entry).
Start-Sleep -Milliseconds 500
Toggle-It (Find-By '解锁帧率限制' ([System.Windows.Automation.ControlType]::CheckBox))
Start-Sleep -Milliseconds 600
$fpsAfterQuick = Read-IniValue 'FpsUnlock'
$navPlugin = Find-By '插件' ([System.Windows.Automation.ControlType]::ListItem)
Invoke-It $navPlugin
Start-Sleep -Milliseconds 900
Toggle-It (Find-By '禁用雾气效果' ([System.Windows.Automation.ControlType]::CheckBox))
Toggle-It (Find-By '禁用雾气效果' ([System.Windows.Automation.ControlType]::CheckBox))
Start-Sleep -Milliseconds 700
Check ((Read-IniValue 'FpsUnlock') -eq $fpsAfterQuick) "插件页保存后不会用旧值覆盖启动页快捷开关（FpsUnlock=$fpsAfterQuick）"
Check ((Read-IniValue 'DisableFog') -eq '1') '插件页开关改动已保存（DisableFog 恢复为 1）'
$navLaunch = Find-By '启动' ([System.Windows.Automation.ControlType]::ListItem)
Invoke-It $navLaunch
Start-Sleep -Milliseconds 800
Toggle-It (Find-By '解锁帧率限制' ([System.Windows.Automation.ControlType]::CheckBox))
Start-Sleep -Milliseconds 600

# 5. Back to plugin page: category filter chip
$navPlugin = Find-By '插件' ([System.Windows.Automation.ControlType]::ListItem)
Invoke-It $navPlugin
Start-Sleep -Milliseconds 900
$allBefore = Count-Controls
Check ($allBefore.Check -eq 45 -and $allBefore.Combo -eq 7) ("全部 66 项（bool={0}/45, key={1}/7）" -f $allBefore.Check, $allBefore.Combo)
$chip = Find-Button '视角与镜头' $true
Check ($null -ne $chip) '可找到“视角与镜头”筛选胶囊'
if ($chip) {
    Toggle-It $chip
    Start-Sleep -Milliseconds 700
    $view = Count-Controls
    Check ($view.Check -eq 8 -and $view.Combo -eq 3 -and $view.Edit -eq 9) ("筛选 视角与镜头 后只显示该类 19 项（bool={0}/8, key={1}/3, 输入框={2}/9 含搜索）" -f $view.Check, $view.Combo, $view.Edit)
    $chipAll = Find-Button '全部' $true
    Toggle-It $chipAll
    Start-Sleep -Milliseconds 700
    $allAfter = Count-Controls
    Check ($allAfter.Check -eq 45 -and $allAfter.Combo -eq 7) '切回“全部”后恢复 66 项'
}

# 6. FPS display plugin view (Plugins\FPS)
$fpsChip = Find-Button '帧率显示 FPS' $true
Check ($null -ne $fpsChip) '可找到“帧率显示 FPS”插件切换胶囊'
if ($fpsChip) {
    Toggle-It $fpsChip
    $fpsLoaded = Wait-Until { (Get-TextValues) | Where-Object { $_ -like '帧率显示 · 共 10 项*' } | Select-Object -First 1 } 6000
    Check $fpsLoaded '帧率显示插件页载入 10 项'
    Start-Sleep -Milliseconds 400
    $fpsCounts = Count-Controls
    Check ($fpsCounts.Check -eq 6 -and $fpsCounts.Combo -eq 1 -and $fpsCounts.Edit -eq 4) ("FPS 项控件数量正确（bool={0}/6, key={1}/1, 输入框={2}/4 含搜索）" -f $fpsCounts.Check, $fpsCounts.Combo, $fpsCounts.Edit)

    $cpu = Find-By 'CPU占用显示' ([System.Windows.Automation.ControlType]::CheckBox)
    $cpuBefore = Toggle-State $cpu
    Toggle-It $cpu
    $cpuAfter = Toggle-State $cpu
    Check ($cpuBefore -ne $cpuAfter) "CPU占用显示 开关可切换（$cpuBefore -> $cpuAfter）"
    $cpuExpected = if ($cpuAfter -eq 'On') { '1' } else { '0' }
    Check (Wait-Until { (Read-IniValue 'ShowCPU' $FpsConfigPath) -eq $cpuExpected } 4000) "FPS 开关写回 Plugins\FPS\config.ini（ShowCPU=$cpuExpected）"

    $restoreFps = Find-By '恢复默认插件配置' ([System.Windows.Automation.ControlType]::Button)
    Invoke-It $restoreFps
    Check (Wait-Until { (Read-IniValue 'ShowCPU' $FpsConfigPath) -eq '1' } 4000) '恢复默认后 FPS 配置回到默认值'

    $mainChip = Find-Button '主插件 · 功能' $true
    Toggle-It $mainChip
    Check (Wait-Until { (Get-TextValues) | Where-Object { $_ -like '共 66 项*' } | Select-Object -First 1 } 6000) '切回主插件后恢复 66 项'
}

$navLaunch = Find-By '启动' ([System.Windows.Automation.ControlType]::ListItem)
Invoke-It $navLaunch

foreach ($s in $script:cfgSnapshots) { [IO.File]::WriteAllBytes($s.Path, $s.Bytes) }

Write-Output ("RESULT failures={0}" -f $script:failures)
if ($script:failures -gt 0) { exit 1 }
