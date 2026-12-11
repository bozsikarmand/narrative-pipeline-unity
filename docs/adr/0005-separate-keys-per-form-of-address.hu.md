[English](0005-separate-keys-per-form-of-address.md) · **Magyar**

# 0005. Külön kulcsok, ha egy sornak két megszólítási formára van szüksége

- **Állapot:** Elfogadva
- **Döntés ideje:** 2026-12 (a demótörténet írása közben)
- **Rögzítve:** 2026-12-05

**Röviden:** Ha egy angol sornak tegező és magázó fordításra is szüksége van, a forgatókönyv elágazik, és minden ág saját kulcsot kap.

## Háttér

Az angolban egyetlen *you* van. A magyar – a némethez, a franciához és sok más nyelvhez hasonlóan – a tegező és a
magázó megszólítás között választ, és a választás az igealakokat is megváltoztatja, nem csak egy névmást. A
demótörténetben ugyanaz a telefonáló ugyanazt az angol sort mondja vagy egy ismerősének (tegezve), vagy egy idegennek
(magázva), egy korábbi választástól függően. Egy kulcs egy fordítást ad, így egy kulcs nem tárolhatja mindkettőt.

## Megfontolt lehetőségek

| Lehetőség | Mellette | Ellene |
|---|---|---|
| Egy kulcs, semleges fordítás | Nincsenek extra kulcsok. | A magyarban gyakran nincs természetes semleges forma; a sor merevnek hat, vagy a jelenet közepén megtörik a regiszter. |
| Egy kulcs, mindkét forma egy szövegben, futásidőben választva (Smart Strings, `{formal}` választó) | Az író egyszer írja meg a sort. | A választó az angolban nem látszik, így az író nem tudja, hogy szükség van rá; a fordítóknak mini-programot kell írniuk; az ellenőrzések és a PO-kontextus nem tudják megmutatni, mikor melyik forma érvényes. |
| Többes számú alakok (`msgid_plural`) kapcsolóként | A PO-eszközök támogatják. | Visszaél a többes számmal; a Unity PO-importja nem képezné le; zavaró a fordítóknak. |
| **Két kulcs, a történet választ** | Minden kulcsnak egy jelentése és egy fordítása van; az elágazás látszik a forgatókönyvben, a PO-kontextusban és a végigjátszási jelentésben. | Az angol szöveg megkettőződik a forrásban. |

## Döntés

Ha egy sornak a történet állapotától függően más-más fordítás kell, a forgatókönyv elágazik, és minden ágnak saját
sora és kulcsa van, még ha az angol szöveg azonos is. Az `.ink` fájlban egy megjegyzés indokolja:

```ink
// Two keys for the same English text: the caller speaks to {caller_name} (informal) or to a stranger (formal).
{ played_along:
    Do something for me. ... #speaker:caller #id:the_request_001
- else:
    Do something for me. ... #speaker:caller #id:the_request_011
}
```

## Következmények

- A fordító két bejegyzést lát ugyanazzal a `msgid`-vel, de eltérő kulccsal (`msgctxt`) és jelenettel, és mindkettőt
  a saját regiszterében fordítja. A végigjátszási ellenőrzések mindkettőt elérik a saját águkon keresztül.
- Az írónak tudnia kell, hol van erre szüksége egy fordításnak. Ez a tudás a fordítótól származik; a munkafolyamat az,
  hogy az elágazás akkor kerül be, amikor a fordító kéri, és a megjegyzés megmarad, hogy később ne vonják vissza össze.
- A `translation-qa` ellenőrizni tudja az eredményt: a modell minden sor megszólítási formáját felcímkézi, egy szabály
  pedig összeveti a címkét a beszélőnként és jelenetenként a `localization/qa/<lang>.toml` fájlban beállított regiszterrel.
- A megkettőzött angol szöveg karbantartási költség: egy szerkesztést mindkét ágban el kell végezni. Az Export-merge
  mindkét fordítást *fuzzy*-ként jelöli, így egy csak az egyik ágban végzett szerkesztés legalább az átnézéskor látszik.
