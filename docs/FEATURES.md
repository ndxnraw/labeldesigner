# ND LabelDesigner — Pre-release

Aktuálny Pre-release pre Windows; vychádza z vývojového stavu zo 7. októbra 2026
a obsahuje úpravy tlače, konceptov, dátumových premenných, dávok na pozadí
a zjednoteného ovládania a predvýstupnej kontroly
z 12. novembra 2026, riadených aktualizácií a prístupnejšieho rozhrania
zo 16. novembra 2026 a úprav EAN/Zebra zo 17. novembra 2026. Zachováva Windows Forms,
lokálne písmo Source Sans 3 a staršie projekty `.ean.xml`.

## Platforma

Aplikácia používa .NET 10 a spoločné jadro pre dokumenty, kontrolu,
vykresľovanie a exporty. Samostatný Windows x64 ZIP obsahuje runtime.
Existujúce projekty, šablóny a profily tlače zostávajú použiteľné offline.
Názov produktu je naďalej Pre-release.

**Spustenie.** Po zobrazení loga sa otvorí úvodná obrazovka s výberom
rozmerov novej etikety (Ctrl+N), otvorením súboru (Ctrl+O), šablónami
a nedávnymi projektmi. Zoznam vychádza z miestnej histórie. Aplikácia
číta súbor až po výbere projektu. Úspešná obnova otvorí rozpracovanú
etiketu priamo v editore. Okno pri štarte zohľadňuje mierku monitora
a priestor vyhradený pre panel úloh. Späť, Znova a vyhľadávanie majú
rovnaké pozadie ako ponuky. Klávesnicové zameranie označuje súvislý obrys.

**Otvorené projekty.** Etikety možno upravovať v samostatných kartách
jedného okna. Ctrl+Tab a Ctrl+Shift+Tab prepínajú medzi kartami. Otvorenie
už načítaného súboru vyberie jeho kartu. Kroky Späť a Znova, výber na
plátne a priblíženie sa uchovávajú pre každú kartu. Rozpracované karty
majú vlastné lokálne obnovovacie kópie. Tlač a export používajú aktívnu
etiketu. Tlačidlo × a stredné tlačidlo myši zatvoria konkrétnu kartu,
Ctrl+W zatvorí aktívnu kartu. Karty možno presúvať myšou aj klávesnicou.
Pravé tlačidlo alebo Shift+F10 ponúkne uloženie, duplikovanie, prácu
s cestou súboru a zatváranie viacerých kariet. Projekt → Uložiť všetky
uloží rozpracované zmeny. Pri zatváraní viacerých zmenených kariet sa
výber na uloženie zobrazí v jednom okne. Domček otvorí úvodnú obrazovku
bez zatvorenia kariet. Esc vráti používateľa do editora. Po zatvorení
poslednej karty zostane úvodná obrazovka s nedávnymi projektmi.

**Nová etiketa podľa formátu.** Šípka vedľa +, ponuka Projekt aj Ctrl+K
otvoria knižnicu rozmerov. Zahŕňa päť štandardných rozmerov etikiet,
vlastné formáty, obľúbené a nedávne rozmery aj lokálne profily médií.
Papier A4 nastavíte v režime Hárok. Náhľad zobrazuje
tvar výseku, bezpečný odstup a rozloženie hárka. Kontrola používa
rovnaké limity ako tlač. Potvrdením sa otvorí prázdna etiketa na novej
karte. V editore Ctrl+N a + naďalej ihneď otvárajú štartovaciu etiketu.
Prázdne plátno má neutrálny stav „Prázdna etiketa“. Tlač a export
vyžadujú obsah. Ak pravidlá zobrazenia skryjú všetky prvky, kontrola
naďalej nahlási problém.

**Vyhľadávanie príkazov a skratky.** Ctrl+K otvorí príkazy editora.
Hľadať možno podľa názvu, ponuky, skratky aj výrazov ako Excel, QR a logo.
Lišta rýchlych nástrojov je predvolene prázdna.
Pripnutie cez Ctrl+medzerník a poradie cez Ctrl+šípku hore alebo dole
sa ukladajú lokálne. Pod tromi bodkami nájdete zvyšné pripnuté nástroje
aj možnosť obnoviť predvolenú lištu.
Šípky menia výber a Enter spustí dostupný príkaz. Vlastné skratky
sa ukladajú do miestneho pracovného priečinka a dopĺňajú predvolené.
Pri zadaní obsadenej kombinácie nastavenia ukážu jej priradenie.

## Nové možnosti

- **Kompaktný tlačový náhľad a nastavenie hárka.** Obnovenie tlačiarní je pri
  ich výbere. Karta Zebra a mriežka hárka zobrazujú nastavenia podľa aktívnych
  volieb. Samolepiace hárky majú páry polí a tlačidlá mimo posúvaného obsahu.
- **Kontrola písiem** v ponuke **Šablóna** zobrazí chýbajúce rodiny písma
  a ich použitie v prvkoch a pomenovaných štýloch. Náhrada sa najprv zobrazí
  vedľa pôvodnej etikety. Kontrola používa bežný náhľad aj uložené scenáre
  a označí zmenené zalomenie, pretečenie a znaky, ktoré písmo neobsahuje.
- **Skúšobný výtlačok** v tlačovom náhľade odošle jednu etiketu z vybraného
  riadka dávky. Pri hárku sa vyberá voľné políčko. Použije sa aktuálne médium,
  orientácia, kalibrácia a pri tlači ZPL aj rozlíšenie a tmavosť Zebra.
  Po odoslaní ostane pôvodný náhľad a celý pripravený počet etikiet.
- **Dvojstĺpcová tabuľka** v ponuke **Vložiť → Pridať tabuľku…** sa presúva
  ako jeden prvok. Nastavte šírku a výšku rámu, podiel ľavého stĺpca, veľkosť
  písma a viditeľnosť oddeľovačov. Tabuľka má najviac 20 rovnako vysokých
  riadkov. Obe bunky v riadku môžu používať pevný text alebo pomenovaný vstup,
  ktorý doplní rýchle vyplnenie či mapovanie CSV/XLSX. Text sa zalamuje v bunke.
  Ak prekročí rám, upozornenie označí bunku a pri dávke aj pôvodný riadok súboru.
- **Farby v editore.** Farbu textu nastavíte vo vlastnostiach prvku. Pri úprave
  čiary alebo obdĺžnika môžete zvoliť farbu čiary, obrysu a výplne podľa tvaru.
  **Šablóna → Paleta farieb šablóny…** uloží do projektu až 32 farieb na ďalšie
  použitie. Farebný výstup používa tlač cez Windows, PDF aj SVG. Pri priamej
  tlači Zebra sa v náhľade zobrazia čiernobiele body ako vo výstupe ZPL.
- **Tlačové pracovisko** sa otvára z ponuky **Dáta → Tlačové pracovisko**
  alebo skratkou Windows s argumentom `--print-station`. V ponuke **Dáta →
  Nastavenie tlačového pracoviska…** vyberte uložené šablóny a ku každej pripnite
  tlačiareň s profilom média. Tam vytvoríte aj skratku. Pracovisko načíta
  pripnuté šablóny iba na čítanie. Pri vyplnení možno vyhľadať položku z
  vloženého alebo pripojeného zdieľaného katalógu podľa kódu či názvu.
  Náhľad zobrazuje médium a počet etikiet. Rovnaký profil sa použije v
  predtlačovej kontrole aj pri odoslaní. Všetky údaje zostávajú lokálne.
- **Tlač viacerých položiek** v ponuke **Dáta → Tlač viacerých položiek…**
  pripraví dočasný zoznam zo zdieľaného katalógu. Každý riadok má vlastné
  údaje a počet etikiet. Rovnaký kód môžete pridať pre odlišné šarže.
  Kliknutím na riadok sa zobrazí jeho etiketa a výsledok kontroly.
  Tlačidlo **Náhľad a úprava…** otvorí údaje vybraného riadka.
  **Tlačiť podľa média…** rozdelí pripravené položky na úlohy s vlastným
  potvrdením. Po prijatí úlohy tlačovým systémom sa jej riadky označia
  ako odoslané. Zoznam platí, kým je jeho okno otvorené.
- **Tlač z katalógu** v ponuke **Dáta → Tlač z katalógu…** vyhľadá
  položku podľa celého alebo čiastočného kódu a podľa názvu. V **Knižnici
  katalógov → Pravidlá tlače z katalógu…** priraďte stĺpec katalógu k
  predvoľbe dávky uloženej v knižnici šablón. Tlač pri každom výbere načíta
  jej aktuálne pravidlá pre šablónu a médium. Pri chýbajúcom alebo
  neplatnom pravidle si vyberiete šablónu pripojenú k danému katalógu.
  Náhľad predvyplní namapované vstupy a ukáže šablónu, tlačiareň a médium.
  Povinné údaje a počet etikiet sa overia pred otvorením tlačového náhľadu.
  Doplnené a upravené hodnoty platia pre otvorenú tlačovú úlohu.
- **Výber šablóny pre riadok dávky** použije stĺpec z CSV/XLSX a pravidlá
  v kroku **Mapovanie → Pravidlá výberu šablóny…**. Každá hodnota vyberie
  uloženú šablónu a voliteľný profil média. Voľba **Uložiť aktuálne
  mapovanie** zapíše stĺpec aj pravidlá do predvoľby. Množstvo a kód pre
  spoločný katalóg môžete priradiť v dávke. Pre ďalšie vstupy pripravte
  mapovanie priamo v cieľovej šablóne a uložte ju do knižnice. Staršie
  mapovanie bez uložených názvov stĺpcov uložte ako aktívnu predvoľbu.
  Náhľad uvádza použitú šablónu a chyby pri pôvodných riadkoch súboru.
  Pri tlači aj exporte sa zobrazia skupiny s počtami podľa rozmerov dokumentu,
  rozloženia a profilu média. Každá tlačová úloha sa potvrdzuje osobitne.
  Porovnanie referenčných dávok je dostupné pri tlači z jednej šablóny.
- **Zdieľaný lokálny katalóg** založíte cez **Dáta → Knižnica katalógov…**
  importom CSV/XLSX alebo skopírovaním katalógu z otvoreného projektu.
  Voľba **Zdieľaný katalóg…** v projekte alebo správe uloženej šablóny
  priradí stĺpce katalógu k pomenovaným vstupom danej šablóny.
  Pri aktualizácii vidno pridané, zmenené a chýbajúce položky, zmeny stĺpcov
  aj chýbajúce priradenia v knižnici šablón a otvorenom projekte.
  Po potvrdení sa zmena prejaví pri ďalšej príprave rýchlej alebo dávkovej
  tlače. Náhľad a výstup danej úlohy používajú rovnaké načítané údaje.
  Zdieľaný katalóg sa ukladá v lokálnom pracovnom priestore. Pri prenose na
  iný počítač použite v prenosnej zálohe voľbu **Šablóny a zdieľané katalógy**.
  Ak súbor obsahuje iba vybrané položky alebo údaje, v knižnici použite
  **Čiastková aktualizácia…**. Vyberte stĺpec s kódom položky a priraďte
  stĺpce súboru iba k údajom, ktoré chcete zmeniť. Páruje sa celý kód vrátane
  úvodných núl. Prázdne bunky, nepriradené stĺpce aj položky mimo súboru
  si ponechajú pôvodné hodnoty. Chýbajúci, neznámy alebo duplicitný kód
  a chyby vo vybraných bunkách sa zobrazia s pôvodným číslom riadka.
  Pred uložením náhľad zobrazí pôvodné a nové hodnoty. Priradenia šablón
  a pravidlá tlače zostanú prepojené s tým istým katalógom.
- **Dávková tlač z katalógu** páruje celý kód položky zo stĺpca CSV/XLSX.
  V kroku **Mapovanie** vyberte **Kód položky z katalógu**. Kód si zachová
  úvodné nuly. Predvoľba dávky uloží výber stĺpca.
  Katalóg doplní pomenované vstupy bez priameho mapovania. Pri namapovanom
  vstupe má prednosť bunka zo súboru, aj keď je prázdna. Krok **Kontrola**
  zobrazí kód položky, výslednú etiketu a pôvodný riadok a stĺpec pri
  chýbajúcom alebo neznámom kóde. Úplne prázdne riadky sa preskočia.
- **Vložený katalóg položiek** v ponuke **Dáta → Vložený katalóg položiek…** importuje
  CSV alebo hárok XLSX. Vyberte stĺpec s jedinečným kódom, voliteľný názov
  a namapujte stĺpce na pomenované vstupy. Uloženú šablónu možno aktualizovať
  cez **Správa šablóny → Katalóg položiek…**. Pred uložením sa zobrazia chyby
  vrátane oboch pôvodných riadkov pri duplicitnom kóde. V rýchlom vyplnení
  možno položku vyhľadať podľa kódu alebo názvu, doplniť šaržu a množstvo
  a skontrolovať etiketu v náhľade. Údaje sa ukladajú so šablónou a fungujú
  offline. Kódy sa porovnávajú bez ohľadu na veľkosť písmen a okrajové
  medzery. V XLSX použite textovú bunku alebo formát s nulami ako `000000`.
- **Prepojenie na vstup** vo vlastnostiach prvku použije ten istý pomenovaný
  vstup v texte, čiarovom aj 2D kóde. K textu možno pridať pevný popis pred
  hodnotu aj za ňu. Pri GS1-128 sa vyberie existujúci aplikačný identifikátor.
  Kódy používajú vstupy typu Text, ktoré zachovajú úvodné nuly z CSV a
  z textových alebo vhodne formátovaných číselných buniek XLSX.
  Kontrola označí vstup a prvok, pri dávke aj pôvodný riadok a stĺpec.
- **Pomenované vstupy šablóny** v ponuke Šablóna majú typ text, číslo alebo
  dátum, predvolenú hodnotu a voliteľnú povinnosť. Bez prvku na plátne môžu
  riadiť výpočty alebo zobrazenie prvkov. Pri rýchlom vyplnení, mapovaní
  CSV/XLSX a v scenároch sa zobrazia pod rovnakým názvom. Zadaná prázdna
  hodnota sa kontroluje ako prázdna. Nepriradený vstup použije predvolenú
  hodnotu. Premenovanie zachová všetky prepojenia.
- **Vypočítané polia** používajú čísla alebo dátumy z textových polí a
  konštánt. Vo vlastnostiach textu vyberiete operáciu aj oba vstupy a uvidíte
  výsledok. Vstupné polia sa zobrazia v rýchlom vyplnení alebo ich namapujete
  na stĺpce CSV/XLSX. Výsledok sa prepočíta pre každý záznam a použije formát
  poľa. Pri chybnej hodnote vidno pri dávke pôvodný riadok aj mapovaný stĺpec.
- **Zvislé skupiny** rozmiestňujú prvky zhora nadol v pevnom ráme v mm.
  Vlastnosti skupiny určujú poradie a rozostup. Skryté prvky uvoľnia miesto
  a neotočené texty sa podľa obsahu rozšíria nadol. Kódy si zachovávajú
  rozmery a natočenie. Na pretečenie rámu upozorní kontrola s prechodom na
  prvok. Rovnaké rozloženie sa používa v scenároch, dávkach, tlači a exporte.
  Nastavenie sa zachová aj pri kopírovaní celej skupiny do bloku.
- **Testovacie scenáre** pri plátne ukladajú pomenované ukážkové hodnoty a
  voliteľný jazyk do šablóny. Hodnoty možno zadať ručne alebo priradiť zo
  zvoleného riadka CSV či hárka XLSX. Spoločná kontrola umožňuje prejsť na
  scenár a dotknutý prvok. Bežný náhľad obnoví údaje šablóny. Scenáre sa
  používajú iba v editore, takže tlač, dávky a exporty používajú bežné údaje.
- **Bezpečné zóny** ukladajú do šablóny okraje v mm a pomenované
  obdĺžniky, ktoré majú zostať voľné. Editor môže prichytávať k hranám,
  kontrola označí zasiahnutý prvok aj zónu a značky sa kreslia iba na plátne.
- **Obrys výseku** zobrazí kruh, ovál alebo zaoblený obdĺžnik a bezpečný
  odstup v mm. Kontrola označí prvky zasahujúce do okraja alebo mimo
  výseku. Tvar sa ukladá do projektu a vodiace čiary sa kreslia iba v editore.
- **Referenčný podklad** na plátne ukladá PNG alebo JPEG do projektu.
  Polohu, rozmery v mm a krytie nastavíte v editore. Tlačový náhľad
  a exporty používajú samotné tlačové prvky etikety.
- **Formát údajov** v textovom poli určuje desatinné miesta, zobrazenú
  jednotku a formát dátumu. Náhľad mapovania CSV/XLSX ukazuje vstup,
  výsledok na etikete a chyby so zdrojovým riadkom.
- **Sprievodca zmenou rozmerov** porovná pôvodnú etiketu a nový formát
  v rovnakej mierke. Umožňuje ukotviť prvky, skontroluje všetky jazyky
  a uloží upravený návrh ako novú šablónu.
- **Varianty rozloženia** uložia do jednej šablóny viac rozmerov etikety,
  polohy prvkov, rámy a voliteľný profil média. Texty, vstupy, preklady,
  štýly a pravidlá vychádzajú zo spoločnej šablóny. Variant vytvoríte zo
  sprievodcu zmenou rozmerov a upravíte v správe variantov. Výber pri
  plátne prepína náhľad a kontrolu scenárov. Ovládanie v rýchlej tlači
  a dávke z jednej šablóny určí rozloženie a predvyplní uložený profil.
  PDF a ZPL používajú rozmery pripraveného variantu. ZPL zohľadní aj DPI
  priradeného profilu Zebra. Dávka, ktorá vyberá
  viac šablón po riadkoch, sa riadi vlastnými pravidlami výberu šablóny a média.
- **Opakovane použiteľné bloky** ukladajú výber prvkov do lokálnej knižnice.
  Náhľad zobrazuje spoločné rozmery a vloženie vytvorí upraviteľnú kópiu
  s prekladmi, obrázkami a pravidlami zobrazenia.
- **Jazykové varianty textu** ukladajú preklady do šablóny. Jazyk možno
  vybrať v projekte a rýchlej tlači alebo ho namapovať zo stĺpca CSV/XLSX.
  Preklad používa pôvodný rám a nastavenie písma. Pri chýbajúcom preklade
  sa výstup zastaví, prípadne použije výslovne zvolený náhradný jazyk.
- **Obrázky podľa údajov** vyberú PNG, JPEG alebo SVG uložené priamo
  v šablóne podľa hodnoty poľa alebo premennej. Logo sa vycentruje
  v pevnom ráme so zachovaným pomerom strán. Pre prázdnu alebo neznámu
  hodnotu možno zastaviť výstup, vynechať obrázok alebo použiť predvolený.
- **Podmienené zobrazenie** umožňuje zobraziť prvok alebo skupinu, keď je
  vyplnené zvolené pole alebo premenná, prípadne keď sa hodnota rovná
  zadanému textu. Vrstvy označia skryté prvky. Rýchla tlač, každý riadok
  dávky, predtlačová kontrola a exporty vrátane ZPL používajú výsledok
  rovnakých pravidiel. Polohy ostatných prvkov sú pevné.
- **Ikony príkazov** dopĺňajú popisy v hornej lište editora, dávkach,
  knižnici šablón a správe aplikácie.
- **Formátovanie častí textu** umožňuje použiť tučné písmo a kurzívu v jednom
  poli. Hodnoty premenných preberajú štýl zástupného textu a všetky štýly sa
  spoločne zalamujú aj prispôsobujú pevnej ploche.
- **Pomenované textové štýly** otvoríte v ponuke **Šablóna → Textové štýly…**
  alebo v paneli vlastností výberu. Štýl určuje písmo, veľkosť, zarovnanie
  vľavo alebo na stred a voliteľné minimum písma pri prispôsobení poľu.
  Príkaz **Priradiť k výberu** ho použije na označené odomknuté textové
  polia. Zmena štýlu sa použije vo všetkých priradených poliach. Tučné
  písmo a kurzíva v častiach textu sa použijú spolu so štýlom.
  Ovládanie **Skontrolovať všetky scenáre** vyhodnotí aj rozpracované
  zmeny štýlov. Z výsledku môžete zmeny potvrdiť a prejsť na dotknuté pole.
  Štýly sa ukladajú v projekte alebo šablóne a fungujú offline. Pri
  odpojení štýlu, kopírovaní poľa a uložení do bloku sa použije jeho
  aktuálne formátovanie priamo v poli.
- **Podmienené textové štýly** nastavíte pri vybranom texte cez
  **Vlastnosti → Štýl podľa údajov…**. Vyberte základný štýl alebo vlastné
  formátovanie, pridajte podmienky pre pomenované vstupy, polia alebo premenné
  a nastavte ich poradie. Použije sa štýl prvého vyhovujúceho pravidla.
  Ak žiadne nevyhovuje, použije sa základné formátovanie.
  V scenári panel zobrazuje použitý štýl. Kontrola scenárov označí text,
  ktorý sa nezmestí do rámu, a umožní prejsť na jeho pole. Rovnaké pravidlá
  sa vyhodnocujú pri rýchlej tlači, dávkach a exportoch PDF a ZPL.
  Odstránením pomenovaného štýlu sa odstránia aj pravidlá, ktoré ho používajú.
  Pri kopírovaní poľa alebo uložení do bloku sa prenesie jeho základné
  formátovanie.
- **Uvoľnenie miesta po aktualizáciách** odstráni overené staršie spravované
  zostavy. Aktívna verzia a možnosť návratu zostávajú dostupné.
- **Prispôsobenie textu pevnému poľu** zalomí text a podľa potreby zmenší
  písmo po nastavené minimum. Rovnako funguje pri rýchlej tlači zo šablóny,
  dávkach a exportoch. Ak sa text stále nezmestí, kontrola zobrazí upozornenie.
- **Čiary a obdĺžniky** sa dajú vložiť a upravovať ako samostatné prvky.
  Obdĺžnik má voliteľný čierny obrys a priehľadnú, čiernu alebo bielu
  výplň. Kontrola rozlíši voľný okraj kódu od jeho prekrytia.
- **Presné rozmiestňovanie na plátne** zobrazuje vodiace čiary pri presúvaní
  prvku alebo skupiny, pravítka v mm alebo cm a vzdialenosti od okrajov.
  Prichytávanie sa dá vypnúť v ponuke Panely alebo dočasne klávesom Alt.
- **Stav tlačovej úlohy** sa dá na vyžiadanie načítať z frontu Windows.
- **Ručný výsledok tlače** eviduje použiteľné etikety z pôvodnej tlače aj
  dotlačí a zostávajúce množstvá po zdrojových riadkoch. Z uloženého obsahu
  pripraví návrh podľa zostatku a upozorní na dotlače bez potvrdenia.
- **Uzavretie dávky** uloží výsledok po zdrojových riadkoch, upozorní na
  nepotvrdené dotlače a pri zostatku vyžiada dôvod. Uzávierky možno
  zobraziť a exportovať do CSV aj po prečistení histórie tlače.
- **Prehľad dávok** spája pokusy o tlač, dotlače a uzávierky trvalým ID
  dávky. Potvrdené množstvá ostávajú dostupné aj po prečistení histórie.
- **Knižnica šablón** ponúka galériu s rozmermi v mm aj kompaktný zoznam.
  Náhľady viditeľných šablón načítava postupne. Hľadanie funguje bez
  diakritiky a obľúbené šablóny možno pripnúť. Karta **Nedávne** uvádza
  názov, priečinok a dátum úpravy projektu, ak je súbor dostupný.
- **Rýchle vyplnenie a tlač** zobrazuje povinné vstupy ako prvé, voliteľné
  v samostatnej sekcii. Náhľad, počet a tlačidlá zostávajú viditeľné
  aj pri dlhom formulári. Po kontrole údajov a zadaní množstva pripraví tlač
  s rozložením uloženej šablóny.
- **Dotlač prerušenej dávky** pripraví z histórie zvyšné strany jednej kópie
  alebo vybrané etikety v pôvodných pozíciách. Nový pokus odkazuje na zdroj.
  História uchová posledný známy stav aj čas zistenia, vrátane informácie,
  či aktuálna kontrola úlohu ešte našla.

- **Prenosná záloha a obnova** na karte **Správa aplikácie → Zálohy**
  prenesie šablóny s predvoľbami dávok, knižnicu zdieľaných katalógov, profily
  médií, potvrdené množstvá a uzávierky cez ZIP. Náhľad umožní vyriešiť
  konflikty pre jednotlivé dávky a priradiť tlačiarne. Pred obnovou vznikne
  lokálna záloha aktuálnych údajov.

- **Predvoľby dávky** ukladajú nastavenia CSV, hárok XLSX a mapovanie v projekte.
  Pri ďalšom importe vyhľadajú stĺpce podľa hlavičiek. Ukážka prvých piatich
  záznamov zobrazí zdroj stĺpca a jeho hodnoty aj pri mapovaní podľa pozície.

- **Kontrola vstupných dát dávky** zobrazí chyby a upozornenia s pôvodným
  riadkom CSV a stĺpcom. Z prehľadu sa dá prejsť na etiketu v náhľade.
  Duplicity sa kontrolujú vo voliteľnom stĺpci s jedinečnými hodnotami.

- **Porovnanie opakovaných dávok** spáruje pripravené riadky s ručne vybraným
  CSV alebo XLSX podľa identifikátora. Zobrazí pridané, odstránené a zmenené
  položky, pôvodné hodnoty a prechod na aktuálnu etiketu. Z pridaných
  a zmenených riadkov sa dá pripraviť výber na tlač s aktuálnymi množstvami.
  Každá predvoľba môže mať uloženú jednu referenčnú dávku. Dá sa zobraziť,
  použiť na porovnanie, nahradiť alebo odstrániť po potvrdení.

- **Čitateľnosť kódov pred tlačou** je v tlačovom náhľade pod **Detaily →
  Čitateľnosť kódov…**. Pre EAN-13, ITF-14, GS1-128, QR a Data Matrix
  kontroluje modul, voľné okraje, orez a skúšobné načítanie pri rozlíšení
  tlačiarne. Pozri [Kontrola čitateľnosti pred tlačou](BARCODE_READABILITY.md).

- **História tlače:** cez **Nástroje → Kontrola a údržba → História tlače** sa zobrazia
  odoslané, zrušené a neúspešné pokusy o tlač. Ak bolo v karte **Detaily**
  zapnuté uloženie obsahu úlohy, z histórie sa dá pripraviť opakovanie celku,
  vybraných strán alebo pôvodných záznamov dávky. Pred tlačou sa otvorí náhľad
  s uloženými nastaveniami a vyžiada sa nové predtlačové potvrdenie. Pozri
  [História tlače](PRINT_HISTORY.md).

- **Pracovný priestor editora:** Projekt, Vložiť, Šablóna, Dáta, Zobrazenie, Nástroje,
  Exportovať a Tlač sú na jednej lište. Pri menšej šírke alebo väčšom písme
  môžu niektoré príkazy zobraziť iba ikonu s popisom. V zozname Prvky ostáva
  zvislé posúvanie a pri dlhom názve ukáže bublina celý text. Pravý panel
  ukazuje obsah a základné formátovanie nad rozbalenou polohou a rozmermi.
  Pri väčšom písme sa dvojice polí zoradia pod seba. Sekcie otvoríte kliknutím,
  medzerníkom, Enterom alebo šípkou vpravo. Editor si ich stav zapamätá podľa
  typu prvku do ukončenia práce. Zarovnanie **Vľavo** alebo **Na stred**
  zvolíte priamo vo vlastnostiach a pri úprave textového štýlu. Mierka, varianty
  a scenáre sú pri plátne. Výber scenára sa zobrazí po uložení prvého scenára.
  Ak sa výber scenára nezmestí vedľa mierky, dostane vlastný riadok.
  Na karte Etiketa prepnete mm a cm priamo. Papier ponúka iba polia
  použiteľné pre zvolený formát. Šírku panelov upravíte ťahaním predelov
  alebo šípkami. Editor si zapamätá šírky aj viditeľnosť panelov.
  **Zobrazenie → Režim sústredenej práce** (F11) dočasne skryje oba panely
  aj spodnú tabuľku. Ďalším stlačením F11 rozloženie obnovíte.
- **Tlač a export:** náhľad prepína medzi celou stranou a detailom vybranej
  etikety. Súhrn zvýrazní výsledný počet etikiet a strán vrátane opakovaní.
  Kontrola ponúkne prechod na opraviteľný prvok alebo riadok dávky.
  Bezchybný export otvorí priamo uloženie súboru.
- **Dávky a šablóny:** v dávke sú samostatné kroky Zdroj, Mapovanie a Kontrola.
  Súbor CSV/XLSX môžete presunúť priamo na Zdroj. V mapovaní môžete hľadať
  stĺpce a skontrolovať ukážky hodnôt aj etiketu pri prvých piatich záznamoch.
  Kontrola filtruje chyby, upozornenia a výber. Zmena filtra zachováva
  pôvodné čísla riadkov, množstvá aj poradie pri tlači a exporte.
  Pri generovaných záznamoch alebo zhodnej predvoľbe s hlavičkou sa dá dávka
  pripraviť už zo Zdroja. Knižnica má karty Šablóny a Nedávne projekty.
  Vyplniť a tlačiť otvorí rýchlu tlač vybranej šablóny priamo z knižnice.
- **GS1 editor:** pomenované polia, rýchle voľby, vyhľadávanie, formáty a chyby
  pri poli, náhľad, zmena poradia a bezpečné zrušenie.
- **Ochrana ovládania kolieskom:** číselné polia a zatvorené rozbaľovacie ponuky
  vyžadujú kliknutie a zameranie; samotný hover alebo prechod klávesom Tab nemení
  hodnotu. Otvorené zoznamy a klávesnicový výber zostávajú dostupné. Tlačové
  tlačidlá a dlhé popisy sa prispôsobujú písmu a šírke; pri nedostatku miesta je
  obsah posúvateľný. Dôležité korekcie majú preložené vysvetlenia aj prístupné opisy.
- **EAN a Zebra:** väčší predvolený popis nových kódov, samostatný ITF-14 a
  EAN-14 / GS1-128 s `(01)`, voliteľná priama ZPL tlač s DPI a tmavosťou
  uloženými podľa média. Staršie veľkosti a bežná tlač Windows zostávajú zachované.
  Postup a rozsah overenia opisuje pribalený BARCODES_ZEBRA.md.
- **Prístupnejšie rozhranie:** zalamované hlavičky kariet, prístupné názvy a stav
  výberu, viditeľný klávesnicový výber a F6/Shift+F6 medzi oblasťami editora.
  Dlhé hlásenia sú dostupné klávesnicou; nastavenia a úprava textu majú posúvanie
  so samostatnými akciami. Chyby pridávajú ďalší postup a zachovávajú podrobnosti.
  Rozsah a obmedzenia overenia opisuje pribalený ACCESSIBILITY.md.
- **Riadené aktualizácie:** Nástroje → Kontrola a údržba → Správa aplikácie… → Aktualizácie, kontrola verejného vydania
  iba na vyžiadanie, správny balík podľa runtime, overenie súčtov a obsahu,
  samostatná príprava a spustenie až po potvrdení. Rozpracovaný dokument možno
  pred prechodom uložiť alebo prechod zrušiť. Nastavenia sa zálohujú; dostupný
  je potvrdený návrat na predchádzajúcu verziu a ručný import ZIPu bez internetu.
  Podrobnosti a obnova spustenia sú v UPDATES.md.
- **Rýchlejší tlačový náhľad:** aktuálny papier a orientácia sa načítajú len raz
  pri príprave nastavenia. Opakované náhľady používajú krátkodobé údaje ovládača
  a obmedzenú pamäť už vykreslených strán. Zmena nastavení, profilov, dokumentu
  alebo prepočítanie údajov zachovajú správnu väzbu na nový výstup.
  Obnoviť tlačiarne vyprázdni pamäť; pred odoslaním tlače sa údaje ovládača aj
  kontrola celého dokumentu overia znova. Časy a metodika sú v PREVIEW_PERFORMANCE.md.
- **Prvky a Kontrola:** trvalé karty pod nastaveniami etikety a papiera.
  Prvky sú zoradené od popredia po pozadie; výber sa synchronizuje s plátnom.
  Zoznam označuje skupiny a zámky a ponúka spoločné príkazy pre vrstvy,
  zamknutie a úpravu. Viacnásobný výber má samostatný panel spoločných akcií.
  F2 upraví vybraný odomknutý prvok zo zoznamu, F4 otvorí vlastnosti,
  F8 kontrolu; Ctrl+PageUp/PageDown prepína karty vo vybranom paneli.
- **Spoločná kontrola výstupu:** tlač aj jednotlivý, hárkový a dávkový export
  používajú rovnaký zoznam chýb a upozornení a súhrn záznamov, etikiet,
  strán, opakovaní celej úlohy a výsledných počtov. Filter nemení platnosť
  kontroly. Chyby nemožno potvrdiť; upozornenia vyžadujú výslovné zaškrtnutie.
  Nesúlad papiera ostáva upozornením. Pred odoslaním tlače sa kontrola opakuje;
  zmena nastavení alebo upozornení vyžiada nové potvrdenie. Papier sa automaticky
  neprispôsobuje; voliteľná kalibrácia média upraví mierku a posun.
  Problém dávky uvádza pôvodný riadok, prvú dotknutú stranu a zachováva väzbu
  na prvok. Späť na úpravy sa pri vybranej položke vráti na prvok alebo riadok.
  Dávkové okno priebežne ukazuje vybrané záznamy, etikety a chyby;
  prázdny výber alebo zahrnutý chybný riadok vypne obe výstupné tlačidlá.
- **Späť a Znova:** ikony a Ctrl+Z/Ctrl+Y, história obsahu, vlastností a rozmerov;
  súvislé ťahanie je jeden krok. V textovom poli zostáva skratka textovému editoru.
- **Obnova práce:** samostatné obnovovacie kópie, nastaviteľný interval 10–3600 s,
  ponuka obnovy po nečakanom ukončení. Uložený projekt sa neprepisuje.
- **Rozpracované koncepty:** chybný alebo prázdny kód, nedokončené premenné
  a nevyhovujúce rozloženie možno uložiť a znova otvoriť na opravu.
  Chyby naďalej blokujú tlač a export. Štruktúra a limity súboru, geometria
  a bezpečnosť vložených obrázkov sa kontrolujú aj pri ukladaní konceptu.
  Prepísanie čitateľného projektu uchová predchádzajúci obsah v `.ean.xml.bak`.
  Nečitateľný prepisovaný súbor nenahradí existujúcu zálohu.
- **Šablóny:** galéria s náhľadmi, vlastné šablóny, odstránenie a otvorenie ako nový
  projekt. Zoznam posledných 15 projektov upozorní na chýbajúci súbor.
- **Dávky:** CSV a XLSX, výber hárka a hlavičky, mapovanie textov, kódov a počtu
  etikiet; náhľad záznamu, označenie chýb a výber záznamov na tlač alebo export.
  Import, príprava záznamov a tlačového plánu, kontrola výstupu aj export
  bežia na pozadí. Okno priebehu uvádza aktuálny krok a dostupný počet položiek;
  tlačidlo Zrušiť aj zavretie okna požiadajú o bezpečné ukončenie operácie.
  Tabuľka výsledkov používa virtuálne riadky. Náhľad vybraného záznamu
  sa pripravuje samostatne a zastarané požiadavky sa zahadzujú.
- **Bezpečné zrušenie:** výsledok nahradí predchádzajúcu tabuľku alebo dávku
  až po úspešnom dokončení. Export sa zapisuje do dočasného súboru;
  pri chybe alebo zrušení sa cieľový súbor nenahradí. Zrušenie po dokončenom
  nahradení súboru sa nepovažuje za zrušený export.
- **Diagnostika:** karta **Správa aplikácie → Diagnostika** zobrazí posledné lokálne záznamy
  a umožní ich uložiť do textového súboru. Chyby dostanú identifikátor,
  typ výnimky, miesto zlyhania a identifikátor zostavy. Správy výnimiek,
  cesty k súborom, názvy tlačiarní ani obsah dokumentov sa do logu nezapisujú.
  Denník rotuje najviac do troch súborov po približne 1 MB.
- **Výber a rozloženie:** Ctrl/Shift, výberový obdĺžnik, spoločný presun,
  kopírovanie, odstránenie, skupiny, zamknutie, zarovnanie, rozostupy a vrstvy.
- **Samolepiace hárky:** riadky, stĺpce, štyri okraje, medzery a prvá voľná pozícia.
  Spoločné rozloženie strán používajú tlač, náhľad aj dávkové exporty.
- **Profily tlačiarní:** formát papiera, orientácia, korekcia X/Y v mm a samostatná
  mierka X/Y 80–120 %. Sprievodca vytvorí nekorigovanú skúšobnú stranu s tromi
  krížikmi; tlačí sa až po kontrole a stlačení Tlačiť. Z nameraných vzdialeností
  vypočíta a po potvrdení uloží korekciu len pre vybrané médium.
  Opakované meranie nahradí kalibráciu. Staré profily majú mierku 100 %.
  Jedna tlačiareň môže mať viac pomenovaných profilov pre rôzne médiá.
  Profil uchováva aj režim ignorovania tlačiteľnej oblasti ovládača.
- **Nesúlad papiera:** menší formát hlásený ovládačom je upozornenie;
  používateľ môže potvrdiť pokračovanie bez automatického prispôsobenia. Náhľad je nezávislý
  od orezania ovládača a zobrazí celý dokument. Rozmery dokumentu a údaj
  ovládača sa zobrazujú samostatne. V karte Médium možno použiť
  rozmery dokumentu ako vlastné médium alebo ignorovať dodatočné orezanie
  podľa ovládača. Fyzické limity zariadenia a orezanie samotného ovládača
  nemožno týmto režimom odstrániť.
- **Diagnostika tlače:** samostatný výpis uvádza nastavené médium, tlačiteľnú
  oblasť, hardvérové okraje, korekcie a runtime. Skutočne vložené médium je
  výslovne neoverené. Výpis možno uložiť; neobsahuje názvy tlačiarní/profilov,
  obsah etikiet ani cesty. Odoslanie do Windows sa nepovažuje za potvrdený výtlačok.
- **Kontrola etikety:** chyby a upozornenia, výber dotknutého prvku kliknutím,
  presahy, text, údaje kódov, voľný priestor kódov a rozlíšenie obrázkov.
  Kontrolné rámčeky sa neexportujú.
- **Prevod ZPL/PRN:** cez **Otvoriť** vyberte súbor a DPI pôvodnej tlačiarne.
  Náhľad zdroja a projektu sa zobrazí v rovnakej mierke. Podporovaný text,
  čiarové kódy, rámčeky a vložená grafika sa prevedú na samostatné prvky.
  Výsledok možno otvoriť v editore, uložiť ako nový projekt alebo pridať
  do knižnice šablón. Porovnanie označuje približné písmo a použité
  náhradné rozmery. Prevod jednej etikety prebieha offline.
- **Import PDF:** vyberte stranu a výrez v náhľade alebo v milimetroch.
  PDF sa vykreslí offline v orientácii strany. Vybraný výrez sa uloží
  ako zamknutá tlačiteľná grafika a určuje rozmery etikety. Grafiku s
  novými editovateľnými prvkami môžete uložiť do projektu alebo šablóny.
- **Obrázky:** PNG, JPEG a podporovaná vektorová podmnožina SVG, uloženie priamo
  v projekte, rotácia, presun, veľkosť, pomer strán a percentuálny výrez.
  Obrázok zo schránky vložíte aj cez Ctrl+V na plátne. Dvojklik otvorí
  úpravu výrezu s úchytmi a posunom v pevnom ráme. Výrez môžete obnoviť
  na celý pôvodný obrázok. Náhrada obrázka zachová polohu, rozmery a
  natočenie rámu. Náhľad, tlač a exporty používajú uložený výrez.
- **Premenné:** číslovanie, prefix/suffix, nulovanie, pevný text a dátum,
  posuny dní/mesiacov. Zápis `{serial}` funguje v textoch a kódoch.
  Jedna úloha vyhodnotí údaje pri príprave a uchová ich pre náhľad aj výstup.
  Zmena tlačiarne, orientácie, počtu kópií alebo priblíženia ich neprepočíta.
  Tlačové okno ukazuje čas prípravy a hodnoty premenných; pri jednej etikete
  ich aktualizuje tlačidlo **Prepočítať údaje**, pri dávke **Pripraviť dávku**.
  Dátum v editore sa po zmene dňa obnoví do 30 sekúnd bez označenia projektu
  za zmenený. Pevné dátumy zostávajú pevné. Projekt uchová definície premenných,
  nie posledné vypočítané hodnoty.
- **QR a Data Matrix:** viac samostatných kódov, vektorová geometria, tiché zóny,
  editovanie dvojklikom a všetky existujúce výstupy. Katalóg dopĺňa Aztec,
  PDF417, GS1 QR a GS1 Data Matrix; pozri [BARCODE_CATALOG](BARCODE_CATALOG.md).

## Ovládanie

Nové funkcie sú v ponuke **Nástroje** na hornej lište. História má dve samostatné
ikony. Dávku pripravte po nastavení mapovania; zmena mapovania vymaže pripravené
výsledky, aby sa omylom nevytlačili staré údaje. Chybné označené riadky blokujú
výstup; možno ich opraviť v zdroji alebo vedome zrušiť ich zahrnutie.

Počet etikiet určuje položky a strany výstupu. Počet kópií v okne tlače opakuje
celú tlačovú úlohu. Priblíženie náhľadu ani kalibračný posun nemenia mierku;
meniť ju môžu iba výslovne nastavené kalibračné faktory média.
Korekcia profilu sa aplikuje na tlač a jej náhľad, nie na exportované súbory.
Mapovanie stĺpcov, hlavička, oddeľovač a voľby dávky sa pri príprave dávky
uložia do projektu. Samotný CSV/XLSX zdroj znova vyberte pri ďalšom otvorení
dávkového okna; jeho údaje sa automaticky neukladajú do projektu.

Viacstranový SVG export vytvorí ZIP so samostatnými transparentnými SVG stranami.
PDF aj DOCX obsahujú všetky strany. Dávkový ZPL obsahuje samostatnú grafickú úlohu
pre každú stranu. Jednotlivý pôvodný ZPL export si zachováva projektové metadáta.

## Formáty a obmedzenia testovacej verzie

- CSV: UTF-8 alebo Windows-1250, bodkočiarka, čiarka alebo tabulátor; podporované
  úvodzovky, diakritika, viacriadkové polia a úvodné nuly.
- XLSX: uložené hodnoty, zdieľané texty, číselné formáty s nulami a dátumy.
  Vzorce sa nepočítajú; chýbajúci uložený výsledok je chyba. Číselné dátumy sa
  normalizujú na `yyyy-MM-dd`; časová časť sa nepreberá. Starý formát XLS nie je podporovaný.
- Najviac 10 000 záznamov/etikiet, 256 stĺpcov, 50 textov a 20 symbolových prvkov
  vrátane obrázkov a dodatočných kódov. Veľké dávky môžu vytvárať veľké exporty.
- Obrázok: do 8 MB a 16 miliónov pixelov. SVG je lokálna vektorová podmnožina:
  cesty, jednoduché tvary, skupiny, transformácie, farby a základný text.
  Externé zdroje, skripty, DTD, filtre, masky a nepodporované konštrukcie sa odmietnu.
  Zložité logo pred importom preveďte na jednoduché vektorové cesty alebo PNG.
- História je obmedzená na 100 stavov / približne 128 MB; veľké obrázky môžu
  znížiť počet uchovaných krokov. História samotná sa neukladá do projektu.
- Obnovovacie kópie, šablóny, profily tlačiarní a nedávne projekty sa ukladajú
  lokálne vedľa súboru nastavení do priečinka s príponou `.workspace`.
- Staršie verzie programu nepoznajú nové typy objektov. Nové projekty upravujte
  v aktuálnom Pre-release; pred otvorením v staršej verzii si ponechajte zálohu.

## Overenie

Regresné testy spustíte cez `scripts/test.cmd`; postup je v `docs/TESTING.md`.
Fyzická tlač, reálne prepínanie monitorov s rozdielnym DPI a správanie všetkých
ovládačov tlačiarní vyžadujú kontrolu na cieľovom počítači.

### Krátka manuálna kontrola

1. Otvorte starý projekt, pridajte PNG a QR; presuňte, otočte a vráťte zmenu
   cez Ctrl+Z. Uložte a znovu otvorte projekt.
2. Zapnite obnovu na 10 sekúnd, zmeňte návrh a počkajte na uloženie kópie.
   Iba na skúšobnom dokumente ukončite proces nečakane; po spustení overte obnovu.
3. Vytvorte skúšobný projekt dávky, importujte vlastný skúšobný CSV a pripravte dávku.
   Skontrolujte názvy, kódy, počty a strany. Chybný kód musí blokovať výstup
   označeného riadka.
4. Vyberte Microsoft Print to PDF; overte A4/A5, orientáciu a prvú voľnú
   pozíciu hárka. PDF tlačte v 100 % mierke. Pri fyzickej tlačiarni odmerajte
   skúšobnú stranu sprievodcu, zadajte namerané vzdialenosti a polohu krížika,
   potvrďte meranie a uložte profil. Overte ďalším skúšobným výtlačkom.
5. Prejdite obe témy, štyri jazyky a 100/125/150/200 % DPI na cieľovom monitore.
   V editore aj nových oknách skontrolujte klávesnicu, čitateľnosť a dostupnosť
   dolných tlačidiel cez posúvanie. Otvorte DOCX v cieľovej verzii Wordu.

## Priama úprava textu

Dvojklik upravuje text na plátne, zmeny sa zobrazujú počas písania. Enter potvrdí, Shift+Enter vloží riadok a Esc obnoví pôvodný stav. Nové texty používajú šírku podľa obsahu; staré ručné rozmery sú zachované. Tlač má karty Médium, Kalibrácia, Zebra a Detaily. Podrobnosti: [EDITOR_REFINEMENT](EDITOR_REFINEMENT.md).
