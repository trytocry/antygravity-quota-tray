$ErrorActionPreference = "Stop"
$dir = $PSScriptRoot

# 1. Сначала пересобираем сам QuotaTray.exe
& (Join-Path $dir "build-tray.ps1")

$csc = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if (-not (Test-Path $csc)) {
    $csc = "C:\Windows\Microsoft.NET\Framework\v4.0.30319\csc.exe"
}
if (-not (Test-Path $csc)) {
    throw "Не найден компилятор csc.exe (.NET Framework 4.x)."
}

$trayExe  = Join-Path $dir "QuotaTray.exe"
$setupSrc = Join-Path $dir "QuotaTraySetup.cs"
$setupOut = Join-Path $dir "QuotaTray-Setup.exe"
$ico      = Join-Path $dir "app.ico"
$icoArg   = if (Test-Path $ico) { "/win32icon:$ico" } else { $null }

# 2. Собираем самодостаточный установщик со встроенным QuotaTray.exe
& $csc /nologo /target:winexe /optimize+ `
    $icoArg `
    /out:$setupOut `
    /resource:"$trayExe,QuotaTray.exe" `
    /r:System.dll `
    /r:System.Drawing.dll `
    /r:System.Windows.Forms.dll `
    $setupSrc

if ($LASTEXITCODE -ne 0) {
    throw "Ошибка компиляции QuotaTray-Setup.exe (код $LASTEXITCODE)."
}

Write-Host "Собран установщик: $setupOut ($([math]::Round((Get-Item $setupOut).Length/1KB, 1)) КБ)"
