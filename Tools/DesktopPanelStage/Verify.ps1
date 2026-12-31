param([string]$EditorData = "E:/UnityEditors/6000.0.85f2/Editor/Data")
$ErrorActionPreference="Stop"
$root=(Resolve-Path "$PSScriptRoot/../..").Path
$src="$root/Assets/WorldCreation"
$staged="$PSScriptRoot/Runtime"
$temp=Join-Path ([IO.Path]::GetTempPath()) ("DesktopPanelCheck-"+[guid]::NewGuid().ToString("N"))
New-Item -ItemType Directory -Path $temp | Out-Null
$dotnet="$EditorData/NetCoreRuntime/dotnet.exe"
$compiler="$EditorData/DotNetSdkRoslyn/csc.dll"
$mono="$EditorData/MonoBleedingEdge"
$lib="$mono/lib/mono/4.5"
Push-Location $root
try {
    $response=Get-ChildItem "Library/Bee/artifacts/*E.dag/WorldCreation.PlayTests.rsp" | Sort-Object LastWriteTime -Descending | Select-Object -First 1
    if (!$response) {throw "Cached editor references required"}
    foreach($name in @("WorldCreation","WorldCreation.PlayTests")) {
        $rsp="$temp/$name.rsp"
        Get-Content "$($response.DirectoryName)/$name.rsp" | Where-Object { $_ -match '^(-r:|-define:)' -and $_ -notmatch '/WorldCreation(\.ref)?\.dll"' } | Set-Content $rsp -Encoding utf8
        if ($name -eq 'WorldCreation') {
            $overlay=Get-ChildItem "$staged/*.cs"
            $files=@((Get-ChildItem "$src/*.cs" | Where-Object { $_.Name -notin $overlay.Name }).FullName)+$overlay.FullName
        } else {
            $files=(Get-ChildItem "$src/Tests/Play/*.cs").FullName
            Add-Content $rsp ('-r:"'+$temp+'/WorldCreation.dll"')
        }
        & $dotnet $compiler /nologo /nostdlib /target:library "/out:$temp/$name.dll" "@$rsp" $files
        if ($LASTEXITCODE) {throw "$name compile failed"}
    }
    Write-Output "Staged desktop overlay and existing Play tests compiled in scratch"
    & $dotnet $compiler /nologo /nostdlib /target:exe /define:QUEST_PROBE "/out:$temp/Probe.exe" "/r:$lib/mscorlib.dll" "/r:$lib/System.dll" "/r:$lib/System.Core.dll" "$staged/DesktopMotion.cs" "$PSScriptRoot/DesktopProbe.cs"
    if ($LASTEXITCODE) {throw "Probe compile failed"}
    & "$mono/bin/mono.exe" "$temp/Probe.exe"
    if ($LASTEXITCODE) {throw "Probe failed"}
} finally { Pop-Location }

