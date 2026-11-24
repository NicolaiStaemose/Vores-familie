<#
  One-time setup of Vores familie in Azure, built to cost nothing:
    - Azure SQL free offer, set to PAUSE when the monthly free amount is used (never bill over)
    - Container Apps environment without Log Analytics (logs are the part that can cost money)
    - one Container App that scales to zero
  Run `az login` first. Every step prints what it does. Re-running is safe for the resource group and environment;
  the SQL server gets a new random name each run, so delete the old one if you run it twice.
  Before this: the images must exist on GitHub Container Registry (run the "Deploy" workflow once, make the packages public).
#>
param(
    [string]$Owner = 'nicolaistaemose',          # GitHub user or organisation, lower case
    [string]$Location = 'swedencentral',
    [string]$ResourceGroup = 'rg-vores-familie',
    [string]$AppName = 'vores-familie'
)
$ErrorActionPreference = 'Stop'

function Step($text) { Write-Host "`n==> $text" -ForegroundColor Cyan }

Step "Signed in as"
az account show --query "{name:name, user:user.name, id:id}" -o table

Step "Resource group $ResourceGroup in $Location"
az group create -n $ResourceGroup -l $Location -o none

Step "Container Apps extension and providers"
az extension add --name containerapp --upgrade -y -o none
az provider register --namespace Microsoft.App --wait
az provider register --namespace Microsoft.Sql --wait

Step "Azure SQL server and free database"
$suffix = -join ((97..122) + (48..57) | Get-Random -Count 6 | ForEach-Object { [char]$_ })
$sqlServer = "sql-$AppName-$suffix"
$sqlUser = 'vfadmin'
# Random password; it only ever lives inside the Container App secret.
$sqlPassword = -join ((48..57) + (65..90) + (97..122) | Get-Random -Count 32 | ForEach-Object { [char]$_ }) + 'aA1!'
az sql server create -n $sqlServer -g $ResourceGroup -l $Location -u $sqlUser -p $sqlPassword -o none
az sql server firewall-rule create -g $ResourceGroup -s $sqlServer -n AllowAzureServices --start-ip-address 0.0.0.0 --end-ip-address 0.0.0.0 -o none
az sql db create -g $ResourceGroup -s $sqlServer -n vores-familie `
    --edition GeneralPurpose --compute-model Serverless --family Gen5 --capacity 2 --auto-pause-delay 60 `
    --use-free-limit --free-limit-exhaustion-behavior AutoPause -o none
$connection = "Server=tcp:$sqlServer.database.windows.net,1433;Database=vores-familie;User ID=$sqlUser;Password=$sqlPassword;Encrypt=True;TrustServerCertificate=False;Connection Timeout=60;"

Step "Container Apps environment (no Log Analytics)"
az containerapp env create -n "$AppName-env" -g $ResourceGroup -l $Location --logs-destination none -o none
$envId = az containerapp env show -n "$AppName-env" -g $ResourceGroup --query id -o tsv

Step "Container App $AppName"
$yaml = (Get-Content (Join-Path $PSScriptRoot 'containerapp.template.yaml') -Raw).
    Replace('__ENVIRONMENT_ID__', $envId).
    Replace('__SQL_CONNECTION__', $connection).
    Replace('__OWNER__', $Owner)
$tmp = Join-Path ([IO.Path]::GetTempPath()) "vf-containerapp.yaml"
Set-Content -Path $tmp -Value $yaml -Encoding utf8
try { az containerapp create -n $AppName -g $ResourceGroup --yaml $tmp -o none } finally { Remove-Item $tmp -Force }

Step "Done"
$fqdn = az containerapp show -n $AppName -g $ResourceGroup --query properties.configuration.ingress.fqdn -o tsv
Write-Host "App address: https://$fqdn" -ForegroundColor Green
Write-Host "Open the Free offer page for the SQL database in the portal and check that it says 'Auto-pause the database until next month'."
Write-Host "Next: set GitHub variable APP_URL to https://$fqdn (used by the wake-up job), then see docs/azure.md."
