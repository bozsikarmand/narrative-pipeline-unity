[English](CI.md) · **Magyar**

# CI-beállítás (GitHub Actions + GitLab CI)

Mindkét pipeline GameCI Docker-image-ekben futtatja a Unity-teszteket (`unityci/editor:ubuntu-<version>-base-4`).
A Unity Personal nem támogatja a tokenalapú aktiválást, ezért a pipeline-ok a karbantartó saját Unity-fiókjával
jelentkeznek be (döntés: 2026-12-03). A hitelesítő adatok kizárólag maszkolt CI-titkokban, illetve -változókban vannak.

## 1. A licencfájl beszerzése (egyszer)

1. Unity Hub → Preferences → Licenses → **Add** → *Get a free personal license*. Ez megírja a
   `~/.local/share/unity3d/Unity/Unity_lic.ulf` fájlt. (Egy Hub-bejelentkezés önmagában csak az újabb
   `~/.config/unity3d/Unity/licenses/UnityEntitlementLicense.xml` fájlt hozza létre, amelyet a GameCI nem használ.)
2. A fiókon a kétlépcsős azonosításnak (2FA) kikapcsolva kell lennie: egy nem interaktív bejelentkezés nem tud rá válaszolni.

## 2. GitHub (Settings → Secrets and variables → Actions)

| Titok | Érték |
|---|---|
| `UNITY_LICENSE` | az `Unity_lic.ulf` teljes tartalma |
| `UNITY_EMAIL` | a Unity-fiók e-mail-címe |
| `UNITY_PASSWORD` | a Unity-fiók jelszava |

A titkok nem jutnak el a forkokból érkező pull requestekhez; ott a job kimarad.

## 3. GitLab (Settings → CI/CD → Variables), mindegyik **Masked** és **Protected**

| Változó | Érték |
|---|---|
| `UNITY_SERIAL` | az `.ulf`-ből kinyert sorozatszám (parancs alább) |
| `UNITY_EMAIL` | a Unity-fiók e-mail-címe |
| `UNITY_PASSWORD` | a Unity-fiók jelszava |

```bash
grep DeveloperData ~/.local/share/unity3d/Unity/Unity_lic.ulf | sed -E 's/.*Value="([^"]+)".*/\1/' | base64 --decode
```

A védett (protected) változók csak a védett branchekhez és tagekhez jutnak el, ezért a Unity-job csak ott fut
(`main`, tagek, vagy rajtuk kézzel indított pipeline), merge requesteken soha.

A GitLab csak akkor tud egy értéket maszkolni, ha az egyetlen sorból áll, legalább 8 karakter hosszú, és korlátozott
karakterkészletből való. Ha a jelszót *masked*-ként elutasítja, olyanra kell cserélni, amely megfelel, ahelyett hogy
maszkolatlan maradna.

## Rotáció

A Unity-jelszó megváltoztatása után mindkét platformon frissíteni kell a `UNITY_PASSWORD` értékét. Ha az `.ulf` vagy a
sorozatszám kiszivárog: mindenhol ki kell jelentkezni a Unity Hubból, újra fel kell venni a licencet (1.1. lépés), és
frissíteni kell a `UNITY_LICENSE` / `UNITY_SERIAL` értékét.

## Licenchelyek

Egy Personal licenc csak néhány egyidejű aktiválást enged, ezeken a saját gépek és a CI osztoznak.
Minden pipeline egyszer aktivál (GitHub: `concurrency: unity-license`; GitLab: egyetlen job
`resource_group: unity-license` beállítással), és a végén visszaadja a licenchelyet. Ha a CI azt jelzi, hogy
*no seats available*, egy éppen nem használt gépen ki kell jelentkezni a Unity Hubból.
