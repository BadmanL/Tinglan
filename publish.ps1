param([string]$Destination=(Join-Path $PSScriptRoot 'dist'))
$ErrorActionPreference='Stop'
$ProgressPreference='SilentlyContinue'
$env:DOTNET_NOLOGO=1
$env:DOTNET_CLI_TELEMETRY_OPTOUT=1
Set-Location $PSScriptRoot
$assets=Join-Path $Destination '音源引擎'
$licenses=Join-Path $assets 'licenses'
$native=Join-Path $assets 'runtimes\win-x64'
New-Item -ItemType Directory -Force $assets,$licenses,$native | Out-Null
if(!(Test-Path 'llama/llama-server.exe')){throw 'Run download.ps1 first'}
# The adjacent CPU variants share most of their code. Compress all backends as one stream.
$engine=Get-ChildItem 'llama/*' -File -Include 'ggml*.dll','llama.dll','llama-server-impl.dll','llama-common.dll','llama-server.exe','libomp.dll','mtmd.dll' | Sort-Object Name
$index=foreach($item in $engine){"$($item.Name) $($item.Length) $((Get-FileHash -LiteralPath $item.FullName -Algorithm SHA256).Hash)"}
if(!(Test-Path engine.br) -or !(Test-Path engine-index.txt) -or (Compare-Object $index (Get-Content engine-index.txt))){
 $br=[IO.Compression.BrotliStream]::new([IO.File]::Create((Join-Path $PSScriptRoot 'engine.br.tmp')),[IO.Compression.CompressionLevel]::SmallestSize)
 try{foreach($item in $engine){
     $file=$item.OpenRead()
     try{$file.CopyTo($br)}finally{$file.Dispose()}
 }}finally{$br.Dispose()}
 [IO.File]::Move((Join-Path $PSScriptRoot 'engine.br.tmp'),(Join-Path $PSScriptRoot 'engine.br'),$true)
 Set-Content -LiteralPath engine-index.txt -Value $index -Encoding Ascii
}
dotnet publish src/Tinglan.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -p:PackEngine=true -p:ContinuousIntegrationBuild=true -p:SatelliteResourceLanguages="en%3Bzh-Hans%3Bzh-Hant" -o portable
if($LASTEXITCODE -ne 0){throw 'Publish failed'}
Copy-Item 'portable/Tinglan.exe' -Destination (Join-Path $Destination 'Tinglan.exe') -Force
$pkgs=if($env:NUGET_PACKAGES){$env:NUGET_PACKAGES}else{Join-Path $env:USERPROFILE '.nuget\packages'}
Copy-Item "$pkgs/whisper.net.runtime/1.9.1/build/win-x64/*.dll" $native -Force
foreach($file in ('small.bin','qwen.gguf')){
 $target=Join-Path $assets $file
 Copy-Item -LiteralPath $file -Destination $target -Force
}
$classic=(Get-Item 'small.bin').Length -eq 190085487
$whisperHash=if($classic){'ae85e4a935d7a567bd102fe55afc16bb595bdb618e11b2fc7591bc08120411bb'}else{'818710568da3ca15689e31a743197b520007872ff9576237bda97bd1b469c3d7'}
if((Get-FileHash (Join-Path $assets 'small.bin')).Hash -ne $whisperHash){throw 'Whisper model damaged'}
if($classic -and (Get-FileHash 'qwen.gguf').Hash -ne '1c15a88244c9e852516e5ba0e394fc97f2182f1f2757413fb99fe6a9214c033b'){throw 'Qwen model damaged'}
if(!$classic -and (Get-Item 'qwen.gguf').Length -ne 282970528){throw 'Qwen model damaged'}
if((Get-FileHash 'qwen.gguf').Hash -ne (Get-FileHash (Join-Path $assets 'qwen.gguf')).Hash){throw 'Qwen copy failed'}
Copy-Item 'llama/LICENSE-LLVM-OpenMP','THIRD_PARTY.md' $licenses
Copy-Item 'LICENSE','START.txt' $Destination
$licenseMap=@{
 'Qwen3-Apache-2.0'='https://huggingface.co/Qwen/Qwen3-0.6B/raw/main/LICENSE'
 'llama.cpp'='https://raw.githubusercontent.com/ggml-org/llama.cpp/b13350/LICENSE'
 'Whisper'='https://raw.githubusercontent.com/openai/whisper/main/LICENSE'
 'whisper.cpp'='https://raw.githubusercontent.com/ggml-org/whisper.cpp/master/LICENSE'
 'Whisper.net'='https://raw.githubusercontent.com/sandrohanea/whisper.net/main/LICENSE'
 'NAudio'='https://raw.githubusercontent.com/naudio/NAudio/main/LICENSE'
}
foreach($name in $licenseMap.Keys){
 $file=Join-Path $licenses "$name.txt"
 if(!(Test-Path $file)){Invoke-WebRequest -Uri $licenseMap[$name] -OutFile $file}
}
foreach ($item in @{'core'='microsoft.netcore.app.runtime.win-x64';'desktop'='microsoft.windowsdesktop.app.runtime.win-x64';'webview'='microsoft.web.webview2'}.GetEnumerator()){
 $dll=Get-ChildItem "$pkgs/$($item.Value)" -Directory | Sort-Object LastWriteTime -Descending | Select-Object -First 1
 Get-ChildItem -LiteralPath $dll.FullName -File | Where-Object Name -Match 'LICENSE|NOTICE' | ForEach-Object{Copy-Item -LiteralPath $_.FullName -Destination (Join-Path $licenses "$($item.Key)-$($_.Name)")}
}
Write-Output 'Ready'
