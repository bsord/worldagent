# Preview by default. Use -PlayIsStopped only after the editor has exited Play.
[CmdletBinding(SupportsShouldProcess=$true)]
param([switch]$PlayIsStopped)
$ErrorActionPreference='Stop'
$destination=(Resolve-Path "$PSScriptRoot/../../Assets/WorldCreation").Path
$baseline=@{}
foreach ($line in Get-Content -LiteralPath "$PSScriptRoot/Baseline.txt") {
    $sha,$file=$line -split ' ',2
    $baseline[$file]=$sha
}
$files=@('DesktopMotion.cs.meta','DesktopView.cs.meta','DesktopMotion.cs','DesktopView.cs','AgentTextPanel.cs','CreationPanel.cs')
$changes=@()
foreach ($file in $files) {
    $source=Join-Path "$PSScriptRoot/Runtime" $file
    $target=Join-Path $destination $file
    $newHash=(Get-FileHash -LiteralPath $source).Hash
    if (Test-Path -LiteralPath $target) {
        $oldHash=(Get-FileHash -LiteralPath $target).Hash
        if ($oldHash -eq $newHash) { continue }
        if ($oldHash -ne $baseline[$file]) { throw "Unexpected local changes in $file. Merge before integrating." }
    } elseif ($baseline.ContainsKey($file)) {
        throw "Original missing: $target"
    }
    $changes+=$file
}
if (!$changes.Count) { Write-Output 'Staged files already match.'; return }
Write-Output ("Files to integrate: "+($changes -join ', '))
if (!$PlayIsStopped) { Write-Output 'Preview only. Exit Play before using -PlayIsStopped.'; return }
if ($PSCmdlet.ShouldProcess($destination,"Integrate staged desktop controls")) {
    foreach ($file in $changes) {
        Copy-Item -LiteralPath (Join-Path "$PSScriptRoot/Runtime" $file) -Destination (Join-Path $destination $file)
    }
    Write-Output 'Integrated. Allow Unity to import and compile before entering Play.'
}
