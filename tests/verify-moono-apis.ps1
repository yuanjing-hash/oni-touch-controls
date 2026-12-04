param(
    [Parameter(Mandatory = $true)][string]$RuntimeDll,
    [Parameter(Mandatory = $true)][string]$MoonoPlayer
)
$ErrorActionPreference = 'Stop'
Add-Type -LiteralPath (Join-Path $MoonoPlayer 'Mono.Cecil.dll')

function Add-Types($types, $index) {
    foreach ($type in $types) {
        $index[$type.FullName] = $type
        Add-Types $type.NestedTypes $index
    }
}

function Is-EngineType([string]$name) {
    return $name -match '^(UnityEngine\.|TMPro\.)'
}

function Type-Signature($type) {
    if ($type -is [Mono.Cecil.GenericParameter]) {
        $prefix = if ($type.Type -eq [Mono.Cecil.GenericParameterType]::Method) { '!!' } else { '!' }
        return $prefix + $type.Position
    }
    if ($type -is [Mono.Cecil.GenericInstanceType]) {
        $arguments = foreach ($argument in $type.GenericArguments) { Type-Signature $argument }
        return $type.ElementType.FullName + '<' + ($arguments -join ',') + '>'
    }
    if ($type -is [Mono.Cecil.ByReferenceType]) { return (Type-Signature $type.ElementType) + '&' }
    if ($type -is [Mono.Cecil.ArrayType]) { return (Type-Signature $type.ElementType) + '[' + (',' * ($type.Rank - 1)) + ']' }
    return $type.FullName
}

function Has-Member($index, $type, $reference) {
    while ($null -ne $type) {
        if ($reference -is [Mono.Cecil.MethodReference]) {
            foreach ($method in $type.Methods) {
                if ($method.Name -eq $reference.Name -and $method.Parameters.Count -eq $reference.Parameters.Count -and
                    $method.GenericParameters.Count -eq $reference.GenericParameters.Count) {
                    $actual = @($method.Parameters | ForEach-Object { Type-Signature $_.ParameterType }) -join ';'
                    $expected = @($reference.Parameters | ForEach-Object { Type-Signature $_.ParameterType }) -join ';'
                    if ($actual -eq $expected -and (Type-Signature $method.ReturnType) -eq (Type-Signature $reference.ReturnType)) { return $true }
                }
            }
        } elseif ($reference -is [Mono.Cecil.FieldReference]) {
            if ($type.Fields | Where-Object Name -eq $reference.Name) { return $true }
        }
        if ($null -eq $type.BaseType) { break }
        $type = $index[$type.BaseType.GetElementType().FullName]
    }
    return $false
}

$assemblies = @()
try {
    $runtime = [Mono.Cecil.AssemblyDefinition]::ReadAssembly((Resolve-Path -LiteralPath $RuntimeDll).Path)
    $assemblies += $runtime
    $index = @{}
    $assemblyPaths = @($MoonoPlayer, (Join-Path $MoonoPlayer 'packages')) | Where-Object { Test-Path -LiteralPath $_ -PathType Container }
    foreach ($file in Get-ChildItem -LiteralPath $assemblyPaths -File -Filter '*.dll' | Where-Object { $_.Name -match '^(OniMoono\.|Unity\.|UnityEngine\.)' }) {
        $assembly = [Mono.Cecil.AssemblyDefinition]::ReadAssembly($file.FullName)
        $assemblies += $assembly
        Add-Types $assembly.MainModule.Types $index
    }

    $types = @($runtime.MainModule.GetTypeReferences() | Where-Object { Is-EngineType $_.FullName })
    $members = @($runtime.MainModule.GetMemberReferences() | Where-Object { Is-EngineType $_.DeclaringType.FullName })
    $missing = @()
    foreach ($type in $types) {
        if (!$index.ContainsKey($type.FullName)) { $missing += $type.FullName }
    }
    foreach ($member in $members) {
        $owner = $index[$member.DeclaringType.GetElementType().FullName]
        if (!(Has-Member $index $owner $member)) { $missing += $member.FullName }
    }
    if ($missing.Count) { throw ('Unresolved engine API references in installed Moono: ' + ($missing -join ', ')) }
    if ($types.Count -eq 0 -or $members.Count -eq 0) { throw 'No compiled engine dependencies found.' }
    Write-Output "PASS $($types.Count) engine types and $($members.Count) engine members are present in installed Moono DLLs."
}
finally {
    foreach ($assembly in $assemblies) { $assembly.Dispose() }
}
