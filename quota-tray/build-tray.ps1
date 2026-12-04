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

& $csc /nologo /target:winexe /optimize+ /out:$out `
    /r:System.dll `
    /r:System.Drawing.dll `
    /r:System.Windows.Forms.dll `
    $src

if ($LASTEXITCODE -ne 0) {
    throw "Ошибка компиляции QuotaTray.exe (код $LASTEXITCODE)."
}

Write-Host "Собран: $out"
