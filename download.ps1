param([switch]$OriginalModels)
$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
Set-Location $PSScriptRoot
function Receive-Parts([string]$url,[string]$outputFile,[long]$size,[string]$sha,[int]$threads){
 if((Test-Path $outputFile) -and (Get-FileHash $outputFile -Algorithm SHA256).Hash -eq $sha){return}
 $folder = Join-Path $PSScriptRoot "parts-$sha"
 New-Item -ItemType Directory -Force $folder | Out-Null
 $chunk = 12MB
 $last = [int][Math]::Floor(($size-1)/$chunk)
 0..$last | ForEach-Object -ThrottleLimit $threads -Parallel {
  $start = $_ * $using:chunk
  $end = [Math]::Min([long]($start + $using:chunk - 1), $using:size - 1)
  $part=Join-Path $using:folder "$_.dat"
  for($try=0;$try -lt 4;$try++){
   if((Test-Path $part) -and ((Get-Item $part).Length -eq ($end-$start+1))){break}
   curl.exe --max-time 150 -fsSL --retry 2 -r "$start-$end" $using:url -o $part
  }
 }
 $stream = [System.IO.File]::Create((Join-Path $PSScriptRoot $outputFile))
 try { foreach($i in 0..$last){ $part = [System.IO.File]::OpenRead((Join-Path $folder "$i.dat")); try { $part.CopyTo($stream) } finally { $part.Dispose() } } }finally{ $stream.Dispose() }
 if((Get-FileHash $outputFile -Algorithm SHA256).Hash -ne $sha){throw "hash mismatch: $outputFile"}
 Write-Host "checked $outputFile"
}
Receive-Parts 'https://github.com/ggml-org/llama.cpp/releases/download/b13350/llama-b13350-bin-win-vulkan-x64.zip' 'llama.zip' 30575662 'a607225317f6b186455aa1aa29ee29dff842212c2461108704d6979840c6d2d3' 3
New-Item -ItemType Directory -Force llama | Out-Null
tar.exe -xf llama.zip -C llama

if($LASTEXITCODE -ne 0){throw 'llama.cpp extraction failed'}
if($OriginalModels){
 Receive-Parts 'https://huggingface.co/ggerganov/whisper.cpp/resolve/main/ggml-small-q5_1.bin?download=true' 'small.bin' 190085487 'ae85e4a935d7a567bd102fe55afc16bb595bdb618e11b2fc7591bc08120411bb' 6
 Receive-Parts 'https://huggingface.co/unsloth/Qwen3-0.6B-GGUF/resolve/main/Qwen3-0.6B-Q6_K.gguf?download=true' 'qwen.gguf' 495107776 '1c15a88244c9e852516e5ba0e394fc97f2182f1f2757413fb99fe6a9214c033b' 9
 return
}
Receive-Parts 'https://huggingface.co/ggerganov/whisper.cpp/resolve/main/ggml-tiny-q5_1.bin?download=true' 'small.bin' 32152673 '818710568da3ca15689e31a743197b520007872ff9576237bda97bd1b469c3d7' 4
Receive-Parts 'https://huggingface.co/unsloth/Qwen3-0.6B-GGUF/resolve/main/Qwen3-0.6B-Q3_K_S.gguf?download=true' 'base.gguf' 323075776 '1d61e10a443e3e335a979eecde30bab6c2489a1e876632e22e0695178d368b67' 6
& ./llama/llama-quantize.exe --allow-requantize --token-embedding-type q4_k base.gguf qwen.gguf Q3_K_S 6
if($LASTEXITCODE -ne 0 -or (Get-Item 'qwen.gguf').Length -ne 282970528){throw 'Qwen conversion failed'}
Write-Output (Get-FileHash 'qwen.gguf' -Algorithm SHA256)
