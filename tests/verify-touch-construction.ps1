param(
    [Parameter(Mandatory = $true)][string]$RuntimeDll,
    [Parameter(Mandatory = $true)][string]$GameManaged,
    [Parameter(Mandatory = $true)][string]$MoonoPlayer
)

$ErrorActionPreference = 'Stop'
Add-Type -LiteralPath (Join-Path $MoonoPlayer 'Mono.Cecil.dll')

function Get-Method($type, [string]$name) {
    $result = @($type.Methods | Where-Object Name -eq $name)
    if ($result.Count -ne 1 -or !$result[0].HasBody) { throw "Expected a managed body for $($type.FullName).$name" }
    return $result[0]
}

function Get-Calls($method) {
    foreach ($instruction in $method.Body.Instructions) {
        if ($instruction.OpCode.Code -in 'Call','Callvirt' -and $instruction.Operand -is [Mono.Cecil.MethodReference]) {
            "$($instruction.Operand.DeclaringType.FullName)::$($instruction.Operand.Name)"
        }
    }
}

function Require-Call($method, [string]$target) {
    if ($target -notin @(Get-Calls $method)) { throw "Missing call $target in $($method.Name)" }
}

$runtime = $null
$game = $null
try {
    $runtimePath = (Resolve-Path -LiteralPath $RuntimeDll).Path
    $gamePath = (Resolve-Path -LiteralPath (Join-Path $GameManaged 'Assembly-CSharp.dll')).Path
    $runtime = [Mono.Cecil.AssemblyDefinition]::ReadAssembly($runtimePath)
    $game = [Mono.Cecil.AssemblyDefinition]::ReadAssembly($gamePath)
    $actions = $runtime.MainModule.GetType('OniTouchControls.GameTouchActions')
    $prefix = "$($actions.FullName)::"

    $finish = Get-Method $actions 'FinishStroke'
    $instructions = @($finish.Body.Instructions)
    $stage = $instructions | Where-Object { $_.OpCode.Code -eq 'Stfld' -and $_.Operand.Name -eq 'Ready' }
    $replay = $instructions | Where-Object { $_.OpCode.Code -eq 'Call' -and $_.Operand.Name -eq 'ReplayStroke' }
    if (!$stage -or !$replay -or $stage.Next.OpCode.Code -ne 'Ret' -or $stage.Offset -ge $replay.Offset) {
        throw 'A construction release must stage and return before the ordinary tool replay.'
    }

    $preview = Get-Method $actions 'ShowNativeBuildPreview'
    Require-Call $preview 'InterfaceTool::OnMouseMove'
    $hoverCalls = @(Get-Calls $preview)
    if ($hoverCalls -match 'OnLeftClick|TryBuild|BuildPath') { throw 'Preview called a construction command.' }

    $commit = Get-Method $actions 'CommitTouchBuild'
    Require-Call $commit ($prefix + 'IsTouchBuildSelectionCurrent')
    Require-Call $commit ($prefix + 'SurfaceAt')
    $consumed = $commit.Body.Instructions | Where-Object { $_.OpCode.Code -eq 'Stfld' -and $_.Operand.Name -eq 'Ready' }
    $commitReplay = $commit.Body.Instructions | Where-Object { $_.OpCode.Code -eq 'Call' -and $_.Operand.Name -eq 'ReplayStroke' }
    if (!$consumed -or !$commitReplay -or $consumed.Previous.OpCode.Code -ne 'Ldc_I4_0' -or $consumed.Offset -ge $commitReplay.Offset) {
        throw 'Confirmation must consume its draft before native placement dispatch.'
    }

    $nativeReplay = Get-Method $actions 'ReplayStroke'
    Require-Call $nativeReplay 'InterfaceTool::OnLeftClickDown'
    Require-Call $nativeReplay 'InterfaceTool::OnLeftClickUp'
    Require-Call (Get-Method $actions 'ExitTouchBuild') 'SelectTool::Activate'
    Require-Call (Get-Method $actions 'AlternateTap') ($prefix + 'ExitTouchBuild')
    Require-Call (Get-Method $actions 'AddTouchBuildPoint') 'OniTouchControls.ITouchRoutePreview::SetBuildRoutePreview'

    foreach ($toolType in 'BuildTool','BaseUtilityBuildTool') {
        $type = $game.MainModule.GetType($toolType)
        foreach ($fieldName in 'def','selectedElements','facadeID','lastCell') {
            if ($fieldName -notin $type.Fields.Name) { throw "Missing native state field $toolType.$fieldName" }
        }
        Require-Call (Get-Method $type 'OnMouseMove') 'DragTool::OnMouseMove'
    }
    $drag = $game.MainModule.GetType('DragTool')
    Require-Call (Get-Method $drag 'OnFocus') 'UnityEngine.GameObject::SetActive'
    Require-Call (Get-Method ($game.MainModule.GetType('PlayerController')) 'UpdateHover') 'InterfaceTool::OnFocus'
    $stopPreview = Get-Method ($game.MainModule.GetType('BaseUtilityBuildTool')) 'StopVisUpdater'
    Require-Call $stopPreview 'UnityEngine.MonoBehaviour::StopCoroutine'

    Write-Output 'PASS touch construction stages before confirming, consumes once, shows a route, exits natively and matches the game preview APIs.'
}
finally {
    if ($runtime) { $runtime.Dispose() }
    if ($game) { $game.Dispose() }
}
