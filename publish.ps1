param([Parameter(Mandatory = $true)][string]$ApiKey)
& (Join-Path $PSScriptRoot "..\publish-first.ps1") -Package Dloizides.Realtime.AspNetCore -ApiKey $ApiKey
