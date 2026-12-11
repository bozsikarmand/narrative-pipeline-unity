[English](0010-story-generator-gated-by-the-pipeline.md) · **Magyar**

# 0010. Történetgenerátor, amelynek kimenetét a pipeline kapuzza

- **Állapot:** Elfogadva
- **Döntés ideje:** 2026-12-07
- **Rögzítve:** 2026-12-07

**Röviden:** Egy különálló eszköz, a `tools/story-gen`, nyelvi modellel Ink-történetet ír egy leírásból (brief); minden
eredményt a meglévő ellenőrzések kapuznak, és a történet rögzíti, hogyan készült.

## Háttér

A demótörténet egy MI-asszisztenssel készült a szerző irányításával, majd a szerző szerkesztette és fordította le.
A szerző saját írásaként bemutatni pontatlan volna, a vegyes szerzőséget pedig nehéz pontosan megfogalmazni. Maga a
pipeline nem függ attól, ki írta a történetet: egy olyan Ink-fájlra van szüksége, amely követi a konvencióit.

Egy generátor kifejezetté és megismételhetővé teszi a szöveg eredetét. A nyelvi modell második felhasználását is
bemutatja a projektben a fordításellenőrzés ([ADR 0007](0007-ai-translation-qa-reports-only.hu.md)) mellett: ott a
modell csak jelez; itt ír, és gépek ellenőriznek mindent, amit ír.

## Megfontolt lehetőségek

| Lehetőség | Mellette | Ellene |
|---|---|---|
| A jelenlegi történet megtartása és szerzőségének leírása | Nincs új munka. | A szöveg sem a szerző írása, sem reprodukálhatóan generált; a leírás homályos marad. |
| A szerző egyedül ír egy új történetet | Egyértelmű szerzőség. | Idő; a projekt a pipeline-ról szól, nem a prózáról. |
| Egylépéses generálás csevegőmodellel | Gyors. | Nincs szerkezeti garancia, nincs megismételhetőség; az eredményt kézzel ellenőrzik, vagy sehogy. |
| **Strukturált folyamatú generátor, a pipeline ellenőrzéseivel kapuzva** | Egy briefből megismételhető; minden eredményt lefordítanak, bejárnak és hosszra ellenőriznek; az eredet rögzítve van. | Egy új, megépítendő és karbantartandó eszköz; a minőség a modelltől függ. |

## Döntés

A `tools/story-gen` megépítése: egy Python-eszköz a `translation-qa` stílusában: csak a standard könyvtárat
használja, bármely OpenAI-kompatibilis szerverrel működik, hőmérséklet- és seed-beállításokkal, lemezen tárolt
válasz-gyorsítótárral.

1. **Brief** (TOML): alaphelyzet, hangnem, célhossz, szereplők és beszélőazonosítók, a választások és befejezések
   száma, sorhosszkorlátok, valamint kerülendő dolgok (megnevezett művek, klisék, sztereotípiák).
2. **Vázlat:** a modell JSON-ként jelenetgráfot ad vissza. Mielőtt bármilyen próza készülne, kód validálja: minden
   jelenet elérhető, minden útvonal véget ér, a választások és befejezések száma a kértnek megfelelő.
3. **Jelenetek:** egyenként készülnek a vázlatból és az előző jelenetből, Inkként, a pipeline konvencióit követve
   (`#speaker:`, `#ending:`, `#maxlen:` a választásokon, soronként egy szöveg, az átirányítások külön sorban). A
   sorkulcsokat továbbra is a címkéző írja.
4. **Javítóciklus:** a fordítási hibák, a `StoryExplorer` által jelzett problémák (zsákutcák, elérhetetlen sorok,
   hiányzó befejezések) és a hossztúllépések korlátozott számú körben visszakerülnek a modellhez. Az a történet,
   amely ezután is elbukik, elutasításra kerül.
5. **Eredetiség-ellenőrzés:** a jellegzetes mondatokra pontos kifejezésként keres a weben; egy beállítható listán
   szereplő sablonos kifejezéseket elutasít.
6. **Eredet:** az `.ink` fejléce rögzíti a generátor verzióját, a modellt, a brief hash-ét és a dátumot.

A magyar fordítás emberi feladat marad; a fordításellenőrzés ugyanúgy ellenőrzi, mint eddig.

## Következmények

- A szerzőség pontosan megfogalmazható: a pipeline és a generátor a szerző tervezése; a történet szövege a szerző
  briefjéből generálódik, és ahol szerkesztették, a szerkesztések a szerzőéi.
- A tisztán gépileg generált szöveg számos joghatóságban nem élvezhet szerzői jogi védelmet, ami a történet
  licencéről szóló döntést is érinti.
- A javítóciklushoz Unityn kívüli Ink-fordító (inklecate) vagy batch módú Unity-futtatás kell; az előbbi gyorsabb, az
  utóbbihoz nem kell külön letöltés.
- A kis helyi modellek gyenge címkéket írtak a fordításellenőrzési mérésben; egy használható történethez valószínűleg
  nagyobb modell kell. Az alapértelmezett backend nyitott kérdés.
- A demó a teljes láncot bemutathatja: brief → generált történet → kulcsok → fordítás → ellenőrzések → build.

## Első szelet (2026-12-07)

A megépített változat négy ponton tér el a döntéstől:

- **A modell soha nem ír Inket.** JSON-ként beszélővel ellátott sorokat ad vissza; az Inket kód állítja elő. Érvénytelen
  Ink-szintaxis így nem fordulhat elő, ezért az Ink-fordító nem része a javítóciklusnak. Egyszer fut, a kész
  történeten, kapuként: az inklecate (az Ink parancssori fordítója; azért esett rá a választás a batch módú Unityvel szemben,
  mert nem kell hozzá licenc, és másodpercek alatt lefut) bármilyen hiba esetén elbuktatja a futást. A
  CI letölt egy rögzített inklecate-kiadást, és lefordítja a demó minden generált történetét.
- **Több sorellenőrzés kódban:** teljes mondatok, minimális hossz, nincs ismétlődő vagy majdnem ismétlődő sor
  (szótövesített szóátfedés, vagy egy átvett hatszavas kifejezés), nincs narrációnak ható szereplői sor, nincs első
  személyű narrátori sor. Minden üzenet megnevezi a kiutat, mert a kis modellek különben két hiba között ingadoznak.
- **Egy átnézői hívás** minden jelenetet elolvas azért, amit a kód nem lát: egy sor, amely nem illik a beszélőjéhez,
  egy kétszer bemutatott esemény. Tanácsot ad, de nem kapuz; amit az utolsó kör után is jelez, azt figyelmeztetésként
  írja ki.
- **Még nem készült el:** az eredetiség webes keresése (5. lépés) és a pipeline-on végigmenő teljes futtatás (azóta
  mindkettő elkészült; lásd alább).

Próbafuttatások a mintabrieffel: a `qwen3:8b` (helyi) gyakran nem tudott követni egy javítási üzenetet, például egy
103 karakteres sor lerövidítését, öt körön belül. Az `openai/gpt-oss-120b` a Groqon, alacsony érvelési szinten (reasoning
effort) írva és magas szinten átnézve, egy teljes történetet készített, amelyben kb. 40 sorból kettőt-hármat még
emberi kéznek kellett szerkesztenie. A Groq ingyenes csomagja ennél a modellnél napi 200 000 tokent enged, ami kb.
három-öt teljes futtatás az átnézővel.

## Történetbiblia (2026-12-08)

Az első *Night Ferry* minden ellenőrzésen átment, és mégsem állt össze: minden jelenet a vázlatból és az előző jelenet
végéből készült, így a modell olyan utalásokat talált ki, amelyeket egyetlen későbbi jelenet sem használt fel, maga a
brief pedig nem adott olyan igazságot, amelyhez igazodni lehetett volna. Két változtatás következett:

- **Egy opcionális `secret` a briefben** és egy **történetbiblia**-lépés a vázlat előtt: az igazság, néhány konkrét
  nyom, hogy az egyes szereplők mit akarnak, mit tudnak és mit titkolnak, és hogy az egyes befejezések mit jelentenek.
  A kód ezt is úgy ellenőrzi, mint bármely más választ. A vázlat minden jelenetnek célt ad, minden nyomot egy
  jelenethez rendel, és minden befejezésnek egy jelentést ad; minden jelenet a bibliát szem előtt tartva készül, az
  átnéző pedig a bibliának ellentmondó sorokat is jelzi.
- **Gazdagabb brief** a demótörténethez (`briefs/night-ferry.toml`): három szereplő, öt fordulópont, három választási
  pont és három befejezés.

A bibliával készült első futtatásnak koherens volt a közepe, de gyengék a befejezései: kettő hasonlóan hatott, egy
pedig ellentmondott a saját jelentésének. Egy befejező jelenet most azt is megkapja, mit jelentenek a többi
befejezések, az átnéző pedig a jelentéséhez méri (ez a problémák negyedik fajtája, amely a jelenet utolsó sorát idézi).

Megfontolva, de nem választva: az eddigi teljes történet átadása minden jelenetnek (több token a Groq ingyenes
csomagjában, és nem ad a modellnek olyan igazságot, amelyre célozhat); egy záró, teljes történetre kiterjedő átnézési
kör (utólag találja meg az ellentmondásokat, amikor a biblia a legtöbbjüket eleve megelőzi). `secret` nélkül a
vázlat promptja változatlan (egy teszt ellenőrzi), így egy ilyen elem nélküli brief a korábbiak szerint tervez.

## Második modell ugyanazon interfész mögött (2026-12-08)

A Groq ingyenes csomagja nagyjából napi egy teljes futtatást enged, és az a futtatás, amely félúton éri el a korlátot,
félig megírt történetet hagy maga után. Az `--llm anthropic` a hivatalos Anthropic SDK-n keresztül hozzáadja a
Claude-ot (opcionális függőség, tokenenként fizetős), a `--fallback-llm` pedig ezen folytatja a futtatást, amint az
első szerver jelzi a korlátját. Minden lépés, ellenőrzés és a gyorsítótár ugyanaz marad; csak a kliens más. Az
eredetet rögzítő fejléc minden modellt megnevez, amely a történet valamely részét írta.

Megfontolva, de nem választva: a Claude Code CLI vezérlése Pro- vagy Max-előfizetéssel. Ennek bejelentkezése a Claude
Code szokásos használatára szolgál, és egy nyilvános tárolóban lévő eszköznek amúgy is a felhasználó saját API-kulcsával
kell futnia.

## Eredetiség-keresés (2026-12-08)

A `story-gen originality` (és a `write --originality-search brave`) egy történet legjellegzetesebb tagmondataira –
írásjelek közötti, legalább hatszavas szakaszokra – pontos kifejezésként keres a Brave Search API-val, és jelzi azt az
oldalt, amelynek címe vagy kivonata ugyanazokat a szavakat ugyanabban a sorrendben tartalmazza. A tartalmas szavaikra
idézőjelek nélkül is keres, és átfogalmazásként jelzi azt a kivonatbeli mondatot, amely a hosszabbik tartalmas
szavainak többségét tartalmazza. Egy harmadik ellenőrzés egy modellt kérdez meg arról, hogy a cselekmény konkrét
részletekben követ-e egy ismert művet (`--model` vagy `write --plot-check`): a szöveges keresés nem lát egy
újramesélt cselekményt. Minden találat figyelmeztetés, nem kapu: a szerző dönt. Egy kontrolltörténetet – Poe egy
átfogalmazott sorát és a *The Monkey's Paw* más szavakkal újramesélve – mindkét új ellenőrzés elkapott. A Brave
választásának oka, hogy havi kreditje kb. 1000 keresést fedez, ami több tucat történethez elég, és saját indexe van.
Megfontolva, de nem választva: a Google Custom Search JSON API (új ügyfelek számára lezárva, 2027-01-01-jén
megszűnik), a Bing Search API (kivezetve), valamint a plágiumkereső szolgáltatások, például a Copyleaks vagy a Winston
AI, amelyek az átfogalmazásokat is megtalálják, de csak kis vagy egyszeri ingyenes kreditet adnak, és megtartják a
beküldött szöveget; egy egyszeri, kézi ellenőrzéshez továbbra is szóba jöhetnek.
