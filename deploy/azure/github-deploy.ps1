<#
  Lets the Deploy workflow on GitHub publish to the web app WITHOUT any stored password:
  Azure trusts a sign-in token that GitHub issues to this repository's main branch only.
    - a managed identity in the resource group (free)
    - the role "Website Contributor" on the web app only
  Run `az login` first, after setup.ps1. Re-running is safe.
#>
param(
    [string]$ResourceGroup = 'rg-vores-familie',
    [string]$Repository = 'NicolaiStaemose/Vores-familie',
    [string]$Branch = 'main'
)
$ErrorActionPreference = 'Stop'
function Step($text) { Write-Host "`n==> $text" -ForegroundColor Cyan }
function Assert-Az { if ($LASTEXITCODE -ne 0) { throw 'The az command above failed.' } }

$app = az webapp list -g $ResourceGroup --query "[0].{name:name, id:id, host:defaultHostName}" -o json | ConvertFrom-Json
Assert-Az
if (-not $app) { throw "No web app found in $ResourceGroup. Run setup.ps1 first." }

# Repositories created after 15 July 2026 put the owner and repository ids into the token's subject.
$repo = Invoke-RestMethod "https://api.github.com/repos/$Repository" -Headers @{ 'User-Agent' = 'deploy-setup' }
if ([datetime]$repo.created_at -gt [datetime]'2026-07-15') {
    $subject = "repo:$($repo.owner.login)@$($repo.owner.id)/$($repo.name)@$($repo.id):ref:refs/heads/$Branch"
} else {
    $subject = "repo:$($repo.full_name):ref:refs/heads/$Branch"
}

Step "Managed identity"
az provider register --namespace Microsoft.ManagedIdentity --wait; Assert-Az
$identity = az identity create -n id-vores-familie-deploy -g $ResourceGroup -o json | ConvertFrom-Json
Assert-Az

Step "Trust $subject"
az identity federated-credential create -n github-main --identity-name $identity.name -g $ResourceGroup `
    --issuer https://token.actions.githubusercontent.com --subject $subject --audiences api://AzureADTokenExchange -o none
Assert-Az

Step "Role on the web app only"
az role assignment create --assignee-object-id $identity.principalId --assignee-principal-type ServicePrincipal `
    --role 'Website Contributor' --scope $app.id -o none
Assert-Az

Step "Done. Add these on GitHub: Settings > Secrets and variables > Actions > Variables (none of them are secret)"
$subscription = az account show --query id -o tsv
Write-Host "  APP_NAME              = $($app.name)"
Write-Host "  APP_URL               = https://$($app.host)"
Write-Host "  AZURE_CLIENT_ID       = $($identity.clientId)"
Write-Host "  AZURE_TENANT_ID       = $($identity.tenantId)"
Write-Host "  AZURE_SUBSCRIPTION_ID = $subscription"
