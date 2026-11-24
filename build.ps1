$ErrorActionPreference = "Stop"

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

dotnet publish $projectPath -c Release -r win-x64 --self-contained false -o $publishDir

if ($LASTEXITCODE -ne 0) {
    Write-Host "[ERROR] Ошибка при сборке проекта!" -ForegroundColor Red
    exit $LASTEXITCODE
}

Write-Host "===> Упаковка в $zipFile..." -ForegroundColor Cyan
Compress-Archive -Path "$publishDir\*" -DestinationPath $zipFile -Force

$zipInfo = Get-Item $zipFile
$sizeMb = [math]::Round($zipInfo.Length / 1MB, 2)

Write-Host "===> Готово!" -ForegroundColor Green
Write-Host "Архив: $($zipInfo.FullName) ($sizeMb MB)" -ForegroundColor Yellow
Write-Host "Примечание: Сборка не содержит вшитый .NET 11 (требуется установленный .NET 11 Desktop Runtime)." -ForegroundColor DarkGray
