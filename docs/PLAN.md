# narrative-pipeline-unity: megvalósítási terv

Állapot: 2026-12-03. Editor: **Unity 6.6.11f1** (nem LTS); a **6.7 LTS** megjelenésekor frissítünk rá
(döntés 2026-12-03; a 6.3 LTS lett volna az alternatíva). GameCI-image (`unityci/editor:ubuntu-<ver>-<modul>-4`) mindkettőhöz van.

## Környezet (gépállapot 2026-12-03)

| Elem | Állapot | Teendő |
|---|---|---|
| Ubuntu 26.04.1 LTS | Hivatalosan a Unity csak a 22.04/24.04-et támogatja | Ha az Editor nem indul, a fallback egy 24.04-es distrobox |
| Unity Hub | telepítve (`/usr/bin/unityhub`) | — |
| Unity CLI 1.2.0 | telepítve (`~/.local/bin/unity`) | build, teszt, projektlétrehozás parancssorból |
| Unity Editor 6000.6.11f1 | telepítve: Web, Linux IL2CPP, Windows Mono | — |
| Licenc | Unity Personal, aktív | GameCI-hez külön secretként |
| GPU: Radeon RX 5500 (Mesa) | rendben | — |
| .NET SDK | nincs | `dotnet-sdk-8.0` vagy újabb, csak az IDE-hez (VS Code C# Dev Kit) |
| Python 3.14, git, gh | van | AI-QA-hoz `uv` |
| Ollama | nincs | csak a 8. lépésnél (vagy Groq free kulcs) |

## Repó váza

A repó gyökere maga a mintaprojekt; a csomag beágyazott UPM-csomag, így git-URL-lel külön is telepíthető
(`...git?path=Packages/dev.armands.narrative-pipeline`).

```
narrative-pipeline-unity/
├─ Assets/
│  ├─ Demo/
│  │  ├─ Story/            story.ink (+ fordított .json), a felhasználó szövege
│  │  ├─ Localization/     String Tables (en, hu), Locale assetek
│  │  ├─ Fonts/            TMP font assetek (latin-ext: ő, ű), fallback lánc
│  │  ├─ UI/               szövegközpontú dialógus-prefab, beállítások menü
│  │  ├─ Scenes/           Boot, Story
│  │  └─ ThirdParty/       CC0 assetek + LICENSE-ok (ha lesz)
│  └─ Tests/
│     ├─ EditMode/         Demo.Tests.EditMode.asmdef
│     └─ PlayMode/         Demo.Tests.PlayMode.asmdef (végigjátszás, képernyőképek)
├─ Packages/
│  ├─ manifest.json
│  └─ dev.armands.narrative-pipeline/
│     ├─ package.json
│     ├─ Runtime/          NarrativePipeline.Runtime.asmdef
│     │  ├─ DialogueRunner.cs        Ink Story léptetése, eseményekkel
│     │  ├─ LineKey.cs               #id:-tag feldolgozása, beszélő/jelenet metaadat
│     │  ├─ LocalizedLineProvider.cs Localization StringTable-lookup + fallback
│     │  └─ Accessibility/           szövegsebesség, betűméret, kontraszt, azonnali szöveg
│     ├─ Editor/           NarrativePipeline.Editor.asmdef
│     │  ├─ InkLineTagger.cs         hiányzó #id: tagek beírása az .ink forrásba
│     │  ├─ PoExporter.cs / PoImporter.cs
│     │  ├─ XliffBridge.cs           a Localization beépített XLIFF-jére épít
│     │  ├─ Validation/
│     │  │  ├─ PlaceholderCheck.cs   {0}, <i>, Ink-tagek egyezése
│     │  │  └─ RenderCheck.cs        TMP-render: túlcsordulás, hiányzó glifa, hiányzó kulcs
│     │  └─ Cli.cs                   -executeMethod belépési pontok a CI-hez
│     ├─ Tests/
│     │  ├─ Editor/        egységtesztek (tagger, PO round-trip, placeholder)
│     │  └─ Runtime/       runner-tesztek kis fixture-sztorival
│     ├─ Samples~/Minimal/ minimális példa a csomaghoz
│     ├─ README.md, CHANGELOG.md, LICENSE.md
├─ tools/translation-qa/   Python (uv): AI-alapú fordítási QA, offline
│  ├─ pyproject.toml
│  ├─ src/translation_qa/  po_reader, glossary, checks, llm_client (OpenAI-kompatibilis: Ollama/Groq)
│  ├─ golden/              szándékosan elrontott fordítások + címkék (JSONL)
│  ├─ glossary.yaml
│  └─ tests/
├─ localization/           a PO-fájlok (en.pot, hu.po) – ez a forrás-igazság a fordításhoz
├─ .github/workflows/
│  ├─ test.yml             GameCI unity-test-runner (EditMode + PlayMode), riport artifact
│  ├─ build.yml            GameCI unity-builder: Win64, Linux64, WebGL
│  ├─ loc-check.yml        CLI: tagger --check, placeholder, render-check
│  └─ qa.yml               translation-qa pytest + golden-eval (LLM nélküli részek)
├─ ProjectSettings/
├─ docs/                   PLAN.md, architektúra, képernyőképek
├─ .gitignore (Unity), .gitattributes (LFS: képek, fontok), .editorconfig
└─ README.md               Mermaid-ábra, saját munka vs. külső asset, AI-asszisztens szerepe
```

## Lépések

Minden lépés végén: zöld CI és egy commit. A ✋ a felhasználó saját teendője.

### 0. Környezet
1. ✅ Hub, Unity CLI, Editor 6.6.11f1, Personal licenc.
2. ✅ Modulok: Web, Linux IL2CPP, Windows Mono. ✅ Füstpróba: projekt batch módban létrejön, Linux build sikeres.
3. Ha 26.04-en gond van: distrobox Ubuntu 24.04 image, abban Hub + Editor.
4. `dotnet-sdk`, VS Code C# Dev Kit + Unity bővítmény.

### 1. Váz és CI-gerinc
1. ✅ Új, üres Built-in projekt a repó helyén (`Unity -batchmode -createProject`, mert a CLI csak URP-sablont kínál), Boot jelenettel a build-listán.
2. ✅ Csomagok a `manifest.json`-ba: `com.unity.localization`, `com.unity.ugui` (TMP benne van), `com.unity.inputsystem`,
   `com.unity.test-framework`, Ink: `https://github.com/inkle/ink-unity-integration.git#upm`.
3. ✅ Beágyazott csomag + asmdef-ek, egy triviális EditMode- és PlayMode-teszt.
4. ✅ `git init` (LFS egyelőre nincs: a git-lfs nincs telepítve, és kevés bináris asset várható), `.gitignore`, `.gitattributes`. ✅ GitHub- és GitLab-repó, remote: `origin`, `gitlab`.
5. ✅ GameCI licenc a **saját Unity-fiókkal** (döntés 2026-12-03; a külön CI-fiókot elvetettük). GitHub: `UNITY_LICENSE`, `UNITY_EMAIL`, `UNITY_PASSWORD`; GitLab: `UNITY_SERIAL`, `UNITY_EMAIL`, `UNITY_PASSWORD` (masked + protected). Lépések: [CI.md](CI.md). A titok nem kerül a chatbe.
6. ✅ `test.yml` (GitHub) és `.gitlab-ci.yml` (GitLab) zöld (2026-12-03, `027b14c`) (Library-cache-sel). Helyben ugyanez: `unity test`.
7. Amikor kijön a 6.7 LTS: `unity install`, projektfrissítés, `ProjectVersion.txt` és CI-image-verzió átírása egy commitban.

### 2. Ink-futtató és stabil kulcsok
1. ✅ Kulcsséma: minden sor és választás `#id:<knot>_<nnn>` taggel; beszélő `#speaker:`, jelenet = a kulcs előtagja.
   A tagek elhelyezését az Ink-fordítóval kimértük (divert előtt; `* [..]` zárójelen belül; vegyes választás: két kulcs).
2. ✅ `InkLineTagger`: hiányzó kulcsok beírása, duplikátum (több fájlon át), figyelmeztetés mid-line divertre és
   inline alternatívára; menüpont + `-executeMethod ...InkLineTaggerCommands.RunFromCommandLine [-inkRoot] [-check]`.
3. ✅ `DialogueSession` (motorfüggetlen: Continue/ContinueToText/Choose/ChooseByKey, Save/LoadState, `KeyIssue`)
   és `DialogueRunner` MonoBehaviour (`LineShown`, `ChoicesShown`, `Ended`).
4. ✅ Tesztek: tagger-szabályok, session, runner (PlayMode), és integrációs teszt: a tagelt fixture lefordul, és
   minden ág minden sora és választása pontosan egy ismert kulcsot visz.
5. ✅ A `-check` a 4. lépés `LocalizationChecks` futásának része (CI-ben EditMode-tesztként).

### 3. Lokalizációs pipeline: kinyerés és visszatöltés
1. ✅ `InkStringExtractor` + közös `InkLineScanner` (ugyanazokat a sorokat látja, mint a tagger): kulcsonként a látható szöveg
   (`{változó}` helykitöltő marad), beszélő, jelenet, előző sor, `#maxlen:`, forráshely.
2. ✅ `PoDocument` (olvasó/író, escape, többsoros string, flag, `#|`, `#~`) és `PoCatalog`: `.pot` építése, msgmerge-szerű
   összefésülés (változott forrás → fuzzy + előző msgid; törölt kulcs → obsolete).
3. ✅ `StringTableSync`: forrástábla az .ink-ből (+ kontextus `Comment` metaadatként), fordítás a `.po`-ból; üres és fuzzy kimarad.
   `LocalizationProject`: settings, locale-ok, gyűjtemény létrehozása. Parancsok: Export (`-check`), Import, XLIFF 1.2.
4. ✅ Futásidő: `StringTableLineLocalizer` (betöltött táblából, WebGL-kompatibilisen; `{változó}` az Ink-változókból; hiány → Ink-szöveg + esemény).
5. ✅ Tesztek: PO round-trip, kinyerés, merge, tábla-szinkron, és teljes kör memóriában (forrás → pot → po → tábla → magyar futás).
   CLI-próbafutás valódi assetekkel (export, tag, import, XLIFF), utána a próbaassetek eltávolítva.
6. A valódi `Dialogue` gyűjtemény és a `localization/dialogue.pot` a történettel (7. lépés) jön létre; az `Export -check`
   ✅ a 4. lépés `LocalizationChecks` futásában van.

### 4. Ellenőrzések: helykitöltők és render
1. ✅ `TranslationChecks`: `{változó}` és rich-text tagek multihalmaza forrás és fordítás között, rossz tag-egymásba ágyazás,
   `#maxlen:` (látható karakterek), szélső szóköz (figyelmeztetés); katalógusszinten elavult msgid, lefordítatlan és fuzzy.
2. ✅ `RenderCheck` (EditMode, batchmode-ban is fut): a valódi `DialogueBoxView` prefabot példányosítja, minden szöveget
   minden betűméret-fokozaton (1×, 1,25×, 1,5×) lemér (`GetPreferredValues` a doboz magasságához), hiányzó glifák
   (`HasCharacters` a fallback-lánccal), üres szöveg; `{változó}` helyén széles mintaszöveg.
3. ✅ `LocalizationChecks`: kulcsok (tagger `-check`) + `.pot`/`.po` naprakészség (`Export -check`) + fordítások + render,
   menüpont és `-executeMethod NarrativePipeline.Editor.LocalizationChecks.RunFromCommandLine [-dialogueView ...]`.
4. ✅ Demó-assetek: Atkinson Hyperlegible Next SDF font (OFL), TMP Essentials, `DialogueBox.prefab` (`DemoAssetBuilder`).
5. ✅ Elfogadási próba (`Assets/Tests/EditMode/DemoContentTests`): szándékosan túl hosszú magyar sor → piros, normál sor → zöld;
   a magyar ékezetek a fontban vannak. A projekt teljes tartalma is itt fut a `LocalizationChecks`-en.
   Döntés: külön `loc-check` CI-job helyett EditMode-teszt, mert így nem kell második licenc-aktiválás.
   Az első valódi futás hibát is fogott: a választógomb 1,5×-nél nem fért el (76 → 96 px).

### 5. Automatikus végigjátszás-teszt
1. ✅ `StoryExplorer` (runtime, motorfüggetlen): mélységi bejárás minden választási ponton (`state.ToJson()` mentés/visszaállítás).
   Hibát jelez zsákutcára (nincs választás, de nincs END), Ink-futásidejű hibára, üres vagy kulcs nélküli szövegre,
   kijárat nélküli ciklusra (állapotgráf, visszafelé elérhetőség) és elérhetetlen sorra vagy választásra a forráshoz képest.
   Ciklusvédelem: állapotkulcs (felkínált választások + változók), mélység- és állapotkorlát.
   Befejezések: `#ending:` tag vagy az utolsó sor kulcsa, darabszám és legrövidebb út.
2. ✅ `PlaythroughChecks` (editor): a fő `.ink` fájlok fordítása forrásból (`INCLUDE`-dal), bejárás, minden sor és választás
   minden nyelven a String Table-ből (kitöltött `{változó}`-kkal) a `RenderCheck`-en, `#screenshot` sorokról PNG nyelvenként,
   `artifacts/playthrough.md` riport. Menüpont és `-executeMethod NarrativePipeline.Editor.PlaythroughChecks.RunFromCommandLine`.
3. ✅ Képernyőkép: `ViewCapture` (kamera + Screen Space - Camera canvas → RenderTexture). Kipróbálva:
   `-nographics` mellett nincs grafikus eszköz (`Null`), a teszt kihagyja a képet; nélküle (OpenGLCore) a kép jó.
   CI-ben mindkét helyen van kép: GameCI (GitHub) OpenGLCore, GitLab `xvfb-run` alatt OpenGLCore; a PNG az artifactban.
4. ✅ NUnit-riport (CI artifact) + `artifacts/playthrough.md` + `artifacts/screenshots/<nyelv>/<kulcs>.png`.
5. ✅ Tesztek: a bejáró fixture-sztorikkal, `ViewCapture` PlayMode-ban, projektszinten `DemoPlaythroughTests`.
   Döntés: a projekt végigjátszás-tesztje EditMode-teszt, mert editor-API-kat használ (String Table gyűjtemény, prefab, fordító);
   a bejáró motorfüggetlen, PlayMode-ban ugyanúgy fut.
   Próbafutás kétnyelvű ideiglenes sztorival: 2 befejezés, magyar képernyőkép kitöltött változóval; a szándékos zsákutcát
   és az elérhetetlen jelenetet jelezte. A próbaassetek utána törölve.
6. ✅ Mellékhatás javítva: a mérés és a rajzolás glifákat írt a dinamikus font assetbe (git-zaj). A `DynamicFontGuard` utána
   visszaüríti az eldobható dinamikus fontokat.

### 6. UI és akadálymentesség
1. ✅ Szövegközpontú dialógus-UI (TMP): dialógusdoboz, fölötte a választások, beállításgomb, kattintásra továbblépő háttér.
   Egy forrásból készül: a `DefaultDialogueUI` kódból építi, ebből lesznek a demó prefabjai (`DemoAssetBuilder`), és
   ezt használják a tesztek is. A Boot jelenet is generált (kamera, canvas, Input System event system, logika).
2. ✅ `DialoguePresenter`: gépelési effekt (`TextReveal`, első gombnyomás befejezi), továbblépés (Space, Enter, A gomb,
   kattintás), választás nyilakkal / d-paddal / 1–9 / egérrel. Az egérrel rámutatás is fókuszt ad.
   Védelmek a dupla léptetés ellen: választás vagy menüzárás után ugyanabban a képkockában nincs továbblépés, és amíg a
   „tovább” gomb le van nyomva, az épp megjelent választás nem fogad bemenetet (az A és az Enter a UI submit is).
3. ✅ Beállításmenü (Esc / Start; `OptionStepper` sorok balra–jobbra): szövegsebesség (lassú, normál, gyors, azonnali),
   betűméret (100/125/150%, ugyanazok a fokozatok, mint a render-checkben), magas kontraszt (fekete-fehér, sárga fókusz),
   nyelv. Jól látható fókuszkeret (`SelectionOutline`), PlayerPrefs-mentés (`ReaderSettings`).
4. ✅ `LocalizedDialogue`: Unity Localization-híd. Nyelvlista, mentett nyelv, a `Dialogue` tábla aszinkron betöltése
   (WebGL-kompatibilis); az opcionális `UI` táblából a menü szövegei. Localization-beállítás nélkül az Ink-szöveg látszik.
5. ✅ PlayMode-tesztek virtuális eszközökkel (`InputTestFixture`): teljes végigjátszás csak billentyűzettel, csak vezérlővel,
   számbillentyűs választás, a menü kezelése billentyűzettel, azonnali szöveg.
   A teszt közben két valódi hibát fogott: a menüsorok eseményei nem kötődtek be kódból épített UI-nál, és az A gomb
   a sor befejezésével együtt az első választást is kiválasztotta.
6. A valódi Boot jelenet végigjátszása billentyűzettel a történettel (7. lépés) együtt, amikor már van `story.json`.

### 7. A történet ✋
1. ✋ A felhasználó megírja angolul (5–8 perc, 2–3 választás, legalább két befejezés), Inkben.
2. Tagger → `en.pot` → ✋ magyar fordítás (Poedit) → import → render- és végigjátszás-teszt mindkét nyelven.
3. Grafika csak ha kell: CC0 (Kenney), licenc a `ThirdParty/`-ben és a README-ben.

### 8. AI-alapú fordítási QA (`tools/translation-qa`)
1. PO-párok beolvasása kontextussal; determinisztikus ellenőrzések előbb (glosszárium-szóegyezés).
2. LLM-ellenőrzések OpenAI-kompatibilis kliensen át (Ollama helyben vagy Groq free): megszólítás (tegezés/magázás)
   szereplőnként, hangnemváltás, kimaradt jelentés. Kimenet: JSON-riport, a fordítást nem írja át.
3. Golden set: a valódi fordításból szándékosan elrontott változatok, kategóriacímkékkel (JSONL).
4. `eval` parancs: precision/recall kategóriánként → README-táblázat. A CI-ben csak az LLM nélküli tesztek futnak.

### 9. Buildek és demó
1. `build.yml`: StandaloneWindows64, StandaloneLinux64, WebGL (tömörítés: Gzip vagy Brotli + itch-kompatibilis beállítás).
2. WebGL-telepítés: itch.io (butler, ✋ `BUTLER_API_KEY`) vagy armands.dev (statikus feltöltés).
3. Kézi elfogadás: minden befejezés végigjátszható angolul és magyarul, billentyűzettel is.

### 10. Dokumentáció
1. README: Mermaid-ábra (forgatókönyv → kulcsok → PO → fordítás → visszatöltés → render-ellenőrzés → végigjátszás-teszt → build),
   telepítés git-URL-lel, CLI-használat, AI-QA-mérés.
2. „Saját munka és külső elemek” szakasz: rendszer, kód, tesztek, szöveg és fordítás a sajátom; assetek és Ink külső,
   licenccel; a projekt AI-asszisztenssel épült.

## Nyitott döntések
- Csomagazonosító: `dev.armands.narrative-pipeline` (a domainből) – megfelel?
- Licenc: kód MIT; a történet szövege külön (pl. CC BY-NC 4.0)?
- Elsődleges csereformátum: PO (Poedit-barát) javasolt, XLIFF másodlagos.
- WebGL-demó helye: itch.io vagy armands.dev.
- Render pipeline: Built-in (egyszerűbb, kisebb WebGL) javasolt URP helyett.
