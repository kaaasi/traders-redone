# Erstreview: Zweite Partie einer Sitzung (PR #506, Issue #505)

- **PR:** [#506](https://github.com/kaaasi/traders-redone/pull/506), `fix/zweite-partie`
- **Merge-Base:** `51bdac286ac2fec7f96cfb291eb93a1a618fb2b7` · **Head:** `97e763e1070f631ad0214e27736f5b579b0ade11` (Checkout nachgewiesen, Arbeitsbaum sauber)
- **Reviewer:** Claude (Opus), eigene Sitzung ohne Implementierungskontext, 25.12.2026

## 1. Merge-Empfehlung

**Ja** für genau diesen Head. Das Rangbild endet in jeder Partie gleich schnell, die erste Partie und Ausgang A sind bitgleich zu `main`, der Kern ist
unverändert. Kein P0, P1 oder P2. In der Rücksetzliste fehlt eine Stelle (Z-1, P3): Sie kann einen einzelnen Feuerdruck verschlucken, sonst nichts.

## 2. Befunde

**Z-1 (P3): Die Feuersperre `DS:302E` D[4] fehlt in der Rücksetzliste und in der Tabelle des Befunds.** Betroffen ist
[`FreshStartData.cs` Z. 58](https://github.com/kaaasi/traders-redone/blob/97e763e1070f631ad0214e27736f5b579b0ade11/src/Traders.App/Deviations/FreshStartData.cs#L58)
(die Bewegungssperre `3786` steht dort, `ControlReader.FireDelay` nicht). Damit stimmt auch der Satz „Die Tabelle nennt jede Stelle“ in
[`20B3_008E_ende.md` Z. 84](https://github.com/kaaasi/traders-redone/blob/97e763e1070f631ad0214e27736f5b579b0ade11/docs/routines/20B3_008E_ende.md#L84) nicht.
- **Beleg:** Mensch hält Feuer über das Ende der ersten Partie; danach steht `302E` auf 99 965. In der zweiten Partie Feuer von Bild 20 bis 120 der ersten Wochenbilanz:
  frische Sitzung bestätigt in Bild 45, zweite Partie **gar nicht**. Ohne gehaltenes Feuer am Ende bestätigen beide in Bild 45.
  In zwei von 60 Zufallssitzungen trat es von selbst auf (Bestätigung 10 Bilder später, danach andere Bilder).
- **Wirkung:** nur, wenn Feuer bei der letzten Abfrage der alten und der ersten der neuen Partie gehalten ist. Loslassen und neu drücken wirkt (`0E9E:0312` löscht die Sperre).
- **Abhilfe:** `(ControlReader.FireDelay, 16, …)` aufnehmen, die Zahl 310 in `HostSessionTests.cs` Z. 146 und im Befund auf 326 ändern, Tabelle ergänzen.
  Probeweise getan: beide Zufallssitzungen und die Probe grün, von `HostSessionTests` nur die feste Zahl rot.

**Z-2 (P3): Zwei weitere gelesene Reste fehlen in der Tabelle, ohne gezeigte Wirkung.** `2C4A` (`11A3:0599`) und `2E6A` (Rasterplanung, `WeekPlanning.PlanGrid`) liest die
Wochenplanung hinter ihren Tabellen, wenn vor „continue“ ein Mensch zum Computer gemacht wird (`40F6` = −1). Beleg: eigenes Zugriffsprotokoll. Der Vergleich mit dem frisch
geladenen Stand (`2E6A` = 84h gegen 0) blieb in dem einen auswertbaren Fall im Zufall gleich. Beim Fix von Z-1 mit aufnehmen oder in der Tabelle nennen.

**Z-3 (P3): Dauer in [`CHANGELOG.md` Z. 33](https://github.com/kaaasi/traders-redone/blob/97e763e1070f631ad0214e27736f5b579b0ade11/CHANGELOG.md#L33) zu niedrig.** Dort steht „über
20 Minuten“. Auf `main` gemessen: 269 025 Bilder ohne Rechenzeit, bei 70 Hz rund 64 Minuten. Besser „rund eine Stunde“.

## 3. Ausgeführte Prüfungen

`tools/pruefen.sh`, alle drei Läufe auf dem Head, Ergebnis grün (dotnet 10.0.402):

| Lauf | bestanden | fehlgeschlagen | übersprungen |
|---|---:|---:|---:|
| Mit Originaldaten (`TR_REQUIRE_GAMEDATA=1`) | 2195 | 0 | 12 |
| Ohne Originaldaten (`TR_SKIP_GAMEDATA=1`) | 878 | 0 | 857 |
| Pflichtlauf ohne Daten (muss scheitern) | 878 | 1317 | 12 |

CI auf dem Head: `linux`, `tests (1)`–`(4)` und `tests (ohne-daten)` grün.

Eigene Proben (temporäre Tests, nicht eingecheckt):

| Punkt | Probe | Ergebnis |
|---|---|---|
| Gegenbeispiel | zwei Partien, Ende je in Woche 0; dazu der rote Test auf `ecfc6ee` | `main`: 7 139 und 269 025 Bilder; Head: zweimal 7 139. Roter Test auf `ecfc6ee` rot, auf dem Head grün |
| Vollständigkeit, Zugriffe | `Dgroup` in einer Kopie protokolliert je Byte den ersten Zugriff nach der Rückkehr; 24 Sitzungen, bis zu vier Partien, Menschen mit Zufallstasten | außer Z-1 und Z-2 nur Einstellungen, Zufall, Ton- und Tastenmerker, Text- und Bildtabellen, Objektsätze |
| Vollständigkeit, Verhalten | 60 Zufallssitzungen (Stufe, Optionen, Feldgröße, 0–4 Menschen, 1–6 Wochen): zweite oder dritte Partie gegen frische Sitzung je Bild (Zufall, Schritt, Ton, Bild) | 36 ganz gleich, 5 bis zur Grenze von 100 000 Bildern gleich, 2 rot (Z-1), 17 nicht auswertbar (Zufallsspieler beendet eine frühere Partie nicht) |
| „continue“ und Laden | in den 36 enthalten: 12-mal „continue“, 7-mal Laden nach weiterer Partie, je gegen den frisch geladenen Stand | gleich |
| Erste Partie gegen `main` | sechs Partien, Prüfsumme je Bild über Datensegment, Bild und Ton; zwei mit Rechenzeit | alle gleich, 32 051 bis 120 201 Bilder (zwei an der Grenze beendet) |
| `--original-ende` | drei der sechs ohne Rückkehr ins Menü; zwei davon bis nach dem Programmende | gleich `main` |
| Rücktaste ins Menü | Ausgang A in Woche 2, dann neue Partie (2×) bzw. „continue“ (1×) bis zum Ende | Prüfsummen gleich `main` |
| Programm wie im Fenster | `HostArguments` mit Vorgaben, mit und ohne Rechenzeit, drei Partien, S über das Ende gehalten | Endbilder je Lauf 7 182 bis 7 241 bzw. 7 678 bis 7 745 Bilder; `MenuMusic` in jedem Menü an, in der Partie aus; Ton bleibt an (`LeftHandKeys`) |

**Mutationen**, alle rot: kein Zurücksetzen; ohne Rangbild, Einkaufsfrist `15B4`, Vorrat `0634`, Gebote `2C7E`, Grobraster `4478`; Zurücksetzen auch außerhalb des
Partieendes; Einstellung `08EA` zusätzlich in der Liste. Gebote, Grobraster und `08EA` fängt nur die feste Zahl 310, kein Verhaltenstest.

**Umfang:** `Traders.Core`, `Traders.Presentation`, `Traders.Vga`, `Traders.Audio`, Projekt- und Lockdateien unverändert; keine Originaldaten im Diff. Die Rücksetzwerte
liest der Host aus `T.EXE`. Kein Byte der Liste steht im Spielstand.

**Akzeptierte `[APPROX]`:** keine neue; das Zurücksetzen gehört zu `MenuAfterGameOver` (R9 F3 = B).

**Nicht nachgestellt:** das Zugriffsprotokoll des PRs im RefEmu (dort als lokal ausgewiesen). **Erwartet offen, bestätigt:** Test unter Windows durch den Nutzer.
