param(
    [string]$Out = 'D:\GameStudy\yuans\artifacts\screens\shot.png',
    [int]$WaitMs = 350,
    [switch]$Screen
)

Add-Type -AssemblyName System.Drawing
Add-Type @"
using System;
using System.Runtime.InteropServices;
public static class Win32Capture {
    [StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X, Y; }
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr hWnd, out RECT rect);
    [DllImport("user32.dll")] public static extern bool GetClientRect(IntPtr hWnd, out RECT rect);
    [DllImport("user32.dll")] public static extern bool ClientToScreen(IntPtr hWnd, ref POINT pt);
    [DllImport("user32.dll")] public static extern bool PrintWindow(IntPtr hWnd, IntPtr hdc, uint flags);
    [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
}
"@
[Win32Capture]::SetProcessDPIAware() | Out-Null

$proc = Get-Process -Name 'LinneaLauncher' -ErrorAction SilentlyContinue | Sort-Object StartTime -Descending | Select-Object -First 1
if (-not $proc) { throw 'LinneaLauncher is not running.' }
$hwnd = $proc.MainWindowHandle
for ($i = 0; $i -lt 50 -and $hwnd -eq [IntPtr]::Zero; $i++) {
    Start-Sleep -Milliseconds 100
    $proc.Refresh()
    $hwnd = $proc.MainWindowHandle
}
if ($hwnd -eq [IntPtr]::Zero) { throw 'Window handle not available.' }
Start-Sleep -Milliseconds $WaitMs

$wr = New-Object Win32Capture+RECT
$cr = New-Object Win32Capture+RECT
$pt = New-Object Win32Capture+POINT
[Win32Capture]::GetWindowRect($hwnd, [ref]$wr) | Out-Null
[Win32Capture]::GetClientRect($hwnd, [ref]$cr) | Out-Null
$pt.X = 0; $pt.Y = 0
[Win32Capture]::ClientToScreen($hwnd, [ref]$pt) | Out-Null

$w = $cr.Right
$h = $cr.Bottom
Write-Output ("window rect: {0},{1} - {2},{3}  ({4}x{5})" -f $wr.Left, $wr.Top, $wr.Right, $wr.Bottom, ($wr.Right - $wr.Left), ($wr.Bottom - $wr.Top))
Write-Output ("client origin: {0},{1}  size: {2}x{3}" -f $pt.X, $pt.Y, $w, $h)

$dir = Split-Path -Parent $Out
if (-not (Test-Path $dir)) { New-Item -ItemType Directory -Force -Path $dir | Out-Null }

# PrintWindow(PW_RENDERFULLCONTENT) reads the window's own composition surface,
# so overlapping windows or an always-on-top chat client cannot pollute captures.
$outerW = $wr.Right - $wr.Left
$outerH = $wr.Bottom - $wr.Top
$outer = New-Object System.Drawing.Bitmap $outerW, $outerH
$g = [System.Drawing.Graphics]::FromImage($outer)
$hdc = $g.GetHdc()
$ok = [Win32Capture]::PrintWindow($hwnd, $hdc, 2)
$g.ReleaseHdc($hdc)
$g.Dispose()

$cropX = $pt.X - $wr.Left
$cropY = $pt.Y - $wr.Top
$result = $null
if ($ok -and $cropX -ge 0 -and $cropY -ge 0 -and ($cropX + $w) -le $outerW -and ($cropY + $h) -le $outerH) {
    $result = $outer.Clone((New-Object System.Drawing.Rectangle $cropX, $cropY, $w, $h), $outer.PixelFormat)
}
$outer.Dispose()

if ($result) {
    $result.Save($Out, [System.Drawing.Imaging.ImageFormat]::Png)
    $result.Dispose()
    Write-Output "saved (PrintWindow): $Out"
    exit 0
}

# Fallback: on-screen capture of the client rectangle.
$bmp = New-Object System.Drawing.Bitmap $w, $h
$g2 = [System.Drawing.Graphics]::FromImage($bmp)
$g2.CopyFromScreen($pt.X, $pt.Y, 0, 0, (New-Object System.Drawing.Size $w, $h))
$g2.Dispose()
$bmp.Save($Out, [System.Drawing.Imaging.ImageFormat]::Png)
$bmp.Dispose()
Write-Output "saved (CopyFromScreen): $Out"
