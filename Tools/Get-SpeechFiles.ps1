# R1193: fetches the four files that turn speech into words for the speech bubbles (260 MB, not in git). Run it once on a PC that
# makes builds: every build made there afterwards carries them by itself, because Unity copies StreamingAssets whole. Without them
# a build runs the same, but its bubbles only ever show "...".
#   .\Tools\Get-SpeechFiles.ps1                     into Assets/StreamingAssets/Speech (git-ignored); what is there already stays
#   .\Tools\Get-SpeechFiles.ps1 -Build <folder>     also into a finished build (the folder that holds its exe)
# Everything comes from its makers' own pages, and a file that is not byte for byte the one tested is refused.
# Whose they are and under which licences: Assets/StreamingAssets/SpeechLicenses.txt, which goes into every build.
param([string]$Build = '', [switch]$Pause)
$ErrorActionPreference = 'Stop'
$speech = Join-Path (Split-Path $PSScriptRoot -Parent) 'Assets\StreamingAssets\Speech'
$model = 'sherpa-onnx-sense-voice-zh-en-ja-ko-yue-int8-2024-07-17'
$single = 'https://huggingface.co/csukuangfj/sherpa-onnx-sense-voice-zh-en-ja-ko-yue-2024-07-17/resolve/main'
$archive = "https://github.com/k2-fsa/sherpa-onnx/releases/download/asr-models/$model.tar.bz2"
$library = 'https://api.nuget.org/v3-flatcontainer/org.k2fsa.sherpa.onnx.runtime.win-x64/2.0.4/org.k2fsa.sherpa.onnx.runtime.win-x64.2.0.4.nupkg'
$tested = [ordered]@{
    'model.int8.onnx'       = 'C71F0CE00BEC95B07744E116345E33D8CBBE08CEF896382CF907BF4B51A2CD51'
    'tokens.txt'            = 'F449EB28DC567533D7FA59BE34E2ABCA8784F771850C78A47FB731A31429A1DC'
    'onnxruntime.dll'       = '7F66F939A881BAF4F46A2216496798EDF4A1429878B646D12674AA62F27D8A25'
    'sherpa-onnx-c-api.dll' = 'ED3560D8ABD22766F97C873C00E51701FA92BE2A2B9A20646E21A8CDE681FB6A'
}

function Test-Good([string]$folder, [string]$name) {
    $file = Join-Path $folder $name
    if (!(Test-Path -LiteralPath $file)) { return $false }
    # Not Get-FileHash: Windows PowerShell cannot find it when PowerShell 7 has started it.
    $stream = [IO.File]::OpenRead($file)
    $sha = [Security.Cryptography.SHA256]::Create()
    try { return ([BitConverter]::ToString($sha.ComputeHash($stream)) -replace '-') -eq $tested[$name] }
    finally { $stream.Dispose(); $sha.Dispose() }
}

function Get-Page([string]$from, [string]$to) {
    $ErrorActionPreference = 'Continue'   # curl says how far it is on the error stream, which is no error
    Write-Host "  $from"
    & "$env:SystemRoot\System32\curl.exe" --location --fail --retry 3 --connect-timeout 20 --progress-bar --output $to $from | Out-Null
    return $LASTEXITCODE -eq 0
}

try {
    $missing = @($tested.Keys | Where-Object { !(Test-Good $speech $_) })
    if ($missing.Count -gt 0) {
        Write-Host "말풍선 글자 파일을 받습니다 (모두 260 MB): $($missing -join ', ')"
        $temp = Join-Path ([IO.Path]::GetTempPath()) ('ChessFightSpeech_' + [Guid]::NewGuid().ToString('N'))
        New-Item -ItemType Directory -Force -Path $temp, $speech | Out-Null
        try {
            $words = @('model.int8.onnx', 'tokens.txt' | Where-Object { $missing -contains $_ })
            foreach ($name in $words) { $null = Get-Page "$single/$name" (Join-Path $temp $name) }
            if (@($words | Where-Object { !(Test-Good $temp $_) }).Count -gt 0) {
                # The same two in one archive, for when the page above cannot be reached. Windows 11's own tar opens it, Windows 10's may not.
                $packed = Join-Path $temp 'model.tar.bz2'
                if (Get-Page $archive $packed) {
                    & { $ErrorActionPreference = 'Continue'
                        & "$env:SystemRoot\System32\tar.exe" -xjf $packed -C $temp --strip-components 1 "$model/model.int8.onnx" "$model/tokens.txt" }
                }
            }
            $libraries = @('onnxruntime.dll', 'sherpa-onnx-c-api.dll' | Where-Object { $missing -contains $_ })
            if ($libraries.Count -gt 0) {
                $packed = Join-Path $temp 'library.zip'
                if (Get-Page $library $packed) {
                    [void][Reflection.Assembly]::LoadWithPartialName('System.IO.Compression.FileSystem')
                    $zip = [IO.Compression.ZipFile]::OpenRead($packed)
                    try {
                        foreach ($name in $libraries) {
                            [IO.Compression.ZipFileExtensions]::ExtractToFile($zip.GetEntry("runtimes/win-x64/native/$name"), (Join-Path $temp $name), $true)
                        }
                    } finally { $zip.Dispose() }
                }
            }
            foreach ($name in $missing) {
                if (!(Test-Good $temp $name)) { throw "$name 파일을 받지 못했거나, 시험한 것과 다른 파일입니다. 인터넷을 확인하고 다시 실행하세요." }
                Move-Item -LiteralPath (Join-Path $temp $name) -Destination (Join-Path $speech $name) -Force
            }
        } finally { Remove-Item -LiteralPath $temp -Recurse -Force -ErrorAction SilentlyContinue }
    }
    Write-Host "준비됨: $speech"
    Write-Host '이제부터 이 PC에서 만드는 빌드에는 저절로 들어갑니다.'
    if ($Build) {
        $data = Get-ChildItem -LiteralPath $Build -Directory -Filter '*_Data' | Select-Object -First 1
        if (!$data) { throw "$Build 폴더에서 빌드를 찾지 못했습니다. exe가 있는 폴더를 적어 주세요." }
        $into = Join-Path $data.FullName 'StreamingAssets\Speech'
        New-Item -ItemType Directory -Force -Path $into | Out-Null
        foreach ($name in $tested.Keys) { Copy-Item -LiteralPath (Join-Path $speech $name) -Destination $into -Force }
        Write-Host "만들어 둔 빌드에도 넣음: $into"
    }
} catch {
    Write-Host "실패: $($_.Exception.Message)" -ForegroundColor Red
    if ($Pause) { Read-Host 'Enter를 누르면 닫힙니다' | Out-Null }
    exit 1
}
if ($Pause) { Read-Host 'Enter를 누르면 닫힙니다' | Out-Null }
