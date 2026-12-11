[English](0006-exhaustive-branch-exploration.md) · **Magyar**

# 0006. Minden ág bejárása forgatókönyvezett végigjátszások helyett

- **Állapot:** Elfogadva
- **Döntés ideje:** 2026-12-03 (`2cf7aba`, 5. lépés)
- **Rögzítve:** 2026-12-05

**Röviden:** Egy bejáró minden pushnál a történet minden választását lejátssza, kézzel írt tesztútvonalak helyett.

## Háttér

Egy elágazó történetnek több útvonala van, mint amennyit bárki újrajátszik egy kiadás előtt, és a ritkán választott
ágakban rejtőznek a zsákutcák, a hibás feltételek és a fordítatlan sorok. Az Ink-fordító elkapja a szintaktikai
hibákat és a hiányzó átirányításokat, de nem veszi észre azt az ágat, amelynek feltétele soha nem lehet igaz, a kiút
nélküli hurkot, vagy azt a sort, amely csak egy nyelven hibás.

## Megfontolt lehetőségek

| Lehetőség | Mellette | Ellene |
|---|---|---|
| Kézi végigjátszások | Megtalálja a hangulati és tempóbeli problémákat. | Lassú; a lefedettség a fegyelemtől függ; nem ismételhető meg minden pushnál. |
| Forgatókönyvezett tesztútvonalak (tesztenként egy választáslista) | Egyszerű; dokumentálja a fontos útvonalakat. | Minden útvonalat kézzel kell megírni, és elavul, amikor a történet változik; csak azt fedi le, amire valaki gondolt. |
| Véletlenszerű játék (monkey testing) | Olcsó; megtalálja az összeomlásokat. | A lefedettség valószínűségi; a hibák nehezen reprodukálhatók. |
| **Minden választás szisztematikus bejárása** | Minden elérhető sor és választás sorra kerül, minden nyelven, minden pushnál; nincs útvonalankénti karbantartandó teszt. | Az útvonalak száma robbanásszerűen nőhet; hurokvédelem kell. A hangulatról semmit nem mond. |

## Döntés

A `StoryExplorer` mélységi bejárással halad végig a történeten. Minden választási pontnál elmenti az Ink-állapotot
(`state.ToJson()`), követ egy választást, majd a következőhöz visszaállítja az állapotot. Jelzi:

- a zsákutcákat (nincs választás és nincs `END`), az Ink futásidejű hibáit, az üres szöveget, valamint a kulcs nélküli
  vagy több kulccsal rendelkező sorokat és választásokat;
- a kiút nélküli hurkokat (állapotgráf, a befejezésektől visszafelé számított elérhetőséggel);
- azokat a sorokat és választásokat, amelyek léteznek a forrásban, de soha nem érhetők el;
- minden befejezést (`#ending:` címke), azzal együtt, hogy hány útvonal vezet hozzá, és melyik a legrövidebb.

A meglátogatott állapotokat a felkínált választások és a változók értékei azonosítják, mélységi és állapotszám-korláttal,
így egy olyan történet, amely ugyanabba a helyzetbe tér vissza, nem kerül kétszer bejárásra.

A `PlaythroughChecks` az editorban futtatja a bejárót, minden elért sort minden nyelven lokalizál, és átadja a
megjelenítési ellenőrzésnek ([ADR 0004](0004-render-check-with-real-ui.hu.md)). Megírja az `artifacts/playthrough.md`
fájlt, a `#screenshot` címkéjű sorokról pedig nyelvenként egy képernyőképet.

Ezen felül egy forgatókönyvezett PlayMode-teszt csak billentyűzettel lejátssza a valódi Boot jelenetet minden
befejezésig, és a menüben nyelvet vált: a UI-t és a bevitelt teszteli, amelyekhez a bejáró nem nyúl.

## Következmények

- Nincsenek útvonalankénti karbantartandó tesztek: egy új ágat a következő futás lefed.
- A bejáró motorfüggetlen (csak az Ink futtatókörnyezetet használja), így ugyanaz a kód fut EditMode-ban, PlayMode-ban
  és a lejátszóban. A projektszintű ellenőrzés EditMode-teszt, mert editor-API-kra van szüksége (String
  Table-gyűjtemény, prefab, fordító).
- A képernyőképekhez grafikus eszköz kell: `-nographics` alatt a kép kimarad; a CI OpenGLCore-on rendereli őket
  (GitHubon GameCI, GitLabon `xvfb-run`).
- Nagy történetek elérhetik az állapotszám-korlátot; a jelentés ekkor ezt közli, ahelyett hogy sikeresnek minősülne.
- A bejárás bizonyítja, hogy minden sor elérhető, van kulcsa, és elfér. Azt nem bizonyítja, hogy a történet jó: az
  továbbra is ember feladata.
