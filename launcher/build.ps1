$ErrorActionPreference = "Stop"
$scriptDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$repoDir = Split-Path -Parent $scriptDir
$releaseDir = Join-Path $repoDir "release"
New-Item -ItemType Directory -Path $releaseDir -Force | Out-Null

# 1. Generate a clean blue/white paper icon (.ico) using System.Drawing
Add-Type -AssemblyName System.Drawing
$icoPath = Join-Path $scriptDir "app.ico"
$bmp = New-Object System.Drawing.Bitmap(64, 64)
$g = [System.Drawing.Graphics]::FromImage($bmp)
$g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
$g.Clear([System.Drawing.Color]::Transparent)

# Rounded blue background
$bgBrush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(37, 99, 235))
$path = New-Object System.Drawing.Drawing2D.GraphicsPath
$r = 14
$path.AddArc(2, 2, $r, $r, 180, 90)
$path.AddArc(62 - $r, 2, $r, $r, 270, 90)
$path.AddArc(62 - $r, 62 - $r, $r, $r, 0, 90)
$path.AddArc(2, 62 - $r, $r, $r, 90, 90)
$path.CloseFigure()
$g.FillPath($bgBrush, $path)

# Paper sheet stack in white
$backSheet = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(191, 219, 254))
$g.FillRectangle($backSheet, 18, 12, 30, 38)
$frontSheet = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::White)
$g.FillRectangle($frontSheet, 14, 16, 30, 38)

# Accent lines on paper
$lineBrush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(37, 99, 235))
$g.FillRectangle($lineBrush, 19, 24, 20, 3)
$g.FillRectangle($lineBrush, 19, 31, 16, 3)
$g.FillRectangle($lineBrush, 19, 38, 20, 3)
$accentBrush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(16, 185, 129))
$g.FillRectangle($accentBrush, 19, 45, 12, 4)

$g.Dispose()

# Save as valid PNG-in-ICO format (supported on Windows Vista/7/10/11)
$pngStream = New-Object System.IO.MemoryStream
$bmp.Save($pngStream, [System.Drawing.Imaging.ImageFormat]::Png)
$pngBytes = $pngStream.ToArray()
$bmp.Dispose()
$pngStream.Dispose()

$icoStream = New-Object System.IO.FileStream($icoPath, [System.IO.FileMode]::Create)
$bw = New-Object System.IO.BinaryWriter($icoStream)
$bw.Write([uint16]0) # reserved
$bw.Write([uint16]1) # type: icon
$bw.Write([uint16]1) # count: 1
$bw.Write([byte]64)  # width
$bw.Write([byte]64)  # height
$bw.Write([byte]0)   # color palette
$bw.Write([byte]0)   # reserved
$bw.Write([uint16]1) # planes
$bw.Write([uint16]32)# bit count
$bw.Write([uint32]$pngBytes.Length)
$bw.Write([uint32]22)# offset (6 + 16)
$bw.Write($pngBytes)
$bw.Close()
$icoStream.Close()

# 2. Compile with built-in .NET C# compiler
$csc = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$exeOut = Join-Path $releaseDir "全家用紙查詢.exe"
$srcFile = Join-Path $scriptDir "Program.cs"

& $csc /nologo /target:winexe /optimize+ /utf8output `
    /r:System.Windows.Forms.dll /r:System.Drawing.dll `
    /win32icon:"$icoPath" `
    /out:"$exeOut" "$srcFile"

if ($LASTEXITCODE -ne 0) {
    throw "csc compilation failed with exit code $LASTEXITCODE"
}

# 3. Create optional server.example.txt (exe works standalone with built-in default token; rename to server.txt to override for another client)
$oldServerTxt = Join-Path $releaseDir "server.txt"
if (Test-Path $oldServerTxt) { Remove-Item $oldServerTxt -Force }
$exampleTxtPath = Join-Path $releaseDir "server.example.txt"
$sample = @"
# 選用設定檔：如要給其他客戶使用，請將檔名改為 server.txt 放在 全家用紙查詢.exe 旁邊
# 內容填入該客戶的專屬 Token 代碼或完整網址即可覆蓋內建預設值 (jielong_demo)
https://mafia6248.github.io/cardhome-paper-stock/?token=jielong_demo
"@
[System.IO.File]::WriteAllText($exampleTxtPath, $sample, (New-Object System.Text.UTF8Encoding($false)))

$fi = Get-Item $exeOut
Write-Output "BUILD_OK: $($fi.FullName) ($($fi.Length) bytes)"
