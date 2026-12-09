$ErrorActionPreference = "Stop"

Write-Host "===> Запуск тестов (Release, win-x64)..." -ForegroundColor Cyan
dotnet test "tests\ProjectCapricorn.Tests\ProjectCapricorn.Tests.csproj" -c Release
if ($LASTEXITCODE -ne 0) {
    Write-Host "[ERROR] Тесты не пройдены!" -ForegroundColor Red
    exit $LASTEXITCODE
}

Write-Host "===> Сборка Project Capricorn (Release, win-x64, Framework-dependent)..." -ForegroundColor Cyan

$projectPath = "ProjectCapricorn\ProjectCapricorn.csproj"
$publishDir = "publish"
$zipFile = "ProjectCapricorn.zip"

if (Test-Path $publishDir) {
    Remove-Item -Recurse -Force $publishDir
}
if (Test-Path $zipFile) {
    Remove-Item -Force $zipFile
}

dotnet publish $projectPath -c Release -r win-x64 --self-contained false -p:DebugType=none -p:DebugSymbols=false -o $publishDir

if ($LASTEXITCODE -ne 0) {
    Write-Host "[ERROR] Ошибка при сборке проекта!" -ForegroundColor Red
    exit $LASTEXITCODE
}

$runtimesDir = Join-Path $publishDir "runtimes"
if (Test-Path $runtimesDir) {
    Get-ChildItem $runtimesDir -Directory | Where-Object { $_.Name -ne "win-x64" } | Remove-Item -Recurse -Force
}

Write-Host "===> Сборка helper повышения прав (CapricornAdminHelper.exe) и копирование в $publishDir..." -ForegroundColor Cyan
$helperPublishDir = "publish-helper"
if (Test-Path $helperPublishDir) {
    Remove-Item -Recurse -Force $helperPublishDir
}
dotnet publish "AdminHelper\CapricornAdminHelper.csproj" -c Release -r win-x64 --self-contained false -p:DebugType=none -p:DebugSymbols=false -o $helperPublishDir
if ($LASTEXITCODE -ne 0) {
    Write-Host "[ERROR] Ошибка при сборке helper!" -ForegroundColor Red
    exit $LASTEXITCODE
}
Copy-Item "$helperPublishDir\*" -Destination $publishDir -Force
Remove-Item -Recurse -Force $helperPublishDir

Write-Host "===> Упаковка в $zipFile..." -ForegroundColor Cyan
Compress-Archive -Path "$publishDir\*" -DestinationPath $zipFile -Force

$zipInfo = Get-Item $zipFile
$sizeMb = [math]::Round($zipInfo.Length / 1MB, 2)

Write-Host "===> Готово!" -ForegroundColor Green
Write-Host "Архив: $($zipInfo.FullName) ($sizeMb MB)" -ForegroundColor Yellow
Write-Host "Примечание: Сборка не содержит вшитый .NET 11 (требуется установленный .NET 11 Desktop Runtime)." -ForegroundColor DarkGray
