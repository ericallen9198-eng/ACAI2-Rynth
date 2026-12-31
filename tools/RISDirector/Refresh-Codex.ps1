param([string]$Python="python")
$ErrorActionPreference="Stop"
$tmp=New-Item -ItemType Directory -Path (Join-Path $env:TEMP ("ris-codex-"+[Guid]::NewGuid()))
try {
    $urls=@{
        cat='https://www.acdreamweave.com/assets/ca-planner/catalog.js'
        wiki='https://wiki.acdreamweave.com/index.php/Class_Abilities'
        facet='https://wiki.acdreamweave.com/index.php/Player_Facets'
    }
    foreach($key in $urls.Keys){
        Invoke-WebRequest $urls[$key] -TimeoutSec 30 -OutFile (Join-Path $tmp.FullName "dw$key.tmp")
    }
    & $Python "$PSScriptRoot/BuildCodex.py" $tmp.FullName "$PSScriptRoot/DreamWeave.sqlite"
    if($LASTEXITCODE){throw "Catalog validation failed"}
} finally {
    foreach($key in $urls.Keys){
        $file=Join-Path $tmp.FullName "dw$key.tmp"
        if(Test-Path -LiteralPath $file){Remove-Item -LiteralPath $file}
    }
    Remove-Item -LiteralPath $tmp.FullName
}
