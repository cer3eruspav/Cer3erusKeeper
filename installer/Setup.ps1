#requires -Version 5.1
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

Add-Type -AssemblyName System.Windows.Forms
Add-Type -AssemblyName System.Drawing
Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem
[System.Windows.Forms.Application]::EnableVisualStyles()

$productName = 'Cer3erusKeeper'
$contextMenuKey = 'Software\Classes\DesktopBackground\Shell\Cer3erusKeeper'
$uninstallKey = 'Software\Microsoft\Windows\CurrentVersion\Uninstall\Cer3erusKeeper'
$defaultInstallPath = Join-Path $env:LOCALAPPDATA 'Programs\Cer3erusKeeper'

function Get-SafeTargetPath {
    param(
        [Parameter(Mandatory = $true)][string]$Root,
        [Parameter(Mandatory = $true)][string]$RelativePath
    )

    if ([IO.Path]::IsPathRooted($RelativePath)) {
        throw "The package contains an invalid path: $RelativePath"
    }

    $rootPath = [IO.Path]::GetFullPath($Root).TrimEnd('\') + '\'
    $targetPath = [IO.Path]::GetFullPath([IO.Path]::Combine($rootPath, $RelativePath))
    if (-not $targetPath.StartsWith($rootPath, [StringComparison]::OrdinalIgnoreCase)) {
        throw "The package path escapes the installation folder: $RelativePath"
    }
    return $targetPath
}

function Register-ContextMenu {
    param([Parameter(Mandatory = $true)][string]$ApplicationPath)

    if (-not (Test-Path -LiteralPath $ApplicationPath -PathType Leaf)) {
        throw "The application executable was not installed: $ApplicationPath"
    }

    $parent = [Microsoft.Win32.Registry]::CurrentUser.CreateSubKey($contextMenuKey)
    if ($null -eq $parent) {
        throw 'Could not create the desktop context-menu registration.'
    }
    try {
        $parent.SetValue('MUIVerb', $productName)
        $parent.SetValue('Icon', "`"$ApplicationPath`",0")
        $parent.SetValue('SubCommands', '')
        $parent.SetValue('Position', 'Top')

        $commands = @(
            @{ Key = 'ReviewDesktop'; Label = 'Review desktop'; Argument = '--archive' },
            @{ Key = 'OpenDrawer'; Label = 'Open archive'; Argument = '--restore' },
            @{ Key = 'OpenApp'; Label = 'Open Cer3erusKeeper'; Argument = '' }
        )
        foreach ($item in $commands) {
            $command = $parent.CreateSubKey("shell\$($item.Key)")
            if ($null -eq $command) {
                throw "Could not create the $($item.Label) context-menu command."
            }
            try {
                $command.SetValue('MUIVerb', $item.Label)
                $command.SetValue('Icon', "`"$ApplicationPath`",0")
                $target = $command.CreateSubKey('command')
                if ($null -eq $target) {
                    throw "Could not create the $($item.Label) command target."
                }
                try {
                    $commandLine = "`"$ApplicationPath`""
                    if ($item.Argument) {
                        $commandLine += " $($item.Argument)"
                    }
                    $target.SetValue('', $commandLine)
                }
                finally {
                    $target.Dispose()
                }
            }
            finally {
                $command.Dispose()
            }
        }
    }
    finally {
        $parent.Dispose()
    }
}

function Register-Uninstaller {
    param([Parameter(Mandatory = $true)][string]$InstallPath)

    $scriptPath = Join-Path $InstallPath 'Uninstall.ps1'
    if (-not (Test-Path -LiteralPath $scriptPath -PathType Leaf)) {
        throw "The uninstaller script was not installed: $scriptPath"
    }
    $powershellPath = Join-Path $PSHOME 'powershell.exe'
    $key = [Microsoft.Win32.Registry]::CurrentUser.CreateSubKey($uninstallKey)
    if ($null -eq $key) {
        throw 'Could not register Cer3erusKeeper in Installed apps.'
    }
    try {
        $key.SetValue('DisplayName', $productName)
        $key.SetValue('DisplayVersion', '1.0.0')
        $key.SetValue('Publisher', 'CER3ERUS TECH')
        $key.SetValue('InstallLocation', $InstallPath)
        $key.SetValue('UninstallString',
            "`"$powershellPath`" -NoProfile -ExecutionPolicy Bypass -File `"$scriptPath`"")
        $key.SetValue('NoModify', 1, [Microsoft.Win32.RegistryValueKind]::DWord)
        $key.SetValue('NoRepair', 1, [Microsoft.Win32.RegistryValueKind]::DWord)
    }
    finally {
        $key.Dispose()
    }
}

function Refresh-Shell {
    if (-not ('Cer3erusKeeperShellRefresh' -as [type])) {
        Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
public static class Cer3erusKeeperShellRefresh
{
    [DllImport("shell32.dll")]
    public static extern void SHChangeNotify(uint eventId, uint flags, IntPtr item1, IntPtr item2);
}
'@
    }
    [Cer3erusKeeperShellRefresh]::SHChangeNotify(0x08000000, 0, [IntPtr]::Zero, [IntPtr]::Zero)
}

function Install-Cer3erusKeeper {
    param(
        [Parameter(Mandatory = $true)][string]$InstallPath,
        [Parameter(Mandatory = $true)][bool]$AddContextMenu
    )

    $root = [IO.Path]::GetFullPath($InstallPath)
    [IO.Directory]::CreateDirectory($root) | Out-Null
    $probePath = Join-Path $root ('.write-test-' + [Guid]::NewGuid().ToString('N'))
    [IO.File]::WriteAllText($probePath, '')
    [IO.File]::Delete($probePath)

    $archivePath = Join-Path $PSScriptRoot 'Cer3erusKeeper.payload.zip'
    if (-not (Test-Path -LiteralPath $archivePath -PathType Leaf)) {
        throw "The application payload was not found: $archivePath"
    }

    $archive = [IO.Compression.ZipFile]::OpenRead($archivePath)
    $installedFiles = [System.Collections.Generic.List[string]]::new()
    try {
        foreach ($entry in $archive.Entries) {
            $relativePath = $entry.FullName.Replace('/', '\')
            $destination = Get-SafeTargetPath -Root $root -RelativePath $relativePath
            if ([string]::IsNullOrEmpty($entry.Name)) {
                [IO.Directory]::CreateDirectory($destination) | Out-Null
                continue
            }

            [IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($destination)) | Out-Null
            $inputStream = $entry.Open()
            $outputStream = [IO.File]::Open(
                $destination,
                [IO.FileMode]::Create,
                [IO.FileAccess]::Write,
                [IO.FileShare]::None)
            try {
                $inputStream.CopyTo($outputStream)
            }
            finally {
                $outputStream.Dispose()
                $inputStream.Dispose()
            }
            $installedFiles.Add($destination.Substring(([IO.Path]::GetFullPath($root).TrimEnd('\') + '\').Length))
        }
    }
    finally {
        $archive.Dispose()
    }

    $manifestPath = Join-Path $root 'install-manifest.json'
    $manifestJson = ConvertTo-Json -InputObject @($installedFiles) -Depth 3
    [IO.File]::WriteAllText($manifestPath, $manifestJson, [Text.UTF8Encoding]::new($false))

    if ($AddContextMenu) {
        Register-ContextMenu -ApplicationPath (Join-Path $root 'Cer3erusKeeper.exe')
    }
    else {
        [Microsoft.Win32.Registry]::CurrentUser.DeleteSubKeyTree($contextMenuKey, $false)
    }
    Register-Uninstaller -InstallPath $root
    Refresh-Shell
}

$form = New-Object System.Windows.Forms.Form
$form.Text = 'Cer3erusKeeper Setup'
$form.StartPosition = 'CenterScreen'
$form.Size = New-Object System.Drawing.Size(660, 690)
$form.MinimumSize = New-Object System.Drawing.Size(620, 650)
$form.BackColor = [System.Drawing.Color]::FromArgb(244, 246, 245)
$form.Font = New-Object System.Drawing.Font('Segoe UI', 9)

$title = New-Object System.Windows.Forms.Label
$title.Text = 'Install Cer3erusKeeper'
$title.Font = New-Object System.Drawing.Font('Segoe UI Semibold', 19)
$title.Location = New-Object System.Drawing.Point(26, 22)
$title.Size = New-Object System.Drawing.Size(580, 35)
$form.Controls.Add($title)

$subtitle = New-Object System.Windows.Forms.Label
$subtitle.Text = 'A small drawer for your desktop files.'
$subtitle.Location = New-Object System.Drawing.Point(28, 62)
$subtitle.Size = New-Object System.Drawing.Size(580, 24)
$subtitle.ForeColor = [System.Drawing.Color]::FromArgb(89, 102, 95)
$form.Controls.Add($subtitle)

$locationLabel = New-Object System.Windows.Forms.Label
$locationLabel.Text = 'Install location'
$locationLabel.Location = New-Object System.Drawing.Point(28, 105)
$locationLabel.Size = New-Object System.Drawing.Size(200, 22)
$form.Controls.Add($locationLabel)

$pathBox = New-Object System.Windows.Forms.TextBox
$pathBox.Text = $defaultInstallPath
$pathBox.Location = New-Object System.Drawing.Point(28, 130)
$pathBox.Size = New-Object System.Drawing.Size(475, 27)
$form.Controls.Add($pathBox)

$browseButton = New-Object System.Windows.Forms.Button
$browseButton.Text = 'Browse...'
$browseButton.Location = New-Object System.Drawing.Point(512, 128)
$browseButton.Size = New-Object System.Drawing.Size(100, 30)
$browseButton.Add_Click({
    $dialog = New-Object System.Windows.Forms.FolderBrowserDialog
    $dialog.Description = 'Choose where Cer3erusKeeper will be installed'
    $dialog.SelectedPath = $pathBox.Text
    if ($dialog.ShowDialog($form) -eq [System.Windows.Forms.DialogResult]::OK) {
        $pathBox.Text = $dialog.SelectedPath
    }
    $dialog.Dispose()
})
$form.Controls.Add($browseButton)

$contextCheckBox = New-Object System.Windows.Forms.CheckBox
$contextCheckBox.Text = 'Add desktop-background right-click commands'
$contextCheckBox.Checked = $true
$contextCheckBox.Location = New-Object System.Drawing.Point(28, 170)
$contextCheckBox.Size = New-Object System.Drawing.Size(500, 25)
$form.Controls.Add($contextCheckBox)

$licenseHeading = New-Object System.Windows.Forms.Label
$licenseHeading.Text = 'License terms'
$licenseHeading.Location = New-Object System.Drawing.Point(28, 207)
$licenseHeading.Size = New-Object System.Drawing.Size(200, 22)
$form.Controls.Add($licenseHeading)

$licenseText = New-Object System.Windows.Forms.TextBox
$licenseText.Multiline = $true
$licenseText.ReadOnly = $true
$licenseText.WordWrap = $true
$licenseText.ScrollBars = [System.Windows.Forms.ScrollBars]::Vertical
$licenseText.Location = New-Object System.Drawing.Point(28, 232)
$licenseText.Size = New-Object System.Drawing.Size(584, 270)
$licenseText.BackColor = [System.Drawing.Color]::White
$licenseParts = @('LICENSE', 'DOTNET-LICENSE.txt', 'THIRD-PARTY-NOTICES.txt')
$licenseText.Text = ($licenseParts | ForEach-Object {
    $path = Join-Path $PSScriptRoot $_
    if (-not (Test-Path -LiteralPath $path -PathType Leaf)) {
        throw "A required license notice was not found: $path"
    }
    "===== $_ =====`r`n" + [IO.File]::ReadAllText($path)
}) -join "`r`n`r`n"
$form.Controls.Add($licenseText)

$acceptCheckBox = New-Object System.Windows.Forms.CheckBox
$acceptCheckBox.Text = 'I agree to the license terms.'
$acceptCheckBox.Location = New-Object System.Drawing.Point(28, 512)
$acceptCheckBox.Size = New-Object System.Drawing.Size(400, 25)
$form.Controls.Add($acceptCheckBox)

$preserveLabel = New-Object System.Windows.Forms.Label
$preserveLabel.Text = 'Uninstall keeps your Backups folder and settings.json.'
$preserveLabel.Location = New-Object System.Drawing.Point(28, 545)
$preserveLabel.Size = New-Object System.Drawing.Size(560, 22)
$preserveLabel.ForeColor = [System.Drawing.Color]::FromArgb(89, 102, 95)
$form.Controls.Add($preserveLabel)

$statusLabel = New-Object System.Windows.Forms.Label
$statusLabel.Location = New-Object System.Drawing.Point(28, 573)
$statusLabel.Size = New-Object System.Drawing.Size(580, 30)
$statusLabel.ForeColor = [System.Drawing.Color]::FromArgb(23, 107, 77)
$form.Controls.Add($statusLabel)

$installButton = New-Object System.Windows.Forms.Button
$installButton.Text = 'Install'
$installButton.Location = New-Object System.Drawing.Point(478, 610)
$installButton.Size = New-Object System.Drawing.Size(134, 34)
$installButton.BackColor = [System.Drawing.Color]::FromArgb(23, 107, 77)
$installButton.ForeColor = [System.Drawing.Color]::White
$installButton.FlatStyle = [System.Windows.Forms.FlatStyle]::Flat
$installButton.Add_Click({
    if (-not $acceptCheckBox.Checked) {
        [System.Windows.Forms.MessageBox]::Show(
            $form,
            'Please accept the license terms before installing.',
            'License required',
            [System.Windows.Forms.MessageBoxButtons]::OK,
            [System.Windows.Forms.MessageBoxIcon]::Information) | Out-Null
        return
    }

    try {
        $target = [IO.Path]::GetFullPath($pathBox.Text.Trim())
        if ([string]::IsNullOrWhiteSpace($pathBox.Text) -or
            $target.Equals([IO.Path]::GetPathRoot($target), [StringComparison]::OrdinalIgnoreCase)) {
            throw 'Choose a folder for the installation.'
        }

        $form.UseWaitCursor = $true
        $installButton.Enabled = $false
        $statusLabel.Text = 'Installing Cer3erusKeeper...'
        [System.Windows.Forms.Application]::DoEvents()
        Install-Cer3erusKeeper -InstallPath $target -AddContextMenu $contextCheckBox.Checked
        $statusLabel.Text = 'Installation completed. Cer3erusKeeper is ready.'
        [System.Windows.Forms.MessageBox]::Show(
            $form,
            'Installation completed. Cer3erusKeeper is ready from the desktop right-click menu.',
            'Cer3erusKeeper',
            [System.Windows.Forms.MessageBoxButtons]::OK,
            [System.Windows.Forms.MessageBoxIcon]::Information) | Out-Null
        $form.DialogResult = [System.Windows.Forms.DialogResult]::OK
        $form.Close()
    }
    catch {
        $form.UseWaitCursor = $false
        $installButton.Enabled = $true
        $statusLabel.Text = $_.Exception.Message
        [System.Windows.Forms.MessageBox]::Show(
            $form,
            $_.Exception.Message,
            'Installation failed',
            [System.Windows.Forms.MessageBoxButtons]::OK,
            [System.Windows.Forms.MessageBoxIcon]::Error) | Out-Null
    }
})
$form.Controls.Add($installButton)

$cancelButton = New-Object System.Windows.Forms.Button
$cancelButton.Text = 'Cancel'
$cancelButton.Location = New-Object System.Drawing.Point(368, 610)
$cancelButton.Size = New-Object System.Drawing.Size(100, 34)
$cancelButton.Add_Click({ $form.Close() })
$form.Controls.Add($cancelButton)
$form.AcceptButton = $installButton
$form.CancelButton = $cancelButton

$form.ShowDialog() | Out-Null
$form.Dispose()
