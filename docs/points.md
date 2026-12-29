# Plan: pointsystem

Status: fase 1 (optjening), fase 2 (belønninger) og fase 3 (streaks) er implementeret.

## Formål

Børnene optjener point på rutiner, daglige opgaver og rengøring og bruger dem på belønninger, som de voksne opretter. Desuden opsparingsmål, streaks med fridag og ros med bonuspoint.

## Antagelser (ret dem, hvis de er forkerte)

- Kun medlemmer med rollen Barn optjener point. Voksne og admin gør ikke.
- Et barn ser kun sin egen saldo. Voksne ser alle børns.
- Admin og voksne opretter belønninger, godkender indløsninger og giver ros.
- Ingen minuspoint for glemte opgaver og ingen rangliste.

## Regler for optjening

| Kilde | Point (standard) | Hvornår | Hvem får dem |
|---|---|---|---|
| Rutine | 5 pr. rutine | Alle dagens punkter i morgen- eller aftenrutinen er krydset af | Barnet, rutinen hører til |
| Daglig opgave | 2, kan ændres pr. opgave | Opgaven krydses af | Den ansvarlige. Uden ansvarlig: den, der krydser af |
| Rengøring | 10, kan ændres pr. opgave | Markeres gjort, og opgaven var forfalden eller aldrig gjort på den dato | Den ansvarlige. Uden ansvarlig: den, der markerer |
| Ros | Vælges af den voksne | En voksen giver den med en kort besked | Det valgte barn |

- Hvis den, der skal have pointene efter tabellen, ikke er et barn, gives ingen point.
- Har opgaven et barn som ansvarlig, får barnet pointene, også når en voksen krydser af. Gjorde den voksne selv arbejdet, kan pointene trækkes tilbage.
- Fjernes et flueben, fjernes pointene igen.
- Samme opgave kan kun give point én gang pr. dato.
- Rengøring giver kun point, når datoen er i dag eller i går. Ældre datoer kan stadig registreres, men uden point.

## Streaks med fridag

- En dag tæller, når alle barnets rutiner den dag er klaret. Dage uden rutiner springes over.
- Én misset dag inden for 7 dage bryder ikke rækken, men tæller heller ikke med.
- For hver 7 talte dage gives 20 bonuspoint.
- I går kan stadig krydses af, så rækken brydes først, når den frist er udløbet.
- Dage tælles fra udgivelsen af streaks. Tidligere dage er ikke med.

## Belønninger og opsparingsmål

- En belønning har navn, ikon og pris i point.
- Et barn kan vælge én belønning som sit mål og ser en bjælke, fx "120 af 200 point".
- Indløsning: barnet anmoder, pointene reserveres, og en voksen godkender eller afviser. Ved afvisning frigives pointene.
- Et barn kan ikke anmode uden nok point. Fjernes et flueben, efter pointene er brugt, kan saldoen blive negativ, indtil den er tjent ind igen.

## Data

Kun nye tabeller og kolonner, så den eksisterende SQLite-database kan opgraderes ved opstart.

- `PointEntry`: familie, medlem, antal (+/-), dato, kilde, kildenøgle (unik), note, oprettet af og hvornår. Saldoen er summen.
  - Kildenøgler, fx `routine:{medlem}:{morgen|aften}:{dato}`, `task:{punkt}:{dato}`, `cleaning:{opgave}:{dato}`.
- `Reward`: navn, ikon, pris, aktiv.
- `Redemption`: barn, belønning, pris på anmodningstidspunktet, status (afventer, godkendt, afvist).
- Nye kolonner: pointværdi på daglige opgaver og rengøringsopgaver, valgt mål pr. barn, forrige "sidst gjort" og "gjort af" på rengøringsopgaver.

## Ændringer i eksisterende kode

- `ChecklistService.SetDoneAsync`: opret eller fjern point, når et flueben sættes eller fjernes.
- `CleaningService.MarkDoneAsync`: tjek om opgaven var forfalden, før datoen overskrives, og opret point.
- Ny fortryd-funktion for rengøring, som gendanner forrige dato og fjerner pointene. Den findes ikke i dag.
- Nyt API til saldo, historik, belønninger, indløsning og ros. Adgangsreglerne håndhæves i API'et, ikke kun i brugerfladen.
- `contracts/openapi.json` opdateres og committes.

## Faser

Hver fase kan udgives for sig og har tests af domæneregler og API.

1. **Optjening:** pointlog, pointværdier, saldo og historik på Min side, fortryd rengøring, ros og tilbagetrækning af point.
2. **Belønninger:** opret belønninger, opsparingsmål med bjælke, indløsning med godkendelse.
3. **Streaks:** beregning, bonus og visning på Min side.

## Kan komme senere

Fælles familiemål, besked til de voksne ved indløsning, opgavebørs, ugeopsummering, point for lektier og ToDo.
