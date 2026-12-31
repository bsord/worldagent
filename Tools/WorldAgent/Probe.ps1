param(
    [string]$EditorData = "E:/UnityEditors/6000.0.85f2/Editor/Data",
    [string]$Blender = ""
)
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path "$PSScriptRoot/../..").Path
$src = "$root/Assets/WorldCreation"
$mono = "$EditorData/MonoBleedingEdge"
$lib = "$mono/lib/mono/4.5"
$out = Join-Path ([IO.Path]::GetTempPath()) ("MeshProbe-" + [guid]::NewGuid().ToString("N") + ".exe")
& "$EditorData/NetCoreRuntime/dotnet.exe" "$EditorData/DotNetSdkRoslyn/csc.dll" /nologo /nostdlib /optimize+ /target:exe "/out:$out" `
    "/r:$lib/mscorlib.dll" "/r:$lib/System.dll" "/r:$lib/System.Core.dll" "/r:$lib/System.Runtime.Serialization.dll" "/r:$lib/System.Xml.dll" `
    "$src/SceneRequest.cs" "$src/MeshAssembly.cs" "$src/WorldPlan.cs" "$src/SurfacePalette.cs" "$src/SurfaceSource.cs" "$src/TerrainSource.cs" "$PSScriptRoot/StreamProbe.cs"
if ($LASTEXITCODE) { throw "Probe compilation failed" }
& "$mono/bin/mono.exe" $out
if ($LASTEXITCODE) { throw "Probe failed" }
if ($Blender) {
    & $Blender --background --offline-mode --factory-startup --disable-autoexec --python-exit-code 1 --python "$PSScriptRoot/blender_stream.py" |
        & "$mono/bin/mono.exe" $out --blender
    if ($LASTEXITCODE) { throw "Blender probe failed" }
}
