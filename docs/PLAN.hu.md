[English](PLAN.md) · **Magyar**

# narrative-pipeline-unity: megvalósítási ütemterv

Állapot: 2026-12-03. Editor: **Unity 6.6.11f1** (nem LTS). A projekt a **6.7 LTS**-re vált, amint az megjelenik
(döntés: 2026-12-03; a 6.3 LTS volt az alternatíva). GameCI image-ek (`unityci/editor:ubuntu-<ver>-<module>-4`) mindkettőhöz léteznek.

## Környezet (fejlesztői gép, 2026-12-03)

| Elem | Állapot | Teendő |
|---|---|---|
| Ubuntu 26.04.1 LTS | a Unity hivatalosan csak a 22.04-et és a 24.04-et támogatja | ha az Editor nem indul el, visszalépés egy Ubuntu 24.04-es distroboxra |
| Unity Hub | telepítve (`/usr/bin/unityhub`) | — |
| Unity CLI 1.2.0 | telepítve (`~/.local/bin/unity`, csak a szerző gépén) | build, teszt és projektlétrehozás parancssorból; a README ehelyett a szokásos `Unity -batchmode` parancssort használja |
| Unity Editor 6000.6.11f1 | telepítve: Web, Linux IL2CPP, Windows Mono | — |
| Licenc | Unity Personal, aktív | külön tárolva CI-secretként a GameCI számára |
| GPU: Radeon RX 5500 (Mesa) | rendben | — |
| .NET SDK | hiányzik | `dotnet-sdk-8.0` vagy újabb, csak az IDE-hez (VS Code C# Dev Kit) |
| Python 3.14, git, gh | megvan | `uv` az MI-alapú QA-eszközhöz |
| Ollama | hiányzik | csak a 8. lépéshez (vagy egy ingyenes Groq-kulcs) |

## A tároló szerkezete

A tároló gyökere a mintaprojekt. A csomag beágyazott UPM-csomag, így önállóan is telepíthető egy git-URL-ről
(`...git?path=Packages/dev.armands.narrative-pipeline`).

```
narrative-pipeline-unity/
├─ Assets/
│  ├─ Demo/
│  │  ├─ Story/            story.ink (+ compiled .json), the author's text
│  │  ├─ Localization/     String Tables (en, hu), Locale assets
│  │  ├─ Fonts/            TMP font assets (Latin Extended: ő, ű), fallback chain
│  │  ├─ UI/               text-first dialogue prefab, settings menu
│  │  ├─ Scenes/           Boot, Story
│  │  └─ ThirdParty/       CC0 assets + LICENSE files (if any)
│  └─ Tests/
│     ├─ EditMode/         Demo.Tests.EditMode.asmdef
│     └─ PlayMode/         Demo.Tests.PlayMode.asmdef (playthroughs, screenshots)
├─ Packages/
│  ├─ manifest.json
│  └─ dev.armands.narrative-pipeline/
│     ├─ package.json
│     ├─ Runtime/          NarrativePipeline.Runtime.asmdef
│     │  ├─ DialogueRunner.cs        steps the Ink Story, raises events
│     │  ├─ LineKey.cs               #id: tag parsing, speaker/scene metadata
│     │  ├─ LocalizedLineProvider.cs Localization StringTable lookup + fallback
│     │  └─ Accessibility/           text speed, text size, contrast, instant text
│     ├─ Editor/           NarrativePipeline.Editor.asmdef
│     │  ├─ InkLineTagger.cs         writes missing #id: tags into the .ink source
│     │  ├─ PoExporter.cs / PoImporter.cs
│     │  ├─ XliffBridge.cs           builds on the Localization package's XLIFF support
│     │  ├─ Validation/
│     │  │  ├─ PlaceholderCheck.cs   {0}, <i>, Ink tags match
│     │  │  └─ RenderCheck.cs        TMP render: overflow, missing glyph, missing key
│     │  └─ Cli.cs                   -executeMethod entry points for CI
│     ├─ Tests/
│     │  ├─ Editor/        unit tests (tagger, PO round-trip, placeholders)
│     │  └─ Runtime/       runner tests with a small fixture story
│     ├─ Samples~/Minimal/ minimal sample for the package
│     ├─ README.md, CHANGELOG.md, LICENSE.md
├─ tools/translation-qa/   Python (uv): offline AI translation QA
│  ├─ pyproject.toml
│  ├─ src/translation_qa/  po_reader, glossary, checks, llm_client (OpenAI-compatible: Ollama/Groq)
│  ├─ golden/              deliberately broken translations + labels (JSONL)
│  ├─ glossary.yaml
│  └─ tests/
├─ localization/           PO files (story/, night_ferry/, ui/): the source of truth for translation
├─ .github/workflows/
│  ├─ test.yml             GameCI unity-test-runner (EditMode + PlayMode), report artifact
│  ├─ build.yml            GameCI unity-builder: Win64, Linux64, WebGL
│  └─ qa.yml               translation-qa pytest + golden eval (the parts without an LLM)
├─ ProjectSettings/
├─ docs/                   PLAN.md, WRITING.md, CI.md, architecture, screenshots
├─ .gitignore (Unity), .gitattributes, .editorconfig
└─ README.md               Mermaid diagram, own work vs. third-party assets, role of the AI assistant
```

A fenti szerkezet az eredeti terv. A fájlnevek a megvalósítás során változtak; a ténylegesen létező részeket a csomag README-je írja le.

## Lépések

Minden lépés zöld CI-jal és egy committal zárul. A ✋ a szerző saját munkáját jelöli (írás és fordítás).

### 0. Környezet
1. ✅ Hub, Unity CLI, Editor 6.6.11f1, Personal licenc.
2. ✅ Modulok: Web, Linux IL2CPP, Windows Mono. ✅ Füstteszt: batch módban létrejön egy projekt, a Linux-build sikeres.
3. Ha az Ubuntu 26.04 gondot okoz: egy Ubuntu 24.04-es distrobox-image, benne a Hubbal és az Editorral.
4. `dotnet-sdk`, VS Code C# Dev Kit + Unity-bővítmény.

### 1. Váz és CI-gerinc
1. ✅ Új, üres Built-in projekt a tároló gyökerében (`Unity -batchmode -createProject`, mert a CLI csak URP-sablont
   kínál), a build listájában egy Boot jelenettel.
2. ✅ Csomagok a `manifest.json`-ban: `com.unity.localization`, `com.unity.ugui` (tartalmazza a TMP-t), `com.unity.inputsystem`,
   `com.unity.test-framework`, Ink: `https://github.com/inkle/ink-unity-integration.git#upm`.
3. ✅ Beágyazott csomag + asmdef-ek, egy triviális EditMode- és egy PlayMode-teszt.
4. ✅ `git init` (egyelőre LFS nélkül: kevés bináris asset várható), `.gitignore`, `.gitattributes`.
   ✅ GitHub- és GitLab-tároló, `origin` és `gitlab` remote.
5. ✅ GameCI-licenc a szerző saját Unity-fiókjával (döntés: 2026-12-03). GitHub: `UNITY_LICENSE`, `UNITY_EMAIL`,
   `UNITY_PASSWORD`; GitLab: `UNITY_SERIAL`, `UNITY_EMAIL`, `UNITY_PASSWORD` (masked + protected). Lépések: [CI.md](CI.hu.md).
6. ✅ A `test.yml` (GitHub) és a `.gitlab-ci.yml` (GitLab) zöld (2026-12-03, `f6e112d`), Library-gyorsítótárral.
   Helyben ugyanez: `unity test`.
7. A 6.7 LTS megjelenésekor: `unity install`, projektfrissítés, a `ProjectVersion.txt` és a CI-image verziója egy commitban.

### 2. Ink-futtató és stabil kulcsok
1. ✅ Kulcsséma: minden sornak és választásnak van egy `#id:<knot>_<nnn>` tagje; a beszélő `#speaker:`, a jelenet = a kulcs előtagja.
   A tagek elhelyezését az Ink-fordítóval mérték ki (divert előtt; a `* [..]` zárójeleken belül; a vegyes választás két kulcsot kap).
2. ✅ `InkLineTagger`: beírja a hiányzó kulcsokat, felismeri az ismétlődéseket (fájlokon átívelően), figyelmeztet a sor
   közepén álló divertekre és a soron belüli alternatívákra; menüpont + `-executeMethod ...InkLineTaggerCommands.RunFromCommandLine [-inkRoot] [-check]`.
3. ✅ `DialogueSession` (motorfüggetlen: Continue/ContinueToText/Choose/ChooseByKey, Save/LoadState, `KeyIssue`)
   és a `DialogueRunner` MonoBehaviour (`LineShown`, `ChoicesShown`, `Ended`).
4. ✅ Tesztek: a tagger szabályai, a session, a runner (PlayMode), valamint egy integrációs teszt: a felcímkézett
   fixture lefordul, és minden ág minden sora és választása pontosan egy ismert kulcsot hordoz.
5. ✅ A `-check` a 4. lépés `LocalizationChecks` futásának része (EditMode-teszt a CI-ban).

### 3. Lokalizációs pipeline: kinyerés és import
1. ✅ `InkStringExtractor` + egy közös `InkLineScanner` (ugyanazokat a sorokat látja, mint a tagger): kulcsonként a
   látható szöveg (a `{variable}` helyőrzők megmaradnak), a beszélő, a jelenet, az előző sor, a `#maxlen:` és a forráshely.
2. ✅ `PoDocument` (olvasó/író, escape-ek, többsoros stringek, flagek, `#|`, `#~`) és `PoCatalog`: felépíti a `.pot`-ot,
   msgmerge-stílusú összefésülés (megváltozott forrás → fuzzy + előző msgid; törölt kulcs → obsolete).
3. ✅ `StringTableSync`: a forrástábla az .ink-ből (+ kontextus `Comment` metaadatként), a fordítások a `.po`-ból;
   az üres és a fuzzy bejegyzések kimaradnak. `LocalizationProject`: létrehozza a beállításokat, a locale-okat és a gyűjteményt.
   Parancsok: Export (`-check`), Import, XLIFF 1.2.
4. ✅ Runtime: `StringTableLineLocalizer` (betöltött táblából, WebGL-biztos; a `{variable}` az Ink-változókból töltődik ki;
   hiányzó bejegyzésnél az Ink-szövegre esik vissza, és eseményt vált ki).
5. ✅ Tesztek: PO oda-vissza út, kinyerés, összefésülés, táblaszinkron, valamint egy teljes, memóriában futó oda-vissza út
   (forrás → pot → po → tábla → magyar futás). Egy próbafuttatás parancssorból valódi assetekkel (export, tag, import, XLIFF);
   a próba-asseteket utána eltávolítottuk.
6. A valódi `Dialogue` gyűjtemény és a `localization/dialogue.pot` a történettel együtt jön létre (7. lépés);
   ✅ az `Export -check` a 4. lépés `LocalizationChecks` futásának részeként fut.

### 4. Ellenőrzések: helyőrzők és megjelenítés
1. ✅ `TranslationChecks`: a `{variable}`-ök és a rich-text tagek multihalmazának egyeznie kell a forrás és a fordítás
   között, hibás tag-egymásba ágyazás, `#maxlen:` (látható karakterek), bevezető/záró szóköz (figyelmeztetés); katalógusonként:
   elavult msgid, a fordítatlan és a fuzzy bejegyzések száma.
2. ✅ `RenderCheck` (EditMode, batch módban is fut): példányosítja a valódi `DialogueBoxView` prefabot, és minden
   szövegméret-fokozaton (1×, 1,25×, 1,5×) megmér minden stringet (`GetPreferredValues` a doboz magasságához), hiányzó glifák
   (`HasCharacters` a fallback-lánccal), üres szöveg; a `{variable}`-ök helyett egy széles mintaszöveg áll.
3. ✅ `LocalizationChecks`: kulcsok (tagger `-check`) + naprakész `.pot`/`.po` (`Export -check`) + fordítások + megjelenítés;
   menüpont és `-executeMethod NarrativePipeline.Editor.LocalizationChecks.RunFromCommandLine [-dialogueView ...]`.
4. ✅ Demó-assetek: Atkinson Hyperlegible Next SDF betűtípus (OFL), TMP Essentials, `DialogueBox.prefab` (`DemoAssetBuilder`).
5. ✅ Átvételi teszt (`Assets/Tests/EditMode/DemoContentTests`): egy szándékosan túl hosszú magyar sor → piros, egy normál
   sor → zöld; a magyar ékezetes betűk benne vannak a betűtípusban. A projekt teljes tartalma itt is végigfut a
   `LocalizationChecks`-en.
   Döntés: külön `loc-check` CI-job helyett EditMode-teszt, így nincs szükség második licencaktiválásra.
   Az első valódi futás hibát talált: a választásgomb 1,5×-nél nem fért ki (76 → 96 px).

### 5. Automatikus végigjátszási tesztek
1. ✅ `StoryExplorer` (runtime, motorfüggetlen): minden választási pont mélységi bejárása (`state.ToJson()`
   mentés/visszaállítás). Jelzi a zsákutcákat (nincs választás, de END sincs), az Ink-futásidejű hibákat, az üres vagy
   kulcs nélküli szöveget, a kijárat nélküli hurkokat (állapotgráf, visszafelé elérhetőség), valamint a forráshoz képest
   elérhetetlen sorokat és választásokat.
   Hurokvédelem: állapotkulcs (felkínált választások + változók), mélységi és állapotkorlát.
   Befejezések: az `#ending:` tag vagy az utolsó sor kulcsa, darabszámmal és a legrövidebb útvonallal.
2. ✅ `PlaythroughChecks` (editor): forrásból lefordítja a fő `.ink` fájlokat (az `INCLUDE`-okkal együtt), bejárja őket,
   minden nyelven minden sort és választást a String Table-ből (kitöltött `{variable}`-ökkel) átfuttat a `RenderCheck`-en,
   a `#screenshot` sorokról nyelvenként PNG-t ír, és megírja az `artifacts/playthrough.md` jelentést.
   Menüpont és `-executeMethod NarrativePipeline.Editor.PlaythroughChecks.RunFromCommandLine`.
3. ✅ Képernyőképek: `ViewCapture` (kamera + Screen Space - Camera canvas → RenderTexture). `-nographics` alatt nincs
   grafikus eszköz (`Null`), és a teszt kihagyja a képet; nélküle (OpenGLCore) a kép helyes.
   A CI mindkét hoszton készít képeket: GameCI (GitHub) OpenGLCore-on, GitLab `xvfb-run` alatt OpenGLCore-on;
   a PNG-k az artifactok között vannak.
4. ✅ NUnit-jelentés (CI-artifact) + `artifacts/playthrough.md` + `artifacts/screenshots/<locale>/<key>.png`.
5. ✅ Tesztek: a bejáró fixture-történetekkel, `ViewCapture` PlayModeban, `DemoPlaythroughTests` projektszinten.
   Döntés: a projekt végigjátszási tesztje EditMode-teszt, mert editor-API-kat használ (String Table-gyűjtemény,
   prefab, fordító); a bejáró motorfüggetlen, és PlayModeban ugyanígy fut.
   Próbafuttatás egy ideiglenes, kétnyelvű történettel: 2 befejezés, egy magyar képernyőkép kitöltött változóval; a szándékos
   zsákutcát és az elérhetetlen jelenetet jelezte. A próba-asseteket utána töröltük.
6. ✅ Mellékhatás javítva: a mérés és a rajzolás glifákat írt a dinamikus betűtípus-assetbe (zaj a gitben). A `DynamicFontGuard`
   utána kiüríti az eldobható dinamikus betűtípusokat.

### 6. UI és akadálymentesség
1. ✅ Szövegközpontú párbeszéd-UI (TMP): párbeszédablak, fölötte a választások, beállítások gomb, kattintásra továbblépő háttér.
   Egyetlen forrás építi fel: a `DefaultDialogueUI` kódból hozza létre, a demó prefabjai ebből generálódnak
   (`DemoAssetBuilder`), és a tesztek is ezt használják. A Boot jelenet szintén generált (kamera, canvas,
   Input System event system, logika).
2. ✅ `DialoguePresenter`: írógép-effektus (`TextReveal`, az első gombnyomás befejezi), továbblépés (Space, Enter, A gomb,
   kattintás), választás nyilakkal / d-paddal / 1–9 gombokkal / egérrel. Az egér fölé vitele is mozgatja a fókuszt.
   Védelem a dupla lépés ellen: választás vagy a menü bezárása után ugyanabban a frame-ben nincs továbblépés, és amíg a
   továbblépés gombja le van nyomva, az újonnan megjelenő választások nem fogadnak bemenetet (az A és az Enter egyben a UI submit is).
3. ✅ Beállítások menü (Esc / Start; `OptionStepper` sorok, balra–jobbra): szövegsebesség (lassú, normál, gyors, azonnali),
   szövegméret (100/125/150%, ugyanazok a fokozatok, mint a megjelenítési ellenőrzésben), nagy kontraszt (fekete-fehér, sárga fókusz),
   nyelv. Jól látható fókuszkeret (`SelectionOutline`), PlayerPrefsben mentve (`ReaderSettings`).
4. ✅ `LocalizedDialogue`: a híd a Unity Localization felé. Locale-lista, mentett locale, a `Dialogue` tábla aszinkron
   betöltése (WebGL-biztos); a menüszövegek a `UI` táblából. Localization-beállítások nélkül az Ink-szöveg jelenik meg.
5. ✅ PlayMode-tesztek virtuális eszközökkel (`InputTestFixture`): teljes végigjátszás csak billentyűzettel és csak
   kontrollerrel, választás számgombokkal, a menü kezelése billentyűzettel, azonnali szöveg.
   A tesztek két valódi hibát fogtak meg: a kódból épített UI-nál a menüsorok eseményei nem voltak bekötve, és az A gomb
   ugyanazzal a lenyomással fejezte be a sort és választotta ki az első lehetőséget.
6. ✅ A valódi Boot jelenet billentyűzetes végigjátszása: `BootScenePlaythroughTests` (a 7. lépésben készült, a történetre vár).

### 7. A történet ✋
1. ✋ A szerző angolul írja meg Inkben (5–8 perc, 2–3 választás, legalább két befejezés).
2. Tagger → `dialogue.pot` + `ui/ui.pot` → ✋ magyar fordítás (Poedit) → import → megjelenítési és végigjátszási tesztek
   mindkét nyelven. Lépésről lépésre: [WRITING.md](WRITING.hu.md).
   Előkészítve (✅): a `hu` locale (`AddLanguage`), a `UI` gyűjtemény és katalógus (menü, záróképernyő, a beszélők neve
   `speaker.<id>` kulcsok alatt), *Compile Ink Stories* + elavult JSON-ellenőrzés, a Boot jelenet a `story.json`-t a
   *Rebuild Demo Assets* révén kapja, záróképernyő *Play again* gombbal, az árva táblaértékek importáláskor törlődnek.
   `BootScenePlaythroughTests`: minden befejezés csak billentyűzettel, majd nyelvváltás a menüből és a magyar sorok
   ellenőrzése. Egy ideiglenes próbatörténettel minden zöld volt; amíg a történet nem létezik, a teszt kihagyja magát.
3. Grafika csak szükség esetén: CC0 (Kenney), licenc a `ThirdParty/` mappában és a README-ben.

### 8. MI-alapú fordításellenőrzés (`tools/translation-qa`)
1. ✅ PO-olvasó az exportáló által adott fordítói kontextussal (beszélő, jelenet, előző sor, választás, hosszkorlát).
   Nincs futásidejű függőség (csak a standard könyvtár); a beállítások TOML-ban vannak (`localization/qa/<lang>.toml`)
   az eredetileg tervezett YAML helyett, mert a `tomllib` beépített.
2. ✅ Először a determinisztikus ellenőrzések: glosszárium (angol ragozott alakok, magyar toldalékok és a megnyúló
   szóvégi magánhangzó, *Vera → Verát*), nevek, helyőrzők, hosszkorlát, számok, kérdő- és felkiáltójelek, fordítatlan szöveg.
3. ✅ Modelles ellenőrzések OpenAI-kompatibilis kliensen keresztül (helyi Ollama, ingyenes Groq vagy bármely kompatibilis szerver):
   - megszólítás (tegezés/magázás): a modell csak felcímkéz minden sort; egy szabály a címkét a beszélőnként és
     jelenetenként beállított regiszterrel, illetve a beszélő szokásos formájával veti össze;
   - kihagyás, betoldás, félrefordítás és hangnem, jelenetenként átnézve, egymondatos magyarázattal.
   Hőmérséklet 0 és lemezen tárolt válasz-gyorsítótár, így a futások megismételhetők. JSON- és Markdown-jelentések; a fordításokat
   soha nem írja át.
4. ✅ `eval` parancs: kategóriánkénti pontosság/felidézés egy címkézett referenciakészleten (JSONL), téves riasztások a helyes sorokon.
5. ✅ CI mindkét hoszton (`ci/translation-qa.sh`, Unity-licenc nem kell): egységtesztek egy ál-modellklienssel, majd a
   determinisztikus ellenőrzések minden `.po`-n; a jelentések az artifactok között.
6. ✅ A végleges történettel és fordításával: a regiszter (kulcsonkénti felülírásokkal) és a glosszárium a
   `localization/qa/hu.toml`-ban; a referenciakészlet (mindkét történet 195 helyes sora, 43 címkézett hibás változat, a CI-ban
   újraépítve és ellenőrizve); egy `qwen3:8b`-futás és a mért táblázat a README-ben. Nagyobb modellek nincsenek lemérve: a készlet és a
   soronkénti `--json` jelentés készen áll egy összehasonlító futásra.

### 9. Buildek és demó
1. ✅ `DemoBuild` (editor): először az Addressables-tartalmat buildeli (ott vannak a Localization String Table-jei), ahelyett
   hogy a gépenként eltérő „build with player” beállításra hagyatkozna, utána a playert. WebGL: Gzip a JavaScriptes
   kitömörítési tartalékkal, így olyan hosztokon is játszható, amelyek nem küldenek `Content-Encoding` fejlécet (itch.io). A `-development`
   teljes stack trace-szel járó fejlesztői buildet ad. Menüpontok és
   `-buildTarget <name> -executeMethod NarrativePipelineDemo.Editor.DemoBuild.BuildFromCommandLine -customBuildTarget <target>`.
   A Unitynek a célplatformon kell elindulnia: ugyanazon futáson belüli váltásnál a szkriptek túl későn fordulnak újra, és az
   Addressables-lépés elbukik („Unable to build with the current configuration”); a szkript ezt most ki is írja.
2. ✅ `build.yml` (GitHub): GameCI `unity-builder` WebGL-re, StandaloneLinux64-re és StandaloneWindows64-re, egyszerre egy
   licenchellyel; kérésre és `v*` tagekre. A GitLab a teszteknél marad.
3. ✅ Helyi WebGL-próba a mintatörténettel (nincs commitolva): a táblák az Addressablesből töltődnek be, a betűtípus megjelenik,
   egér és billentyűzet működik. Valódi hibát talált: a nyelvváltás `NullReferenceException`-t dobott, mert a
   player kiüríti a memóriából az előző locale tábláit, a UI-tábla érkezett meg elsőként, és a sort a már kiürített
   párbeszédtáblával rajzolta újra. Az editor soha nem ürít ki táblát, így a PlayMode-teszt ezt nem láthatta. Javítva a
   `StringTableLineLocalizer`-ben (kiürített tábla esetén a forrásszövegre esik vissza) és a `LocalizedDialogue`-ban (a UI-tábla
   megvárja a párbeszédtáblát, így a kettő egyszerre vált), regressziós teszttel.
4. ✅ WebGL-telepítés: [narrative.armands.dev](https://narrative.armands.dev), egy statikus assetekkel dolgozó Cloudflare Worker
   (`deploy/web/wrangler.toml`, `ci/deploy-web.sh`), a labs.armands.dev kísérleti kártyáiról linkelve.
5. ✅ Átvétel: minden befejezés játszható angolul és magyarul, billentyűzettel is.
   ✅ Automatizálva a WebGL-buildben: a `ci/webgl-acceptance.sh` fej nélküli Chromiumban, csak billentyűzettel lejátssza mind a 12
   befejezést, és a képernyőn megjelenő minden sort és választást összeveti a PO-katalógusokkal (764), képernyőképekkel.
   Kézzel: a szerző átnézte a telepített oldal képernyőképeit (olvashatóság, elrendezés, hangnem), 2026-12-08.

### 10. Dokumentáció
1. ✅ README: Mermaid-diagram (forgatókönyv → kulcsok → PO → fordítás → import → megjelenítési ellenőrzés → végigjátszási teszt → build),
   telepítés git-URL-ről (az Ink-integrációval együtt, amely nincs a Unity registryben), parancssori táblázat.
   Az MI-alapú QA mérési táblázata a `qwen3:8b`-futást tartalmazza (8.6. lépés).
2. ✅ „Saját munka és külső részek” szakasz: a rendszer, a kód, a tesztek, a történet szövege és a fordítás a szerző saját munkája;
   az Ink, a Unity-csomagok, a betűtípus és a GameCI külső részek, licencekkel; az MI-asszisztens szerepe.

### 11. Történetgenerátor (`tools/story-gen`)
Tervezés és alternatívák: [ADR 0010](adr/0010-story-generator-gated-by-the-pipeline.hu.md).
1. ✅ Brief-formátum (TOML) kötelező fordulópontokkal (beat), és egy minta-brief; az Ink-konvenciók a renderelőben élnek.
2. ✅ Vázlatlépés: jelenetgráf JSON-ként, kódban validálva (elérhetőség, befejezések, ágak, fordulópontok), még mielőtt bármi próza készülne.
3. ✅ Jelenetlépés: a modell beszélővel ellátott sorokat ad vissza JSON-ként; a kód Inkké rendereli `#speaker:`, `#ending:`,
   `#maxlen:` tagekkel; a kulcsokat a taggerre hagyja.
4. Ellenőrzések Unity nélkül: ✅ szerkezeti, hossz-, mondat-, ismétlés- és beszélőellenőrzések, egy átnézői hívás, valamint egy
   javítási hurok, amely körszám-korláttal visszaadja a hibákat a modellnek; ✅ a kész történetet az
   inklecate fordítja le (kapu, nem a javítási hurok része: a modell sorokat ad vissza, nem Inket).
5. Eredetiség: ✅ közhelylista; ✅ pontos kifejezésre és átfogalmazott mondatra irányuló webes keresés a jellegzetes tagmondatokra, valamint
   a modell cselekmény-ellenőrzése (`story-gen originality`, Brave Search API; a találat figyelmeztetés).
5a. ✅ Történetbiblia: opcionális `secret` a briefben; a modell először az igazságot, a nyomokat, a szereplők céljait és a
   befejezések jelentését írja meg; a vázlat ezeket jelenetekhez rendeli, minden jelenet ezek alapján készül, és az átnéző
   jelzi az ellentmondásokat; a befejező jeleneteket a jelentésükhöz képest is ellenőrzi.
5b. ✅ Második backend: Claude az Anthropic API-n keresztül (`--llm anthropic`), és `--fallback-llm`, hogy a futás ezen
   fejeződjön be, ha a Groq a napi limitjét jelzi; a fejléc megnevez minden modellt, amely a történet egy részét írta.
6. ✅ Eredetfejléc az `.ink`-ben (generátorverzió, modell, brief-hash, dátum, átnéző); válasz-gyorsítótár.
7. ✅ Tesztek ál-modellklienssel, mint a `translation-qa`-ban; a CI modell nélkül futtatja őket (`ci/story-gen.sh`).
8. ✅ Elejétől a végéig: brief → történet → tagger → export → magyar fordítás (✋) → ellenőrzések → WebGL-build.
   Eddig: a *Night Ferry* (`claude-opus-5-5`, a `briefs/night-ferry.toml` alapján, történetbibliával, `--knot-prefix ferry`;
   az első, az `openai/gpt-oss-120b` által biblia nélkül írt változat nem állt össze) a demó második története a
   *The Sunday Caller* mellett, egy történetmenüből választható; kulcsokkal ellátva, exportálva, inklecate-tel lefordítva, ellenőrizve és végigjátszva,
   WebGL-re buildelve. Magyar fordítás: az MI-asszisztens készítette az első változatot, a szerző nézte át, a referenciakészlet része.
   README: mi generált, mi a szerzőé, és egy futás mért költsége és ideje (story-gen README,
   *Measured runs*: körülbelül 5 perc, körülbelül 30 kérés, 1,04 USD Claude-on).

## Nyitott döntések
- Csomagazonosító: döntés: `dev.armands.narrative-pipeline` (a domainből), 2026-12-08.
- Licenc: a kód MIT; a történet szövege CC BY-NC 4.0 (döntés: 2026-12-07, `LICENSE-STORY.md`).
- Csereformátum: döntés: elsődlegesen PO (Poedit-barát), másodlagosan XLIFF, 2026-12-08.
- A WebGL-demó helye: döntés: narrative.armands.dev (2026-12-07), a többi demóhoz hasonlóan armands.dev-aldomainen.
- Render pipeline: döntés: Built-in (egyszerűbb, kisebb WebGL) az URP helyett, 2026-12-08.
- Történetgenerátor (11. lépés): modell vagy szolgáltatás. Döntés 2026-12-08-án: nincs rögzített választás, a `--model` mindig meg van adva;
  a Claude (`claude-opus-5-5`) írta a demótörténetet, és ez a `--fallback-llm` a Groq napi limitjére, míg
  az `openai/gpt-oss-120b` a Groqon az ingyenes lehetőség vázlatokhoz. Döntés: a generált történeteket az inklecate fordítja le a Unityn kívül.
  Döntés: a generált történet a demótörténet mellett van, egy történetmenüből választható.
