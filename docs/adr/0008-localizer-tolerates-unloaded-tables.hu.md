[English](0008-localizer-tolerates-unloaded-tables.md) · **Magyar**

# 0008. A lokalizáció túléli a kiürített String Table-öket a player buildekben

- **Állapot:** Elfogadva
- **Döntés ideje:** 2026-12-03 (`af7e56f`, 9. lépés)
- **Rögzítve:** 2026-12-05

**Röviden:** Egy kiürített String Table helyett a forrásszöveg jelenik meg, és a UI- és a párbeszédtáblák együtt váltanak nyelvet.

## Háttér

Az első WebGL-build `NullReferenceException` kivételt dobott, amikor a játékos nyelvet váltott. Lejátszó buildben a
Unity Localization nyelvváltáskor kiüríti az előző nyelv String Table-jeit a memóriából; az editor ezt soha nem teszi,
így minden PlayMode-teszt sikeres volt. A két tábla aszinkron módon töltődött be: először a `UI` tábla érkezett meg, a
menü újrarajzolta az aktuális sort, a sort pedig az épp kiürített `Dialogue` táblában kereste.

## Megfontolt lehetőségek

| Lehetőség | Mellette | Ellene |
|---|---|---|
| Minden nyelv tábláinak betöltve tartása | Egyáltalán nincs kiürített állapot. | Szembemegy a Localization csomag memóriamodelljével; minden nyelvvel nő. |
| A táblák szinkron betöltése | Egyszerű sorrend. | WebGL-en nem lehetséges, ott nincsenek blokkoló betöltések. |
| A kivétel elkapása a UI-ban | Kis változtatás. | Elrejti az okot; más hívók továbbra is hibáznának. |
| **A lokalizáló ellenőrzi, hogy a táblája él-e, és tartalékra vált; a UI megvárja a párbeszédtáblát** | Bármilyen érkezési sorrendben helyes; nincsenek üres vagy rossz nyelvű képkockák. | Két kis szabályt kell észben tartani új táblák felvételekor. |

## Döntés

- A `StringTableLineLocalizer` a kiürített táblát hiányzónak tekinti, és a forrásszöveget adja vissza, ugyanúgy, mint
  egy hiányzó bejegyzés esetén.
- A `LocalizedDialogue` egy új `UI` táblát csak az új `Dialogue` tábla megérkezése után alkalmaz, így a menü és a
  párbeszéd együtt vált nyelvet.

## Következmények

- Egy regressziós teszt az editorban reprodukálja a kiürített tábla esetét, amely egyébként soha nem üríti ki a táblákat.
- „A futó játék csökkentett módban működik, az ellenőrzések elbuknak” szabály ([DESIGN.md](../DESIGN.hu.md)) itt is
  érvényes: a játékos legfeljebb egy képkockáig lát forrásszöveget, kivételt soha.
- A tanulság az ütemtervben rögzítve van: a lokalizációt kiadás előtt egy valódi lejátszó buildben is ki kell
  próbálni, mert az editor elrejti ezt a hibatípust.
