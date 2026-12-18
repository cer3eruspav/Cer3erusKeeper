#requires -Version 5.1
[CmdletBinding()]
param(
    [string]$InstallPath = $PSScriptRoot
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

Add-Type -AssemblyName System.Windows.Forms

try {
    $root = [IO.Path]::GetFullPath($InstallPath).TrimEnd('\')
    $manifestPath = Join-Path $root 'install-manifest.json'
    if (-not (Test-Path -LiteralPath $manifestPath -PathType Leaf)) {
        throw 'The install manifest is missing. No files were removed.'
    }

    $files = @(Get-Content -LiteralPath $manifestPath -Raw -Encoding UTF8 | ConvertFrom-Json)
    if ($files.Count -eq 0) {
        throw 'The install manifest is empty or invalid. No files were removed.'
    }

    $answer = [System.Windows.Forms.MessageBox]::Show(
        'Remove Cer3erusKeeper? The Backups folder and settings.json will remain.',
        'Uninstall Cer3erusKeeper',
        [System.Windows.Forms.MessageBoxButtons]::YesNo,
        [System.Windows.Forms.MessageBoxIcon]::Question)
    if ($answer -ne [System.Windows.Forms.DialogResult]::Yes) {
        exit 0
    }

    $runningApp = Get-Process -Name 'Cer3erusKeeper' -ErrorAction SilentlyContinue
    if ($runningApp) {
        throw 'Close Cer3erusKeeper before uninstalling, then run the uninstaller again.'
    }

    $rootPrefix = $root + '\'
    $backupRoot = Join-Path $root 'Backups'
    $backupPrefix = $backupRoot.TrimEnd('\') + '\'
    $deferredScript = Join-Path $root 'Uninstall.ps1'
    $errors = [System.Collections.Generic.List[string]]::new()

    foreach ($relativePath in $files) {
        $relative = [string]$relativePath
        if ([IO.Path]::IsPathRooted($relative)) {
            throw "The install manifest contains an invalid path: $relative"
        }

        $target = [IO.Path]::GetFullPath([IO.Path]::Combine($root, $relative))
        if (-not $target.StartsWith($rootPrefix, [StringComparison]::OrdinalIgnoreCase)) {
            throw "The install manifest path escapes the installation folder: $relative"
        }

        if ($target.Equals((Join-Path $root 'settings.json'), [StringComparison]::OrdinalIgnoreCase) -or
            $target.Equals($manifestPath, [StringComparison]::OrdinalIgnoreCase) -or
            $target.Equals($backupRoot, [StringComparison]::OrdinalIgnoreCase) -or
            $target.StartsWith($backupPrefix, [StringComparison]::OrdinalIgnoreCase) -or
            $target.Equals($deferredScript, [StringComparison]::OrdinalIgnoreCase)) {
            continue
        }

        if (Test-Path -LiteralPath $target -PathType Leaf) {
            try {
                Remove-Item -LiteralPath $target -Force
            }
            catch {
                $errors.Add($target + ' — ' + $_.Exception.Message)
            }
        }
    }

    if ($errors.Count -gt 0) {
        $errorDetails = $errors -join [Environment]::NewLine
        throw ('Some application files could not be removed:' + [Environment]::NewLine + $errorDetails)
    }

    Remove-Item -LiteralPath $manifestPath -Force
    $contextMenuPath = 'Registry::HKEY_CURRENT_USER\Software\Classes\DesktopBackground\Shell\Cer3erusKeeper'
    if (Test-Path -LiteralPath $contextMenuPath) {
        Remove-Item -LiteralPath $contextMenuPath -Recurse -Force
    }
    $uninstallKey = 'Registry::HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Uninstall\Cer3erusKeeper'
    if (Test-Path -LiteralPath $uninstallKey) {
        Remove-Item -LiteralPath $uninstallKey -Recurse -Force
    }

    Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
public static class Cer3erusKeeperShellRefresh
{
    [DllImport("shell32.dll")]
    public static extern void SHChangeNotify(uint eventId, uint flags, IntPtr item1, IntPtr item2);
}
'@
    [Cer3erusKeeperShellRefresh]::SHChangeNotify(0x08000000, 0, [IntPtr]::Zero, [IntPtr]::Zero)

    $directories = foreach ($relativePath in $files) {
        $target = [IO.Path]::GetFullPath([IO.Path]::Combine($root, [string]$relativePath))
        Split-Path -Parent $target
    }
    foreach ($directory in ($directories | Sort-Object Length -Descending -Unique)) {
        if ($directory.StartsWith($rootPrefix, [StringComparison]::OrdinalIgnoreCase) -and
            (Test-Path -LiteralPath $directory -PathType Container) -and
            -not (Get-ChildItem -LiteralPath $directory -Force | Select-Object -First 1)) {
            Remove-Item -LiteralPath $directory -Force
        }
    }

    Remove-Item -LiteralPath $deferredScript -Force
    [System.Windows.Forms.MessageBox]::Show(
        'Cer3erusKeeper was removed. Backups and settings were kept.',
        'Uninstall complete',
        [System.Windows.Forms.MessageBoxButtons]::OK,
        [System.Windows.Forms.MessageBoxIcon]::Information) | Out-Null
}
catch {
    [System.Windows.Forms.MessageBox]::Show(
        $_.Exception.Message,
        'Uninstall failed',
        [System.Windows.Forms.MessageBoxButtons]::OK,
        [System.Windows.Forms.MessageBoxIcon]::Error) | Out-Null
    exit 1
}
