$ErrorActionPreference = 'Stop'
& "$PSScriptRoot\build.cmd" --quiet
if ($LASTEXITCODE -ne 0) { throw "Build failed ($LASTEXITCODE)" }
