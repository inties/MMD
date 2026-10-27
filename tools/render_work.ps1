# Starts a local player capture. Encode only after capture.json confirms completion.
param(
    [string]$WorkId = 'march7th-train',
    [string]$OutputName = ('candidate-' + (Get-Date -Format 'yyyyMMdd-HHmmss')),
    [int]$Frames = 0,
    [int]$StartFrame = 0
)
$ErrorActionPreference = 'Stop'
$repository = Split-Path -Parent $PSScriptRoot
$player = Join-Path $repository ('build/' + $WorkId + '/player/MmdWork.exe')
$output = Join-Path $repository ('build/' + $WorkId + '/' + $OutputName)
if (Test-Path -LiteralPath $output) { throw 'Choose a new output name.' }
New-Item -ItemType Directory -Path $output | Out-Null
$capture = Join-Path $output 'frames'
$log = Join-Path $output 'player.log'
$nativeArgs = @('--capture', '--output', $capture, '-screen-width', '960', '-screen-height', '540', '-screen-fullscreen', '0', '-force-d3d11', '-logFile', $log)
if ($Frames -gt 0) { $nativeArgs += @('--frames', [string]$Frames) }
if ($StartFrame -gt 0) { $nativeArgs += @('--start-frame', [string]$StartFrame) }
$quotedArgs = $nativeArgs | ForEach-Object { '"' + $_ + '"' }
$process = Start-Process -FilePath $player -ArgumentList $quotedArgs -WindowStyle Hidden -PassThru
[PSCustomObject]@{ ProcessId = $process.Id; Output = $output; Completion = (Join-Path $capture 'capture.json') }
