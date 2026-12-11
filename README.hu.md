[English](README.md) · **Magyar**

# narrative-pipeline-unity

Szövegfeldolgozó lánc (pipeline) egy narratív Unity-játékhoz, a forgatókönyvtől a lokalizált, tesztelt buildig:
Ink-párbeszéd stabil sorkulcsokkal, PO/XLIFF lokalizációs oda-vissza út, TextMeshPro-megjelenítés ellenőrzése,
minden elágazást lefedő automatikus végigjátszási tesztek és egy offline, MI-alapú fordításellenőrző eszköz.

**Állapot:** aktív (2026); a pipeline kész, a történet készül. A tervezést és a
[döntési jegyzőkönyveket](docs/adr/README.hu.md) a [docs/DESIGN.hu.md](docs/DESIGN.hu.md), az ütemtervet a
[docs/PLAN.hu.md](docs/PLAN.hu.md), az írás → fordítás → ellenőrzés munkafolyamatot a [docs/WRITING.hu.md](docs/WRITING.hu.md)
írja le. A dokumentumok angolul és magyarul is elérhetők (`*.md`, `*.hu.md`).

**Átnézőknek:** a Python-rész Unity nélkül, egy perc alatt lefut – lásd [Tesztek futtatása helyben](#tesztek-futtatása-helyben).

## A demó

**Kipróbálható böngészőben:** [narrative.armands.dev](https://narrative.armands.dev).

![A demó böngészőben (WebGL): két sor angolul, majd a beállítások menüben 150%-os szövegméret, nagy kontraszt és
magyar nyelv kerül beállításra, és a történet magyarul folytatódik](docs/images/demo.gif)

Két rövid, elágazó történet, amelyek egy történetmenüből választhatók és billentyűzettel játszhatók: *The Sunday Caller*
(*A vasárnapi hívó*) angolul és magyarul, valamint a történetgenerátor által írt *Night Ferry* (*Éjszakai komp*),
szintén mindkét nyelven. A felvételen a beállítások menü 150%-ra állítja a szövegméretet,
bekapcsolja a nagy kontrasztot és magyarra vált; a történet ugyanattól a sortól folytatódik az új nyelven.

| Választások | Beállítások |
|---|---|
| ![Két választási lehetőség a párbeszédablak fölött, az első kijelölve](docs/images/choices.png) | ![Beállítások menü: szövegsebesség, szövegméret, nagy kontraszt, nyelv](docs/images/settings.png) |

A végigjátszási ellenőrzés minden történet minden ágát lejátssza, és történetenként egy térképet ír a jelentésébe
(`artifacts/playthrough.md`). *The Sunday Caller*:
ahol két befejezés ugyanazt a jelenetet követi, a térkép megmutatja a változót, amely eldönti, melyik következik:

```mermaid
flowchart TD
    start((Kezdet)) --> ring
    ring -->|"Felveszem a telefont"| call
    ring -->|"Hagyom csörögni"| let_it_ring --> call
    call -->|"Azt mondom, én vagyok Myrl"| pretend --> the_request
    call -->|"Azt mondom, téves hívás"| wrong_number --> the_request
    the_request -->|"Kopogok a csövön"| do_it
    the_request -->|"Leteszem"| hang_up
    do_it -->|"ha played_along = true"| taken(["befejezés: taken"])
    do_it -->|"ha played_along = false"| hunted(["befejezés: hunted"])
    hang_up --> inside(["befejezés: inside"])
```

A csomópontok a történet jeleneteinek (knot) nevei, a választások a játék magyar szövegei.

## Pipeline

```mermaid
flowchart LR
    ink["story.ink<br/>(szerző)"] --> keys["Sorkulcsok<br/>(id címkék)"]
    keys --> compile["Fordítás<br/>story.json"]
    keys --> pot["Exportálás<br/>történetenként egy .pot, ui.pot"]
    pot --> po["&lt;történet&gt;/hu.po<br/>(fordító, Poedit)"]
    po --> qa["translation-qa<br/>szabályok + opcionális LLM"]
    po --> import["Importálás<br/>String Table-ök"]
    import --> checks["Ellenőrzések<br/>helyőrzők, hossz,<br/>TMP-megjelenítés"]
    compile --> play["Végigjátszási tesztek<br/>minden ág, minden nyelv"]
    import --> play
    checks --> build["Build<br/>WebGL, Linux, Windows"]
    play --> build
```

Minden lépés parancssorból fut, és a CI a build kivételével mindet lefuttatja minden push után
(GitHub Actions és GitLab CI; beállítás: [docs/CI.hu.md](docs/CI.hu.md)).

## Könyvtárszerkezet

| Útvonal | Tartalom |
|---|---|
| `Packages/dev.armands.narrative-pipeline/` | A UPM-csomag (Runtime, Editor, Tests). Részletek a [README](Packages/dev.armands.narrative-pipeline/README.md)-jében. |
| `Assets/Demo/` | Mintaprojekt: egy rövid, játszható történet, amely végigviszi a pipeline-t |
| `localization/` | PO-fájlok (a fordítás hiteles forrása) és a QA-beállítások |
| `tools/translation-qa/` | Offline, MI-támogatott fordításellenőrzés (Python). Részletek a [README](tools/translation-qa/README.md)-jében. |
| `tools/story-gen/` | Történetgenerátor: Ink-történet egy leírásból (brief), kódos ellenőrzésekkel kapuzva (Python). Részletek a [README](tools/story-gen/README.md)-jében. |
| `ci/` | A GitLab-jobok által futtatott shell-szkriptek; a GitHub QA-workflow is ezekkel futtatja a fordításellenőrzést és a történetgenerátort |
| `.github/workflows/`, `.gitlab-ci.yml` | CI GitHub Actionsön és GitLab CI-on |
| `deploy/web/` | A WebGL-demó Cloudflare Worker-beállításai |
| `docs/` | Tervezés, döntési jegyzőkönyvek, ütemterv, írási munkafolyamat, CI-beállítás, képek (angolul és magyarul) |

## A csomag telepítése

Unity 6000.6 szükséges (a projekt a 6.7 LTS megjelenésekor arra vált). A csomag az Ink-integrációra épül, amely nincs
a Unity registryben, ezért mindkét git-URL-t fel kell venni a `Packages/manifest.json`-ba:

```json
{
  "dependencies": {
    "com.inkle.ink-unity-integration": "https://github.com/inkle/ink-unity-integration.git#upm",
    "dev.armands.narrative-pipeline": "https://github.com/bozsikarmand/narrative-pipeline-unity.git?path=Packages/dev.armands.narrative-pipeline"
  }
}
```

A Unity Localization (`com.unity.localization`) és a uGUI szokásos függőségként érkezik.

## Parancssor

Minden belépési pont a `-batchmode -nographics -quit -projectPath . -executeMethod <metódus>` kapcsolókat kapja, és hiba esetén 1-es kóddal lép ki.
Mindegyiknek van menüpontja is a *Tools → Narrative Pipeline* alatt.

| Metódus | Feladat |
|---|---|
| `NarrativePipeline.Editor.InkLineTaggerCommands.RunFromCommandLine` | Beírja a hiányzó `#id:` kulcsokat az `.ink` fájlokba; `-check` esetén csak jelez. |
| `NarrativePipeline.Editor.InkStoryCompiler.CompileAllFromCommandLine` | Minden fő `.ink` fájlt `.json`-ra fordít; `-check` esetén elavult fájlnál hibát ad. |
| `NarrativePipeline.Editor.LocalizationCommands.ExportFromCommandLine` | Megírja a `.pot` fájlokat, és minden `.po`-ba beolvasztja őket; `-check` esetén hibát ad, ha elavultak. |
| `NarrativePipeline.Editor.LocalizationCommands.ImportFromCommandLine` | Feltölti a String Table-öket az `.ink` (forrás) és a `.po` fájlokból. |
| `NarrativePipeline.Editor.LocalizationCommands.AddLanguageFromCommandLine -lang hu` | Felvesz egy nyelvet a tábláival és üres `.po` fájlokkal. |
| `NarrativePipeline.Editor.LocalizationCommands.ExportXliffFromCommandLine` | XLIFF 1.2 export azoknak az eszközöknek, amelyek ezt a PO-nál jobban kezelik. |
| `NarrativePipeline.Editor.LocalizationChecks.RunFromCommandLine` | Kulcsok, fájlfrissesség, helyőrzők, rich text, hosszkorlátok, TMP-megjelenítés minden nyelven és szövegméretben. |
| `NarrativePipeline.Editor.PlaythroughChecks.RunFromCommandLine -out artifacts` | Minden ágat lejátszik, amit elér, azt lokalizálja és megjelenítésre ellenőrzi, majd megírja az `artifacts/playthrough.md`-t. |

Fordításellenőrzés Unity nélkül:

```bash
cd tools/translation-qa
uv run translation-qa check ../../localization/story/hu.po --config ../../localization/qa/hu.toml   # csak szabályok
uv run translation-qa check ../../localization/story/hu.po --llm ollama --model qwen3:8b             # modellel is
```

## Tesztek futtatása helyben

### Unity nélkül

Python 3.11+ és [uv](https://docs.astral.sh/uv/) kell hozzá; fiók nem szükséges, és miután az `uv` telepítette a
függőségeket, hálózat sem.

```bash
cd tools/translation-qa
uv run pytest                                                                         # a QA-eszköz tesztjei
uv run translation-qa check ../../localization/story/hu.po --config ../../localization/qa/hu.toml   # szabályellenőrzés a valódi PO-n
cd ../story-gen
uv run pytest                                                                         # a történetgenerátor tesztjei
cd ../.. && bash ci/story-gen.sh                                                      # mint a CI-ban: a generált történetet is lefordítja (letölti az inklecate-et, sha256-tal ellenőrzi)
```

### Unityvel

**Unity 6000.6.11f1** kell hozzá (a `ProjectSettings/ProjectVersion.txt` szerinti verzió, a Unity Hubból telepíthető) és
egy aktivált **Unity-licenc** – az ingyenes Personal licenc elég. Az első futás importálja a projektet és feloldja a
csomagokat (köztük az Ink-integrációt a GitHubról), ami több percig tart. A szokásos Unity-parancssor:

```bash
UNITY=~/Unity/Hub/Editor/6000.6.11f1/Editor/Unity   # Linux; macOS: /Applications/Unity/Hub/Editor/6000.6.11f1/Unity.app/Contents/MacOS/Unity
                                                    # Windows: "C:\Program Files\Unity\Hub\Editor\6000.6.11f1\Editor\Unity.exe"
"$UNITY" -batchmode -nographics -projectPath . -runTests -testPlatform EditMode -testResults artifacts/EditMode.xml -logFile -
"$UNITY" -batchmode -nographics -projectPath . -runTests -testPlatform PlayMode -testResults artifacts/PlayMode.xml -logFile -
```

A 0-s kilépési kód sikert jelent, a 2-es hibás teszteket, a 3-as futási hibát; az eredmények NUnit XML-ként az
`artifacts/` mappába kerülnek. `-nographics` nélkül (vagy fej nélküli Linuxon `xvfb-run` alatt) a képernyőképes tesztek
is lefutnak; vele kihagyják magukat. A CI ugyanezt a parancsot futtatja a [`ci/unity-test.sh`](ci/unity-test.sh)
szkripten keresztül a GameCI image-ben, amely a `unity-editor` binárist és a `CI_PROJECT_DIR` változót adja; a CI
licencbeállítása a [docs/CI.hu.md](docs/CI.hu.md)-ben van. A [Parancssor](#parancssor) részben leírt pipeline-lépések
ugyanezt a binárist használják `-quit -executeMethod <metódus>` kapcsolókkal.

## A demó buildelése

```bash
Unity -batchmode -nographics -projectPath . -buildTarget WebGL \
  -executeMethod NarrativePipelineDemo.Editor.DemoBuild.BuildFromCommandLine -customBuildTarget WebGL
```

Linux: `-buildTarget Linux64 ... -customBuildTarget StandaloneLinux64`; Windows: `-buildTarget Win64 ...
-customBuildTarget StandaloneWindows64`. A Unitynek a célplatformon kell elindulnia: platformváltáskor a szkriptek
csak a build-metódus visszatérése után fordulnak újra. A `-development` kapcsoló teljes stack trace-szel járó
fejlesztői buildet készít. A kimenet a `builds/<cél>/` mappába kerül. Az editorban: *Tools → Narrative Pipeline Demo →
Build*. A CI kérésre mindhárom célra buildel (`.github/workflows/build.yml`).

A WebGL-buildet egy statikus assetekkel dolgozó Cloudflare Worker szolgálja ki a [narrative.armands.dev](https://narrative.armands.dev)
címen (`deploy/web/wrangler.toml`). WebGL-build után a `ci/deploy-web.sh` telepíti; ehhez wrangler-bejelentkezés vagy
`CLOUDFLARE_API_TOKEN` kell.

**Átvételi teszt böngészőben.** A PlayMode-tesztek az editorban futnak, amely soha nem tölti ki a memóriából a String
Table-öket; a WebGL-lejátszó viszont igen, és egy hiba csak ott jelentkezett. A `ci/webgl-acceptance.sh` fej nélküli
Chromiumban, csak billentyűzettel játssza le a WebGL-buildet: minden történet minden befejezését (az útvonalak az
`artifacts/playthrough.md`-ből jönnek) angolul, majd – a beállítások menüben történő nyelvváltás után – magyarul. A
képernyőn megjelenő minden sornak és választásnak a PO-katalógus szövegének kell lennie. Az oldal `?trace` paraméterrel
nyílik meg, amitől a demó minden képernyőt egy JSON-sorként kiír a böngésző konzoljára
(`Assets/Demo/Runtime/PlaythroughTrace.cs`); enélkül a demó semmit nem ír ki. Ha a konzolon hiba jelenik meg, a futás
elbukik. Minden befejezés utolsó soráról, a történetmenüről és a beállítások menüről képernyőkép készül az
`artifacts/webgl/` mappába, hogy egy ember átnézhesse. A `--url https://narrative.armands.dev/` kapcsoló a helyi build
helyett a telepített oldalt ellenőrzi. Legutóbbi futás: 12 befejezés, 764 ellenőrzött sor és választás, 318 s.

## MI-alapú fordításellenőrzés: mérések

Az ellenőrzéseket a `translation-qa eval` méri egy referenciakészleten (`localization/qa/hu.golden.jsonl`, a
`make_golden.py` állítja elő): a két történet átnézett magyar fordításának mind a 195 sora helyes elemként
(112 a *The Sunday Caller*-ből, 83 a *Night Ferry*-ből), valamint 43 szándékosan elrontott változat, mindegyik
megjelölve azokkal a hibakategóriákkal, amelyeket ki kell váltania. A CI újraépíti a készletet, hibát ad, ha az már nem
egyezik a történetek katalógusaival, és lemér rajta a determinisztikus ellenőrzéseket.

Determinisztikus ellenőrzések (modell nélkül): minden elhelyezett glosszárium-, helyőrző-, írásjel-, fordítatlansági
és hosszhibát megtalálnak, téves riasztás nélkül. Az írásjel-ellenőrzés összeveti a mondatvégi `?`/`!` jelet, és azt is
megköveteli, hogy a forrásban bárhol szereplő `?` vagy `!` a fordításban is előforduljon valahol; így a sor közepén
elveszett kérdés (`call_008`) is kiderül, a fordítás ugyanakkor továbbra is összevonhat vagy szétbonthat mondatokat.

Modelltámogatott ellenőrzések, `qwen3:8b` (Q4_K_M, Ollama, gondolkodás kikapcsolva, hőmérséklet 0; 15 perc egy
Radeon RX 5500 XT-n), a *Night Ferry* felvétele előtt mérve, a *Sunday Caller* 112 során:

| Kategória | Megjelölt | Megtalált | Téves riasztás | Pontosság | Felidézés |
|---|---|---|---|---|---|
| megszólítás (address) | 9 | 6 | 13 | 32% | 67% |
| kihagyás (omission) | 5 | 0 | 3 | 0% | 0% |
| betoldás (addition) | 4 | 2 | 0 | 100% | 50% |
| félrefordítás (mistranslation) | 7 | 1 | 20 | 5% | 14% |
| hangnem (tone) | 4 | 0 | 4 | 0% | 0% |

A 112 helyes sorból 27-et jelölt meg. Egy 8B-s helyi modell erre a feladatra nem elég jó: egy egész jelenet tegező
sorait magázónak jelölte, és félrefordítás-jelzéseinek többsége helyes, szó szerinti fordítás (`vödröt` a „bucket”
szóra). A determinisztikus ellenőrzések a megbízható rész. A modelles ellenőrzések csak jeleznek, soha nem írnak át,
így kimenetük egy olvasnivaló-lista az emberi átnéző számára. A `translation-qa eval --json` soronként listáz minden
elmulasztott hibát és téves riasztást. Nagyobb modellek még nincsenek lemérve; ugyanaz a készlet és jelentés közvetlen
összehasonlítást tesz lehetővé.

## Beállítások

Környezeti változók, csak a nevük; a kulcsok a tárolón kívül vannak.

| Változó | Ki használja |
|---|---|
| `UNITY_LICENSE`, `UNITY_EMAIL`, `UNITY_PASSWORD`, `UNITY_SERIAL` | CI: a Unity-licenc aktiválása (lásd [docs/CI.hu.md](docs/CI.hu.md)) |
| `CLOUDFLARE_API_TOKEN` | `ci/deploy-web.sh`, ha nincs wrangler-bejelentkezés |
| `OLLAMA_HOST` | translation-qa és story-gen: az Ollama-szerver címe |
| `GROQ_API_KEY` | translation-qa és story-gen: kulcs a Groq által futtatott modellekhez (opcionális) |
| `ANTHROPIC_API_KEY` | story-gen: kulcs a Claude-hoz az Anthropic API-n keresztül (opcionális) |
| `OPENAI_API_KEY` | story-gen: az OpenAI-kompatibilis `--base-url` alapértelmezett kulcsváltozója (opcionális) |
| `BRAVE_API_KEY` | story-gen: webes keresés egy történet jellegzetes tagmondataira (opcionális) |
| `INKLECATE`, `INKLECATE_DIR` | story-gen és `ci/story-gen.sh`: az Ink-fordító helye |

## Saját munka és külső részek

**A szerző saját munkája:** a pipeline tervezése, a csomag és a demó kódja, a tesztek, a CI-beállítás, a
fordításellenőrző és a történetgenerátor eszköz, a demótörténet szerkesztése és magyar fordítása.

**MI-segítség:** a projekt egy MI-kódolóasszisztenssel (Claude Code) készült, amely a szerző irányításával írt kódot,
teszteket és dokumentációt; a döntéseket a szerző hozta, és ő nézte át és tesztelte az eredményt.
A demótörténet, a *The Sunday Caller* első változata szintén az asszisztenssel készült a szerző irányításával, majd a
szerző szerkesztette. A fordításellenőrző eszköz modellje csak hibákat jelez; fordítást soha nem ír. A
történetgenerátor ([tools/story-gen](tools/story-gen)) kifejezetté teszi a modell szerepét: a generált történet a
fejlécében rögzíti a modellt, a briefet és a dátumot ([ADR 0010](docs/adr/0010-story-generator-gated-by-the-pipeline.hu.md)). A
demó második története, a *Night Ferry* ilyen generált történet (`claude-opus-5-5` az Anthropic API-n keresztül, a
[briefs/night-ferry.toml](tools/story-gen/briefs/night-ferry.toml) alapján, amelyet az MI-asszisztens fogalmazott meg,
és a szerző nézett át). Utólag négy sort az asszisztens kézzel szerkesztett a szerző kérésére; a fejléc ezt jelzi.
Magyar fordításának első változatát az MI-kódolóasszisztens készítette a szerző kérésére, és a szerző nézte át;
átmegy a pipeline ellenőrzésein, és része a QA-referenciakészletnek.

**Külső részek**, mindegyik a saját licence alatt:

| Rész | Szerző | Licenc |
|---|---|---|
| [Ink](https://github.com/inkle/ink) és a [Unity-integrációja](https://github.com/inkle/ink-unity-integration) | inkle | MIT |
| Unity Localization, TextMeshPro, uGUI, Input System, Addressables | Unity Technologies | Unity Companion License |
| [Atkinson Hyperlegible Next](https://github.com/googlefonts/atkinson-hyperlegible-next) betűtípus | The Atkinson Hyperlegible Next Project Authors (Braille Institute) | SIL OFL 1.1 ([OFL.txt](Assets/Demo/Fonts/AtkinsonHyperlegibleNext/OFL.txt)) |
| [GameCI](https://game.ci) actionök és Docker-image-ek (csak CI) | GameCI | MIT |

A demóban a betűtípuson kívül nincs grafika vagy zene.

## Licenc

Kód: MIT, lásd [LICENSE](LICENSE). A demótörténetek és fordításaik: CC BY-NC 4.0, lásd
[LICENSE-STORY.md](LICENSE-STORY.md), amely felsorolja az érintett fájlokat.
A külső részek megtartják saját licencüket (lásd fent).

## Szerző

Bozsik Armand Viktor
