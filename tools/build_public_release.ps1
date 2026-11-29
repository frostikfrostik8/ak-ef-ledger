param(
  [string]$Version = "0.4.5",
  [string]$OutRoot = "C:\AEF\dist\release",
  [string]$AppDir = "C:\AEF\dist\AK-EF-Ledger"
)

$ErrorActionPreference = "Stop"
$repo = Split-Path $PSScriptRoot -Parent
if (git -C $repo status --porcelain) {
  throw "Рабочее дерево не чистое: публичный релиз собирается только из закоммиченного HEAD."
}

$revision = (git -C $repo rev-parse --short HEAD).Trim()
$name = "AK-EF-Ledger-v$Version-win-x64"
$root = Join-Path $OutRoot "v$Version"
$stage = Join-Path $root $name
$archive = Join-Path $env:TEMP "aef-public-source-$Version.zip"
$extract = Join-Path $env:TEMP "aef-public-source-$Version"

if (Test-Path $root) { Remove-Item $root -Recurse -Force }
New-Item -ItemType Directory -Force -Path $stage | Out-Null
if (Test-Path $extract) { Remove-Item $extract -Recurse -Force }
git -C $repo archive --format=zip --output=$archive HEAD
Expand-Archive -Path $archive -DestinationPath $extract -Force

dotnet publish (Join-Path $extract "src\AefAccount\AefAccount.csproj") `
  -c Release -r win-x64 --self-contained false `
  -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true `
  -p:SourceRevisionId=$revision `
  -o $stage --nologo -v:quiet
if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed" }

# В публичной сборке арт-пак не поставляется: только встроенная Веспер в exe.
Remove-Item (Join-Path $stage "assets") -Recurse -Force -ErrorAction SilentlyContinue

New-Item -ItemType Directory -Force -Path "$stage\scripts","$stage\data","$stage\.secrets","$stage\licenses" | Out-Null
Copy-Item (Join-Path $extract "scripts\*.py") "$stage\scripts\" -Force
Copy-Item (Join-Path $extract "data\schema.sql") "$stage\data\" -Force
Copy-Item (Join-Path $extract "README.md"),(Join-Path $extract "README.ru.md"),
  (Join-Path $extract "CHANGELOG.md"),(Join-Path $extract "LICENSE"),
  (Join-Path $extract "SECURITY.md"),(Join-Path $extract "THIRD-PARTY-NOTICES.md") $stage -Force
Copy-Item (Join-Path $extract "docs") "$stage\docs" -Recurse -Force

foreach ($file in @("init_db.cmd", "launch.cmd", "update_snapshot.cmd")) {
  $source = Join-Path $AppDir $file
  if (Test-Path $source) { Copy-Item $source $stage -Force }
}
$readme = Join-Path $AppDir ".secrets\README.txt"
if (Test-Path $readme) { Copy-Item $readme "$stage\.secrets\" -Force }
$licenses = Join-Path $AppDir "licenses\*"
if (Test-Path $licenses) { Copy-Item $licenses "$stage\licenses\" -Force }

$forbidden = Get-ChildItem $stage -Recurse -File | Where-Object {
  $_.FullName -match '\\assets\\|\\data\\snapshots\\|\\data\\art_cache\\|aef\.db$|endfield_token|token\.txt$'
}
if ($forbidden) {
  throw "В публичной сборке найдены запрещённые файлы: $($forbidden.FullName -join ', ')"
}
$zip = Join-Path $root "$name.zip"
Compress-Archive -Path "$stage\*" -DestinationPath $zip -CompressionLevel Optimal
$hash = (Get-FileHash $zip -Algorithm SHA256).Hash
$size = (Get-Item $zip).Length
"$zip"
"size=$size"
"sha256=$hash"
