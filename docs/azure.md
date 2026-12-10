# Vores familie i Azure (gratis opsætning)

## Sådan er det sat op

```
Internet ─▶ Web app på App Service, F1 (HTTPS fra Azure)
              ├─ API (ASP.NET Core), som også viser Blazor-appen
              └─ data\   SQLite-database, krypteringsnøgler og backups
```

- **Region:** Sweden Central. **Adresse:** Azures standarddomæne (`*.azurewebsites.net`) med gratis HTTPS.
- **Én app, Windows:** Windows er valgt, fordi appens disk er et netværksdrev, og SQLite's fillåse er mere pålidelige dér.
- **Data** ligger uden for selve udgivelsen, så en ny version ikke rører dem.
- **Dvale:** F1 lukker appen ned, når ingen bruger den. Første kald efter en pause tager nogle sekunder.
- **Notifikationer:** `.github/workflows/wake.yml` pinger `/healthz` omkring kl. 07 og 19 (gratis), så API'et vågner og sender.
- **Udgivelse:** `.github/workflows/deploy.yml` tester, bygger og udgiver, når noget merges til `main`.

## Det koster ikke noget, men der er grænser

F1 sender ingen regning. Når en grænse er nået, **stopper appen**, til den nulstilles.

| Grænse | Cirka | Bemærk |
|---|---|---|
| CPU-tid | 60 minutter om dagen | Kan være delt med andre F1-apps i samme region (fx MyTime) |
| Udgående data | 165 MB om dagen | Første besøg på en ny telefon henter hele appen |
| Disk | 1 GB | Rigeligt til databasen og 7 backups |

Tjek de aktuelle tal under appen → *Quotas* i portalen.

Abonnementet er Pay-As-You-Go. Opret derfor ikke andre ressourcer uden at tjekke prisen, og sæt en **budgetalarm**: Cost Management → Budgets → nyt budget på fx 5 kr. med mail.

## Første gang

1. **Installér Azure CLI** (`winget install -e --id Microsoft.AzureCLI`) og log ind: `az login`.
2. **Opret ressourcerne:**

   ```powershell
   ./deploy/azure/setup.ps1
   ```

   Scriptet opretter resource group `rg-vores-familie`, en F1-plan og en web app, og skriver appens navn og adresse.
3. **Giv GitHub lov til at udgive.** Scriptet opretter en identitet, som kun må udgive til web appen, og kun fra `main`. Der gemmes intet kodeord.

   ```powershell
   ./deploy/azure/github-deploy.ps1
   ```

4. **Læg variablerne på GitHub:** repoet → Settings → Secrets and variables → Actions → fanen *Variables*. Opret de fem, scriptet viser (`APP_NAME`, `APP_URL`, `AZURE_CLIENT_ID`, `AZURE_TENANT_ID`, `AZURE_SUBSCRIPTION_ID`).

5. **Udgiv:** merge til `main`, eller kør *Deploy* fra fanen Actions.
6. **Notifikationer:** lav VAPID-nøgler som i [push.md](push.md) og læg dem på:

   ```powershell
   ./deploy/azure/set-secrets.ps1 -PushPublicKey '...' -PushPrivateKey '...' -PushSubject 'mailto:din@email.dk'
   ```

7. **Google (login og kalender):** læg klient-id og secret på med samme script (`-GoogleClientId`, `-GoogleClientSecret`, `-GoogleCalendarClientId`, `-GoogleCalendarClientSecret`), og tilføj i Google-konsollen: `https://<adressen>/api/auth/google-signin` og `https://<adressen>/api/google/callback`.

## Backup

Appen tager en kopi af databasen én gang om dagen (når den er vågen) og gemmer de 7 nyeste i `data\backups`. Kopierne ligger på samme disk som databasen, så hent en ned en gang imellem:

```powershell
./deploy/azure/backup.ps1
```

Filen lægges i `Dokumenter\VoresFamilie-backup`. Den indeholder familiens data, så del den ikke.

**Gendan en backup:**

1. Stop appen: `az webapp stop -n <appnavn> -g rg-vores-familie`
2. Åbn `https://<scm-adressen>` (portalen → appen → *Advanced Tools*) → *Debug console* → mappen `data`.
3. Omdøb `vores-familie.db` til `vores-familie.gammel.db`, og kopiér backuppen til `vores-familie.db`.
4. Start appen: `az webapp start -n <appnavn> -g rg-vores-familie`

Går selve web appen tabt, forsvinder krypteringsnøglerne også. Efter gendannelse på en ny app skal alle logge ind igen og forbinde Google-kalenderen på ny.

## Vær opmærksom på

- Google-kalendersynken kører kun, mens appen er vågen. Den henter også, når nogen åbner appen.
- GitHub slår planlagte job fra i offentlige repoer efter 60 dage uden aktivitet. Får I ingen notifikationer, så slå *Wake app for notifications* til igen under Actions.
- Brug samme VAPID-nøgler hele tiden (se push.md).
- Nye tabeller og kolonner oprettes selv ved opstart. Omdøbes eller fjernes en kolonne, kræver det et særskilt opgraderingstrin.
- Slet alt igen (også databasen): `az group delete -n rg-vores-familie`.
