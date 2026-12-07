<#
  Adds or updates settings that must stay secret (Push keys, Google) on the web app.
  Only the values you pass are changed. Values go straight to Azure; nothing is written to disk or the repo.
  Example:
    ./set-secrets.ps1 -PushPublicKey '...' -PushPrivateKey '...' -PushSubject 'mailto:din@email.dk'
#>
param(
    [string]$ResourceGroup = 'rg-vores-familie',
    [string]$AppName,
    [string]$PushPublicKey,
    [string]$PushPrivateKey,
    [string]$PushSubject,
    [string]$GoogleClientId,
    [string]$GoogleClientSecret,
    [string]$GoogleCalendarClientId,
    [string]$GoogleCalendarClientSecret
)
$ErrorActionPreference = 'Stop'

$values = [ordered]@{
    'Push__PublicKey'                      = $PushPublicKey
    'Push__PrivateKey'                     = $PushPrivateKey
    'Push__Subject'                        = $PushSubject
    'Authentication__Google__ClientId'     = $GoogleClientId
    'Authentication__Google__ClientSecret' = $GoogleClientSecret
    'Google__Calendar__ClientId'           = $GoogleCalendarClientId
    'Google__Calendar__ClientSecret'       = $GoogleCalendarClientSecret
}
$settings = @($values.GetEnumerator() | Where-Object { $_.Value } | ForEach-Object { "$($_.Key)=$($_.Value)" })
if (-not $settings) { Write-Host 'Nothing to set.'; return }

if (-not $AppName) { $AppName = az webapp list -g $ResourceGroup --query "[0].name" -o tsv }
if (-not $AppName) { throw "No web app found in $ResourceGroup. Run setup.ps1 first." }

# -o none: az would otherwise print the values back.
az webapp config appsettings set -n $AppName -g $ResourceGroup --settings @settings -o none
if ($LASTEXITCODE -ne 0) { throw 'The az command failed.' }
Write-Host "Updated on ${AppName}: $(($values.Keys | Where-Object { $values[$_] }) -join ', ')" -ForegroundColor Green
