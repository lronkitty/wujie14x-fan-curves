[CmdletBinding()]
param([string] $Dotnet = 'dotnet')

$ErrorActionPreference = 'Stop'
$project = Join-Path $PSScriptRoot 'src/Mechrevo14x.Boost/Mechrevo14x.Boost.csproj'
$tests = Join-Path $PSScriptRoot 'tests/Mechrevo14x.Boost.Tests/Mechrevo14x.Boost.Tests.csproj'
& $Dotnet build $project -c Release
if ($LASTEXITCODE -ne 0) { throw 'Boost build failed.' }
& $Dotnet test $tests -c Release
if ($LASTEXITCODE -ne 0) { throw 'Boost tests failed.' }

$out = Join-Path $PSScriptRoot 'artifacts'
New-Item -ItemType Directory -Path $out -Force | Out-Null
$exe = Join-Path $PSScriptRoot 'src/Mechrevo14x.Boost/bin/Release/net48/Mechrevo14x.Boost.exe'
Copy-Item -LiteralPath $exe -Destination $out
Get-FileHash -LiteralPath (Join-Path $out 'Mechrevo14x.Boost.exe')
