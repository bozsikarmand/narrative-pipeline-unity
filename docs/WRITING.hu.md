[English](WRITING.md) · **Magyar**

# A demótörténet megírása és fordítása

A lépések egy üres `.ink` fájltól egy olyan történetig, amely minden nyelven játszható. Minden lépésnek van
menüpontja a *Tools → Narrative Pipeline* alatt, és batch módú belépési pontja a CI számára.

## 1. Írás

A történet az `Assets/Demo/Story/story.ink` fájlba kerül. Egy `.ink` fájl a fő fájl; a többi `INCLUDE`-dal vehető fel.

```ink
-> harbour

== harbour ==
The fog has not lifted for three days. #speaker:narrator
You're late. #speaker:harbour_master #screenshot
* [Apologise]
    -> apology
* [Say nothing #maxlen:40]
    -> silence
```

- **Beszélő:** `#speaker:<id>`, kisbetűvel, aláhúzásjelekkel. Az azonosítóból UI-szöveg lesz (`speaker.harbour_master`,
  amely „Harbour master” formában jelenik meg, amíg le nem fordítják). A `narrator` beszélőnek nincs névtáblája.
- **Befejezések:** a történetnek el kell jutnia a `-> END`-ig, a befejezést pedig az utolsó során egy `#ending:<name>`
  címke nevezi meg. A demóhoz legalább kettő kell.
- **Képernyőképek:** egy soron a `#screenshot` címke hatására a sorról minden nyelven kép kerül az `artifacts/screenshots/` mappába.
- **Hosszkorlát:** `#maxlen:<n>` egy soron vagy egy választás szögletes zárójelén belül, ha a fordításnak rövidnek kell maradnia.
- A címkéző (tagger) írási konvencióit a csomag README-je írja le (*Line keys*): soronként egy szöveg, az átirányítás (divert) külön sorban.

**Több történet.** Az `Assets/Demo/Story/` minden fő `.ink` fájlja önálló történet. Kettő vagy több esetén a demó
történetmenüvel indul, a záróképernyő pedig a *Play again* mellett a *Choose another story* lehetőséget is felkínálja.

- **Cím:** globális címke a tartalom első sora fölött, `# title: The Sunday Caller`. Ez a történet neve a menüben, és
  UI-szöveg lesz belőle (`story.title.<file name>`), így a UI többi részével együtt fordítják. Cím nélkül a történet a
  fájlnevével szerepel a listában.
- **A knot-nevek az egész projektben egyediek:** a sorkulcsok a knot-nevekből (jelenetnevekből) származnak, ezért két
  történetben nem lehet azonos nevű knot. A történetgenerátor `--knot-prefix ferry` kapcsolója egy generált történet
  minden knotjának ugyanazt az előtagot adja (`ferry_boarding`).

## 2. Kulcsok

Az *Add Missing Ink Line Keys* minden olyan sorra és választásra, amelynek még nincs, egy `#id:<knot>_<nnn>` címkét ír.
A kulcsok soha nem számozódnak újra: egy sor átírásakor a kulcsa megmarad, így a fordítása is, átnézésre megjelölve.

## 3. Fordítás és bekötés

- A *Compile Ink Stories* az `.ink` mellé megírja a `story.json` fájlt. Az editorban az Ink-csomag ezt mentéskor is
  elvégzi, batch módban viszont a menüpontra van szükség.
- A *Tools → Narrative Pipeline Demo → Rebuild Demo Assets* a Boot jelenetet minden lefordított történetre
  ráirányítja, elsőként a `story.json`-ra.

## 4. Exportálás fordításra

Az *Export Strings* történetenként egy és a UI-hoz egy katalógust ír, és beolvasztja őket a `.po` fájlokba:

| Katalógus | Sablon | Fordítás | Tartalom |
|---|---|---|---|
| Történet (fő `.ink` fájlonként egy) | `localization/<story>/<story>.pot` | `localization/<story>/<lang>.po` | a történet minden sora és választása, az `INCLUDE`-dal felvett fájlokkal együtt |
| UI | `localization/ui/ui.pot` | `localization/ui/<lang>.po` | beállítások menü, történetmenü és címek, záróképernyő, beszélőnevek |

Új nyelv: `-executeMethod NarrativePipeline.Editor.LocalizationCommands.AddLanguageFromCommandLine -lang <code>`.
Ez létrehozza a nyelvi beállítást (locale), a hozzá tartozó String Table-öket és minden katalógushoz egy üres `.po` fájlt.

Minden történet fordítása, átnézése és diffelése a saját fájljában történik; mindegyik ugyanazt az egy `Dialogue`
String Table-gyűjteményt tölti fel, így a játék nem változik. A `-singleCatalog` kapcsoló ehelyett minden történetet a
`localization/dialogue.pot` fájlba tesz.

## 5. Fordítás

Minden `<lang>.po` fájl Poeditben (vagy bármely PO-szerkesztőben) nyitható meg. A kontextusoszlop a sorkulcsot
tartalmazza. A fordítói megjegyzések mutatják a beszélőt, a jelenetet, az előző sort, azt, hogy a szöveg választás-e,
valamint az esetleges hosszkorlátot. A *fuzzy* (átnézendő) jelölésű bejegyzések nem kerülnek importálásra, amíg a
fordító el nem távolítja a jelölést.

## 6. Importálás és ellenőrzés

1. Az *Import Translations into String Tables* a `.po` fájlokból feltölti a `Dialogue` és a `UI` gyűjteményt.
   A történetből kikerült kulcsok minden táblából törlődnek.
2. A *Run Localization Checks* ellenőrzi a kulcsokat, a fájlok frissességét, a helyőrzőket és címkéket, a
   hosszkorlátokat, valamint azt, hogy minden szöveg minden nyelven, minden szövegméretben elfér-e a párbeszédablakban.
3. A *Run Playthrough Checks* minden ágat lejátszik. Jelzi a zsákutcákat, a kiút nélküli hurkokat és az elérhetetlen
   sorokat, majd megírja az `artifacts/playthrough.md` fájlt és a képernyőképeket.
4. A CI-ban a tesztek ugyanezt végzik, a `BootScenePlaythroughTests` pedig csak billentyűzettel lejátssza a Boot jelenet
   minden befejezését, majd a beállítások menüben nyelvet vált, és minden befejezést újra lejátszik, ellenőrizve, hogy
   a képernyőn minden sor a magyar változat.
