[English](0009-ci-on-two-hosts-with-one-licence.md) · **Magyar**

# 0009. CI GitHubon és GitLabon egyetlen Unity-licenchellyel

- **Állapot:** Elfogadva
- **Döntés ideje:** 2026-12-03 (`758ed46`, `e67a022`, `af7e56f`)
- **Rögzítve:** 2026-12-05

**Röviden:** A GitHub és a GitLab is pipeline-onként egyetlen jobban futtat minden Unity-ellenőrzést, így egy licenchely elég; a lejátszó buildek kérésre futnak.

## Háttér

A tároló a GitHubon és a GitLabon is megtalálható, és az ellenőrzések csak akkor védik a projektet, ha minden pushnál
lefutnak. A CI-ban futó Unitynek licenc kell. A Unity Personal nem támogatja a tokenalapú aktiválást, és csak néhány
egyidejű aktiválást enged, amelyeken a fejlesztő saját gépei is osztoznak. A runnerek az ingyenes, hosztolt runnerek.

## Megfontolt lehetőségek

| Lehetőség | Mellette | Ellene |
|---|---|---|
| CI csak egy szolgáltatón | Fele annyi konfiguráció. | A másik tükörnek nincsenek ellenőrzései; egy oda érkező push ellenőrizetlen. |
| Ellenőrzésenként külön job (címkéző, export, megjelenítés, végigjátszás) | Jobonként egyértelmű hibák. | Minden job aktiválja a Unityt: egyszerre több licenchely, és jobonként percekig tartó indulás. |
| Lejátszó buildek minden pushnál | Korán elkapja a csak buildben jelentkező hibákat. | Célplatformonként és pushonként több perc és egy licenchely. |
| **Mindkét szolgáltató; pipeline-onként egy Unity-job; buildek kérésre** | Minden push ellenőrzésre kerül mindkét szolgáltatón, a licenchely-korláton belül. | Két konfigurációt kell összhangban tartani; a hibák egyetlen hosszú tesztjobban derülnek ki. |

## Döntés

- Mindkét szolgáltató GameCI Docker-image-ekben, ugyanazokkal a szkriptekkel (`ci/`) futtatja a Unity-teszteket.
- Minden Unity-ellenőrzés EditMode- vagy PlayMode-teszt, így pipeline-onként egy job egyetlen aktiválással mindet
  lefuttatja. A licenchely használata sorba van rendezve: GitHubon `concurrency: unity-license`, GitLabon
  `resource_group: unity-license`.
- A fordításellenőrzési szabályok minden pushnál saját jobban futnak; ehhez csak Python kell, licenc nem.
- A lejátszó buildek (WebGL, Linux, Windows) csak GitHubon futnak, kérésre és `v*` tagekre.
- A hitelesítő adatok kizárólag maszkolt CI-titkokban vannak. GitLabon védettek (protected) is, így a Unity-jobok csak
  védett refeken futnak, forkokból érkező merge requesteken soha; GitHubon a forkokból érkező pull requestek kihagyják a jobot.

## Következmények

- Minden `main`-re érkező push mindkét szolgáltatón tesztelésre kerül; a tesztjelentések, a végigjátszási jelentés és
  a képernyőképek artifactként érhetők el.
- A szolgáltatók közötti különbségeket egyszer kellett kezelni: a GitLab-jobok nem adhatnak át `--shm-size`
  kapcsolót, ezért a job maga növeli meg a `/dev/shm` méretét; a képernyőképek ott `xvfb-run` alatt renderelődnek.
- Egy csak buildben jelentkező hiba eljuthat a `main`-re; ezt a kiadás előtti helyi WebGL-próba fedi le
  ([ADR 0008](0008-localizer-tolerates-unloaded-tables.hu.md)).
- A Unity-jelszó megváltoztatása vagy a licenc rotálása mindkét szolgáltató frissítését jelenti ([CI.md](../CI.hu.md)).
