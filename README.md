# Battle for Qvar

Tahová taktická strategie na hexové mapě (systém jako Battle for Wesnoth), temná fantasy bez magie a střelných zbraní, pixel art ve stylu Darkest Dungeon. Engine: Unity, jazyk C#.

Základní návrh hry: [Battle for Qvar – základní návrh hry](https://claude.ai/artifact/Po1BUxpqGVvMSifcAeECbk)

## Jak prototyp spustit

1. Nainstaluj **Unity Hub** a **Unity 6 LTS** (6000.0.x). Funguje i Unity 2022.3 LTS.
2. V Unity Hub: **Add → Add project from disk** a vyber složku tohoto repozitáře. Pokud se Hub zeptá na verzi, vyber nainstalovanou.
3. Projekt se poprvé importuje pár minut.
4. Stiskni **Play**. Scénu skládat nemusíš: hra se sama vytvoří v jakékoli otevřené scéně (`Bootstrap.cs`).

Pokud Unity při Play hlásí chybu kolem `UnityEngine.Input`, nastav **Edit → Project Settings → Player → Active Input Handling** na **Both** a restartuj editor.

## Ovládání

| Akce | Ovládání |
| --- | --- |
| Výběr jednotky, pohyb, útok | levé tlačítko myši |
| Posun mapy | WASD / šipky, nebo tažení pravým či prostředním tlačítkem |
| Zoom | kolečko myši |
| Další jednotka | N |
| Zrušit výběr / dialog | Esc |
| Ukončit tah | Enter nebo tlačítko vpravo nahoře |

Kliknutím na nepřítele (červeně zvýrazněný) se otevře okno útoku s volbou zbraně, šancí zásahu a odhadem výsledku. Pokud jednotka u nepřítele nestojí, dojde k němu na hex nejblíž k myši.

## Co prototyp umí

- Dvě mapy: **Černá voda** (z qvar.json balíčku Qvar-v6, řeka s brodem, mostem a mělčinou, základny LA a KC) a **Zkušební údolí** 16×12
- 17 terénů z katalogu Qvar-v6 (louka, step, cesta, listnatý / jehličnatý / hluboký les, kopce, hory, bažina, mělká a hluboká řeka, brod, most, vesnice, hrad, ruiny, jeskyně) s cenou pohybu a obranou pro každý typ pohybu
- 4 frakce s vlastním vůdcem a 3 typy rekrutů: Lesní aliance, Královská čistka, Odboj zvířat, Entity folkloru. Frakci pro sebe i pro AI vybíráš v úvodní nabídce
- Najímání: vůdce stojící v pevnosti najímá na volná pole hradu (panel vpravo nahoře), AI najímá taky
- Schopnosti: vůdcovství, regenerace, uhýbání zónám kontroly; zvláštnosti zbraní: rozběh, první úder, přesnost
- Typy pohybu: pěchota, lehcí, jezdectvo, zvířata, letci, velké bytosti, přízraky
- Pohyb s cenou terénu a zónou kontroly, zabírání vesnic, zlato a údržba
- Souboj ve stylu Wesnothu: střídavé údery, šance zásahu podle terénu cíle, odolnosti, odveta jen zbraní stejného dosahu
- Léčení ve vesnicích a odpočinkem, XP za boj
- Střídání tahů, jednoduchá AI (útočí, kde se to vyplatí, jinak zabírá vesnice a postupuje; vůdce drží pevnost)
- Výhra: padne nepřátelský vůdce nebo všechny jeho jednotky. Prohra: padne tvůj vůdce, nebo dojde 30 kol

## Struktura

```
Assets/
  Scripts/Core/     pravidla hry bez závislosti na Unity (mapa, jednotky, souboj, AI)
  Scripts/Game/     Unity vrstva: vykreslení, animace, vstup, rozhraní
  Scripts/Editor/   automatické nastavení importu pixel artu
  Resources/Art/    grafika (Terrain_v6 dílky a budovy základen, overlaye, jednotky + JSON metadata)
  Resources/Data/   mapy ve formátu qvar.json (cerna_voda.json)
Tests/AiSelfPlay.cs konzolový test jádra: AI hraje samo proti sobě za všechny dvojice frakcí
```

## Grafika

Sprity jsou 64×64 px (jednotky) a 96×84 px (hexy), 64 px = 1 jednotka v Unity, Point filtr. Hra si spritesheety krájí sama podle `<jednotka>.json`, takže nové jednotky stačí přidat do `Assets/Resources/Art/Units/<id>/` a v `UnitDatabase` nastavit `ArtId`. Co v Art chybí, nahradí hra vygenerovaným placeholderem.

## Test jádra bez Unity

```
mcs -out:sim.exe Tests/AiSelfPlay.cs Assets/Scripts/Core/*.cs && mono sim.exe
```
