# Review PR #492 – Tasten nach Platz, Enter als Feuer, nur Tastatursteuerungen (#490), Nachprüfung

Head `4dbcd9999ccb8e3f9323ff4fce29c367fa123dde` (= PR-Head und Übergabe), Base `076febf5f5c5b22fd4faaeb510d738b3cb1b9724` (`main`). Nachprüfung zu
[`2026-12-24-tasten.md`](2026-12-24-tasten.md) (Head `9b8a6b2`): Delta ohne die Änderungen aus #487, dazu die Punkte des Auftrags am neuen Head.
Reviewer: Claude (Opus 5.6, geplanter Lauf, frische Sitzung ohne Mitarbeit am PR). Checkout nachgewiesen (HEAD = Head, Arbeitsbaum leer), Originaldaten geprüft (`traders-referenz` `53e6721`).

## 1. Merge-Empfehlung

**Ja** für genau diesen Head. F1 und F2 sind behoben, der Konflikt mit #487 ist richtig gelöst, die CI ist grün. Kein P0–P2; neu ist nur N1 (P3, Testlücke, das Verhalten ist richtig).

## 2. Befunde

| Befund | Ergebnis |
|---|---|
| F1 | **Behoben.** `HostKeyboard` entsteht nur noch aus `HostOptions`. Mutationen „Enter feuert immer“, „Schalter umgekehrt“ und „Schalter beim Einlesen verloren“ sind rot. Das Gegenbeispiel in seiner neuen Form (`HostGame.cs:76`: `new HostKeyboard(new HostOptions())`) bleibt grün; diesen Rest nennt die Übergabe. Im laufenden Programm geprüft: Beide Enter geben `1C` und `52`, mit `--original-tasten` nur `1C`. |
| F2 | **Behoben** in `DgroupLayout.cs`, `GameState.cs` und `DATENLAYOUT.md`. Aus `T.EXE` gelesen: Die Sprungleiste `0E9E:0258` enthält `0135, 0135, 0113, 00C1, 006F, 01BF`, also Joystick, Joystick, Maus, linke Tasten, rechte Tasten, Parallelport. |

**N1 (P3, Beleg) – Beim Öffnen des F12-Fensters schon gehaltene Tasten sind nicht durch einen Test gesichert.** Mutation `Open(pressed.Labels)` → `Open([])`
([`BugReportControl.cs:54`](https://github.com/kaaasi/traders-redone/blob/4dbcd9999ccb8e3f9323ff4fce29c367fa123dde/src/Traders.App/BugReport/BugReportControl.cs#L54)) bleibt grün: 156 bestanden, 2 übersprungen, Filter
`KeysAndControlsTests|HostKeyMapTests|BugReport|HostArgumentsTests`. Die Stelle stammt aus #487, dieser PR hat sie auf Beschriftungen umgestellt. Kein Grund, den Merge aufzuhalten.

**Prüfpunkte**

1. **Konfliktlösung: richtig.** `window.Return` bekommt Beschriftungen, `Close` und das Spiel bekommen Plätze. Rot sind: `Return` fehlt, `Return` leer, `Return` mit Plätzen, Sperre nach dem Schließen fehlt, Fokusverlust ignoriert.
2. **Tasten nach Platz: richtig.** Laufendes Programm unter Xvfb ohne Originaldaten, Tasten per XTEST, gelesen aus `tasten.txt` des Berichts: je 98 Tasten mit deutscher und US-Belegung, mit und ohne
   `--original-tasten`. In allen vier Läufen keine Abweichung vom erwarteten Scancode. Beide Enter und P sind diesmal dabei. Belegung am X-Server nachgewiesen (Platz Y = `z` bzw. `y`).
3. **Enter nach dem Menü: kein ungewolltes Feuer.** Voreinstellung mit Rechenzeit, Enter bzw. Ziffernblock-Enter in Haupt- und Steuerungsmenü je 700 Bilder gehalten, danach 3000 Bilder: kein Feuer. Neu gedrückt feuert es.
4. **Enter nach dem F12-Fenster: kein ungewolltes Feuer** (im Programm, beide Belegungen):
   - Strg+Enter speichert, Enter bleibt gehalten, die Leertaste schließt: Weder Enter noch Leertaste kommen im Spiel an, die nächste Taste schon.
   - Fokus weg, Enter außen gedrückt, zurück ins Fenster: Es bleibt offen; nach dem Schließen mit Q kommt Enter nicht an.
   - Text auf deutscher Belegung: `zyüöäß<` steht richtig im Bericht.
5. **Keine hängenden Tasten.** Pfeil hoch, Q und Enter gehalten, Fokus weg, außen losgelassen, zurück: alles losgelassen, nichts neu gedrückt. Dasselbe beim Öffnen von F12 mit gehaltenen Tasten.
   Ein außen gedrücktes und beim Zurückwechseln ins Spiel noch gehaltenes Enter gilt als gedrückt und endet mit dem Loslassen, wie im Erstreview beschrieben und wie jede andere Taste.
6. **Kein Mensch ohne nutzbare Steuerung.** Sieben Zufallsläufe durch die Menüs, davon fünf mit Laden: 25 Spielstände mit zufälligen Arten 0–5. In jedem Bild hat jeder Mensch Art 3 oder 4. Nach dem Laden bleiben 3 und 4 erhalten,
   sonst gilt 4 (Spieler 1, 3) bzw. 3 (Spieler 2, 4); Computerspieler behalten ihre Art. Keine Kalibrierung.
7. **`--original-tasten`: bitgleich.** Vier Zufallsläufe zu 25 000 Bildern gegen `main` (ohne diesen PR), je zwei mit und ohne Rechenzeit, mit Enter im Spiel, Wechsel der Steuerungsarten, Kalibrierung und Laden:
   SHA-256 über das Datensegment jedes Bildes und das Bild jedes 20. Bildes gleich. Die Läufe blieben in der ersten Woche. Gegen das Original belegen es die Differenztests im Gesamtlauf; das Diff in `Traders.Core` besteht
   aus zwei Kommentaren, in `Presentation`, `Vga`, `Audio` und `Assets` ist es leer.

**Offen wie erwartet:** Test unter Windows durch den Nutzer; `restliste.md` führt die Leitstelle nach.

## 3. Ausgeführte Prüfungen

`tools/pruefen.sh --hintergrund --schnell` (lokal, Head `4dbcd99`): „Ergebnis: grün“, `ENDE-MARKER rc=0`.

| Lauf | bestanden | fehlgeschlagen | übersprungen |
|---|---:|---:|---:|
| Mit Originaldaten (`TR_REQUIRE_GAMEDATA=1`) | 2130 | 0 | 12 |

- **CI auf dem Head:** grün ([Lauf 51705016324](https://github.com/kaaasi/traders-redone/actions/runs/51705016324)): `linux`, alle fünf `tests (…)`, `bauen` für win-x64 und linux-x64.
- **Mutationen** (eigene Kopie): 8 von 10 rot, grün sind der bekannte Rest von F1 und N1.
- **Akzeptierte `[APPROX]`:** `EnterFires`, `KeyboardControls` (Nutzer 24.12.2026, abschaltbar). **Annahme:** SDL verhält sich unter Windows wie unter Linux; nicht ausgeführt.
