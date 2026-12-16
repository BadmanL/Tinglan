Add-Type -AssemblyName System.Speech
$synth=New-Object System.Speech.Synthesis.SpeechSynthesizer
$synth.GetInstalledVoices()| ForEach-Object {$_.VoiceInfo.Name}
$synth.SelectVoiceByHints([System.Speech.Synthesis.VoiceGender]::NotSet,[System.Speech.Synthesis.VoiceAge]::NotSet,0,[CultureInfo]'en-US')
$fmt=New-Object System.Speech.AudioFormat.SpeechAudioFormatInfo(16000,16,1)
$synth.SetOutputToWaveFile((Join-Path $PWD 'sample.wav'),$fmt)
$synth.Speak('The music is playing, and the sun is rising over the mountains.')
$synth.Dispose()
