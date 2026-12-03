# Reuse the complete, previously tested 8.7.0 catalog for the visual edition.
$ErrorActionPreference = 'Stop'
$repository = $env:GITHUB_REPOSITORY
$run = '42069938465'
$expectedSetupHash = 'a681f5881b29b5269426bd5a7a8ca423d5a1156c5266f9c3eab84bcad1c8e15d'
$staging = Join-Path $env:RUNNER_TEMP 'ptitsy-8.7-recovery'
$installerDir = Join-Path $staging 'installer'
$proofDir = Join-Path $staging 'proof'
New-Item -ItemType Directory -Force -Path $staging | Out-Null

gh run download $run --repo $repository --name 'Ptitsy-NN-8.7-Setup-only' --dir $installerDir
if ($LASTEXITCODE -ne 0) {
  Write-Warning 'Previous Windows installer not available. The licensed catalog will be rebuilt.'
  exit 0
}
gh run download $run --repo $repository --name 'Ptitsy-NN-8.7-Evidence' --dir $proofDir
if ($LASTEXITCODE -ne 0) {
  Write-Warning 'Previous media evidence not available. The licensed catalog will be rebuilt.'
  exit 0
}

$setup = Join-Path $installerDir 'MoOLVa-8.7-Setup-x64.exe'
if ((Get-FileHash $setup -Algorithm SHA256).Hash -ne $expectedSetupHash) {
  throw 'Previous installer SHA-256 does not match the successful 8.7.0 build'
}
$published = Get-Content (Join-Path $proofDir 'test-report.json') -Raw | ConvertFrom-Json
if ($published.version -ne '8.7.0' -or $published.status -ne 'PASS' -or $published.catalog.voices -ne 298) {
  throw 'Previous 8.7.0 media evidence does not describe the complete audited catalog'
}

$sevenZip = Join-Path $env:ProgramFiles '7-Zip\7z.exe'
$installerTree = Join-Path $staging 'nsis'
& $sevenZip x $setup "-o$installerTree" -y -bso0
if ($LASTEXITCODE -ne 0) { throw 'Unable to unpack the verified NSIS installer' }
$payload = Get-ChildItem $installerTree -Recurse -Filter 'app-64.7z' -File | Select-Object -First 1
if (-not $payload) { throw 'No x64 application payload in the verified installer' }
$windows = Join-Path $staging 'windows'
& $sevenZip x $payload.FullName "-o$windows" -y -bso0
if ($LASTEXITCODE -ne 0) { throw 'Unable to unpack the verified Windows application' }
$archive = Join-Path $windows 'resources\app.asar'
$extracted = Join-Path $staging 'application'
npx --yes --package '@electron/asar@3.4.1' asar extract $archive $extracted
if ($LASTEXITCODE -ne 0) { throw 'Unable to read the verified application resource archive' }

$coverage = Get-Content (Join-Path $extracted 'data/coverage.json') -Raw | ConvertFrom-Json
foreach ($field in @('species', 'photos', 'birdCalls', 'articles')) {
  if ($coverage.$field -ne 298) { throw "Incomplete 8.7.0 catalog field: $field" }
}
foreach ($name in @('media', 'models', 'data.js', 'habitat-data.js', 'atlas-ultra-data.js', 'candidate-voices87.js', 'quality-triage87.js')) {
  Copy-Item (Join-Path $extracted "app/$name") -Destination app/ -Recurse -Force
}
Copy-Item (Join-Path $extracted 'data/coverage.json') -Destination data/ -Force
Copy-Item (Join-Path $extracted 'data/audio-audit.json') -Destination data/ -Force
python scripts/verify_cache.py
if ($LASTEXITCODE -ne 0) { throw 'The restored catalog failed its offline integrity checks' }
python scripts/voice_guard85.py
if ($LASTEXITCODE -ne 0) { throw 'The restored archive failed its original-voice SHA-256 checks' }

$proofDestination = 'dist/release-evidence'
New-Item -ItemType Directory -Force -Path $proofDestination | Out-Null
foreach ($item in @('audio-review82.*', 'audio-review83.*', 'audio-audit85.*', 'clean-variants85.json',
  'candidate-review86.*', 'voice-sources84.csv', 'voice-goal84.json', 'remaining-voices90.json',
  'eagle-repair93.json', 'final-voice94.json', 'photo-review', 'voice-candidates87.*')) {
  $mediaEvidence = Get-ChildItem -Path $proofDir -Filter $item
  if ($mediaEvidence) { Copy-Item -Path $mediaEvidence.FullName -Destination $proofDestination -Recurse -Force }
}
Write-Host 'Recovered the full 298-species catalog, photos, recorded voices, maps and offline models from the verified 8.7.0 installer.'
'ready=true' >> $env:GITHUB_OUTPUT
