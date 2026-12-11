[English](0007-ai-translation-qa-reports-only.md) · **Magyar**

# 0007. MI-alapú fordításellenőrzés, amely csak jelez, offline fut, és mérve van

- **Állapot:** Elfogadva
- **Döntés ideje:** 2026-12-03 (`a1422e4`, 8. lépés)
- **Rögzítve:** 2026-12-05

**Röviden:** Először szabályok ellenőriznek; a nyelvi modell csak jelzi a problémákat, fordítást soha nem ír, és a pontosságát mérik.

## Háttér

A szabályalapú ellenőrzések elkapják a hibás helyőrzőket, neveket és számokat, de nem veszik észre a rossz
megszólítási formát, egy elhagyott tagmondatot vagy egy olyan sort, amelynek hangneme nem illik a jelenethez. Egy
nyelvi modell ezek egy részét látja. Ugyanakkor problémákat is kitalálhat, futásonként eltérően válaszolhat, és ha
szerkeszthet, a fordító döntéseit a sajátjaival cserélheti le.

## Megfontolt lehetőségek

| Lehetőség | Mellette | Ellene |
|---|---|---|
| Nincs modell, csak szabályok | Determinisztikus és ingyenes. | A jelentésbeli és regiszterproblémákat egyáltalán nem veszi észre. |
| Gépi fordítás vagy modelles utószerkesztés | Gyors első vázlatok. | Lecseréli a fordító munkáját; a hibák gördülékenynek tűnnek; a fordítás szerzősége tisztázatlanná válik. |
| Egy hosztolt, zárt API mint egyetlen backend | A legerősebb modellek. | Költség, fiók és hálózati hozzáférés minden futáshoz; a forgatókönyv szövege elhagyja a gépet. |
| **Egy csak jelző modell, szabályok mögött, bármely OpenAI-kompatibilis szerveren** | A fordító kezében marad az irányítás; helyi modellen (Ollama) vagy ingyenes hosztolt modellen (Groq) fut; a backend cserélhető. | A kisebb helyi modellek gyengébbek; az értéket mérni kell, nem feltételezni. |

## Döntés

A `tools/translation-qa` egy különálló Python-eszköz (csak a standard könyvtárat használja), amely ugyanazokat a `.po`
fájlokat és kontextus-megjegyzéseket olvassa, mint a Unity-pipeline.

1. **Először a szabályok.** Glosszárium és nevek (angol ragozott alakokkal és magyar toldalékokkal), helyőrzők,
   hosszkorlátok, számok, kérdő- és felkiáltójelek, fordítatlan szöveg. Ezek minden pushnál lefutnak a CI-ban.
2. **A modell csak jelez.** Egyszerre egy jelenetet néz át kihagyás, betoldás, félrefordítás és hangnem szempontjából,
   és egymondatos indoklást ad. Fordítást soha nem ír és nem ír át.
3. **Ahol lehet, címkék, nem ítéletek.** A megszólítási formánál a modell csak felcímkézi a sorokat (tegező, magázó
   vagy egyik sem); egy szabály veti össze a címkét a beszélőnként és jelenetenként beállított regiszterrel.
4. **Megismételhető futások.** Hőmérséklet 0, és minden válasz lemezre kerül gyorsítótárba, modell, prompt és
   beállítások szerint.
5. **Mérve.** A `translation-qa eval` egy referenciakészleten futtatja az ellenőrzéseket, amely a valódi fordítás
   szándékosan elrontott változataiból és helyes sorokból áll, és kategóriánként és modellenként pontosságot és
   felidézést jelent.

## Következmények

- A modellre soha nincs szükség a játék buildeléséhez vagy teszteléséhez, és a CI nem függ modellszervertől vagy API-kulcstól.
- A modell eredményei az átnéző számára adott tippek, a forrás és az indoklás mellett megjelenítve; a fordító dönt.
- A README mérési táblázata üres marad, amíg a referenciakészlet el nem készül a végleges fordításból: néhány
  tesztadat-sorból (fixture) származó számoknak nem lenne jelentésük.
- A referenciakészlet gondosságot igényel: egy helyes sort és elrontott változatait nem szabad ugyanabban a kérésben
  elküldeni, különben a modell egymással veti össze őket, nem a forrással. Az `eval` külön körökben küldi őket.
- A szerény hardveren fontos beállítások (`--reasoning-effort none`, `--timeout`, `OLLAMA_HOST`) az eszköz opciói,
  amelyek egy helyi GPU-n végzett tesztelés során derültek ki.
