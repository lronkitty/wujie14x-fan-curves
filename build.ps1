[CmdletBinding()]
param(
    [string] $Dotnet = 'dotnet',
    [string] $FanControlApiDll
)

$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$plugin = Join-Path $root 'src/FanControl.Mechrevo14x/FanControl.Mechrevo14x.csproj'
$test = Join-Path $root 'tests/FanControl.Mechrevo14x.Tests/FanControl.Mechrevo14x.Tests.csproj'
if (-not $FanControlApiDll) {
    $FanControlApiDll = Join-Path ${env:ProgramFiles(x86)} 'FanControl/FanControl.Plugins.dll'
}
$FanControlApiDll = (Resolve-Path -LiteralPath $FanControlApiDll).Path
$apiHash = 'E01326CDC84AFCD48287855559E624993E23F77213D57A1DD0A50696F5A48E4B'
if ((Get-FileHash -LiteralPath $FanControlApiDll).Hash -ne $apiHash) {
    throw 'The API DLL does not match Fan Control V287 (.NET Framework 4.8).'
}

& $Dotnet build $plugin -c Release "-p:FanControlApiDll=$FanControlApiDll"
if ($LASTEXITCODE -ne 0) { throw 'Plugin build failed.' }

& $Dotnet test $test -c Release "-p:FanControlApiDll=$FanControlApiDll"
if ($LASTEXITCODE -ne 0) { throw 'Plugin tests failed.' }

$out = Join-Path $root 'artifacts'
New-Item -ItemType Directory -Path $out -Force | Out-Null
Copy-Item -LiteralPath (Join-Path $root 'src/FanControl.Mechrevo14x/bin/Release/net48/FanControl.Mechrevo14x.dll') -Destination $out
Get-FileHash -LiteralPath (Join-Path $out 'FanControl.Mechrevo14x.dll')
