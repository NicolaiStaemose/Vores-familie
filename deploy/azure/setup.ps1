<#
  One-time setup of Vores familie in Azure, built to cost nothing:
    - one Windows App Service plan on the free F1 tier (it stops at its daily limits, it never bills)
    - one web app; the database is a SQLite file on the app's own disk
  Run `az login` first. Re-running is safe: it reuses the web app that is already in the resource group.
#>
param(
    [string]$Location = 'swedencentral',
    [string]$ResourceGroup = 'rg-vores-familie',
    [string]$AppName            # optional; must be unique in all of Azure
)
$ErrorActionPreference = 'Stop'

function Step($text) { Write-Host "`n==> $text" -ForegroundColor Cyan }
# az does not stop the script by itself when it fails.
function Assert-Az { if ($LASTEXITCODE -ne 0) { throw 'The az command above failed.' } }

Step "Signed in as"
az account show --query "{name:name, user:user.name, id:id}" -o table
Assert-Az

Step "Resource group $ResourceGroup in $Location"
az provider register --namespace Microsoft.Web --wait; Assert-Az
az group create -n $ResourceGroup -l $Location -o none; Assert-Az

Step "App Service plan (F1, free)"
$plan = 'plan-vores-familie'
# az creates Linux plans unless told otherwise.
az appservice plan create -n $plan -g $ResourceGroup -l $Location --sku F1 --is-linux false -o none; Assert-Az

if (-not $AppName) { $AppName = az webapp list -g $ResourceGroup --query "[0].name" -o tsv; Assert-Az }
if (-not $AppName) {
    $suffix = -join ((97..122) + (48..57) | Get-Random -Count 5 | ForEach-Object { [char]$_ })
    $AppName = "vores-familie-$suffix"
}

Step "Web app $AppName"
az webapp create -n $AppName -g $ResourceGroup -p $plan --runtime 'dotnet:10' -o none; Assert-Az
az webapp update -n $AppName -g $ResourceGroup --https-only true -o none; Assert-Az
az webapp config set -n $AppName -g $ResourceGroup --min-tls-version 1.2 --ftps-state Disabled -o none; Assert-Az

Step "Settings"
# Storage__DataPath is relative to the app's home folder, which releases do not touch.
az webapp config appsettings set -n $AppName -g $ResourceGroup -o none --settings `
    Database__Provider=Sqlite Storage__DataPath=data WEBSITE_RUN_FROM_PACKAGE=1
Assert-Az

Step "Done"
$hostName = az webapp show -n $AppName -g $ResourceGroup --query defaultHostName -o tsv
Write-Host "App address: https://$hostName" -ForegroundColor Green
Write-Host "Next, on GitHub (Settings > Secrets and variables > Actions > Variables):"
Write-Host "  APP_NAME = $AppName"
Write-Host "  APP_URL  = https://$hostName"
Write-Host "Then continue in docs/azure.md."
