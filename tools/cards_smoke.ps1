param(
  [string]$Exe = "",
  [string]$DbPath = "",
  [string]$OutDir = "",
  [int]$WaitSeconds = 4
)

$distRoot = Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
if (-not $Exe) { $Exe = Join-Path $distRoot "AK-EF-Ledger\AkEfLedger.exe" }
if (-not $DbPath) { $DbPath = Join-Path $distRoot "AK-EF-Ledger\data\aef.db" }
if (-not $OutDir) { $OutDir = Join-Path $distRoot "screenshots\cards-smoke" }

$ErrorActionPreference = "Stop"
Add-Type -AssemblyName System.Drawing
Add-Type @"
using System;
using System.Text;
using System.Runtime.InteropServices;
public static class CardShot {
  public delegate bool EnumProc(IntPtr hWnd, IntPtr lParam);
  [DllImport("user32.dll")] public static extern bool EnumWindows(EnumProc cb, IntPtr lParam);
  [DllImport("user32.dll")] public static extern int GetWindowText(IntPtr hWnd, StringBuilder text, int count);
  [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint pid);
  [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr hWnd);
  [DllImport("user32.dll")] public static extern bool GetClientRect(IntPtr hWnd, out RECT rect);
  [DllImport("user32.dll")] public static extern bool PrintWindow(IntPtr hWnd, IntPtr hdc, uint flags);
  [StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left, Top, Right, Bottom; }
  public static IntPtr FindModal(uint processId) {
    IntPtr found = IntPtr.Zero;
    EnumWindows((hWnd, lParam) => {
      if (!IsWindowVisible(hWnd)) return true;
      uint pid;
      GetWindowThreadProcessId(hWnd, out pid);
      if (pid != processId) return true;
      var text = new StringBuilder(512);
      GetWindowText(hWnd, text, text.Capacity);
      if (text.ToString().Contains("· AK:EF")) { found = hWnd; return false; }
      return true;
    }, IntPtr.Zero);
    return found;
  }
}
"@

New-Item -ItemType Directory -Force -Path $OutDir | Out-Null
$query = @'
import sqlite3, json, sys
connection = sqlite3.connect(sys.argv[1])
rows = [
    {"name": row[0], "charId": row[1]}
    for row in connection.execute(
        "select name, char_id from snapshot_operators "
        "where snapshot_id = (select max(snapshot_id) from snapshot_operators) "
        "order by name"
    )
    if row[1]
]
print(json.dumps(rows, ensure_ascii=False))
'@
$operators = ($query | python - $DbPath | ConvertFrom-Json)
$manifest = New-Object System.Collections.ArrayList
$index = 0

foreach ($operator in $operators) {
    $index++
    $name = [string]$operator.name
    $charId = [string]$operator.charId
    $safe = [regex]::Replace($name, "[^A-Za-z0-9._-]", "_")
    $path = Join-Path $OutDir ("{0:00}-{1}.png" -f $index, $safe)
    $process = Start-Process -FilePath $Exe -ArgumentList @("--page=roster", "--operator-id=$charId") -PassThru
    $handle = [IntPtr]::Zero
    for ($attempt = 0; $attempt -lt 3 -and $handle -eq [IntPtr]::Zero; $attempt++) {
        Start-Sleep -Seconds $WaitSeconds
        $process.Refresh()
        if ($process.HasExited) { break }
        $handle = [CardShot]::FindModal([uint32]$process.Id)
    }

    $ok = $false
    if ($handle -ne [IntPtr]::Zero) {
        $rect = New-Object CardShot+RECT
        [CardShot]::GetClientRect($handle, [ref]$rect) | Out-Null
        $width = $rect.Right - $rect.Left
        $height = $rect.Bottom - $rect.Top
        if ($width -gt 100 -and $height -gt 100) {
            $bitmap = New-Object System.Drawing.Bitmap $width, $height
            $graphics = [System.Drawing.Graphics]::FromImage($bitmap)
            $hdc = $graphics.GetHdc()
            $ok = [CardShot]::PrintWindow($handle, $hdc, 2)
            $graphics.ReleaseHdc($hdc)
            $bitmap.Save($path, [System.Drawing.Imaging.ImageFormat]::Png)
            $graphics.Dispose()
            $bitmap.Dispose()
        }
    }

    if (-not $process.HasExited) { Stop-Process -Id $process.Id -Force }
    $manifest.Add([pscustomobject]@{ name = $name; charId = $charId; path = $path; ok = $ok }) | Out-Null
    Write-Output ("{0}/{1} {2} -> {3}" -f $index, $operators.Count, $name, $(if ($ok) { "OK" } else { "FAIL" }))
}

$manifestPath = Join-Path $OutDir "manifest.json"
$manifest | ConvertTo-Json -Depth 4 | Set-Content $manifestPath -Encoding utf8
$sheetArgs = @((Join-Path $PSScriptRoot "cards_contact_sheets.py"), "--manifest", $manifestPath, "--out", $OutDir)
$sheets = & python @sheetArgs
Write-Output "manifest: $manifestPath"
Write-Output "sheets:"
$sheets | ForEach-Object { Write-Output "  $_" }
Write-Output "Проверка: отправьте листы суб-агентам по одному (не больше 3 изображений за раз)."
Write-Output ("Ошибок: {0} из {1}" -f (($manifest | Where-Object { -not $_.ok }).Count), $manifest.Count)
