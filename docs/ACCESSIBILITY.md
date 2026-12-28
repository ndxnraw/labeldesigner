# Prístupnosť a spoľahlivosť rozhrania — Pre-release

Úpravy rozhrania v zostave .NET 10 fungujú offline a bez účtu.

## Klávesnica a orientácia

- V dávke prejdete medzi krokmi cez **Ctrl+PageDown / Ctrl+PageUp**. V mapovaní
  zvoľte cieľové pole, stlačte **Ctrl+F** a zadajte časť názvu stĺpca.
  **↑ / ↓** menia výber, **Enter** priradí stĺpec a **Esc** ukončí hľadanie.
  **Ctrl+← / →** posúva predel náhľadu. V Kontrole prepínajú **Ctrl+1 až Ctrl+4**
  filtre Všetky, Chyby, Upozornenia a Vybrané. **Ctrl+A** mení výber iba
  viditeľných riadkov. Medzerník v prvom stĺpci prepne jednotlivý riadok.
- V knižnici šablón **Ctrl+F** prejde na hľadanie, **Esc** vymaže filter,
  **↓** v poli hľadania vyberie prvý výsledok a **Enter** otvorí formulár
  na vyplnenie. **Ctrl+D** prepne pripnutie výberu, **Ctrl+L** prepne
  galériu a zoznam. **Ctrl+PageDown** prejde na nedávne projekty.
- V rýchlom vyplnení prejdite klávesom **Tab** na Voliteľné údaje.
  **→** sekciu rozbalí a **←** ju zbalí. Počet a tlačidlá sú pod
  formulárom. Pri menšej šírke majú skrátené popisy alebo ikony
  s plným názvom pre čítačku obrazovky.
- **Ctrl+K** otvorí vyhľadávanie príkazov. Šípky menia výber, textové pole
  si ponechá fokus počas písania. Enter vykoná dostupný príkaz a Esc zavrie
  okno. **Ctrl+medzerník** prepne pripnutie na lište a **Ctrl+↑ / Ctrl+↓**
  zmenia poradie. V okne Prispôsobiť rýchle nástroje Enter prepína pripnutie,
  Použiť zmeny potvrdí a Esc ich zahodí.
- Na hornej lište šípky **← / →** menia výber a **↓** otvorí ponuku.
  **Esc** na lište vráti ovládanie na plátno. Tri bodky sprístupnia
  nástroje, ktoré sa pri zväčšení písma nezmestili.
- Nastavenia skratiek zachytia kombináciu kláves priamo v poli
  Vlastná skratka. Pri úprave textu majú prednosť skratky textového poľa.
- **Tab / Shift+Tab:** postup medzi dostupnými ovládacími prvkami. Vlastné tlačidlá
  a rozbaľovacie polia prekresľujú označenie aktívneho prvku pri zmene výberu.
- **F6 / Shift+F6:** presun medzi príkazovou lištou, ľavými kartami, plátnom
  a vlastnosťami. Skryté panely sa preskočia.
- **Tab** umožní prejsť na predel pri plátne. Šípky vľavo a vpravo posúvajú
  predel, so **Shiftom** po jednom pixeli. **Enter** skryje príslušný panel.
- **F11** dočasne skryje bočné panely a tabuľku. Ďalšie stlačenie obnoví
  ich pôvodný stav. Predtým priradená vlastná skratka F11 má prednosť.
  Režim sústredenej práce nájdete aj cez **Ctrl+K** a v ponuke Zobrazenie.
- **F4:** vlastnosti výberu; v prípade potreby sa panel zobrazí. Pri prázdnom výbere
  možno klávesnicou prečítať vysvetlenie, prečo sa neponúkajú úpravy.
- **F8** otvorí kontrolu dokumentu. V zozname prvkov **F2** alebo **Enter** upraví
  výber a **Shift+F10** otvorí jeho ponuku akcií.
- **Ctrl+plus / Ctrl+mínus** mení mierku plátna a **Ctrl+0** ju prispôsobí oknu.
  Rovnaké akcie sú pod plátnom.
- **Ctrl+PageUp / Ctrl+PageDown:** prepínanie kariet. Keď má výber hlavička karty,
  fungujú aj šípky doľava/doprava a Home/End. Šípky v textovom poli nemenia kartu.

Hlavičky kariet sa prispôsobujú šírke a písmu; dlhý názov sa zalomí. Karty majú
prístupný názov, rolu a stav výberu. Polia aktualizujú prístupný názov pri zmene
jazyka a popisu jednotiek. Podporované sú slovenčina, angličtina, čeština a maďarčina.
Vlastné tlačidlá a rozbaľovacie polia rešpektujú systémové kontrastné farby;
význam výberu a závažnosť hlásenia sa neodovzdávajú iba farbou.

## Dialógy a chyby

Text spoločných hlásení je dostupný cez Tab, možno ho označiť, kopírovať a posúvať
klávesnicou. Závažnosť je uvedená slovom. Tlačidlá Áno/Nie/Zrušiť si zachovávajú
pôvodný význam aj potvrdenia; sú oddelené od posúvateľného obsahu.

Nastavenia a úprava textového poľa majú posúvateľný obsah a samostatný pás akcií.
Pri zmenšení zostáva dostupné zavretie alebo potvrdenie. Escape ruší/zatvára dialóg;
v úprave textu zostáva Enter v samotnom viacriadkovom texte novým riadkom.

V **Nástroje → Kontrola a údržba → Správa aplikácie…** sú karty Aktualizácie,
Zálohy a Diagnostika. Karty rešpektujú systémové kontrastné farby a spoločné
tlačidlo Zavrieť ostáva viditeľné aj pri posúvaní obsahu. Záznamy diagnostiky
sa dajú označiť a kopírovať klávesnicou. Pri potvrdeniach aktualizácií,
návratu a čistenia je predvolená voľba Nie.

Chyby aplikácie obsahujú vysvetlenie a odporúčaný postup pre chýbajúce oprávnenie,
nedostupný súbor/zariadenie alebo neplatné údaje. Pôvodné podrobnosti a existujúci
diagnostický odkaz zostávajú zachované. Správa nemení údaje ani automaticky
neopakuje zlyhanú operáciu.

## Rozsah overenia

`AccessibilityUiTests` pokrýva klávesnicové prepínanie, prístupné názvy/stavy,
malé rozmery, návrat po zmene veľkosti, dlhé hlásenia a skutočné dialógy. Karty
sa skúšajú s písmom pri 100/125/150/200 %; dialógy so synteticky zväčšenými
rozmermi aj písmom v obmedzenom priestore. Skúšajú sa oba motívy a štyri jazyky.
Správa aplikácie sa skúša aj pri vynútenej vetve vysokého kontrastu so
systémovými farbami a písmom do 200 %.
Staršie sady ďalej overujú tlačový náhľad, aktualizačné potvrdenia, koncepty,
export a ochranu neuloženého dokumentu.

Ide o automatické skúšky WinForms a jeho prístupnostných objektov. Nenahrádzajú
ručné overenie čítačkou obrazovky, zapnutého kontrastného motívu Windows,
presunu medzi fyzickými monitormi s rôznym DPI ani fyzickej tlače. Tieto kroky
zostávajú súčasťou overenia na konkrétnom pracovisku.
