[English](0003-po-as-translation-source-of-truth.md) · **Magyar**

# 0003. A PO-fájlok mint a fordítás hiteles forrása

- **Állapot:** Elfogadva
- **Döntés ideje:** 2026-12-03 (`11ba559`, 3. lépés)
- **Rögzítve:** 2026-12-05

**Röviden:** A fordítók `.po` fájlokban dolgoznak; a Unity String Table-öket ezekből generálja a pipeline, és kézzel soha nem szerkesztik őket.

## Háttér

A Unity Localization String Table assetekben tárolja a fordításokat. A játék ezekből olvas, de a fordítók számára
rossz munkaterületek: szerkesztésükhöz Unity kell, az assetek szerializált YAML-fájlok, amelyek rosszul diffelhetők és
merge-elhetők, és nem ismerik azt a fogalmat, hogy „a forrás megváltozott, ezt a fordítást át kell nézni”.

A fordítónak szabványos eszköz kell, kontextus minden sorhoz, és egyértelmű jelzés azokról a sorokról, amelyek a
fordítás óta megváltoztak. A csapatnak a fordítás átnézhető szöveges formátumban kell a gitben.

## Megfontolt lehetőségek

| Lehetőség | Mellette | Ellene |
|---|---|---|
| String Table-ök szerkesztése Unityben | Nincs extra lépés. | A fordítóknak Unity kell; rossz diffek; nincs átnézési állapot; ütközések a közös assetekben. |
| CSV vagy Google Sheets (a Localization csomag bővítménye) | Mindenki ismeri. | Nincsenek szabványos mezők a kontextusra vagy az átnézési állapotra; online szolgáltatás; idézőjelezési és sortörési buktatók. |
| XLIFF mint elsődleges formátum | Iparági szabvány; a CAT-eszközök támogatják; a Localization csomag importálni tudja. | Bőbeszédű XML; egyetlen fordító számára nehézkesebb; az átnézési állapot kezelése eszközönként eltér. |
| **PO (gettext)** | Egyszerű szöveg, jól diffelhető; ingyenes szerkesztők (Poedit) és a legtöbb CAT-eszköz olvassa; `msgctxt` a kulcsnak, fordítói megjegyzések a kontextusnak, *fuzzy* jelölés az előző `msgid`-vel a megváltozott sorokhoz; a `msgmerge` működése jól ismert. | A Unity nem támogatja a PO-t: olvasót, írót és merge-et kell írni hozzá. |

## Döntés

A `localization/` mappa `.po` fájljai a fordítások hiteles forrásai. A String Table-ök ezekből generálódnak, és
kézzel soha nem szerkesztik őket.

- Az **Export** a kulcsokkal ellátott `.ink` fájlokból megírja a `dialogue.pot` (történet) és az `ui/ui.pot` (menü,
  záróképernyő, beszélőnevek) fájlt, és a `msgmerge`-hez hasonlóan minden `<lang>.po` fájlba beolvasztja őket: a
  megváltozott forrássor *fuzzy* lesz, és megtartja az előző `msgid`-t; a törölt kulcs elavulttá válik (`#~`).
- Minden bejegyzés `msgctxt`-ként hordozza a kulcsot, fordítói megjegyzésekként pedig a beszélőt, a jelenetet, az
  előző sort, azt, hogy választásról van-e szó, valamint a hosszkorlátot.
- Az **Import** feltölti a String Table-öket: a forrásnyelvet az `.ink`-ből, a többit a `.po` fájlokból. Az üres és a
  *fuzzy* bejegyzések kimaradnak, így át nem nézett fordítás soha nem jut el a játékosokhoz. A történetből kikerült
  kulcsok minden táblából törlődnek.
- Az XLIFF 1.2 export másodlagos formátumként megmarad azoknak az eszközöknek, amelyek ezt részesítik előnyben.

## Következmények

- A csomag saját PO-megvalósítást tartalmaz (`PoDocument`, `PoCatalog`), külső függőség nélkül, oda-vissza tesztekkel
  lefedve (escape-szekvenciák, többsoros szövegek, jelölők, előző `msgid`, elavult bejegyzések).
- Az `Export -check` elbuktatja a CI-t, ha a `.pot` vagy `.po` fájlok régebbiek a történetnél, így a gitben lévő
  fájlok mindig megfelelnek a forgatókönyvnek. Egy kézzel szerkesztett PO-fájlnak egy exportfuttatásra lehet szüksége a
  formázása normalizálásához.
- A fordításellenőrzés (`tools/translation-qa`) ugyanazokat a `.po` fájlokat és kontextus-megjegyzéseket olvassa, Unity nélkül.
- Egy kihagyott *fuzzy* bejegyzés helyett a játékban a forrásszöveg jelenik meg. Ez teszteléskor látható, és éppen ez
  a cél: a fordítónak el kell távolítania a jelölést.
- A String Table assetek továbbra is commitolva vannak, mert a lejátszó build ezeket olvassa; ezek buildtermékek,
  amelyek történetesen az `Assets/` mappában vannak.

## Frissítés (2026-12-08): történetenként egy katalógus

A demó második történetével egyetlen `dialogue.pot` egy átnézett fordítást és egy át nem nézett vázlatot kevert. Az
Export most történetenként egy katalógust ír (`localization/<story>/<story>.pot` és a hozzá tartozó `<lang>.po`
fájlok); az Import továbbra is mindegyikből ugyanazt az egy `Dialogue` String Table-gyűjteményt tölti fel, így a
futásidejű rész nem változik. Minden történet önállóan fordítható, nézhető át, és vehető fel a QA-referenciakészletbe
vagy hagyható ki belőle. A `-singleCatalog` kapcsoló megtartja a régi elrendezést.
