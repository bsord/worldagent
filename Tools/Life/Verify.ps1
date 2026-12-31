param([string]$EditorData = "E:/UnityEditors/6000.0.85f2/Editor/Data", [string]$WavDir = "")
$ErrorActionPreference = 'Stop'
$src = (Resolve-Path "$PSScriptRoot/../../Assets/WorldCreation").Path
$mono = "$EditorData/MonoBleedingEdge"
$lib = "$mono/lib/mono/4.5"
$out = Join-Path ([IO.Path]::GetTempPath()) ("LifeProbe-" + [guid]::NewGuid().ToString("N") + ".exe")
& "$EditorData/NetCoreRuntime/dotnet.exe" "$EditorData/DotNetSdkRoslyn/csc.dll" /nologo /nostdlib /define:QUEST_PROBE /target:exe "/out:$out" `
    "/r:$lib/mscorlib.dll" "/r:$lib/System.dll" "/r:$lib/System.Core.dll" `
    "$src/SceneRequest.cs" "$src/MeshAssembly.cs" "$src/WorldPlan.cs" "$src/SurfacePalette.cs" "$src/MeshJson.cs" "$src/ResponseDebug.cs" `
    "$src/GeneratedWinding.cs" "$src/GeneratedSolid.cs" "$src/WorldActions.cs" "$src/WorldLife.cs" "$src/WorldBuild.cs" "$src/CurvedParts.cs" "$src/PanoramaArt.cs" "$src/WorldFinish.cs" "$src/QuestMesh.cs" "$PSScriptRoot/LifeProbe.cs"
if ($LASTEXITCODE) { throw "Compilation failed" }
if ($WavDir) { & "$mono/bin/mono.exe" $out $WavDir } else { & "$mono/bin/mono.exe" $out }
$code = $LASTEXITCODE
Remove-Item $out -ErrorAction SilentlyContinue
if ($code) { throw "Life probe failed" }
