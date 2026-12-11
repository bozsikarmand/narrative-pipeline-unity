[English](0001-ink-as-script-format.md) · **Magyar**

# 0001. Az Ink mint forgatókönyv-formátum

- **Állapot:** Elfogadva
- **Döntés ideje:** 2026-12-03 (`758ed46`, projektváz)
- **Rögzítve:** 2026-12-05

**Röviden:** A történet Inkben készül; a pipeline adja hozzá azt a lokalizációs réteget, amely az Inkből hiányzik.

## Háttér

A demó egy rövid, elágazó történet, amelyet egy író ír, és legalább egy nyelvre lefordítanak. A forgatókönyv
formátuma meghatározza, hogyan dolgozik az író, hogyan jelennek meg a változások a verziókezelőben, és a lokalizációs
réteg mekkora részét kell megépíteni.

Követelmények:

- egyszerű szöveg, amely gitben tisztán diffelhető és merge-elhető;
- elágazások, változók és feltételek kód nélkül;
- olyan futtatókörnyezet, amely működik a Unity lejátszó buildjeiben, a WebGL-t is beleértve;
- motorfüggetlen futtatókörnyezet, hogy a történet jeleneten kívül is lejátszható és ellenőrizhető legyen;
- ingyenes és nyílt forráskódú.

## Megfontolt lehetőségek

| Lehetőség | Mellette | Ellene |
|---|---|---|
| **Ink** (inkle) | Egyszerű szöveg, íróbarát szintaxis; Inky szerkesztő az íráshoz és kipróbáláshoz; a fordító és a futtatókörnyezet MIT-licencű, és Unityben fut, WebGL-en is; a futtatókörnyezet tiszta C#, jelenetfüggőség nélkül. | Nincsenek sorazonosítói és saját lokalizációs támogatása; nincs a Unity csomagregisztrijében. |
| **Yarn Spinner** | Elsősorban Unityre készült; beépített sorazonosítói és lokalizációs munkafolyamata van. | A pipeline nagy része, amelyről ez a projekt szól, tervezés helyett konfiguráció lenne. |
| Vizuális csomópont-szerkesztők (Articy:draft, Dialogue System for Unity) | Sok narratív tervező ismeri őket; gazdag metaadatok. | Fizetősek; bináris vagy eszközspecifikus projektfájlok, amelyek rosszul diffelhetők; nehézkesebbek, mint amit egy rövid demó igényel. |
| Saját formátum (JSON, YAML, CSV) | Teljes kontroll. | Elemzőt, írási eszközt és elágazási logikát kell építeni és karbantartani, rosszabb írási élményért. |

## Döntés

A forgatókönyv Inkben készül, a hivatalos Unity-integrációval git-függőségként
(`https://github.com/inkle/ink-unity-integration.git#upm`).

A hiányzó részeket (stabil sorkulcsok, PO-export és -import, ellenőrzések) a csomag adja hozzá. Éppen ez a hiány a
választás oka: a Yarn Spinner a lokalizációs részt eleve megoldotta volna, a projekt pedig azért létezik, hogy ezt a
réteget megtervezze és tesztelje.

## Következmények

- A sorkulcsokat a pipeline Ink-címkékként adja hozzá ([ADR 0002](0002-stable-line-keys-in-source.hu.md)).
- Az Ink megenged olyan szerkezeteket, amelyek nem képezhetők le soronként egy fordítható szövegre (soron belüli
  alternatívák, átirányítás előtti szöveg). A csomag README-jében leírt írási konvenciók ezeket kizárják, a címkéző
  figyelmeztet rájuk, a végigjátszási ellenőrzések pedig jeleznek minden olyan sort, amelynek nincs kulcsa, vagy több is van.
- A `DialogueSession` és a `StoryExplorer` kizárólag az Ink futtatókörnyezetre épül, így ugyanaz az ágbejárás fut az
  editoros ellenőrzésekben, a PlayMode-tesztekben és a lejátszóban.
- A csomag telepítéséhez két git-URL kell a `manifest.json`-ban (lásd a gyökérkönyvtári README-t).
- Batch módban az Ink nem fordul le mentéskor, ahogy az editorban, ezért a csomagnak saját fordítási parancsa van,
  elavultfájl-ellenőrzéssel.
