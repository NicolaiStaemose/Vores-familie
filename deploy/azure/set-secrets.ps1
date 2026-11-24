<#
  Adds or updates settings that must stay secret (Push keys, Google) on the Container App.
  Only the values you pass are changed. Values go straight to Azure; nothing is written to disk or the repo.
  Example:
    ./set-secrets.ps1 -PushPublicKey '...' -PushPrivateKey '...' -PushSubject 'mailto:din@email.dk'
#>
param(
    [string]$ResourceGroup = 'rg-vores-familie',
    [string]$AppName = 'vores-familie',
    [string]$PushPublicKey,
    [string]$PushPrivateKey,
    [string]$PushSubject,
    [string]$GoogleClientId,
    [string]$GoogleClientSecret,
    [string]$GoogleCalendarClientId,
    [string]$GoogleCalendarClientSecret
)
$ErrorActionPreference = 'Stop'

# secret name, environment variable, value, whether it is secret
$settings = @(
    @('push-public', 'Push__PublicKey', $PushPublicKey, $false),
    @('push-private', 'Push__PrivateKey', $PushPrivateKey, $true),
    @('push-subject', 'Push__Subject', $PushSubject, $false),
    @('google-id', 'Authentication__Google__ClientId', $GoogleClientId, $false),
    @('google-secret', 'Authentication__Google__ClientSecret', $GoogleClientSecret, $true),
    @('google-cal-id', 'Google__Calendar__ClientId', $GoogleCalendarClientId, $false),
    @('google-cal-secret', 'Google__Calendar__ClientSecret', $GoogleCalendarClientSecret, $true)
) | Where-Object { $_[2] }

if (-not $settings) { Write-Host 'Nothing to set.'; return }

# Everything goes in as a Container Apps secret, and the environment variable points at it.
$secrets = $settings | ForEach-Object { "$($_[0])=$($_[2])" }
az containerapp secret set -n $AppName -g $ResourceGroup --secrets @secrets -o none
$vars = $settings | ForEach-Object { "$($_[1])=secretref:$($_[0])" }
az containerapp update -n $AppName -g $ResourceGroup --container-name backend --set-env-vars @vars -o none
Write-Host "Updated: $(($settings | ForEach-Object { $_[1] }) -join ', ')" -ForegroundColor Green
