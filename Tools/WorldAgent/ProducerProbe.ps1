param([string]$EditorData = "E:/UnityEditors/6000.0.85f2/Editor/Data", [switch]$Inference, [switch]$Loopback)
$ErrorActionPreference = 'Stop'
$src = (Resolve-Path "$PSScriptRoot/../../Assets/WorldCreation").Path
$mono = "$EditorData/MonoBleedingEdge"
$lib = "$mono/lib/mono/4.5"
$out = Join-Path ([IO.Path]::GetTempPath()) ("ProducerProbe-" + [guid]::NewGuid().ToString("N") + ".exe")
& "$EditorData/NetCoreRuntime/dotnet.exe" "$EditorData/DotNetSdkRoslyn/csc.dll" /nologo /nostdlib /optimize+ /target:exe "/out:$out" `
    "/r:$lib/mscorlib.dll" "/r:$lib/System.dll" "/r:$lib/System.Core.dll" `
    "$src/SceneRequest.cs" "$src/MeshAssembly.cs" "$src/WorldPlan.cs" "$src/SurfacePalette.cs" "$src/ProducerSession.cs" "$src/LocalMeshServer.cs" "$PSScriptRoot/ProducerProbe.cs"
if ($LASTEXITCODE) { throw "Producer probe compilation failed" }
if ($Inference) {
    $mode = if ($Loopback) { "loopback" } else { "stdio" }
    python -B "$PSScriptRoot/test_inference.py" $mode "$mono/bin/mono.exe" "$out"
} else {
    python -B "$PSScriptRoot/test_producer.py" "$mono/bin/mono.exe" "$out"
}
if ($LASTEXITCODE) { throw "Producer probe failed" }
