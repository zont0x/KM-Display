param(
    [ValidateSet("FrameworkDependent", "SelfContained")]
    [string]$Mode = "SelfContained"
)

$proj = Join-Path $PSScriptRoot "src\KmVdd.csproj"
$name = if ($Mode -eq "SelfContained") { "self-contained" } else { "framework-dependent" }
$out = Join-Path $PSScriptRoot "dist\$name"

if ($Mode -eq "SelfContained") {
    dotnet publish $proj -c Release -r win-x64 --self-contained true -o $out
} else {
    dotnet publish $proj -c Release -r win-x64 --no-self-contained -o $out
}

if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

Get-ChildItem $out -Filter "*.pdb" | Remove-Item -Force
Write-Output "Published to: $out"
