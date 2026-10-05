$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'

$targetDir = Join-Path $PSScriptRoot '..\src\ScreenRegionOcr\tessdata'
$url = 'https://github.com/tesseract-ocr/tessdata_fast/raw/main/eng.traineddata'
$outFile = Join-Path $targetDir 'eng.traineddata'

New-Item -ItemType Directory -Force -Path $targetDir | Out-Null

if (Test-Path -LiteralPath $outFile) {
    "eng.traineddata already present: $outFile"
    exit 0
}

"Downloading pretrained Tesseract model: $url"
Invoke-WebRequest -Uri $url -OutFile $outFile -UseBasicParsing
"Saved: $outFile"