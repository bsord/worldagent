param([string]$EditorData="E:/UnityEditors/6000.0.85f2/Editor/Data")
$ErrorActionPreference="Stop"
$root=(Resolve-Path "$PSScriptRoot/../..").Path
$src="$root/Assets/WorldCreation"
$dir=New-Item -ItemType Directory -Path ([IO.Path]::Combine([IO.Path]::GetTempPath(),"QuestSpeech-"+[guid]::NewGuid().ToString("N")))
$android="$EditorData/PlaybackEngines/AndroidPlayer"
$mono="$EditorData/MonoBleedingEdge"
$lib="$mono/lib/mono/4.5"
try {
    & "$EditorData/NetCoreRuntime/dotnet.exe" "$EditorData/DotNetSdkRoslyn/csc.dll" /nologo /nostdlib /define:QUEST_PROBE /target:exe "/out:$dir/Voice.exe" "/r:$lib/mscorlib.dll" "/r:$lib/System.dll" "/r:$lib/System.Core.dll" "$src/WorldProvider.cs" "$src/HeadsetTranscriber.cs" "$src/MeshJson.cs" "$src/PushToTalk.cs" "$src/QuestPanel.cs" "$PSScriptRoot/SpeechProbe.cs"
    if($LASTEXITCODE){throw "Voice compile failed"}
    & "$mono/bin/mono.exe" "$dir/Voice.exe"
    if($LASTEXITCODE){throw "Voice probe failed"}
    $java = (Get-ChildItem "$root/Assets/Plugins/Android/Quest*.java").FullName
    & "$android/OpenJDK/bin/javac.exe" -classpath "$android/SDK/platforms/android-35/android.jar" -d $dir.FullName $java "$PSScriptRoot/SealQuest.java"
    if($LASTEXITCODE){throw "Android plugin compile failed"}
    & "$android/OpenJDK/bin/java.exe" -cp $dir.FullName SealQuest
    if($LASTEXITCODE){throw "Envelope tests failed"}
    if((Get-FileHash "$src/Resources/Lantern.bytes").Hash -ne (Get-FileHash "$root/Tools/Cove/Lantern.lws").Hash){throw "Packaged Lantern Sound differs"}
    "Java plugin compiled and packaged scene matches Lantern.lws"
} finally {
    if($dir.Name -match '^QuestSpeech-[a-f0-9]{32}$'){ Remove-Item -LiteralPath $dir.FullName -Recurse -Force }
}
