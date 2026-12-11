[English](DESIGN.md) · **Magyar**

# Tervezési áttekintés

A pipeline magas szintű terve: a probléma, a célok, az architektúra és az egészet összetartó szabályok.
Az egyes döntések a mérlegelt alternatívákkal együtt az [adr/](adr/README.hu.md) mappában vannak.
A megvalósítás lépésenkénti sorrendjét a [PLAN.md](PLAN.hu.md) tartalmazza.

## Probléma

Egy szövegközpontú narratív játékban a forgatókönyv maga a tartalom. A gyártás késői szakaszáig változik, a fordítás
még változás közben folyik, és egyetlen sor, amely kilóg a dobozából vagy a fordításban elveszít egy változót, az adott
nyelven minden játékos számára elrontja a játékot. Jellemző hibák:

- Az író átszerkeszt egy sort, és a fordítása csendben eltűnik, vagy ami még rosszabb, a régi jelentéshez kötve marad.
- A fordító kontextus nélkül, táblázatból dolgozik: nem tudja, ki beszél, kihez, melyik jelenetben, milyen hosszkorláttal.
- A lefordított sor hosszabb a forrásnál, és kilóg a párbeszédablakból, de csak nagyobb szövegméretnél.
- Egy ágat a kiadás előtt soha senki nem játszik végig, így a zsákutcáját vagy hiányzó kulcsát a játékosok találják meg.

A projekt egy rövid, játszható demótörténet köré építi fel azt a szövegfeldolgozó pipeline-t, amely ezeket megelőzi.

## Célok

1. **Az írók egyszerű szöveget írnak.** A történet egy Ink-fájl; a pipeline maga teszi hozzá, amire szüksége van
   (sorkulcsok), anélkül hogy az írónak azonosítókat kellene kezelnie.
2. **A fordítások túlélik a szerkesztést.** Minden sornak stabil kulcsa van. Egy forrássor módosítása megtartja a
   fordítását, és átnézésre jelöli; egy sor törlése visszavonja a fordítását.
3. **A fordítók szabványos eszközöket és teljes kontextust kapnak.** A PO-fájlok Poeditben nyílnak meg; minden
   bejegyzés tartalmazza a beszélőt, a jelenetet, az előző sort, a választás jelzőt és a hosszkorlátot.
4. **A hibákat gépek találják meg, még a játékosok előtt.** A kulcsokat, a helyőrzőket, a rich-text tageket, a
   hosszkorlátokat, a megjelenítést minden szövegméretben és minden nyelven, valamint a történet minden ágát
   automatikusan ellenőrzi a rendszer, helyben és a CI-ban.
5. **Alapértelmezetten akadálymentes olvasás.** Szövegsebesség, szövegméret, nagy kontraszt, valamint teljes egészében
   billentyűzettel vagy kontrollerrel játszható játék; az ellenőrzések ugyanazokon a méreteken mérik a szöveget,
   amelyeket a játékos választhat.
6. **Minden lépés parancssorból fut.** Egyik lépéshez sem kell, hogy valaki végigkattintson az editoron.

## Nem célok

- Párbeszédszerkesztő vagy csomópontgráf. Ezt az Ink és a szerkesztője (Inky) már jól megoldja.
- Szinkron-, hang- vagy szájszinkron-pipeline.
- Gépi fordítás. Az MI-eszköz csak jelzi a hibákat; fordítást soha nem ír.
- Felhőszolgáltatások. Minden, az opcionális nyelvi modellt is beleértve, futtatható offline.
- Grafika és zene a betűtípuson túl; a demó azért létezik, hogy a pipeline-t megmozgassa.

## Korlátok

- **Unity 6 (6000.6), Built-in render pipeline**, a Unity Localization csomaggal; a WebGL-nek működnie kell, mert a
  demót böngészőben kell tudni játszani.
- **Az Ink nincs a Unity registryben**, ezért a csomag egy git-URL-től függ.
- **Egyetlen Unity Personal licenc a CI-ban**, ingyenes runnereken (GitHub Actions és GitLab CI). A jobok nem
  igényelhetnek egyszerre második licencaktiválást.
- **Kis csapat, kis költségvetés**: nincsenek fizetős eszközök, és a fordításellenőrzésnek laptopon (helyi Ollama) vagy
  ingyenes, hosztolt modellel is futnia kell.

## Architektúra

```mermaid
flowchart TB
    subgraph Package["UPM package: dev.armands.narrative-pipeline"]
        subgraph Runtime["Runtime (player builds)"]
            session["DialogueSession<br/>engine-independent Ink stepping, keys, speaker"]
            runner["DialogueRunner / DialoguePresenter<br/>UI, input, text reveal, settings"]
            localizer["StringTableLineLocalizer<br/>key → translated text, fallback to source"]
            explorer["StoryExplorer<br/>visits every branch"]
            render["RenderCheck<br/>TMP measurement"]
        end
        subgraph Editor["Editor (batch mode, CI)"]
            tagger["InkLineTagger<br/>writes #id: keys"]
            po["PoDocument / PoCatalog<br/>export, merge, import"]
            checks["LocalizationChecks / PlaythroughChecks"]
        end
    end
    subgraph Tools["tools/translation-qa (Python, no Unity)"]
        qa["rule checks + optional LLM checks, eval"]
    end
    tagger --> po
    po --> checks
    checks --> render
    checks --> explorer
    explorer --> session
    runner --> session
    runner --> localizer
    po -. ".po files" .-> qa
```

Három rész, mindegyik önállóan is használható:

| Rész | Hol fut | Mitől függ |
|---|---|---|
| **Runtime** | player buildek, PlayMode-tesztek | Ink runtime, Unity Localization, TextMeshPro, Input System |
| **Editor** | Unity editor és batch mód | Runtime, Ink-fordító |
| **translation-qa** | bármely gép Pythonnal | csak a standard könyvtár; egy OpenAI-kompatibilis modell opcionális |

Tervezési szabályok a csomagon belül:

- **A történetlogika nem tud a Unityről.** A `DialogueSession` és a `StoryExplorer` kizárólag az Ink runtime-ra épül,
  így ugyanaz a bejárás fut az editorellenőrzésekben, a PlayMode-tesztekben és a playerben.
- **Egyetlen UI-forrás.** A `DefaultDialogueUI` kódból építi fel a párbeszéd-UI-t; a demó prefabjai ebből készülnek,
  és a megjelenítési ellenőrzés ugyanezt a prefabot méri. Így egy elrendezésváltozás után sem mérhet az ellenőrzés
  elavult másolatot.
- **A futó játék csökkentett módban működik, az ellenőrzések elbuknak.** Futásidőben a hiányzó fordítás a forrásszövegre esik vissza, és
  eseményt vált ki, így a játékos soha nem lát üres sort. Az ellenőrzésekben ugyanez a helyzet hiba.

## Adatok és hiteles források

Minden adatnak pontosan egy helye van, ahol emberek szerkesztik. Minden más generált, és a CI ellenőrzi, hogy
naprakész-e.

| Adat | Hol szerkesztik | Mi generálódik belőle | Frissességi ellenőrzés |
|---|---|---|---|
| Forrásszöveg, szerkezet, beszélők, korlátok | `Assets/Demo/Story/story.ink` (író) | `story.json` (fordító) | `InkStoryCompiler -check` |
| Sorkulcsok | egyszer beírva a `story.ink`-be (tagger) | — | `InkLineTagger -check` |
| Fordítási sablonok | — | `localization/<story>/<story>.pot`, `ui/ui.pot` (export) | `Export -check` |
| Fordítások | `localization/<lang>.po` (fordító) | String Table-ök (import) | `LocalizationChecks` |
| UI-szövegek (menü, beszélők neve) | `localization/ui/<lang>.po` | String Table-ök (import) | `LocalizationChecks` |
| QA-szabályok (regiszter, glosszárium) | `localization/qa/<lang>.toml` | — | `translation-qa check` |

String Table-t senki nem szerkeszt kézzel: az import felülírja. Lásd: [ADR 0003](adr/0003-po-as-translation-source-of-truth.hu.md).

## Minőségi kapuk

Minden ellenőrzés a lehető legközelebb fut ahhoz a ponthoz, ahol a hiba keletkezik, és mindegyik lefut a CI-ban minden
push után.

| Ellenőrzés | Mit fog meg | Hol fut |
|---|---|---|
| Tagger `-check` | kulcs nélküli sorok, fájlok közötti kulcsismétlődés | `LocalizationChecks` (EditMode-teszt) |
| Fordító `-check` | a `story.ink`-nél régebbi `story.json` | `LocalizationChecks` |
| Export `-check` | forrásváltozás után újra nem generált `.pot`/`.po` | `LocalizationChecks` |
| `TranslationChecks` | hiányzó vagy fölösleges `{variables}` és rich-text tagek, hibás tag-egymásba ágyazás, `#maxlen:`-túllépés, fordítatlan és fuzzy bejegyzések száma | `LocalizationChecks` |
| `RenderCheck` | kilógás 1×, 1,25× és 1,5× szövegméretnél, hiányzó glifák, üres szöveg, minden nyelven | `LocalizationChecks`, `PlaythroughChecks` |
| `StoryExplorer` | zsákutcák, kijárat nélküli hurkok, elérhetetlen sorok, Ink-futásidejű hibák, kulcs nélküli sorok bármely ágon | `PlaythroughChecks` (EditMode-teszt) |
| A Boot jelenet végigjátszása | minden történet minden befejezése játszható csak billentyűzettel, a történetmenün keresztül; nyelvváltás a menüből | PlayMode-teszt |
| `translation-qa` szabályok | glosszárium- és névkonzisztencia (magyar toldalékokkal), számok, írásjelek, fordítatlan szöveg | külön CI-job, Unity-licenc nélkül |
| `translation-qa` modelles ellenőrzések | hibás megszólítás, kihagyás, betoldás, félrefordítás, hangnem | kérésre, referenciakészleten mérve |

## Kockázatok és ismert korlátok

| Kockázat vagy korlát | Kezelése |
|---|---|
| Az Ink egy forrássoron több szöveget is megenged (`{a\|b}`, szöveg egy divert előtt), amit egyetlen kulcs nem fed le. | Írási konvenciók a csomag README-jében; a tagger figyelmeztet, a bejáró pedig jelzi a több kulcsot tartalmazó sort. |
| Egy helyőrző nem kaphat magyar toldalékot (`{caller_name}` + *-t*). | Írási szabály: a fordítás oda teszi a nevet, ahol nem kell toldalék. Nyelvtanilag tudatos helyőrzőrendszer nem tartozik a projekt hatókörébe. |
| A megjelenítési ellenőrzés a `{variables}` értékét egy mintaértékkel méri, nem minden lehetséges értékkel. | A minta szándékosan széles; a hosszú értékű változóknak saját `#maxlen:` kell. |
| A modelltámogatott QA nem determinisztikus, és téves riasztásokat adhat. | Hőmérséklet 0, lemezen tárolt válasz-gyorsítótár, ahol lehet, címkék szabad szöveges ítéletek helyett, és kategóriánként mért pontosság és felidézés. A modell soha nem szerkeszt szöveget. |
| Az editor soha nem tölti ki a memóriából a String Table-öket, a player viszont igen, így egyes lokalizációs hibák csak buildekben jelentkeznek. | Helyi WebGL-próba kiadás előtt; az így talált hibára regressziós teszt van. |
| A Unity 6.6 nem LTS-kiadás. | A 6.7 LTS-re váltás egyetlen commitként van tervezve (editor, projektverzió, CI-image). |

## Döntési jegyzőkönyvek

A tervet formáló döntések fájlonként egy-egy jegyzőkönyvben vannak rögzítve az [adr/](adr/README.hu.md) mappában, a
mérlegelt alternatívákkal és a következményekkel együtt.
