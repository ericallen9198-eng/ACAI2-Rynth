#requires -Version 7.0
param([Parameter(Mandatory,Position=0)][string[]]$Path)
$ErrorActionPreference = 'Stop'
[string[]]$files = foreach ($pattern in $Path) {
    foreach ($file in Get-Item -Path $pattern) {
        if ($file.Extension -notin '.af','.met') { throw "Expected .af: $file" }
        $file.FullName
    }
}
if (!$files) { throw 'No .af files found.' }
$core = 'C:\Games\RynthCore'
$plugin = 'C:\Games\RynthSuite\RynthAi\RynthCore.Plugin.RynthAi.dll'
$source = Join-Path $PSScriptRoot Check.cs
$version = (Get-FileHash $plugin).Hash.Substring(0,12) + (Get-FileHash $source).Hash.Substring(0,12)
$cache = "$env:TEMP\IRB-parser-$version"
$host32 = 'C:\Program Files (x86)\dotnet\dotnet.exe'
if (!(Test-Path "$cache\ready")) {
    New-Item $cache -ItemType Directory -Force | Out-Null
    Copy-Item "$core\*.dll" $cache -Force
    Copy-Item "$core\Runtime\PluginShared\RynthCore.*.dll" $cache -Force
    Copy-Item $plugin $cache -Force
    Copy-Item "$core\RynthCore.App.Avalonia.runtimeconfig.json" "$cache\Parser.runtimeconfig.json" -Force
    $dotnet = 'C:\Program Files\dotnet'
    $sdk = Get-ChildItem "$dotnet\sdk\10.*" -Directory | Sort-Object LastWriteTime -Descending | Select-Object -First 1
    $pack = Get-ChildItem "$dotnet\packs\Microsoft.NETCore.App.Ref\10.*" -Directory | Sort-Object LastWriteTime -Descending | Select-Object -First 1
    $refs = Get-ChildItem "$pack\ref\net10.0\*.dll" | ForEach-Object {"/reference:$($_.FullName)"}
    & "$dotnet\dotnet.exe" "$sdk\Roslyn\bincore\csc.dll" /nologo "/out:$cache\Parser.dll" /platform:x86 $refs $source
    if ($LASTEXITCODE) { throw 'Parser compilation failed.' }
    Set-Content "$cache\ready" $version
}
& $host32 "$cache\Parser.dll" @files
if ($LASTEXITCODE) { throw 'Meta validation failed. See findings above.' }
