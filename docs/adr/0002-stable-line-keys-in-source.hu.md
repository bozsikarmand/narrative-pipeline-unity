[English](0002-stable-line-keys-in-source.md) · **Magyar**

# 0002. Stabil sorkulcsok az Ink-forrásba írva

- **Állapot:** Elfogadva
- **Döntés ideje:** 2026-12-03 (`86a466a`, 2. lépés)
- **Rögzítve:** 2026-12-05

**Röviden:** Minden sor egy `#id:` kulcsot kap, amelyet egyszer írnak az `.ink` fájlba, és soha nem számoznak újra, így a fordítások bármilyen szerkesztés után követik a sort.

## Háttér

Minden sornak és választásnak olyan azonosító kell, amely összeköti a fordításaival, a képernyőképeivel és a
teszteredményeivel. Az azonosítónak túl kell élnie a forgatókönyv szerkesztéseit: egy sor átfogalmazását, elé
beszúrt sorokat, egy jelenet áthelyezését, egy knot szétbontását. Ha nem éli túl, a fordítások elvesznek, vagy ami
rosszabb, rossz sorhoz kapcsolódnak.

## Megfontolt lehetőségek

| Lehetőség | Mi történik, ha a forgatókönyv változik |
|---|---|
| A sor szövegének hash-e | Bármilyen átfogalmazás új kulcsot ad: a fordítás elvész ahelyett, hogy átnézésre jelölnék. Két azonos sor ütközik. |
| Pozíció (fájl, sorszám vagy Ink-útvonal) | Egy sor beszúrása az utána következő összes kulcsot eltolja; a fordítások rossz sorokhoz kerülnek. |
| Az Ink belső tartalomútvonala | A szerkezettel együtt változik (knotok, gatherek, a választások sorrendje), és az író nem látja. |
| Kézzel írt kulcsok | Hibalehetőséggel teli; duplikátumok és hézagok; az írónak nem kellene azonosítókat kezelnie. |
| **Egyszer generálva, a forrásban tárolva** | A kulcs bármilyen szerkesztés, áthelyezés vagy átrendezés során a sorral együtt mozog. |

## Döntés

Minden sor és választás egy `#id:<knot>_<nnn>` Ink-címkét kap. Az `InkLineTagger` megírja a hiányzókat; a meglévő
kulcsok soha nem számozódnak újra. Egy új sor a knotjában a következő szabad számot kapja, így egy knoton belül a
számoknak nem kell sorrendben lenniük.

- A kulcs előtagja az a knot, ahol a sor először címkét kapott; ez egyben a fordítói kontextusban szereplő *jelenet* is.
- Egy választás a szögletes zárójelen belül kapja a kulcsát (`* [Text #id:…]`), így a kulcs csak a választás szövegét
  címkézi. Az a választás, amely kiválasztása előtt és után más szöveget mutat, két kulcsot kap.
- A duplikált kulcsokat a pipeline az összes `.ink` fájlban keresi, nem csak egyen belül.
- A `-check` mód csak jelez, és a CI-t elbuktatja, ha egy sornak nincs kulcsa, vagy egy kulcs duplikált.

## Következmények

- Egy sor átfogalmazásakor a kulcsa megmarad. A PO-merge ekkor megtartja a fordítást, *fuzzy*-ként jelöli, és eltárolja
  az előző forrásszöveget, így a fordító pontosan látja, mi változott ([ADR 0003](0003-po-as-translation-source-of-truth.hu.md)).
- Ha egy sor másik knotba kerül, megtartja a régi előtagját. A fordítónak mutatott jelenet így elavult lehet;
  ez elfogadott, mert a kulcs átnevezése árván hagyná a fordítást.
- Ugyanannak az angol szövegnek szándékosan lehet két kulcsa, ha két fordításra van szüksége (például egy magázó és
  egy tegező megszólításra a magyarban).
- A kulcsok láthatók a forrásban. Az Inky címkeként mutatja őket; ez az író számára némi olvasási zajjal jár.
- A címkék elhelyezését az Ink-fordítóval kellett kimérni (átirányítás előtt, választás szögletes zárójelén belül,
  vegyes választások), és a címkéző szabályait olyan tesztek fedik le, amelyek a felcímkézett eredményt le is fordítják.
- Futásidőben a `DialogueSession` minden sorhoz közzéteszi a kulcsot és egy `KeyIssue` értéket (hiányzó, több), így a
  végigjátszási ellenőrzések bizonyítani tudják, hogy minden elérhető sornak pontosan egy kulcsa van.
