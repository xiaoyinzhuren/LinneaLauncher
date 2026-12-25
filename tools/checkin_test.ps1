$ErrorActionPreference = 'Stop'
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

function Get-All {
    $root.FindAll([System.Windows.Automation.TreeScope]::Descendants, [System.Windows.Automation.Condition]::TrueCondition)
}
function Get-TextValues {
    $values = New-Object System.Collections.Generic.List[string]
    foreach ($el in (Get-All)) {
        try {
            if ($el.Current.ControlType -eq [System.Windows.Automation.ControlType]::Text) {
                $values.Add([string]$el.Current.Name)
            }
        } catch {}
    }
    return $values
}
function Has-Text([string]$text) { (Get-TextValues) -contains $text }
function Has-TextLike([string]$pattern) {
    $null -ne ((Get-TextValues) | Where-Object { $_ -like $pattern } | Select-Object -First 1)
}
function Find-Element([string]$name, $controlType = $null) {
    $conditions = New-Object System.Collections.Generic.List[System.Windows.Automation.Condition]
    $conditions.Add((New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::NameProperty, $name)))
    if ($controlType) {
        $conditions.Add((New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ControlTypeProperty, $controlType)))
    }
    $cond = if ($conditions.Count -eq 1) { $conditions[0] } else { New-Object System.Windows.Automation.AndCondition($conditions.ToArray()) }
    return $root.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $cond)
}
function Invoke-Element($el) {
    $pattern = [System.Windows.Automation.InvokePattern]$el.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern)
    $pattern.Invoke()
    Start-Sleep -Milliseconds 400
}
function Set-EditValue($el, [string]$value) {
    $p = [System.Windows.Automation.ValuePattern]$el.GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern)
    $p.SetValue($value)
}
function Toggle-State($el) {
    [string]$el.GetCurrentPattern([System.Windows.Automation.TogglePattern]::Pattern).Current.ToggleState
}
function Toggle-It($el) {
    $el.GetCurrentPattern([System.Windows.Automation.TogglePattern]::Pattern).Toggle()
    Start-Sleep -Milliseconds 400
}
function Wait-Until([scriptblock]$condition, [int]$timeoutMs = 6000) {
    $deadline = (Get-Date).AddMilliseconds($timeoutMs)
    while ((Get-Date) -lt $deadline) {
        if (& $condition) { return $true }
        Start-Sleep -Milliseconds 250
    }
    return $false
}

# 1. Navigate to the checkin page
$navCheckin = Find-Element '签到' ([System.Windows.Automation.ControlType]::ListItem)
Check ($null -ne $navCheckin) '导航中可找到“签到”'
if ($navCheckin) { Invoke-Element $navCheckin }
Check (Wait-Until { Has-Text '米游社账号' }) '签到页显示“米游社账号”卡片'
Check (Has-Text '一键签到') '签到页显示“一键签到”卡片'
Check ((Has-TextLike '启动时自动签到*') -and ($null -ne (Find-Element '启动时自动签到' ([System.Windows.Automation.ControlType]::CheckBox)))) '签到页显示“启动时自动签到”说明与开关'

# 0. Pre-clean: remove any leftover test account so the run is idempotent
$leftover = Find-Element '移除账号 900000001' ([System.Windows.Automation.ControlType]::Button)
if ($leftover) {
    try { Invoke-Element $leftover } catch {}
    [void](Wait-Until { $null -eq (Find-Element '移除账号 900000001' ([System.Windows.Automation.ControlType]::Button)) } 6000)
}

# 2. One-click checkin without accounts -> helpful hint
$checkinButton = Find-Element '一键签到' ([System.Windows.Automation.ControlType]::Button)
Check ($null -ne $checkinButton) '可找到“一键签到”按钮'
if ($checkinButton) {
    Invoke-Element $checkinButton
    Check (Wait-Until { Has-Text '还没有绑定账号，请先在上面粘贴 Cookie 添加。' } 3000) '未绑定账号时点击签到给出提示'
}

# 3. Add a local test account (no network validation in AddAccountAsync)
$cookieBox = Find-Element '米游社 Cookie' ([System.Windows.Automation.ControlType]::Edit)
$nameBox = Find-Element '账号备注名' ([System.Windows.Automation.ControlType]::Edit)
$addButton = Find-Element '添加账号' ([System.Windows.Automation.ControlType]::Button)
Check ($null -ne $cookieBox -and $null -ne $nameBox -and $null -ne $addButton) '可找到 Cookie / 备注名 / 添加账号控件'
if ($cookieBox -and $nameBox -and $addButton) {
    Set-EditValue $cookieBox 'account_id=900000001; ltoken=fake_token_for_ui_test'
    Set-EditValue $nameBox '测试账号'
    Invoke-Element $addButton
    Check (Wait-Until { Has-TextLike '已添加账号*' } 6000) '添加账号后给出成功提示'
    Check (Wait-Until { Has-TextLike '*测试账号*900000001*' } 6000) '账号列表出现新账号行'
    Check (Has-Text '当前') '新账号自动设为当前'
}

# 4. Toggle 全部账号 switch both ways
$batch = Find-Element '签到全部已绑定账号' ([System.Windows.Automation.ControlType]::CheckBox)
Check ($null -ne $batch) '可找到“签到全部已绑定账号”开关'
if ($batch) {
    $st = Toggle-State $batch
    Toggle-It $batch
    Check ((Toggle-State $batch) -ne $st) '“签到全部已绑定账号”开关可切换'
    Toggle-It $batch
}

# 5. Auto checkin switch can be toggled and restored
$auto = Find-Element '启动时自动签到' ([System.Windows.Automation.ControlType]::CheckBox)
if ($auto) {
    $st = Toggle-State $auto
    Toggle-It $auto
    Check ((Toggle-State $auto) -ne $st) '“启动时自动签到”开关可切换'
    Toggle-It $auto
}

# 6. Remove the test account
$script:removeButton = $null
$foundRemove = Wait-Until { $script:removeButton = Find-Element '移除账号 900000001' ([System.Windows.Automation.ControlType]::Button); $null -ne $script:removeButton } 6000
Check $foundRemove '可找到账号行的“移除”按钮'
if ($foundRemove) {
    try { Invoke-Element $script:removeButton } catch {}
    Check (Wait-Until { Has-Text '还没有绑定账号。在下面粘贴米游社网页端请求头里的 Cookie 即可添加。' } 6000) '移除后回到空账号状态'
}

# back to launch page for any following test
$navLaunch = Find-Element '启动' ([System.Windows.Automation.ControlType]::ListItem)
if ($navLaunch) { Invoke-Element $navLaunch }

Write-Output ("RESULT failures={0}" -f $script:failures)
if ($script:failures -gt 0) { exit 1 }
