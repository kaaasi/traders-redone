# Erstreview: Testbefunde v0.9 – W A S D, Menümusik, Start ohne Originaldateien (PR #504)

- **PR:** [#504](https://github.com/kaaasi/traders-redone/pull/504), `fix/testbefunde`, Issues #501, #502, #503
- **Merge-Base:** `1e37a29cd6540987f0340b3b1a6aef2008920a40` · **Head:** `fcc21898a0a009ff4cc20556d6a8dfbe7e5e345c` (Checkout nachgewiesen, Arbeitsbaum sauber)
- **Reviewer:** Claude (Opus), eigene Sitzung ohne Implementierungskontext, 25.12.2026

## 1. Merge-Empfehlung

**Ja** für genau diesen Head. Die drei Issues sind erfüllt, der Kern ist unverändert. Mit `--original-tasten --original-musik` ist der Port in meinen Partien
bitgleich zu `main`. Kein P0 oder P1. Der einzige P2 (T-1) besteht schon auf `main` und hängt nicht an diesem PR; er ist als #505 erfasst und in
PR #506 in Arbeit. Zwei P3 betreffen Text.

**Nachmessung 4 des Tons (Windows):** Sie gilt für das **Spiel** weiter. Ab Partiebeginn sind OPL-Schreibungen und gerenderte Samples gleich `main`; zusätzlich läuft
je Aufruf nur eine Abfrage (0,015 µs gemessen). Für das **Menü** deckt sie den zweiten OPL2 nicht ab: rund 4 ms Rechenzeit je Sekunde Ton und einmal rund 0,3 ms je
Stückbeginn (hier unter Linux). Eine neue Messung halte ich nicht für nötig, der Höreindruck im Windows-Test genügt.

## 2. Befunde

**T-1 (P2, nicht aus diesem PR): Nach der zweiten Partie einer Sitzung bleibt das Endbild etwa 65 Minuten stehen.** Die Zähler `DS:1085`/`1089` stehen nach dem ersten
Ende auf 0 und laufen beim zweiten einmal durch 65 536 (`docs/routines/20B3_008E_ende.md`, dort beschrieben). Beleg: Hostprobe mit `--ohne-rechenzeit --ohne-roboter`,
zweimal `DgroupLayout.Target` = 0, Leertaste alle 100 Bilder. Rückkehr ins Menü nach dem ersten Ende: 7 143 Bilder (102 s bei 70 Hz), nach dem zweiten: 273 001 Bilder
(3 900 s). Das Original endet nach einer Partie, sichtbar wird es erst durch `MenuAfterGameOver`. `Traders.Core` und `MenuAfterGameOver` sind im PR
unverändert, `main` verhält sich also gleich. Die Übergabe meldet es selbst. Gegen „v0.9 ohne bekannte Fehler“ spricht es, bis #505 behoben ist (Spur `fix/zweite-partie`, #506).

**T-2 (P3): Spitzenpegel in `TON.md` §9 zu niedrig.** [Dort](https://github.com/kaaasi/traders-redone/blob/fcc21898a0a009ff4cc20556d6a8dfbe7e5e345c/docs/analyse/TON.md#L312) steht 17 711 von 32 767.
Über 420 s (ganzer Vorspann und Menüstück) mit vier Klicks je Sekunde messe ich **26 451** (zwischen 150 und 180 s). Die Aussage „kein Übersteuern“ stimmt: 0 begrenzte Samples.

**T-3 (P3): Kommentar in `MenuMusic.cs`** [Zeile 29](https://github.com/kaaasi/traders-redone/blob/fcc21898a0a009ff4cc20556d6a8dfbe7e5e345c/src/Traders.App/Deviations/MenuMusic.cs#L29)
nennt für den Vorspann „some two minutes“. `TON.md` nennt 211 s, `LIESMICH.txt` „rund dreieinhalb Minuten“; richtig ist das Zweite.

**Referenz-Repo**, beide ohne Befund:
- [#14](https://github.com/kaaasi/traders-referenz/pull/14) `daten/spielanleitung-wasd` (`05e7f16`): eine Datei, 6 Zeilen. Beide Tabellen und der Satz zur Tastatur sind umgestellt, keine alte
  Belegung übrig; Q und S als Menütasten blieben zu Recht. Erst mit #504 mergen.
- [#13](https://github.com/kaaasi/traders-referenz/pull/13) `daten/fehlerbericht-2026-12-25` (`66398b5`): drei Berichte und eine Zeile in `README.md`. Keine Benutzer- oder Rechnernamen in Texten,
  Datensegmenten und PNG-Textfeldern gefunden, Pfade stehen als `<Pfad>`.

## 3. Ausgeführte Prüfungen

`tools/pruefen.sh`, alle drei Läufe auf dem Head, Ergebnis grün (dotnet 10.0.402):

| Lauf | bestanden | fehlgeschlagen | übersprungen |
|---|---:|---:|---:|
| Mit Originaldaten (`TR_REQUIRE_GAMEDATA=1`) | 2188 | 0 | 12 |
| Ohne Originaldaten (`TR_SKIP_GAMEDATA=1`) | 878 | 0 | 851 |
| Pflichtlauf ohne Daten (muss scheitern) | 878 | 1310 | 12 |

CI auf dem Head: `linux`, `tests (1)`–`(4)` und `tests (ohne-daten)` grün, ebenso `bauen (win-x64)` und `bauen (linux-x64)`.

Eigene Proben (temporäre Tests, nicht eingecheckt). Sie, das Programm unter Xvfb und die Mutationen liefen teils auf `ce9a4c6`; bis zum Head kamen nur ein Test und ein
Befund aus `main` hinzu (#500), kein Programmcode.

| Punkt | Probe | Ergebnis |
|---|---|---|
| Gleichheit mit `main` | 240 s Menü und Spiel mit Zufallstasten, je 2 Startwerte: `main` mit `--original-tasten`, Head zusätzlich mit `--original-musik` | Datensegment je Bild (samt `DS:10D2`), Bildzeitachse, OPL-Schreibungen und **alle** Samples gleich |
| Standard gegen `main` | 240 s ohne Buchstabentasten, mit und ohne Rechenzeit | Datensegment, Bildzeitachse und OPL-Schreibungen des Originals gleich; Samples ab 1 s nach Partiebeginn gleich |
| Schnelle Klicks | 60 s Zufallstasten F1–F6 und F9 alle 47 ms, 5 Startwerte (in einem kam kein Klick zustande) | Zusatz ist Sample für Sample die unberührte Musik; Klicks unverändert im Originalkanal |
| Geladene Partie | Spielstand laden und starten | Musik endet 16 ms nach Wochenbeginn, danach Samples gleich |
| Musikdateien | `FXDRIVER.EXE`, `TRADMENU.CMF`, `TRADINTR.CMF` fehlend bzw. beschädigt | Programm läuft; nur ein beschädigter Treiber führt zur Ausnahme, die die Meldung auffängt |
| Meldung | Bilder bei 100 × 60, 200 × 120, 320 × 200 (1×), 960 × 600 (3×), 1920 × 1080 angesehen | lesbar; im kleinen Fenster gekürzt, bei 100 × 60 fehlt das letzte Wort |
| Ziehen am Programm | Xvfb, echtes XDND: leerer Ordner, unvollständiger, Ordner zwei Ebenen über `dos` mit Umlauten, ß und Leerzeichen | Meldung nennt Ordner und Dateien; richtiger Ordner startet sofort |
| Merken | zweiter Start ohne Angabe; Ordner danach entfernt | Hauptmenü; danach Meldung mit „zuletzt benutzter Ordner“ |
| Pfad im Bericht | Ausnahmetexte mit Profil-, Laufwerks- und Netzpfad durch `Privacy.Clean` | nur `<Pfad>\` und letzter Teil bleiben |

Durch die Tests des PRs geprüft und nachgelesen: 1024 Tastenkombinationen beider Spieler, am Übergang gehaltene Tasten in beide Richtungen, Q, A und S im Menü, „Ton aus“ und
an, Menü nach Spielende und nach Backspace, F12 im Menü, Vorrang der Suchorte, beschädigte und nicht schreibbare Einstellungsdatei. Der Host liest Scancodes, die Belegung
(deutsch oder US) spielt daher keine Rolle; mit einer echten Tastatur nicht geprüft.

**Mutationen**, alle 11 rot: Loslassen am Übergang, W/S vertauscht, Q steuert weiter, Make-Zähler nach der Übersetzung, Untertakt nicht übernommen, Ende bei Partiebeginn fehlt,
„Ton aus“ ignoriert, keine Blende, Pfad im Berichtsbild, unvollständiger Ordner genommen, `IOException` der Einstellungsdatei nicht gefangen.

**Umfang:** `Traders.Core`, `Traders.Presentation`, `Traders.Audio`, `Traders.Vga`, Projekt- und Lockdateien unverändert; keine Binär- oder Originaldateien im Diff.
`LIESMICH.txt` und `CHANGELOG.md` stimmen mit dem Verhalten überein.

**Akzeptierte `[APPROX]`:** `LeftHandKeys`, `MenuMusic`, `OriginalFilesStart` (Nutzerwunsch, die ersten beiden abschaltbar), Blende 10 ms, Suchtiefe 3 Ebenen und 2000 Ordner.

**Erwartet offen, bestätigt:** Test unter Windows durch den Nutzer (Explorer-Ziehen, `%LOCALAPPDATA%`, Höreindruck, echte Tastatur). Nicht ausgeführt: `AudioThreadProbeRuns`
gegen `main` (Angabe des PRs, durch den eigenen Vergleich oben im Ergebnis gestützt).
