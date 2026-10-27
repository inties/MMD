# Starts this repository's Unity editor with the work configuration and a local log.
param(
    [string]$Method = 'MmdStudio.Editor.WorkBuilder.Build',
    [string]$Work = 'works/march7th-train/work.json',
    [string]$Log = 'tmp/setup/unity-build.log',
    [switch]$OpenEditor
)
$ErrorActionPreference = 'Stop'
$repository = Split-Path -Parent $PSScriptRoot
$project = Join-Path $repository 'UnityProject'
$versionText = Get-Content -LiteralPath (Join-Path $project 'ProjectSettings/ProjectVersion.txt') -Encoding UTF8
$version = ($versionText | Where-Object { $_ -match '^m_EditorVersion: ' }) -replace '^m_EditorVersion: ', ''
$unity = 'C:\Program Files\Unity\Hub\Editor\' + $version + '\Editor\Unity.exe'
if (-not $env:ALLUSERSPROFILE) { $env:ALLUSERSPROFILE = $env:ProgramData }
$env:MMD_WORK = Join-Path $repository $Work
$logPath = Join-Path $repository $Log
New-Item -ItemType Directory -Path (Split-Path -Parent $logPath) -Force | Out-Null
$nativeArgs = @('-projectPath', $project, '-logFile', $logPath, '-force-d3d11')
if (-not $OpenEditor) { $nativeArgs += @('-batchmode', '-quit', '-executeMethod', $Method) }
else { $nativeArgs += @('-executeMethod', 'MmdStudio.Editor.WorkBuilder.Open') }
$quotedArgs = $nativeArgs | ForEach-Object { '"' + $_ + '"' }
$process = Start-Process -FilePath $unity -ArgumentList $quotedArgs -WindowStyle Hidden -PassThru
[PSCustomObject]@{ ProcessId = $process.Id; Project = $project; Log = $logPath }
