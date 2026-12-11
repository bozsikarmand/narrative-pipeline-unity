[English](0004-render-check-with-real-ui.md) · **Magyar**

# 0004. Megjelenítési ellenőrzés a valódi UI-prefabbal, minden szövegméretben

- **Állapot:** Elfogadva
- **Döntés ideje:** 2026-12-03 (`22efb72`, 4. lépés)
- **Rögzítve:** 2026-12-05

**Röviden:** Minden szöveg a valódi párbeszédablakban kerül lemérésre, minden nyelven, minden olyan szövegméretben, amelyet a játékos választhat.

## Háttér

Egy fordítás lehet helyes, és mégis elronthatja a játékot: kilóg a párbeszédablakból, olyan betűt használ, amely
hiányzik a betűtípusból (a magyar *ő* és *ű* a szokásos gyanúsítottak), vagy az alapértelmezett szövegméretben elfér,
de az akadálymentességi beállítások által kínált nagyobb méretekben nem. Ezek a problémák a betűtípustól, az ablak
elrendezésétől és a szövegmérettől függenek, nem csak a szövegtől.

## Megfontolt lehetőségek

| Lehetőség | Mellette | Ellene |
|---|---|---|
| Csak karakterkorlátok (`#maxlen:`) | Egyszerű; Unityn kívül is működik. | A karakterszám nem szélesség: a *W* és az *i* eltér, a tördelés a szóhosszaktól függ, és egy korlát semmit nem mond a hiányzó glifákról vagy a nagyobb szövegméretekről. |
| Pszeudolokalizáció | Korán, a fordítás előtt megmutatja az elrendezési problémákat. | Csak akkor talál problémát, ha valaki megnézi; nem teszteli a valódi fordítást. |
| Képernyőképek átnézése ember által | Mindent lát. | Lassú, könnyű kihagyni, és lehetetlen minden pushnál minden sorra, minden méretben megismételni. |
| **A valódi szöveg lemérése a valódi UI-jal** | Ugyanaz a betűtípus, tartalék betűtípus-lánc, ablak és méretek, mint a játékban; CI-ban fut. | Unity kell hozzá, és a TextMeshPro-hoz kötött. |

## Döntés

A `RenderCheck` példányosítja a valódi párbeszédablak-prefabot, és minden szöveget minden nyelven, minden, a játékos
által választható szövegméretben (1×, 1,25×, 1,5×) lemér a TextMeshPro `GetPreferredValues` metódusával az ablak
magasságához képest. Ellenőrzi a hiányzó glifákat is (`HasCharacters`, a tartalék lánccal együtt), valamint az üres
szöveget. A `{variables}` helyőrzőket szándékosan széles mintaértékkel méri.

A karakterkorlátok is megmaradnak a választásokhoz és más olyan helyekhez, ahol a rövid szöveg tervezési, nem
elrendezési szabály (`#maxlen:`, a `TranslationChecks` ellenőrzi).

## Következmények

- Az ellenőrzés EditMode-ban és batch módban, grafikus eszköz nélkül fut, így a szokásos tesztfuttatás része, és nem
  kell hozzá külön CI-job vagy licenchely.
- A prefab ugyanabból a kódból generálódik, mint a futásidejű UI (`DefaultDialogueUI`), így egy elrendezésváltozás a
  következő futáskor lemérésre kerül, és nem térhet el attól, amit a játékosok látnak.
- A dinamikus TMP-betűtípussal való mérés mellékhatásként glifákat ad a betűtípus-assethez, ami elrejti a hiányzó
  glifákat, és megváltoztat egy commitolt fájlt. A `DynamicFontGuard` megakadályozza, hogy a betűtípus az ellenőrzés
  alatt glifákat adjon hozzá, utána pedig kiüríti az eldobható dinamikus betűtípusokat.
- Valódi problémákat talált: a választásgomb 1,5×-es méretben nem fért el (magasságát 76-ról 96 px-re növelték), és a
  történet írása közben több hosszú sor kilógott 1,5×-es méretben, ezeket lerövidítették vagy kettébontották.
- Nem ítéli meg a kontrasztot, a furcsán ható sortöréseket vagy a szokatlanul hosszú értékű változókat; ezekhez
  `#maxlen:` vagy a végigjátszási képernyőképeket átnéző ember kell.
