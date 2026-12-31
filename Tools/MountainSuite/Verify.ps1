param([string]$EditorData = "E:/UnityEditors/6000.0.85f2/Editor/Data", [switch]$Preview)
$ErrorActionPreference = "Stop"
$root = (Resolve-Path "$PSScriptRoot/../..").Path
$src = Join-Path $root "Assets/WorldCreation"
$mono = "$EditorData/MonoBleedingEdge"
$lib = "$mono/lib/mono/4.5"
$temp = Join-Path ([IO.Path]::GetTempPath()) ("MountainCheck-"+[guid]::NewGuid().ToString("N"))
New-Item -ItemType Directory -Path $temp | Out-Null
Push-Location $root
try {
    $compiler = "$EditorData/DotNetSdkRoslyn/csc.dll"
    $dotnet = "$EditorData/NetCoreRuntime/dotnet.exe"
    $output = "$temp/Probe.exe"
    $files = @("SceneRequest","WorldClip","MeshOperations","WorldActions","WorldBuild","CurvedParts","PanoramaArt","LandscapeStream","WorldFinish","SurfacePalette","WorldPlan","MeshAssembly","MeshJson","GeneratedWinding","GeneratedSolid","QuestMesh") | ForEach-Object { "$src/$_.cs" }
    & $dotnet $compiler /nologo /nostdlib /define:QUEST_PROBE /target:exe "/out:$output" "/r:$lib/mscorlib.dll" "/r:$lib/System.dll" "/r:$lib/System.Core.dll" $files "$src/Tests/Play/MountainFixture.cs" "$src/Tests/Play/ClipFixture.cs" "$PSScriptRoot/MountainProbe.cs" "$PSScriptRoot/SurfaceRaster.cs" "$PSScriptRoot/ChannelRaster.cs"
    if ($LASTEXITCODE) { throw "Probe compile failed" }
    $previewFile="$temp/Surface.bmp"
    if ($Preview) {
        & "$mono/bin/mono.exe" $output $previewFile
        Write-Output "CPU reference: $previewFile"
    } else { & "$mono/bin/mono.exe" $output }
    if ($LASTEXITCODE) { throw "Fixture verification failed" }
    $land="$temp/Landscape.exe"
    & $dotnet $compiler /nologo /nostdlib /target:exe "/out:$land" "/r:$lib/mscorlib.dll" "/r:$lib/System.dll" "/r:$lib/System.Core.dll" "$src/LandscapeStream.cs" "$src/LandscapeTexture.cs" "$root/Tools/Cove/TextureProbe.cs" "$root/Tools/Cove/LandscapeProbe.cs"
    if ($LASTEXITCODE) { throw "Landscape probe compile failed" }
    python -E -S -B "$root/Tools/Cove/test_stream.py" "$mono/bin/mono.exe" "$land"
    if ($LASTEXITCODE) { throw "Landscape probe failed" }
    # Only reuse local reference paths and compiler symbols. Never invoke Unity or emit inside Assets/Library.
    $response = Get-ChildItem "Library/Bee/artifacts/*E.dag/WorldCreation.PlayTests.rsp" | Sort-Object LastWriteTime -Descending | Select-Object -First 1
    if (!$response) { throw "No cached Editor references available" }
    foreach ($name in @("WorldCreation","WorldCreation.PlayTests")) {
        $rsp = "$temp/$name.rsp"
        Get-Content "$($response.DirectoryName)/$name.rsp" | Where-Object { $_ -match '^(-r:|-define:)' -and $_ -notmatch '/WorldCreation(\.ref)?\.dll"' } | Set-Content $rsp -Encoding utf8
        if ($name -eq "WorldCreation") {
            foreach ($libName in @("Universal.Runtime","Core.Runtime")) {
                $ref="$($response.DirectoryName)/Unity.RenderPipelines.$libName.ref.dll"
                if (!(Select-String -Path $rsp -SimpleMatch "Unity.RenderPipelines.$libName.")) {
                    Add-Content $rsp ('-r:"'+$ref+'"')
                }
            }
            $files = (Get-ChildItem "$src/*.cs").FullName
        } else {
            $files = (Get-ChildItem "$src/Tests/Play/*.cs").FullName
            Add-Content $rsp ('-r:"'+$temp+'/WorldCreation.dll"')
        }
        & $dotnet $compiler /nologo /nostdlib /target:library "/out:$temp/$name.dll" "@$rsp" $files
        if ($LASTEXITCODE) { throw "$name compile failed" }
    }
    Write-Output "Editor runtime and Play Mode test assemblies compiled in scratch."
} finally { Pop-Location }
