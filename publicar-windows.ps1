$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot

if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) {
    throw 'O .NET 8 SDK não foi encontrado. Instale o SDK antes de publicar.'
}

$publish = Join-Path $PSScriptRoot 'publish'
$updaterPublish = Join-Path $PSScriptRoot 'updater-publish'
foreach ($folder in @($publish, $updaterPublish)) {
    if (Test-Path $folder) { Remove-Item $folder -Recurse -Force }
}

Write-Host 'Publicando River Tech PDV Windows 0.1.1...' -ForegroundColor Cyan
dotnet publish .\RiverTech.PDV.Desktop.csproj -c Release -r win-x64 --self-contained true -p:PublishReadyToRun=true -p:DebugType=None -p:DebugSymbols=false -o $publish
if ($LASTEXITCODE -ne 0) { throw 'Falha ao publicar o River Tech PDV.' }

Write-Host 'Publicando atualizador independente...' -ForegroundColor Cyan
dotnet publish .\Updater\RiverTech.Updater.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=None -p:DebugSymbols=false -o $updaterPublish
if ($LASTEXITCODE -ne 0) { throw 'Falha ao publicar o atualizador do PDV.' }

if (-not (Test-Path (Join-Path $publish 'RiverTech.PDV.exe'))) { throw 'Executável do PDV não encontrado.' }
if (-not (Test-Path (Join-Path $publish 'PDV\index.html'))) { throw 'Arquivos locais do PDV não foram publicados.' }
if (-not (Test-Path (Join-Path $updaterPublish 'RiverTech.Updater.exe'))) { throw 'Executável do atualizador não encontrado.' }

Write-Host ''
Write-Host 'Publicação concluída.' -ForegroundColor Green
Write-Host "PDV: $publish"
Write-Host "Atualizador: $updaterPublish"
Write-Host 'Agora compile RiverTech-PDV.iss no Inno Setup para gerar o instalador único.' -ForegroundColor Yellow
