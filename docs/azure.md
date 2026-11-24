# Vores familie i Azure (så gratis som muligt)

## Sådan er det sat op

```
Internet ─▶ Container App (HTTPS fra Azure, 0–1 kopi)
              ├─ proxy    (Caddy: serverer Blazor-appen, sender /api og /healthz videre)
              └─ backend  (ASP.NET Core)  ─▶ Azure SQL (gratis udgave)
```

- **Region:** Sweden Central. **Adresse:** Azures standarddomæne (`*.azurecontainerapps.io`) med gratis HTTPS.
- **Scale to zero:** når ingen bruger appen, kører der ingenting, og det koster intet. Første kald efter en pause tager 5–10 sekunder.
- **Notifikationer:** timeren ligger i API'et, som sover. `.github/workflows/wake.yml` pinger `/healthz` omkring kl. 07 og 19 (gratis), så API'et vågner og sender. Vinduet er en time, så en forsinkelse hos GitHub gør ikke noget.
- **Cookie-nøgler** (login og Google-tokens) ligger i databasen, så man ikke bliver logget ud, når appen genstarter.
- **Billeder** bygges af `.github/workflows/deploy.yml` og lægges i GitHub Container Registry (gratis). De indeholder ingen hemmeligheder.

## Det kan koste penge (og sådan undgår vi det)

| Ting | Risiko | Hvad vi gør |
|---|---|---|
| Azure SQL | Over det gratis kvantum | Databasen sættes til at **pause** resten af måneden, aldrig betale ekstra |
| Container Apps | Over 180.000 vCPU-sek./måned | Scale to zero, højst 1 kopi på 0,5 vCPU |
| Logs (Log Analytics) | Betaling ved meget logning | Slået fra i miljøet |
| Container Registry | Ca. nogle få dollar om måneden | Bruger GitHub Container Registry i stedet |
| Udgående data | Over 100 GB/måned | Ikke realistisk for en familie |

Sæt en **budgetalarm** i portalen: Cost Management → Budgets → nyt budget på fx 5 kr. med mail, så du ser det, hvis noget alligevel begynder at koste.

## Første gang

1. **Installér Azure CLI** (`winget install -e --id Microsoft.AzureCLI`) og log ind: `az login`.
2. **Byg billederne:** merge til `main`, eller kør *Deploy* fra fanen Actions på GitHub. Under repoets *Packages* skal begge billeder (`vores-familie-backend` og `vores-familie-proxy`) sættes til **Public** (Package settings → Change visibility). Der er ingen hemmeligheder i dem.
3. **Opret ressourcerne:**

   ```powershell
   ./deploy/azure/setup.ps1
   ```

   Scriptet viser hvert trin. Når det er færdigt, skriver det appens adresse. Tjek i portalen, at databasen bruger *Free offer* med *Auto-pause the database until next month*.
4. **Fortæl GitHub adressen:** repoet → Settings → Secrets and variables → Actions → Variables → ny variabel `APP_URL` = `https://<adressen>`.
5. **Automatisk udgivelse** (valgfrit): lav en service principal og gem JSON'en som secret `AZURE_CREDENTIALS`:

   ```powershell
   az ad sp create-for-rbac --name sp-vores-familie-deploy --role contributor --scopes /subscriptions/<abonnements-id>/resourceGroups/rg-vores-familie --sdk-auth
   ```

   Derefter opdaterer *Deploy* appen hver gang noget merges til `main`.
6. **Notifikationer:** lav VAPID-nøgler som i [push.md](push.md) og læg dem på:

   ```powershell
   ./deploy/azure/set-secrets.ps1 -PushPublicKey '...' -PushPrivateKey '...' -PushSubject 'mailto:din@email.dk'
   ```

7. **Google (login og kalender):** læg klient-id og secret på med samme script (`-GoogleClientId`, `-GoogleClientSecret`, `-GoogleCalendarClientId`, `-GoogleCalendarClientSecret`) og tilføj appens adresse som redirect-URI i Google-konsollen: `https://<adressen>/api/auth/google-signin` og kalender-stien fra [google-setup.md](google-setup.md).

## Vær opmærksom på

- Google-kalendersynken kører kun, mens appen er vågen. Den henter også, når nogen åbner appen.
- Brug samme VAPID-nøgler hele tiden (se push.md).
- Skal appen altid være vågen (fx så første kald ikke tager sekunder), sæt *minimum replicas* til 1. Det kan koste penge ud over det gratis kvantum.
- Slet alt igen: `az group delete -n rg-vores-familie`.
