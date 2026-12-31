# Review: PR #539 – Computergegner im Handel, negative Geldbeträge (#537)

- PR: #539 · Base (Merge-Basis mit `main`) `7c000ed975273233a3b5eea5515905f406562302` · Head `f229e8c1ab8e58efbf05fe1923d9f8ff5e2d99d2`
- Erstreview, vollständig. Reviewer: Claude (Opus 5.6), eigene Sitzung ohne Implementierungskontext.
- Checkout: `git rev-parse HEAD` = Head, `git status --porcelain` leer. Eigene Proben und Mutationen nur in einer zweiten Arbeitskopie.

## 1. Merge-Empfehlung: **ja** für `f229e8c1`

Beide Teile tun, was #537 verlangt. Eigene Proben fanden keine weitere Abbruchstelle und keinen Unterschied zum Original, wo dieses
rechnet. Kein P0 bis P2; zwei P3 betreffen nur die Beschreibung.

## 2. Befunde

### OF-1 (P3): Zweiter Bereich mit Maßstab 0 fehlt in der Beschreibung

[negative-geldbetraege.md, Zeile 19](https://github.com/kaaasi/traders-redone/blob/f229e8c1ab8e58efbf05fe1923d9f8ff5e2d99d2/docs/analyse/negative-geldbetraege.md#L19)
nennt den 16-Bit-Umlauf nur für `06A0` und `0029`. Der Maßstab `0825:02D7` hat ihn auch, sogar bei **positivem** Vermögen.
Der Code ist richtig (`scale == 0` fängt beide Bereiche); es fehlt der Hinweis dort, in A134 und im Kommentar `Report.cs:234`.

Beleg: unverändertes Original, Aufruf `0825:02D7` über `RulesHarness.RunOriginal`, alle vier Spieler mit gleichem Vermögen, danach `DS:1584`:

| Vermögen | 7864199 | 7864200 | 7864319 | 7864320 | −7864439 | −7864440 | −7864559 | −7864560 |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| Maßstab | −1 | **0** | **0** | 1 | 1 | **0** | **0** | −1 |

### OF-2 (P3): Der Weg ins Minus braucht kein hohes Ziel

[Zeile 52](https://github.com/kaaasi/traders-redone/blob/f229e8c1ab8e58efbf05fe1923d9f8ff5e2d99d2/docs/analyse/negative-geldbetraege.md#L52)
sagt, der Überlauf der Beute setze ein Ziel von 40 000 oder 50 000 voraus. Die Beute **aller** Gegner landet aber in einem Wort (`DS:4BDA`).
Drei Gegner mit je 15 000 genügen, also auch das Vorgabeziel 20 000. „Selten“ und die Antwort im PR bleiben richtig.

Beleg: `CombatHits.Loot` des Ports, reihum gegen drei Gegner mit gleichem Bargeld, Teile des Roboters auf 99 (20 % je Treffer), bis `DS:4BDA` negativ ist:

| Bargeld je Gegner | Treffer | `DS:4BDA` |
|---:|---:|---:|
| 15 000 | 18 | −32335 |
| 19 000 | 12 | −31885 |
| 39 000 | 5 | −29656 |

Ob 18 Treffer in einem Kampf erreichbar sind, ist nicht geprüft.

**Hinweis für die Entscheidung des Nutzers (kein Befund, Verhalten des Originals, im PR genannt):** Beide verbliebenen Eigenheiten hängen
zusammen. Direkt nach dem Roboterkampf (Aufruf 18) folgt die Endprüfung (Aufruf 19). Wird durch den Überlauf auch das Vermögen negativ, endet
die Partie sofort, als wäre das Ziel erreicht. Hergeleitet aus dem Code, nicht gespielt.

### Zu den besonderen Prüfpunkten

**1. Handel: erfüllt.**
- `141D:0397` gelesen: Nach `039C` schreibt jeder Zweig `[bp-2]` selbst, nur „Countdown > 4, beide `random(3)` ≠ 0“ nicht. Das Wort liegt
  dann im Rahmen (≥ SP), ein Interrupt überschreibt es nicht mehr.
- Eigene Probe, unverändertes gegen korrigiertes Original, 5760 Eingaben aus Woche 0 bis 3 mit zufälligem Restwort: Ziehungen und Befehlszahl
  immer gleich. In den 1279 Fällen des Zweigs unterscheidet sich nur das Aktionsbyte, in den 4481 anderen kein Byte des Datensegments.
- Kein Hängenbleiben: −1 löst in `0B9F:00FE` nichts aus; bei Countdown 4 und 0 setzt `0397` immer 2 oder 3. Vorgabepartie im RefEmu bis Woche 4,
  mit und ohne Hook: je 19 200 Aufrufe, 49 Abschlüsse, dasselbe Bargeld am Ende (533/602/586/533).
- `SideChoiceCorrectionTests` zeigt den Fehler ohne Hook, `Uncorrected` zeigt ihn in Woche 0.

**2. Negatives Geld: erfüllt.**
- Alle Schreibzugriffe auf `DS:3CD2` in der Disassemblierung und alle Divisionen, Zufallsargumente, Indizes und Schleifen im Kern und in
  `Traders.Presentation` durchgesehen, die von Geld abhängen: keine fünfte Stelle. Maßstab 0 führt im Original immer zum Abbruch, weil
  `0560` stets folgt; die Korrektur ändert also keinen Fall, in dem das Original weiterläuft.
- 13 Routinen mit je 40 512 eigenen Eingaben (ganzer 32-Bit-Bereich, Umlaufstellen, ±2³¹): Datensegment und Ergebnis gleich, ebenso die
  Befehlszahl der 10 gezählten Routinen.
- Ganze Partien Bild für Bild gegen den RefEmu, zufällige Beträge in jeder Phase (85 bis 115 Änderungen je Partie), bis zur Endprüfung der
  Woche 4, mit und ohne Mensch: 8 von 9 Startwerten durchgehend gleich. Startwert 4 brach im **Testaufbau** ab: `random(0)` in
  `WeekIncidents.Blight` (Rang 3, ohne Bezug zu Geld) braucht einen zweiten Uhrwert, die Probe gibt nur einen vor. Kein Befund.
- 16 Partien nur im Port über sechs ganze Wochen plus Endbilder mit Rechenzeit und Roboterkampf: kein Abbruch, kein Halt, keine endlose Phase.

**3. Tests und Aussage zum Minus: erfüllt.**
- Entfallen sind nur Prüfungen des Stapelworts, das es im Port nicht mehr gibt (`StackWordLost`, `SiZero`, Rückgabewert aus #192). Die drei Tests,
  die eine Ausnahme bei Teiler 0 erwarteten, vergleichen jetzt mit dem korrigierten Original und belegen weiter dessen Abbruch.
- `KnownPictures`: eine Stelle entfällt, zwei sind nachgeführt. Jede gilt nur, wenn das Original das Bild in einer Wiederholung selbst zeigt; keine Toleranz ist weiter.
- Erwartungswerte stammen aus dem Original. Nur `Defined_results_are_sensible_in_the_game` prüft festgelegte Werte, für die es kein Original gibt.
- Tabelle der Abzüge (§3) gegen die Schreibzugriffe geprüft: vollständig. Die Bedingung in der letzten Zeile ist zu eng, siehe OF-2.

## 3. Ausgeführte Prüfungen

`tools/pruefen.sh` (alle drei Läufe) auf dem Head, dotnet 10.0.402, `ENDE-MARKER rc=0`, Ergebnis grün:

| Lauf | bestanden | fehlgeschlagen | übersprungen |
|---|---:|---:|---:|
| Mit Originaldaten (`TR_REQUIRE_GAMEDATA=1`) | 2296 | 0 | 12 |
| Ohne Originaldaten (`TR_SKIP_GAMEDATA=1`) | 878 | 0 | 892 |
| Pflichtlauf ohne Daten (muss scheitern) | 878 | 1418 | 12 |

CI auf dem Head: `linux`, `tests (1)` bis `tests (4)` und `tests (ohne-daten)` grün.

Mutationen (je eine Änderung, `dotnet test --filter` auf die betroffenen Klassen):

| Mutation | Ergebnis |
|---|---|
| `ChooseSide`: Vorgabe 3 statt −1 | 9 von 9 rot |
| Budget bei Teiler 0: 1 statt 0 | 2 rot |
| Mindestpreis bei Teiler 0: 200 statt 0 | 3 rot |
| Ölpreis bei Teiler 0: 5 statt 0 | 3 rot |
| Maßstab 2 statt 1 | 3 rot |
| `RaiseToMinimumCost` ohne Sonderfall | 1 rot |
| Hook `141D:039C` setzt 3 statt −1 | 13 von 16 rot |

**Akzeptierte `[APPROX]`:** A130 bis A134 (Klasse E, korrigierte Fehler des Originals im Auftrag des Nutzers, #537); A045 entfällt zu Recht.

**Nicht ausgeführt / Annahmen:** kein neuer Vergleich mit den DOSBox-Aufnahmen (im PR als Lücke genannt); Rechenzeit von Geldereignis `17CB:001E`,
Bonus `1B03` und Beute bei negativem Bargeld nicht eigens gegen das Original gezählt, nur `1B03` am Code verglichen.
Das Zusammenspiel mit #540 (`nur-tasten`) ist nicht geprüft.
