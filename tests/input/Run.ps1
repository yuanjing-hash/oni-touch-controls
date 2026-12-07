param([Parameter(Mandatory = $true)][string]$GameManaged)

$ErrorActionPreference = 'Stop'
$repo = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$root = Join-Path $repo 'build/input-tests'
$compiler = Join-Path $env:WINDIR 'Microsoft.NET/Framework64/v4.0.30319/csc.exe'
$core = Join-Path $GameManaged 'UnityEngine.CoreModule.dll'
$facade = Join-Path $GameManaged 'netstandard.dll'
$out = Join-Path $root 'TouchGestureTests.exe'
New-Item -ItemType Directory -Force -Path $root | Out-Null
Copy-Item -LiteralPath $core,$facade -Destination $root -Force
& $compiler /nologo /target:exe /platform:x64 /checked- /warnaserror+ "/reference:$core" "/reference:$facade" "/out:$out" `
    (Join-Path $repo 'src/TouchContracts.cs') (Join-Path $repo 'src/TouchText.cs') `
    (Join-Path $repo 'src/WindowsTouchSource.cs') `
    (Join-Path $repo 'src/TouchGestureRecognizer.cs') (Join-Path $PSScriptRoot 'TouchGestureTests.cs')
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
& $out
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

$selection = Join-Path $root 'TouchWorldSelectionTests.exe'
& $compiler /nologo /target:exe /platform:x64 /checked- /warnaserror+ "/out:$selection" `
    (Join-Path $repo 'src/TouchContracts.cs') (Join-Path $repo 'src/TouchWorldSelection.cs') `
    (Join-Path $repo 'src/MoonoPointerPosition.cs') `
    (Join-Path $PSScriptRoot 'TouchWorldSelectionTests.cs')
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
& $selection
exit $LASTEXITCODE
