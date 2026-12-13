param(
    [string] $Python = 'python',
    [string] $Dotnet = 'dotnet'
)
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$artifacts = Join-Path $root 'artifacts'
$app = Join-Path $artifacts 'Mechrevo14x.CurveGui'
$work = Join-Path $root '.research/curve-gui-build'
$source = Join-Path $root 'src/Mechrevo14x.CurveGui'
New-Item -ItemType Directory -Force -Path $work | Out-Null

& $Python "$source/make_icon.py"
if ($LASTEXITCODE -ne 0) { throw 'Icon generation failed.' }

& $Python -m PyInstaller --noconfirm --windowed --name Mechrevo14x.CurveGui `
    --distpath $artifacts --workpath $work --specpath $work `
    --icon "$source/wujie-fan.ico" --add-data "$source/wujie-fan.ico;." `
    --add-data "$root/fan-table-aggressive.toml;." --add-data "$root/fan-table-super-aggressive.toml;." "$source/app.py"
if ($LASTEXITCODE -ne 0) { throw 'PyQt packaging failed.' }

& $Dotnet publish "$root/src/Mechrevo14x.CurveControl/Mechrevo14x.CurveControl.csproj" `
    --configuration Release --runtime win-x64 --self-contained true --output "$app/backend"
if ($LASTEXITCODE -ne 0) { throw 'Hardware backend publish failed.' }

Copy-Item -LiteralPath "$root/src/Mechrevo14x.CurveGui/README.md" -Destination "$app/README.md" -Force
