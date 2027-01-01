# Review: PR #549 – Testlücke Pause, fliegende Rakete und gehaltenes K (#534)

- PR: #549 · Base (Merge-Basis mit `main`) `c150c2964203b9a80ee89231f647e726a80d1e9e` · Head `499fb3aaf40492584b97d2530ab3dac7f07f0899`
- Erstreview, vollständig. Reviewer: Claude (Opus 5.6), eigene Sitzung ohne Implementierungskontext.
- Checkout: `git rev-parse HEAD` = Head, `git status --porcelain` leer. Probe und Mutationen nur in einer zweiten Arbeitskopie.

## 1. Merge-Empfehlung: **ja** für `499fb3a`

Der neue Test stellt den Fall aus #534 wirklich her und prüft Hinweis und Wirkung in jedem Bild. Von 18 eigenen Mutationen machen ihn 16 rot;
die beiden grünen sind erklärt und kein Mangel des Tests. Spielcode und vorhandene Tests sind unverändert.

## 2. Befunde

Keine (P0 bis P3).

### Zu den besonderen Prüfpunkten

**1. Fall aus #534: erfüllt.** Eigene Probe: Ausgabe bei jeder Zustandsänderung in `Held` von
[`K_held_from_the_pause_over_the_end_of_a_rocket_does_not_count`](https://github.com/kaaasi/traders-redone/blob/499fb3aaf40492584b97d2530ab3dac7f07f0899/tests/Traders.Tests/App/EndBattleKeyTests.cs#L371-L442).
Mit und ohne Rechenzeit ist der Verlauf gleich, ebenso die Zahl der Durchgänge mit `--original-kampf`:

| Bild | Durchgang | Tasten | Raketen / Schusszustand | Hinweis |
|---:|---:|---|---|---|
| 0 | 36 | P | 1 / 1 | nein |
| 12 | 36 | – (Pause) | 1 / 1 | nein |
| 32 | 36 | K (Pause) | 1 / 1 | nein |
| 52 | 36 | K, P | 1 / 1 | nein |
| 64 | 37 | K (es geht weiter) | 1 / 1 | nein |
| 1656 | 833 | K | 0 / 2 (Explosion) | nein |
| 1694 | 852 | K | 0 / 0 | **ja** |
| 1795 | 902 | – (losgelassen) | 0 / 0 | ja |

- Der Kampf steht in der Pause wirklich (Durchgang 36), K geht in der Pause nach unten, die Rakete fliegt danach noch rund 800 Durchgänge.
- Das gehaltene K bewirkt auch 100 Bilder nach dem Wiedererscheinen des Hinweises nichts. Erst Loslassen und neuer Druck beenden den Kampf.
- Abgeschaltetes K: Bis zum Loslassen sind Datensegment, Bild und Rücklaufzähler beider Programme in jedem Bild gleich. Danach läuft der Kampf dort mit
  gehaltenem K 100 Bilder weiter, mit weiteren Durchgängen.

**2. Mutationen: erfüllt**, Tabelle in Abschnitt 3. M05, M08 und M18 findet in dieser Testklasse nur der neue Test; er schließt also eine echte Lücke.

**3. Kein Spielcode, keine Tests gestrichen: erfüllt.** `git diff --stat` Base..Head: `docs/arbeitspakete.md` +2, `EndBattleKeyTests.cs` +73, keine gelöschte
Zeile; nichts unter `src/`, keine Änderung an Toleranzen oder Test-Infrastruktur.

**Hinweis (kein Befund dieses PR):** Ab der Pause hat jedes Bild genau einen Strahlrücklauf, auch mit Rechenzeit. Der Fall mit Rechenzeit prüft hier deshalb
keine Bilder ohne Rücklauf. M13 (K nur beim Rücklauf gelesen) bleibt in der ganzen Klasse `EndBattleKeyTests` grün; außerhalb dieser Klasse nicht geprüft. #534 verlangt das nicht.

## 3. Ausgeführte Prüfungen

`tools/pruefen.sh` (alle drei Läufe) auf dem Head, dotnet 10.0.402, `ENDE-MARKER rc=0`, Ergebnis grün:

| Lauf | bestanden | fehlgeschlagen | übersprungen |
|---|---:|---:|---:|
| Mit Originaldaten (`TR_REQUIRE_GAMEDATA=1`) | 2351 | 0 | 12 |
| Ohne Originaldaten (`TR_SKIP_GAMEDATA=1`) | 904 | 0 | 894 |
| Pflichtlauf ohne Daten (muss scheitern) | 904 | 1447 | 12 |

CI auf dem Head: `linux`, `tests (1)` bis `tests (4)` und `tests (ohne-daten)` grün (ein früherer Lauf auf demselben Head wurde abgebrochen).

Mutationen, je eine Änderung im Spielcode, `dotnet test tests/Traders.Tests --filter FullyQualifiedName~EndBattleKeyTests` (21 Testfälle, ohne Mutation alle grün).
„Neuer Test“ gilt jeweils für beide Fälle, mit und ohne Rechenzeit:

| Mutation | neuer Test | übrige rote Testfälle der Klasse |
|---|---|---:|
| M01 K wirkt, solange es unten ist, statt beim Druck | rot | 1 |
| M02 Hinweis im Flug (Raketenzähler und Schusszustand ungeprüft) | rot | 1 |
| M03 nur der Schusszustand ungeprüft | rot | 1 |
| M04 nur der Raketenzähler ungeprüft | grün | 1 |
| M05 P löscht den Merker „K unten“ beim nächsten Hinweis | rot | **0** |
| M06 Druck in Pause oder Flug wird bis zum Hinweis aufgehoben | rot | 3 |
| M07 gehaltenes K nur gemerkt, solange der Hinweis steht | rot | 1 |
| M08 Hinweis steht in der Pause | rot | **0** |
| M09 Hinweis kommt einen Rücklauf zu spät | rot | 3 |
| M10 nach einem Flug kein Hinweis mehr | rot | 1 |
| M11 mit `--original-kampf` wirkt K wie Esc | rot | 1 |
| M12 `--original-kampf` ohne Wirkung | rot | 11 |
| M13 K nur beim Strahlrücklauf gelesen | grün | 0 |
| M14 Loslassen von K wird nicht bemerkt | rot | 2 |
| M15 gehaltenes K unterdrückt den Hinweis | rot | 1 |
| M16 mit `--original-kampf` wirkt K wie Esc, erst ab dem zweiten Druck | rot | 1 |
| M17 P hält den Kampf nicht an | rot | 1 |
| M18 die Rakete verschwindet beim Fortsetzen | rot | **0** |

M04 ist grün, weil der Schusszustand den ganzen Flug abdeckt; den Zähler allein prüft `Hint_and_key_need_one_robot_in_the_field_and_nothing_in_the_air`
(dort rot). Zu M13 siehe Hinweis oben.

**Akzeptierte `[APPROX]`:** keine neuen.

**Nicht ausgeführt / Annahmen:** Kein Vergleich mit dem RefEmu, da keine Originalroutine berührt ist; Maßstab ist das Programm mit `--original-kampf`. Wie im
vorhandenen Raketentest wird der zweite Roboter von Hand auf den Startmodus gesetzt. Die Verträglichkeit mit #548 und #550 ist nicht geprüft.
