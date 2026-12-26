[CmdletBinding()]
param([string]$DotNet = 'dotnet', [string]$SevenZip = "$env:ProgramFiles\7-Zip\7z.exe", [string]$Makensis = 'makensis')
$ErrorActionPreference = 'Stop'
$projectRoot = Split-Path $PSScriptRoot -Parent
$project = Join-Path $projectRoot 'XSlayer\XSlayer.csproj'
$artifacts = Join-Path $projectRoot 'artifacts'
$publish = Join-Path $artifacts 'publish'
$engineDirectory = Join-Path $projectRoot 'engine'
$engine = Join-Path $engineDirectory 'libmpv-2.dll'
$archive = Join-Path $artifacts 'mpv-dev.7z'
$uri = 'https://github.com/shinchiro/mpv-winbuild-cmake/releases/download/20261210/mpv-dev-x86_64-20261210-git-afd386480c.7z'
$archiveHash = '9F7CB0C52E4E1297AA5AB2E33FE59273B81646A8D93B9361042D8D4C875D3AF5'
$engineHash = '0CDEA144D82472C0FA7B74E6184D30CBEA123D2BCAD9F4F8DEC9BDED4FCCB62A'
New-Item -ItemType Directory -Force $artifacts,$engineDirectory | Out-Null
if (!(Test-Path -LiteralPath $engine) -or (Get-FileHash -LiteralPath $engine).Hash -ne $engineHash) {
    Invoke-WebRequest $uri -OutFile $archive
    if ((Get-FileHash -LiteralPath $archive).Hash -ne $archiveHash) { throw 'mpv download checksum mismatch' }
    & $SevenZip e $archive "libmpv-2.dll" "-o$engineDirectory" -y
    if ($LASTEXITCODE -or (Get-FileHash -LiteralPath $engine).Hash -ne $engineHash) { throw 'mpv extraction failed' }
}
& $DotNet restore $project --locked-mode -r win-x64 -p:SelfContained=true -p:PublishSingleFile=true
if ($LASTEXITCODE) { throw 'Restore failed' }
& $DotNet publish $project -c Release -r win-x64 --self-contained true --no-restore -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=None -o $publish
if ($LASTEXITCODE) { throw 'Publish failed' }
$version = ([xml](Get-Content -Raw $project)).Project.PropertyGroup.Version
$setup = Join-Path $artifacts "XSlayer-Setup-$version-x64.exe"
& $Makensis /INPUTCHARSET UTF8 "/DAPP_VERSION=$version" "/DPUBLISH_DIR=$publish" "/DOUTPUT_FILE=$setup" (Join-Path $PSScriptRoot 'installer.nsi')
if ($LASTEXITCODE) { throw 'Installer build failed' }
Get-FileHash -LiteralPath $setup
