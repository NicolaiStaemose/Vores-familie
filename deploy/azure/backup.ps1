<#
  Downloads the newest daily database backup from Azure to this PC.
  The file holds the family's data and password hashes: keep it private and out of the repo.
  Run `az login` first.
#>
param(
    [string]$ResourceGroup = 'rg-vores-familie',
    [string]$AppName,
    [string]$Folder = (Join-Path ([Environment]::GetFolderPath('MyDocuments')) 'VoresFamilie-backup')
)
$ErrorActionPreference = 'Stop'

if (-not $AppName) { $AppName = az webapp list -g $ResourceGroup --query "[0].name" -o tsv }
if (-not $AppName) { throw "No web app found in $ResourceGroup." }

# The file API on the app's management site (Kudu), signed in with your own az login.
$scm = az webapp show -n $AppName -g $ResourceGroup --query "enabledHostNames[?contains(@, '.scm.')] | [0]" -o tsv
$token = az account get-access-token --resource https://management.azure.com --query accessToken -o tsv
if (-not $scm -or -not $token) { throw 'Could not sign in to the app. Run az login and try again.' }
$headers = @{ Authorization = "Bearer $token" }

$files = Invoke-RestMethod "https://$scm/api/vfs/data/backups/" -Headers $headers
$newest = $files | Where-Object { $_.name -like '*.db' } | Sort-Object name -Descending | Select-Object -First 1
if (-not $newest) { throw 'There is no backup yet. Open the app once and try again.' }

New-Item -ItemType Directory -Force $Folder | Out-Null
$target = Join-Path $Folder $newest.name
Invoke-WebRequest "https://$scm/api/vfs/data/backups/$($newest.name)" -Headers $headers -OutFile $target -UseBasicParsing
Write-Host "Saved $target" -ForegroundColor Green
