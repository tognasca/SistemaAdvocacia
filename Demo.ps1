$ErrorActionPreference="Stop"
Set-Location $PSScriptRoot
$env:ASPNETCORE_ENVIRONMENT='Development'
$env:DB=$null
$env:ADMIN_PASSWORD=$null
$env:DATAJUD_KEY=$null
$env:ASPNETCORE_URLS="http://127.0.0.1:5274"
dotnet run --no-launch-profile
