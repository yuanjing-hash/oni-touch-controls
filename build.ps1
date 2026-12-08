param(
    [Parameter(Mandatory = $true)][string]$GameManaged,
    [string]$Compiler,
    [string]$OutputDirectory = (Join-Path $PSScriptRoot 'build/delivery')
)
$ErrorActionPreference = 'Stop'
if (!$Compiler) {
    $roslyn = Get-Command csc.exe -ErrorAction SilentlyContinue
    if ($roslyn) { $Compiler = $roslyn.Source }
    else {
        $vswhere = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio/Installer/vswhere.exe'
        if (Test-Path -LiteralPath $vswhere) {
            $Compiler = & $vswhere -latest -products '*' -requires Microsoft.Component.MSBuild `
                -find 'MSBuild\**\Bin\Roslyn\csc.exe' | Select-Object -First 1
        }
    }
}
if (!$Compiler -or !(Test-Path -LiteralPath $Compiler -PathType Leaf)) {
    throw '找不到 Roslyn csc.exe。请通过 -Compiler 指定编译器。'
}

$names = @('Assembly-CSharp.dll', 'Assembly-CSharp-firstpass.dll', '0Harmony.dll', 'Newtonsoft.Json.dll',
    'UnityEngine.CoreModule.dll', 'UnityEngine.InputLegacyModule.dll', 'UnityEngine.UI.dll',
    'UnityEngine.UIModule.dll', 'UnityEngine.UIElementsModule.dll', 'UnityEngine.TextRenderingModule.dll', 'UnityEngine.PhysicsModule.dll',
    'UnityEngine.Physics2DModule.dll', 'Unity.TextMeshPro.dll', 'netstandard.dll')
$references = foreach ($name in $names) {
    $path = Join-Path $GameManaged $name
    if (!(Test-Path -LiteralPath $path -PathType Leaf)) { throw "Missing game assembly $path" }
    "/reference:$path"
}

$output = [IO.Path]::GetFullPath($OutputDirectory)
if (Test-Path -LiteralPath $output) { throw 'OutputDirectory must be fresh. Existing builds are preserved.' }
$versionLine = Get-Content -LiteralPath (Join-Path $PSScriptRoot 'mod_info.yaml') |
    Where-Object { $_ -match '^version: [0-9]+\.[0-9]+\.[0-9]+$' }
if (@($versionLine).Count -ne 1) { throw 'mod_info.yaml must supply an unambiguous three-part version.' }
$version = $versionLine.Substring(9)
$stage = Join-Path $output 'copy'
$runtime = Join-Path $stage 'mods/local/OniTouchControls'
New-Item -ItemType Directory -Force -Path $runtime | Out-Null
$dll = Join-Path $runtime 'OniTouchControls.dll'
$sources = @(Get-ChildItem -LiteralPath (Join-Path $PSScriptRoot 'src') -Filter '*.cs' -File | Sort-Object Name | ForEach-Object FullName)
& $Compiler /nologo /target:library /langversion:7.3 /deterministic+ /optimize+ /warnaserror+ "/out:$dll" @references @sources
if ($LASTEXITCODE -ne 0) { throw 'Touch mod compilation failed.' }
foreach ($name in @('mod.yaml', 'mod_info.yaml')) {
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot $name) -Destination $runtime
}
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'LICENSE') -Destination (Join-Path $runtime 'LICENSE.txt')
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'SOURCE-LICENSE.txt') -Destination $runtime
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'docs/install.txt') -Destination (Join-Path $stage '使用说明.txt')

$archive = Join-Path $output "oni-touch-controls-v$version.zip"
Add-Type -AssemblyName System.IO.Compression.FileSystem
[IO.Compression.ZipFile]::CreateFromDirectory($stage, $archive)
$expected = @('mods/local/OniTouchControls/OniTouchControls.dll', 'mods/local/OniTouchControls/mod.yaml',
    'mods/local/OniTouchControls/mod_info.yaml', 'mods/local/OniTouchControls/LICENSE.txt',
    'mods/local/OniTouchControls/SOURCE-LICENSE.txt', '使用说明.txt')
$zip = [IO.Compression.ZipFile]::OpenRead($archive)
try {
    $zipPaths = @($zip.Entries | ForEach-Object { $_.FullName.Replace('\','/') })
    if (@(Compare-Object $expected $zipPaths).Count -ne 0) { throw 'Unexpected installation package contents.' }
    foreach ($entry in $zip.Entries) {
        $stream = $entry.Open()
        try { $actual = (Get-FileHash -InputStream $stream -Algorithm SHA256).Hash }
        finally { $stream.Dispose() }
        $file = Join-Path $stage $entry.FullName
        if ($actual -ne (Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash) { throw "ZIP mismatch: $($entry.FullName)" }
    }
}
finally { $zip.Dispose() }
$digest = (Get-FileHash -LiteralPath $archive -Algorithm SHA256).Hash.ToLowerInvariant()
Set-Content -Encoding ASCII -LiteralPath "$archive.sha256" -Value ($digest + '  ' + [IO.Path]::GetFileName($archive))
Write-Output "$archive ($digest)"
