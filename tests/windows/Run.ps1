param([Parameter(Mandatory = $true)][string]$GameManaged)

$ErrorActionPreference = 'Stop'
$repo = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$output = Join-Path $repo 'build/windows-tests'
$compiler = Join-Path $env:WINDIR 'Microsoft.NET/Framework64/v4.0.30319/csc.exe'
$core = Join-Path $GameManaged 'UnityEngine.CoreModule.dll'
$facade = Join-Path $GameManaged 'netstandard.dll'
$test = Join-Path $output 'NativeLifecycleTests.exe'

New-Item -ItemType Directory -Force -Path $output | Out-Null
Copy-Item -LiteralPath $core,$facade -Destination $output -Force
& $compiler /nologo /target:exe /platform:x64 /checked- /warnaserror+ "/reference:$core" "/reference:$facade" "/out:$test" `
    (Join-Path $repo 'src/TouchContracts.cs') (Join-Path $repo 'src/TouchText.cs') `
    (Join-Path $repo 'src/WindowsTouchSource.cs') `
    (Join-Path $PSScriptRoot 'NativeLifecycleTests.cs')
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
& $test
exit $LASTEXITCODE
