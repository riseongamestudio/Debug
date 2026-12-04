param([switch]$Check, [string]$Dotnet = 'dotnet')
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$version = & $Dotnet --version
if ($LASTEXITCODE -ne 0 -or $version -ne '8.0.408') { throw "Generator builds require .NET SDK 8.0.408; selected '$version'." }
& $Dotnet build "$root/Generator~/RiseOn.Debug.Generator.csproj" -c Release --nologo /p:RestoreLockedMode=true /p:PathMap="$root=/_/Debug"
if ($LASTEXITCODE -ne 0) { throw 'Generator build failed.' }
$built = "$root/Generator~/bin/Release/netstandard2.0/RiseOnDebugGenerator.dll"
$output = "$root/Analyzer/RiseOnDebugGenerator.dll"
if ($Check) {
    if (!(Test-Path -LiteralPath $output) -or (Get-FileHash -LiteralPath $built).Hash -ne (Get-FileHash -LiteralPath $output).Hash) { throw 'Committed generator differs from source.' }
} else {
    New-Item -ItemType Directory -Force "$root/Analyzer" | Out-Null
    Copy-Item -LiteralPath $built -Destination $output
}
