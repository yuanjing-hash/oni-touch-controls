param(
    [Parameter(Mandatory = $true)][string]$GameManaged,
    [Parameter(Mandatory = $true)][string]$Compiler
)
$ErrorActionPreference = 'Stop'
$repo = Split-Path -Parent $PSScriptRoot
$output = Join-Path $repo ('build/preferences-test-' + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Force -Path $output | Out-Null
$json = Join-Path $output 'Newtonsoft.Json.dll'
Copy-Item -LiteralPath (Join-Path $GameManaged 'Newtonsoft.Json.dll') -Destination $json
$runner = Join-Path $output 'PreferencesTests.exe'
& $Compiler /nologo /target:exe /langversion:7.3 /warnaserror+ "/reference:$json" "/out:$runner" `
    (Join-Path $repo 'src/TouchPreferences.cs') (Join-Path $repo 'src/TouchContracts.cs') `
    (Join-Path $repo 'src/TouchDockBounds.cs') (Join-Path $PSScriptRoot 'PreferencesTests.cs')
if ($LASTEXITCODE -ne 0) { throw 'Preference regression fixture compilation failed.' }
& $runner (Join-Path $output 'game-root')
if ($LASTEXITCODE -ne 0) { throw 'Preference regression fixture failed.' }
