$ErrorActionPreference = "Stop"
$src = Join-Path $PSScriptRoot "QuotaTray.cs"
$out = Join-Path $PSScriptRoot "QuotaTray.exe"

$csc = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if (-not (Test-Path $csc)) {
    $csc = "C:\Windows\Microsoft.NET\Framework\v4.0.30319\csc.exe"
}
if (-not (Test-Path $csc)) {
    throw "Не найден компилятор csc.exe (.NET Framework 4.x)."
}

$ico = Join-Path $PSScriptRoot "app.ico"
if (-not (Test-Path $ico) -and (Test-Path (Join-Path $PSScriptRoot "make-icon.ps1"))) {
    & (Join-Path $PSScriptRoot "make-icon.ps1")
}
$icoArg = if (Test-Path $ico) { "/win32icon:$ico" } else { $null }

& $csc /nologo /target:winexe /optimize+ /out:$out `
    $icoArg `
    /r:System.dll `
    /r:System.Drawing.dll `
    /r:System.Windows.Forms.dll `
    $src

if ($LASTEXITCODE -ne 0) {
    throw "Ошибка компиляции QuotaTray.exe (код $LASTEXITCODE)."
}

Write-Host "Собран: $out"
