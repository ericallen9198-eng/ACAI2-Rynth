$ErrorActionPreference='Stop'
function Merge-Registration([string]$Existing, [string]$PluginPath) {
    if ($PluginPath.Contains(';')) { throw 'Rynth cannot register paths containing semicolons.' }
    $entries = @($Existing.Split(';') | ForEach-Object { $_.Trim() } | Where-Object { $_ })
    if ($entries -notcontains $PluginPath) { $entries += $PluginPath }
    return ($entries -join ';')
}

function Register-Recorder([string]$PluginPath) {
    # RynthCore's ApplyInstallerPluginRegistration consumes this on next launch.
    $name='PendingPluginRegistration'
    $key=[Microsoft.Win32.Registry]::CurrentUser.CreateSubKey('Software\Rynth')
    try {
        $existing=$key.GetValue($name)
        if ($null -eq $existing) {
            $machine=[Microsoft.Win32.RegistryKey]::OpenBaseKey('LocalMachine','Registry32')
            try {
                $shared=$machine.OpenSubKey('Software\Rynth')
                if ($shared) {
                    try { $existing=$shared.GetValue($name) } finally { $shared.Dispose() }
                }
            } finally { $machine.Dispose() }
        }
        $value=Merge-Registration $existing $PluginPath
        $key.SetValue($name,$value,[Microsoft.Win32.RegistryValueKind]::String)
        if ($key.GetValue($name) -ne $value) { throw 'Unable to verify plugin registration.' }
    } finally { $key.Dispose() }
}

try {
    if (Get-Process -Name 'RynthCore.App.Avalonia','acclient' -ErrorAction SilentlyContinue) {
        throw 'Close RynthCore and the game, then run Install.cmd again.'
    }
    if (!(Get-Command dotnet -ErrorAction SilentlyContinue) -or !(dotnet --list-sdks | Select-String '^10\.')) {
        throw 'Install the .NET 10 SDK from https://dotnet.microsoft.com/download/dotnet/10.0 and run Install.cmd again.'
    }
    $root=Join-Path $env:LOCALAPPDATA 'RynthNavRecorder'
    $config=Join-Path $root 'folder.txt'
    $ai='C:\Games\RynthSuite\RynthAi'
    if (Test-Path -LiteralPath $config) { $ai=Split-Path -Parent (Get-Content -LiteralPath $config -Raw).Trim() }
    if (!(Test-Path -LiteralPath $ai -PathType Container)) {
        $ai=(Read-Host 'Paste your RynthAi data folder path (the parent of NavProfiles)').Trim().Trim('"')
    }
    if (!(Test-Path -LiteralPath $ai -PathType Container)) { throw 'RynthAi data folder not found.' }
    $nav=Join-Path (Get-Item -LiteralPath $ai).FullName 'NavProfiles'
    $dest=Join-Path $root 'Plugin'
    $stage=Join-Path $root ([guid]::NewGuid().ToString())
    Push-Location (Join-Path $PSScriptRoot 'source')
    try {
        dotnet publish NavRecorder.csproj -c Release -o $stage -p:NuGetAudit=false
        if ($LASTEXITCODE -ne 0) { throw 'Windows publish failed.' }
        $marker='obj\Release\net10.0-windows\win-x86\rynth-plugin.embedded'
        if (!(Test-Path $marker)) { throw 'Missing Windows manifest marker.' }
        $dll=Join-Path $stage 'NavRecorder.dll'
        if ([Reflection.AssemblyName]::GetAssemblyName($dll).Name -ne 'NavRecorder') { throw 'Invalid plugin assembly.' }
    } finally { Pop-Location }
    [IO.Directory]::CreateDirectory($nav) | Out-Null
    $backup=$dest+'.backup-'+[guid]::NewGuid()
    $path=Join-Path $dest 'NavRecorder.dll'
    if (Test-Path -LiteralPath $dest) { Move-Item -LiteralPath $dest -Destination $backup }
    try {
        Move-Item -LiteralPath $stage -Destination $dest
        [IO.File]::WriteAllText($config,$nav)
        Register-Recorder $path
    } catch {
        if (Test-Path -LiteralPath $dest) { Move-Item -LiteralPath $dest -Destination $stage }
        if (Test-Path -LiteralPath $backup) { Move-Item -LiteralPath $backup -Destination $dest }
        throw
    }
    Write-Host "Installed $path"
    Write-Host "Recording folder: $nav"
    Write-Host 'Start RynthCore to finish automatic registration. Click the path icon in game.'
} catch { Write-Host $_.Exception.Message -ForegroundColor Red; exit 1 }
