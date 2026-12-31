# VAL-TrueRes 編譯腳本
# 使用 .NET Framework 內建 csc.exe 編譯，產出單一 exe（無需安裝任何 runtime）
# i18n：i18n\Lang.<culture>.resx（標準 .NET resx 格式，可用 VS 資源編輯器修改）以 csc /resource
#       原樣嵌入 exe（資源名 TrueRes.i18n.<culture>.resx），執行期由 ResXResourceReader 解析並快取
#       （見 I18n.cs）。不需要 resgen／附屬組件，維持單一 exe 可攜。
# 新增語言：① 加 i18n\Lang.<culture>.resx ② 下方 $cultures 加代碼 ③ I18n.Cultures 登記顯示名稱/字型
$src = Split-Path -Parent $MyInvocation.MyCommand.Path
$csc = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if (-not (Test-Path $csc)) { $csc = "$env:WINDIR\Microsoft.NET\Framework\v4.0.30319\csc.exe" }

$cultures = @("zh-TW", "en-US", "ja-JP", "ko-KR")
$resArgs = @()
foreach ($c in $cultures) {
    $resx = "$src\i18n\Lang.$c.resx"
    if (-not (Test-Path $resx)) { Write-Host "缺少資源檔: $resx" -ForegroundColor Red; exit 1 }
    $resArgs += "/resource:$resx,TrueRes.i18n.$c.resx"
}

& $csc /nologo /target:winexe /out:"$src\TrueRes.exe" `
    /reference:System.Windows.Forms.dll /reference:System.Drawing.dll /reference:System.Management.dll /reference:Microsoft.CSharp.dll `
    $resArgs `
    "$src\Display.cs" "$src\I18n.cs" "$src\MonitorCheck.cs" "$src\Theme.cs" "$src\Program.cs"

if ($LASTEXITCODE -eq 0) {
    Write-Host "編譯成功: $src\TrueRes.exe" -ForegroundColor Green
} else {
    Write-Host "編譯失敗 (Exit $LASTEXITCODE)" -ForegroundColor Red
}exit $LASTEXITCODE
