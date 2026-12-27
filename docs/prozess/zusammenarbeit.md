# Zusammenarbeit mehrerer Agenten

Gilt für alle Agenten und ergänzt [AGENTS.md](../../AGENTS.md). Jeder geeignete Agent kann ein Paket, ein Review oder – nach
Freigabe des Nutzers – die Leitstelle übernehmen, **nur anhand dessen, was in GitHub steht**; kein Schritt setzt einen Chatverlauf
voraus. Sonderfälle: [anhang.md](anhang.md). Vorbild ist der Ablauf in `kaaasi/eishockey-manager-redone` (Stand 10.11.2026).

## 1. Rollen

| Rolle | Aufgaben | Darf nicht |
|---|---|---|
| **Nutzer** (Projektinhaber) | Ziele, Go für Rundenpläne, Entscheidungen, Ernennung der Leitstelle, letzte Entscheidung | – |
| **Leitstelle** (vom Nutzer ernannt) | Runden planen, Spuren schneiden und als geplante Läufe starten, Merge-Prüfung, Review-Anfragen, `STATUS.md`/`CHANGELOG.md`/Plan pflegen | selbst portieren; eigene Änderungen (auch Integrations-Commits) ohne unabhängiges Review mergen (Ausnahme: §5 Punkt 10) |
| **Implementierer** | eine Spur auf **einem** Branch `paket/<spur>` mit **einem** PR | eigenen PR freigeben oder mergen; fremde Branches ohne Übergabe ändern |
| **Reviewer** (anderer Agent oder frische Sitzung ohne Implementierungskontext) | unabhängiges Review mit festen SHAs, Datei in `docs/reviews/` | Code oder den geprüften PR ändern (außer Label `review-ja`/`review-nein`) |

**Aktuelle Leitstelle:** Claude, je Runde eine frische Sitzung (Nutzer 10.11.2026); sie merged geprüfte PRs selbst (Nutzer 11.11.2026); Stand nur in GitHub (`docs/arbeitspakete.md`,
PRs, Labels). **Spuren und Erstreviews:** Claude (geplante Läufe). **Gesamtreview am Rundenende:** ChatGPT. Einen Wechsel
entscheidet der Nutzer; er wird hier per PR eingetragen (Datum, neue Rolle, Grund).

## 2. Spur übernehmen oder beginnen

Übernahmefähig ist eine Spur, wenn in `docs/arbeitspakete.md` oder im Draft-PR stehen: Ziel, Teile, Abnahme mit Differenz- bzw.
Regressionstest; Branch, Base-SHA, Dateigrenzen, Abhängigkeiten; Modell; Stand (Draft-PR, letzter Head-SHA, Bearbeiter). Ablauf:
`docs/vorlagen/spur-start.md`. **Bearbeiter ohne Übergabekommentar → nicht anfangen**, den Nutzer fragen (geplante Läufe:
`spur-start.md` „Teile und Fortsetzung“ Schritt 1). Wer übernimmt, vergleicht `git log -1` mit dem Head-SHA der letzten Übergabe
und arbeitet erst bei gleichem Stand und grünem `tools/pruefen.sh` weiter. Neu: Branch von aktuellem `main`, sofort **Draft-PR**
(Titel `Spur <name>: …`, `Bearbeiter: <Agent>`, Base-SHA) – er ist die Sperre für den Branch. Fertig: Beschreibung nach Vorlage,
„Ready for review“.

## 3. Übergabe zwischen Agenten

**Jede Arbeitssitzung endet mit einem Übergabekommentar** im PR nach [docs/handoffs/VORLAGE.md](../handoffs/VORLAGE.md) – nach
erledigter Arbeit wie bei Abbruch (Kontingent, Sitzungsende, Umverteilung); bei absehbarem Abbruch **vorher**. Alles ist gepusht,
der Kommentar nennt **Head-SHA**, erledigt/offen/nächsten Schritt, Testtabelle, Risiken, neue `[APPROX]` und `Bearbeiter: frei`
(oder den Nachfolger). **Höchstens 15 Zeilen plus Testtabelle**; was in PR oder Review steht, wird verlinkt.

Ohne PR (z. B. reine Analyse): `docs/handoffs/<datum>-<thema>.md` auf eigenem Branch. Abbruch ohne Kommentar: Es gilt der letzte
gepushte Stand; der Nachfolger schreibt zuerst einen Übernahmekommentar („übernommen ab SHA …, Tests …“). Sitzungslinks
(z. B. im Commit-Trailer) sind nur Hinweise, keine Berechtigung und keine Übergabe.

## 4. Parallele Arbeit ohne Überschreiben

- **Ein Branch – ein Bearbeiter.** Je gleichzeitigem Agenten ein eigener Klon bzw. Worktree. Fortsetzungen einer Spur arbeiten
  **nacheinander** auf `paket/<spur>` mit einem PR (`spur-start.md` „Teile und Fortsetzung“).
- Kein Force-Push (in geplanten Läufen gesperrt, Erfahrung R9); `main` wird per Merge-Commit in den eigenen Branch geholt.
- Dateigrenzen einhalten; Berührungen gemeinsamer Dateien im PR begründen. Überschneidende Spuren laufen nacheinander.
- `docs/arbeitspakete.md` nur im eigenen Statusabschnitt; Planabschnitte ändert die Leitstelle.
- Abgeschlossene Branches erst löschen, wenn geprüft ist, dass keine unintegrierte Arbeit darauf liegt (`git log main..<branch>`).
- Status nur in GitHub (`docs/arbeitspakete.md`, PRs, Labels, `STATUS.md`); ein GitHub-Project ist optional und darf keine
  zweite, von Hand gepflegte Statusquelle werden.
- **Fixlauf außerhalb des Plans** (Nutzer 24.11.2026): Belegt eine Spur oder ein Review einen Fehler in fremden Dateien, behebt ihn
  nicht die Spur, sondern ein eigener Fixlauf `fix/<thema>` mit eigenem PR, Issue und Erstreview. Die Leitstelle trägt ihn als
  Nachtrag in den Plan ein (Ziel, Dateigrenzen, Modell) und legt ihn nach dem Kurzsatz des Nutzers im Chat an („Lege den Fixlauf für
  #<nr> an“); die Spur arbeitet ohne die betroffene Probe weiter (Skip mit Verweis auf das Issue).
- **Vor einem Fixlauf wegen abweichender Bilder oder Zeiten** (Erfahrung R12, #468, #494): zuerst prüfen, ob das Original je nach
  Interruptphase selbst so schwankt (A066). Liegt der Port in dieser Spanne, ist es kein Fehler: Issue mit Beleg schließen.
- **Halt nach zwei Fixläufen zum selben Thema** (Erfahrung R12, Ton #447 bis #475): Bleibt danach ein Befund mit derselben Ursache, legt
  die Leitstelle keinen dritten an, sondern klärt die Ursache und legt dem Nutzer vor: Umbau, Restbefund annehmen oder weiter
  nachbessern, je mit Aufwand und Empfehlung.
- **Nacharbeit nach dem Rundenabschluss** (Erfahrung R12): Ab dem dritten Fixlauf bekommt sie einen kurzen Plan in
  `docs/arbeitspakete.md` (Ziel, Ende, offene Punkte, Status je PR) und wird geführt wie eine Runde.
- **Geplante Läufe (Aufgaben) legt allein die Leitstelle an** (oder der Nutzer) – Spuren, Fixläufe und Reviews nie, auch nicht
  als Fortsetzung oder Nachprüfung (Nutzer 12.11.2026). Sie melden Bedarf mit Label `spur-wartet` und fertigem Prompt in der
  Übergabe. Hintergrundagenten nur mit Auftrag des Nutzers bzw. der Leitstelle.

## 5. Unabhängiges Review

- Die Leitstelle legt das Review als geplanten Lauf an bzw. gibt dem Nutzer den ausgefüllten **Kurzaufruf** aus
  `docs/vorlagen/review-anfrage.md` (PR, Base- und Head-SHA, Gegenbeispiele, erwartet offen, Ablage).
- Reviewer ist nie die umsetzende Sitzung; hat derselbe Agent umgesetzt, prüft eine **neue** Sitzung ohne diesen Verlauf.
- Ergebnis: `docs/reviews/JJJJ-MM-TT-<thema>.md` auf `review/<thema>`, PR nur mit dieser Datei; ohne Schreibzugriff Datei an den
  Nutzer, die Leitstelle legt ab.
- Ändert sich der Head nach dem Review, ist eine **Nachprüfung** des Deltas nötig (`…-nachpruefung.md`) – außer in den Fällen von
  Punkt 4 unten.
- **Sparsame Kette:**
  1. **Erstreview** (Spur- oder Integrations-PR): vollständig (Claude Opus) – alle drei Läufe von `tools/pruefen.sh`, Mutationen der neuen Tests,
     Differenztests gegen RefEmu nachvollzogen, Fehlerfälle, Fundstellen in `T.EXE`.
     Endet das Original laut Befund nur unter einer Bedingung oder „zieht endlos“ (17.11.2026, Leitstelle R8, Erfahrung #217), prüft das
     Erstreview, ob der Differenztest eine Machbarkeitsprüfung im Testaufbau (verwirft den Fall mit klarer Meldung oder scheitert)
     oder einen Abbruchzähler im Harness hat; Empfehlung: eigener Zufallsstartwert je Testfall (`new Random(seed + n)`).
  2. **Fixlauf:** behebt die Befunde, `tools/pruefen.sh --schnell`.
  3. **Nachprüfung** nur, wenn der Fixlauf **P0/P1** behebt: nur Delta, Gegenbeispiele und Rückmutationen dieser Befunde.
  4. **Delta-Prüfung der Leitstelle** statt Nachprüfung, wenn das Delta **nur P2/P3** behebt oder nur ein Merge von `main`
     ohne Konflikt ist (`update-branch` bzw. Merge-Commit; Prüfung mit `git diff <alt> <neu> -- <Spurdateien>` leer und
     `git show --first-parent`): Delta (`compare`/`--stat`), CI auf dem Head, Testtabelle des Fixlaufs; Vermerk im Merge-Kommentar
     („Delta geprüft durch Leitstelle, nur P2/P3“ bzw. „… nur Merge von main“). Damit gilt §6 Nr. 1 für den neuen Head.
  5. **P3** bekommt keinen eigenen Lauf: Issue mit Label `P3`, gesammelt an den letzten Lauf der Runde. Ein ohnehin laufender
     Fixlauf darf P3 mitnehmen. **Vor einem Release** (Erfahrung R12) werden nur P3 behoben, die man im Spiel sieht, hört oder beim
     Bedienen merkt; die übrigen bleiben gesammelt. Der Nutzer kann mehr verlangen (für v0.9: alle).
  6. **Gesamtreview** am Rundenende (ChatGPT): risikoorientiert ([anhang.md](anhang.md) C).
  7. **Befund nur mit Beleg:** Wer eine Lesart von `T.EXE`, einen Originalwert oder „fehlt im Port“ behauptet, nennt einen
     **ausführbaren Beleg** (roter Test oder RefEmu-Probe: Befehl, Eingangszustand, Ergebnis; bei „fehlt“ zusätzlich die erfolglose
     Codesuche). Ohne Beleg höchstens P3 „Verdacht“. Widerspricht ein Fixlauf mit eigenem Beleg: Label `beleg-strittig`, keine
     Nachprüfung für diesen Punkt; die Leitstelle führt beide Belege aus und entscheidet.
  8. **Verkettung und Labels:** Der Fixlauf setzt bei behobenem P0/P1 `spur-wartet` und schreibt den fertigen Kurzaufruf der
     Nachprüfung (`review-anfrage.md`) in die Übergabe; die Leitstelle legt sie an (Nutzer 12.11.2026). Die Leitstelle
     wartet auf Labels bzw. Review-PRs, nicht auf Kommentare. **Wer ein Label abarbeitet, entfernt es;** die Leitstelle darf Labels jederzeit setzen und entfernen (Nutzer 11.11.2026):

     | Label | gesetzt von, wann | entfernt von, wann |
     |---|---|---|
     | `review-ja` / `review-nein` | jedes Review am geprüften PR (das andere entfernen) | durch das nächste Review; `review-nein` der Fixlauf mit dem Push des neuen Heads |
     | `leitstelle-delta` | Fixlauf, der nur P2/P3 behebt oder nur `main` einmergt | Leitstelle nach der Delta-Prüfung |
     | `beleg-strittig` | Fixlauf, der einem belegten Befund mit eigenem Beleg widerspricht | Leitstelle nach ihrer Entscheidung |
     | `spur-wartet` | jeder Lauf, nach dem ein weiterer nötig ist (Fortsetzung, Nachprüfung, Review) oder der blockiert ist | Leitstelle nach Anlegen des Laufs bzw. Entscheidung oder Vorlage beim Nutzer |

     Reviews ohne Netz (ChatGPT/Codex) setzen kein Label; dann wartet die Leitstelle auf den Review-PR (`review/*`) und setzt das
     Label beim Auswerten.
  9. **Länge:** Review-Bericht höchstens 120 Zeilen (Urteil, Befunde mit Beleg, Prüftabelle); PR-Beschreibungen ebenso knapp.
  10. **Ohne Review-Lauf** (Nutzer 28.12.2026): Die Leitstelle prüft selbst und vermerkt das im Merge-Kommentar („geprüft durch
      Leitstelle, kein Review-Lauf“ mit Grund), wenn ein PR **nur** Doku ändert (`*.md`, ohne `docs/routines/`) oder **nur** wenige Tests
      bzw. Testtexte, ohne Erwartungswerte, Toleranzen oder Test-Infrastruktur zu ändern, und diese Tests nicht von ihr selbst stammen.
      Regeln (`AGENTS.md`, `CLAUDE.md`, `docs/prozess/`, `docs/vorlagen/`) ändert sie so nur im Auftrag des Nutzers. Alles
      andere, besonders Spielkern, Ton, Werkzeuge der Prüfung und CI, braucht ein unabhängiges Review. Im Zweifel Review-Lauf.

  **Modellwahl** (Nutzer 17.11.2026): je Lauf das Modell mit dem geringsten Tokenverbrauch für ein brauchbares Ergebnis.
  Claude Haiku für rein Mechanisches (Merge von `main`, erzeugten Block neu schreiben, Konflikte nur in Doku, Tippfehler); Claude
  Sonnet für einfache Testergänzungen, Doku-Befunde und kleine Fixes mit klarem Befund; Claude Opus für Disassembly, Spielkern,
  Zufall, KI, RefEmu, Differenztests, Erstreviews und Nachprüfungen von Code; Claude Fable nur in Ausnahmen (z. B. Opus scheitert
  zweimal an derselben Stelle), mit Begründung. Die Leitstelle setzt das Modell ([anhang.md](anhang.md) F).
- **Befunde als Issues:** je Befund ein Issue `<ID>: <Kurzbeschreibung>`, Labels `befund` und `P0`–`P3`, Link auf die
  Review-Datei; der behebende PR schließt es (`Fixes #<nr>`). Ohne Zugriff auf Issues Befunde im PR nennen; die Leitstelle legt an.

## 6. Merge-Prüfung (vor jedem Merge, von Leitstelle oder Nutzer)

GitHub Free erzwingt nichts davon ([anhang.md](anhang.md) B); die Liste ist verbindlich und wird im Merge-Kommentar abgehakt:

1. [ ] **Head-SHA** = vom Review freigegebener SHA (sonst Nachprüfung; Ausnahmen mit Delta-Prüfung nach §5 Punkt 4).
2. [ ] **Base aktuell:** ohne Konflikt gegen aktuellen `main`; ist `main` seit dem Review im Code neu (nicht nur Doku, per `compare`):
   `main` in den PR holen (`PUT …/pulls/<nr>/update-branch`, bei Doku-Konflikten Fixlauf ohne Befund mit Haiku, `spur-start.md` „Fixlauf“) und die CI auf dem neuen Head mit
   Originaldaten abwarten; Tabelle aus dem CI-Log in den Merge-Kommentar (Delta „nur Merge von main“, §5 Nr. 4). Ein lokaler Lauf
   der Leitstelle zählt nur, wenn er vollständig endet (Hintergrundprozesse enden mit der Antwort, Erfahrung R9).
3. [ ] **CI grün auf genau diesem Head** (Check-Runs des Head-SHA; maßgeblich ist der Sammeljob `linux`: grün nur, wenn alle Teil-Jobs
   `tests (1)` … `tests (4)` und `tests (ohne-daten)` grün sind und die Zählprüfung „jeder Test genau einmal“ besteht; fehlt `linux`
   oder ist ein `tests (…)` rot, zählt es nicht). Nur `docs/**`/`*.md` geändert: CI startet nicht
   (Pfadfilter in `build.yml`) → „entfällt, nur Doku“ nach Bestätigung per `compare`/`--stat`. Gilt nicht für
   `docs/routines/**` und `STATUS.md`: sie sind Eingaben von `tools/abdeckung.py --check`, dafür läuft die CI immer.
4. [ ] **Originaldaten-Nachweis:** Tabelle von `tools/pruefen.sh` mit Originaldaten zum Head (PR, Fixlauf, Review oder CI mit
   `TRADERS_REFERENZ_TOKEN`; in der CI steht der Lauf mit Originaldaten verteilt auf `tests (1)` … `tests (4)`, die Summen und die
   Zählprüfung stehen in der Zusammenfassung von `linux`); bei Integrations-PRs alle drei Läufe einmal. Ein Review „nur Codelesen“, an unverifiziertem Stand
   oder „Originaldaten nicht geprüft“ zählt nicht.
5. [ ] **Review-Freigabe** als Datei in `docs/reviews/` (Ausnahme: §5 Punkt 10); offene P0/P1/P2 behoben oder vom Nutzer ausdrücklich zurückgestellt.
6. [ ] Kein Draft; Pflichtangaben vollständig; Restlücken in `docs/arbeitspakete.md` übertragen.
7. [ ] Merge **mit SHA-Bindung** (`PUT /repos/kaaasi/traders-redone/pulls/<nr>/merge` mit `sha=<freigegebener Head>`,
   `merge_method=merge`). In der Weboberfläche: Head-SHA unmittelbar vor dem Klick vergleichen.
8. [ ] Danach: CI auf `main` prüfen; Review-PR mergen; Status in `docs/arbeitspakete.md`, `STATUS.md`, `CHANGELOG.md` nachziehen.

## 7. Vertretung der Leitstelle → [anhang.md](anhang.md) A

## 8. GitHub Free → [anhang.md](anhang.md) B

Alle Agenten schreiben über dasselbe GitHub-Konto; wer was gemacht hat, zeigen nur Commit-Trailer, `Bearbeiter:` und
Übergabekommentare – deshalb Pflicht.
