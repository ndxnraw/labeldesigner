# Katalóg kódov — Pre-release

V ponuke **Pridať kód…** vyhľadajte typ alebo zvoľte kategóriu EAN/UPC,
1D, 2D či GS1. Dvojklik na kód alebo F2 v zozname prvkov otvorí rovnaký
editor. Pri úprave zostáva zachovaná rodina prvku (lineárny alebo 2D).
Vlastnosti hlavného kódu zostávajú dostupné aj v pravom paneli.

- **Ctrl+F** vyberie vyhľadávanie. Šípka nadol prejde na zoznam a Enter
  do obsahu. Zmena filtra aj typu zachová rozpísaný text. **Vložiť príklad**
  nahradí obsah vzorkou zvoleného typu.
- **Ctrl+D** alebo hviezdička prepne obľúbený typ. Posledných šesť potvrdených
  typov a obľúbené typy sa ukladajú do lokálnych nastavení bez obsahu kódov.
- Náhľad zobrazuje samostatný kód. Skontrolujte rozmery v mm, šírku modulu
  v bodoch pri DPI etikety a pri EAN alebo UPC aj kontrolnú číslicu.
  Ak hrozí orezanie popisu, môžete upraviť jeho veľkosť v bodoch alebo šírku
  kódu. Nesprávne údaje vymažú náhľad a znemožnia potvrdenie.
  **F1** zobrazí celý popis a výsledok kontroly. Rozmiestnenie na etikete
  a čitateľnosť výsledku na danom médiu kontrolujte pred tlačou.
- **Identifikátory…** otvorí pre GS1-128, GS1 QR a GS1 Data Matrix pomenované
  polia s náhľadom. Aj nesprávny dátum alebo kontrolnú číslicu možno opraviť
  priamo v poli, ak vstup zachová zápis `(AI)údaje`. Pre GS1-128 platí
  limit 48 znakov kódovaných údajov. Pri 2D rozhoduje aj kapacita typu.
- Pomenované vstupy sú chránené. Náhľad použije predvolenú hodnotu, ak je
  dostupná. Pri premenných zobrazí prvý záznam a zachová zápis v šablóne.
  **Ctrl+Enter** potvrdí úpravu, **Esc** ju zruší. Všetko funguje offline.

Katalóg má 21 možností (vrátane GS1 variantov):

| Rodina | Možnosti |
| --- | --- |
| EAN / UPC | EAN-13, EAN-8, UPC-A, UPC-E |
| Lineárne | Code 128, Code 39, Code 39 Full ASCII, Code 93, ITF (2 z 5), ITF-14, Codabar, MSI, Plessey |
| GS1 lineárne | EAN-14 / GS1-128 (01), GS1-128 s identifikátormi AI |
| 2D | QR, Data Matrix, Aztec, PDF417 |
| GS1 2D | GS1 QR, GS1 Data Matrix |

## Pravidlá údajov

- UPC-E prijíma 7 číslic bez kontrolnej číslice alebo 8 s ňou, systém 0/1.
  Kontrola sa počíta z rozšíreného UPC-A, nie priamo zo skrátených číslic.
- Code 93 dopĺňa kontrolné znaky C a K. Code 39 Full ASCII prijíma tlačiteľné
  ASCII 32–126, najviac 80 symbolov po rozšírení. Napríklad malé písmeno
  zaberá dva symboly. Oba typy prijímajú najviac 80 vstupných znakov.
- Codabar prijíma číslice a `- $ : / . +`. Začiatočná aj koncová značka
  A–D musia byť zadané spolu; bez značiek sa doplní A na oboch koncoch.
- MSI **nepridáva kontrolnú číslicu**. Túto variantu použite iba tam, kde ju
  prijíma skener a nadväzujúci systém. Plessey prijíma 0–9/A–F a dopĺňa CRC.
  Plessey potrebuje veľkú šírku pri danom DPI; nezmenšujte ho pod kontrolovaný
  limit rozlíšenia. Jeho dekódovanie priamo knižnicou aplikácie nie je dostupné.
- Bežné 2D kódy prijímajú text a URL v UTF-8 vrátane diakritiky. PDF417 má
  obdĺžnikový pomer strán a samostatnú šírku aj výšku. Ostatné 2D typy sú štvorcové.
- GS1 2D zadávajte napríklad ako `(01)12345678901231(10)LOT(21)SERIAL`.
  Používajú existujúci podporovaný zoznam AI v editore GS1 (nie celý štandard
  GS1). AI a kontrolné číslice sa overia; FNC1 aj oddeľovače premenlivých polí
  sa vytvoria automaticky. Zátvorky sú vyhradené na AI, nie na obsah poľa.
  GS1-128 si zachováva limit 48 dátových znakov vrátane AI; 2D tento limit nemá.

Generovanie, náhľad, dávkové premenné, uloženie projektov, tlač a exporty
fungujú bez internetu na .NET 10. Staršie projekty
zachovávajú typy a údaje; nové typy vyžadujú túto alebo novšiu aplikáciu.
Poštové, zdravotnícke, kompozitné a platobné šablóny tento balík nezavádza.
Výber rodín bol inšpirovaný [katalógom TEC-IT](https://barcode.tec-it.com/en/);
aplikácia nepoužíva jeho službu ani obrázky.

## Overenie a knižnica

`BarcodeCatalogTests` kontroluje checksumy, neplatné vstupy, dekódovanie nových
typov, FNC1 metadáta, percentá a oddeľovače GS1, Unicode, geometriu a predtlačovú
kontrolu PDF417, XML/schránku, SVG a vyhľadávanie/aplikovanie/zrušenie dialógu
vo všetkých štyroch jazykoch. Plessey má známu testovaciu sekvenciu s CRC;
nemá dekódovací test. Štandardná testovacia sada pre .NET 10 obsahuje 32 skupín testov.
Skutočnú kvalitu na konkrétnom médiu a čítačke treba overiť vytlačenou etiketou.

Pribalený ZXing `DataMatrixWriter` má lokálnu úpravu vetvy GS1: používa ECC200
ASCII s číselnými dvojicami a FNC1. Kompaktný encoder v krátkych poliach mohol
vynechať návrat do ASCII a vytvoriť nadbytočný dekódovaný obsah. Bežný Data Matrix
naďalej používa pôvodné kompaktné kódovanie; test overuje zhodnú maticu. GS1 QR
zdvojuje percentá iba v alfanumerickom režime podľa interpretácie FNC1.
Licencia a pôvod ZXing zostávajú v `src/third-party/ZXing/`.

Na samostatné overenie editora kódov pre .NET 10 spustite na Windows
`./scripts/test-sdk.ps1 -Suites BarcodeCatalogTests`. Snímky okien a skúšobné
výstupy PDF, SVG a ZPL sú v priečinku danej sady v `build/sdk-test-results/`.
