#requires -Version 5.1
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$projectRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
$appProject = Join-Path $projectRoot 'src\Cer3erusKeeper\Cer3erusKeeper.csproj'
$setupScript = Join-Path $projectRoot 'installer\Setup.ps1'
$artifactsRoot = Join-Path $projectRoot 'artifacts'
$appPublish = Join-Path $artifactsRoot 'app-publish'
$releaseRoot = Join-Path $artifactsRoot 'release'
$setupStaging = Join-Path $artifactsRoot 'setup-staging'
$legacySetupOutput = Join-Path $artifactsRoot 'setup-publish'
$payloadPath = Join-Path $setupStaging 'Cer3erusKeeper.payload.zip'
$dotnetRoot = Split-Path -Parent (Get-Command dotnet).Source
$dotnetLicense = Join-Path $dotnetRoot 'LICENSE.txt'
$dotnetNotices = Join-Path $dotnetRoot 'ThirdPartyNotices.txt'
$iexpressPath = Join-Path $env:WINDIR 'System32\iexpress.exe'

foreach ($requiredPath in @($appProject, $setupScript, $dotnetLicense, $dotnetNotices, $iexpressPath)) {
    if (-not (Test-Path -LiteralPath $requiredPath -PathType Leaf)) {
        throw "Required release input was not found: $requiredPath"
    }
}

New-Item -ItemType Directory -Path $artifactsRoot -Force | Out-Null
foreach ($outputPath in @($appPublish, $releaseRoot, $setupStaging)) {
    if (Test-Path -LiteralPath $outputPath) {
        Remove-Item -LiteralPath $outputPath -Recurse -Force
    }
    New-Item -ItemType Directory -Path $outputPath -Force | Out-Null
}
if (Test-Path -LiteralPath $legacySetupOutput) {
    Remove-Item -LiteralPath $legacySetupOutput -Recurse -Force
}
Copy-Item -LiteralPath $dotnetLicense -Destination (Join-Path $artifactsRoot 'DOTNET-LICENSE.txt') -Force
Copy-Item -LiteralPath $dotnetNotices -Destination (Join-Path $artifactsRoot 'THIRD-PARTY-NOTICES.txt') -Force

dotnet publish $appProject `
    --configuration Release `
    --runtime win-x64 `
    --self-contained true `
    --output $appPublish `
    -p:DebugSymbols=false `
    -p:DebugType=None
if ($LASTEXITCODE -ne 0) {
    throw "Application publish failed with exit code $LASTEXITCODE."
}

Copy-Item -LiteralPath $dotnetLicense -Destination (Join-Path $appPublish 'DOTNET-LICENSE.txt') -Force
Copy-Item -LiteralPath $dotnetNotices -Destination (Join-Path $appPublish 'THIRD-PARTY-NOTICES.txt') -Force
Copy-Item -LiteralPath $dotnetLicense -Destination (Join-Path $releaseRoot 'DOTNET-LICENSE.txt') -Force
Copy-Item -LiteralPath $dotnetNotices -Destination (Join-Path $releaseRoot 'THIRD-PARTY-NOTICES.txt') -Force
Copy-Item -LiteralPath (Join-Path $projectRoot 'LICENSE') -Destination (Join-Path $releaseRoot 'LICENSE') -Force

Compress-Archive -Path (Join-Path $appPublish '*') -DestinationPath $payloadPath -Force

$setupFiles = @(
    @{ Source = $setupScript; Name = 'Setup.ps1' },
    @{ Source = (Join-Path $projectRoot 'LICENSE'); Name = 'LICENSE' },
    @{ Source = $dotnetLicense; Name = 'DOTNET-LICENSE.txt' },
    @{ Source = $dotnetNotices; Name = 'THIRD-PARTY-NOTICES.txt' }
)
foreach ($file in $setupFiles) {
    Copy-Item -LiteralPath $file.Source -Destination (Join-Path $setupStaging $file.Name) -Force
}

$setupExecutable = Join-Path $releaseRoot 'Cer3erusKeeper-Setup.exe'
$sedPath = Join-Path $artifactsRoot 'Cer3erusKeeper-Setup.sed'
$sedContent = @"
[Version]
Class=IEXPRESS
SEDVersion=3
[Options]
PackagePurpose=InstallApp
ShowInstallProgramWindow=0
HideExtractAnimation=1
UseLongFileName=1
InsideCompressed=0
CAB_FixedSize=0
CAB_ResvCodeSigning=0
RebootMode=N
InstallPrompt=
DisplayLicense=
FinishMessage=
TargetName=$setupExecutable
FriendlyName=Cer3erusKeeper Setup
AppLaunched=powershell.exe -NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File Setup.ps1
PostInstallCmd=<None>
AdminQuietInstCmd=
UserQuietInstCmd=
SourceFiles=SourceFiles
[Strings]
FILE0="Setup.ps1"
FILE1="Cer3erusKeeper.payload.zip"
FILE2="LICENSE"
FILE3="DOTNET-LICENSE.txt"
FILE4="THIRD-PARTY-NOTICES.txt"
[SourceFiles]
SourceFiles0=$setupStaging\
[SourceFiles0]
%FILE0%=
%FILE1%=
%FILE2%=
%FILE3%=
%FILE4%=
"@
[IO.File]::WriteAllText($sedPath, $sedContent, [Text.Encoding]::ASCII)
& $iexpressPath /N $sedPath
$iexpressExitCode = $LASTEXITCODE
if ($iexpressExitCode -ne 0) {
    throw "IExpress failed to start package creation (exit code $iexpressExitCode)."
}

$lastSize = -1L
$stableSizeCount = 0
for ($attempt = 0; $attempt -lt 300 -and $stableSizeCount -lt 3; $attempt++) {
    if (Test-Path -LiteralPath $setupExecutable -PathType Leaf) {
        $currentSize = (Get-Item -LiteralPath $setupExecutable).Length
        if ($currentSize -gt 0 -and $currentSize -eq $lastSize) {
            $stableSizeCount++
        }
        else {
            $stableSizeCount = 0
            $lastSize = $currentSize
        }
    }
    Start-Sleep -Seconds 2
}
if ($stableSizeCount -lt 3) {
    throw 'IExpress did not create a stable setup executable within 10 minutes.'
}

$iexpressIntermediateFiles = @(
    (Join-Path $releaseRoot '~Cer3erusKeeper-Setup.CAB'),
    (Join-Path $releaseRoot '~Cer3erusKeeper-Setup.DDF'),
    (Join-Path $releaseRoot '~Cer3erusKeeper-Setup_LAYOUT.INF'),
    (Join-Path $releaseRoot '~Cer3erusKeeper-Setup.RPT')
)
foreach ($intermediateFile in $iexpressIntermediateFiles) {
    if (Test-Path -LiteralPath $intermediateFile -PathType Leaf) {
        Remove-Item -LiteralPath $intermediateFile -Force
    }
}

Write-Output "Release files are ready in: $releaseRoot"
