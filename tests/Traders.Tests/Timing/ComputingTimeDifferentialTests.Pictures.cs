using System.IO.Compression;
using System.Security.Cryptography;
using Traders.RefEmu.Machine;

namespace Traders.Tests.Timing;

/// <summary>
/// The pictures of whole weeks, one by one (#489, review of PR #484 P3; #494): no picture of the port may be stepped over in the
/// comparison with the original, and none of the original's may be missing in the port. The robot battles have their own, stricter test
/// (<see cref="Robot_battle_pictures_lie_within_the_span_of_the_original_over_the_timer_phase"/>).
/// </summary>
public partial class ComputingTimeDifferentialTests
{
    /// <summary>
    /// A place where the port shows a picture that the content alone does not explain. It is accepted only if the original
    /// itself shows it there in a repetition from <paramref name="Start"/> with another timer phase (A066).
    /// </summary>
    /// <param name="Frame">RefEmu frame of the picture (for one only the port shows: the frame it would come on).</param>
    /// <param name="Extra">The port shows one picture more than the original's own run.</param>
    /// <param name="Start">RefEmu frame from which the original is repeated.</param>
    /// <param name="Reason">What differs.</param>
    /// <param name="Effect">Effect started at <paramref name="Start"/> in the repetitions (−1: none).</param>
    /// <param name="Ticks">Timer periods by which the repetitions' interrupts start later (whole ticks; the phase comes on top).</param>
    private sealed record KnownPicture(long Frame, bool Extra, long Start, string Reason, int Effect = -1, int Ticks = 0);

    // All of them are single frames in which a palette step 2295:00C5 is half written: the step writes its registers in the
    // retrace after its wait and is cut where the retrace ends; a timer interrupt before that point moves the cut.
    private static readonly KnownPicture[] KnownPictures =
    [
        // the original's own run has the whole step in this frame, with another phase the half one first (as the port)
        new(7309, true, 7299, "fade-out of the shop, week 0"),
        new(143744, true, 143734, "fade-out of the shop, week 8"),
        // the port's effect 3 of the second field round still sounds here: the load pause after it is shorter (A064; about 16 frames
        // from the effect to the picture in the port, 153 in the original). While it sounds, two of eight ticks of the effect
        // machine are long (289 and 515 instructions instead of 170; port and RefEmu alike), and the one of 515 cuts the step 20
        // registers earlier. The repetitions sound it too: from the first wait end after the load (frame 93077) with the first
        // tick fifteen later, which puts the long tick on this frame (seven later, one round of eight ticks before, until the trade's
        // correction of #537 moved the original's course)
        new(93093, true, 93076, "fade-in of the contest, week 5, effect 3 still sounding", Effect: 3, Ticks: 15),
        // a long tick of the sound cuts the original's own step earlier than one ordinary interrupt does
        new(27737, false, 27727, "trade, week 1"),
        new(38149, false, 38139, "robot phase, week 2"),
        new(52550, false, 52540, "robot phase, week 3"),
        new(72675, false, 72665, "trade, week 4"),
        new(144781, false, 144771, "robot phase, week 8"),
        // the first step after a new page: the picture before has other pixels and other registers
        new(64050, false, 64040, "planting, week 4"),
        new(68213, false, 68203, "robot phase, week 4"),
        new(139509, false, 139499, "planting, week 8"),
    ];

    /// <summary>
    /// A picture of the original's own run that the port does not show (#494). It is accepted only if the original itself leaves it
    /// out there in a repetition from <paramref name="Start"/> with another timer phase (A066) and then goes from the picture before
    /// it to the one after it exactly as the port does (<see cref="ExplainMissing"/>).
    /// </summary>
    /// <param name="Frame">RefEmu frame of the picture.</param>
    /// <param name="Start">RefEmu frame from which the original is repeated (before the picture before it).</param>
    /// <param name="Reason">Why it comes and goes with the phase.</param>
    private sealed record MissingPicture(long Frame, long Start, string Reason);

    private static readonly MissingPicture[] MissingPictures =
    [
        // the last palette step before the set-up of the shop changes no visible colour behind register 163: without an interrupt its
        // retrace writes 164 registers and shows it whole at once (as the port), behind one only 157, and one frame more shows the rest
        new(51977, 51967, "fade-out of the shop, week 3"),
        // the page copy 0A96:0C3F onto the page shown, 260 315 own instructions after the wait's end (entry of 23CD:06B9; the frame's
        // picture is taken 261 436 after the start of the retrace): with six interrupts before it (1 024 instructions) it is in that
        // picture, in the colours before the fade-in; with the seventh (1 192, as the port) it comes after it, and the next picture
        // shows it with the first palette step
        new(80007, 79993, "page copy of the stations, week 5"),
    ];

    /// <summary>
    /// Where the original draws on the page shown, one window for each routine: the report's opening wipe 0825:09C9, the
    /// catastrophe's columns 111D:07E2 and the trade's transition 0B9F:080C (21FD:0590). A picture there shows the line in
    /// progress at the end of the retrace.
    /// </summary>
    private static readonly (string Call, long From, long To)[] LineWindows =
        [("c3", 2860, 2895), ("c4", 94770, 94806), ("c23", 7876, 7985)];

    /// <summary>Calls that draw on the page shown (<see cref="LineWindows"/>): their pictures are kept pixel by pixel.</summary>
    private static bool DrawsOnShownPage(string label) => LineWindows.Any(w => label.EndsWith(w.Call, StringComparison.Ordinal));

    private static IReadOnlyList<long> PictureStartFrames { get; } =
        [.. KnownPictures.Select(k => k.Start).Concat(MissingPictures.Select(k => k.Start)).Concat(LineWindows.Select(w => w.From)).Distinct().Order()];

    /// <summary>
    /// Pixels by which a line in progress may differ behind one timer interrupt: 26 (168–173 instructions, 6 to 7 a pixel in the
    /// trade's lines, 11 to 13 in the others). The original's own pictures differ in the same way over the timer phase
    /// (<see cref="Robot_phase_scenario_line_in_progress_moves_with_the_timer_phase_in_the_original"/>).
    /// </summary>
    private const int InterruptPixels = 26;

    /// <summary>Least instructions of a pixel of the slow line routine 23CD:3821 (11 or 13): converts interrupts to pixels.</summary>
    private const int PixelInstructions = 11;

    /// <summary>Registers by which a repetition's cut may differ from the port's at a known place: interrupts differ by a few instructions.</summary>
    private const int ReplayRegisters = 1;

    /// <summary>Timer phases of the repetitions at the known places (a half-written step shows in about one of ten).</summary>
    private const int PicturePhases = 64;

    private static Content ContentOf(byte[] pixels, byte[] dac, bool pack) => new(Convert.ToHexString(SHA1.HashData(pixels)),
        [.. dac.Take(768).Select(v => (byte)(v & 0x3F))], pack ? Pack(pixels) : null);

    private static byte[] Pack(byte[] pixels)
    {
        using var packed = new MemoryStream();
        using (var z = new DeflateStream(packed, CompressionLevel.Fastest)) z.Write(pixels);
        return packed.ToArray();
    }

    private static byte[] Unpack(byte[] packed)
    {
        using var z = new DeflateStream(new MemoryStream(packed), CompressionMode.Decompress);
        using var pixels = new MemoryStream();
        z.CopyTo(pixels);
        return pixels.ToArray();
    }

    /// <summary>
    /// Every picture the port shows in the week calls of the scenario roboterwochen (weeks 0 to 10, up to the end of the RefEmu
    /// run) is one of the original's at the same place in the order of the call, or stands for one on the same frame and shows
    ///   (a) the same pixels and the same palette step, cut at most <see cref="InterruptRegisters"/> registers apart (one timer
    ///       interrupt, A066; <see cref="StepCutError"/>),
    ///   (b) the same drawing on the page shown, a few pixels of the line in progress further or less far
    ///       (<see cref="LineError"/>), or
    ///   (c) what the original shows there itself with another timer phase (<see cref="KnownPictures"/>, repeated here).
    /// Any other picture is an error, above all one the port shows in addition (#489): before, no test looked for one. The other way
    /// round, every picture of the original's calls that no picture of the port is or stands for is an error too (#494), unless the
    /// original itself leaves it out with another timer phase (<see cref="MissingPictures"/>, repeated here). Program
    /// start and menu are not compared (the port has no loading there).
    /// Counter-checks: <see cref="Robot_phase_and_the_other_calls_report_changed_pictures"/>,
    /// <see cref="Robot_phase_and_the_other_calls_report_left_out_pictures"/>.
    /// </summary>
    // Against the RefEmu, 2295:00C5: the cut of every palette step in the picture of its retrace
    [GameDataFact]
    public void Robot_phase_and_the_other_calls_show_no_picture_only_the_port_has()
    {
        var r = Run(SpanScenario);
        var found = ComparePictures(r, r.PortChanges);
        output.WriteLine($"{found.Calls} calls, {found.Paired} pictures of the port are the original's; " + string.Join(", ",
            found.Others.GroupBy(o => o.Kind).Select(g => $"{g.Count()} {g.Key}")) + $"; {found.OnlyOriginal.Count} only in the original");
        foreach (var o in found.Others.Where(o => o.Kind == "known")) output.WriteLine($"{o.Label} port {o.Port.Frame}: {o.Text}");
        foreach (var o in found.OnlyOriginal) output.WriteLine($"{o.Label} original {o.Known.Frame}: {o.Text}");
        Assert.True(found.Errors.Count == 0, $"{found.Errors.Count} pictures differ between port and original: {string.Join("; ", found.Errors.Take(20))}");
        Assert.True(found.Calls > 90 && found.Paired > 25_000, $"only {found.Calls} calls, {found.Paired} pictures compared");
        // a known place that no longer differs is to be removed from the list
        var unused = KnownPictures.Where(k => found.Others.All(o => o.Known != k)).ToList();
        Assert.True(unused.Count == 0, $"known places without a difference: {string.Join(", ", unused.Select(k => k.Frame))}");
        var shown = MissingPictures.Where(k => found.OnlyOriginal.All(o => o.Known != k)).ToList();
        Assert.True(shown.Count == 0, $"known missing pictures that are not missing: {string.Join(", ", shown.Select(k => k.Frame))}");
    }

    /// <summary>
    /// Counter-checks to <see cref="Robot_phase_and_the_other_calls_show_no_picture_only_the_port_has"/>: in every call an
    /// invented picture and a second showing of the next picture, each at three places on a frame without a change, are reported;
    /// and so is every picture accepted for another one once a pixel or a colour register of it is changed.
    /// </summary>
    [GameDataFact]
    public void Robot_phase_and_the_other_calls_report_changed_pictures()
    {
        var r = Run(SpanScenario);
        var green = new List<string>();
        int inserted = 0;
        long end = r.PortChanges.Last(c => c.Label == r.OriginalChanges[^1].Label).Frame;
        foreach (var call in r.PortChanges.Where(c => c.Label.StartsWith('w') && c.Frame <= end).GroupBy(c => c.Label))
        {
            // the RefEmu run ends within its last call
            if (call.Key == r.OriginalChanges[^1].Label) continue;
            var pictures = call.ToList();
            var free = Enumerable.Range(0, pictures.Count - 1).Where(i => pictures[i + 1].Frame > pictures[i].Frame + 1).ToList();
            foreach (int i in new[] { free.Count / 4, free.Count / 2, free.Count * 3 / 4 }.Distinct().Where(k => k < free.Count).Select(k => free[k]))
                foreach (string hash in new[] { Invented, pictures[i + 1].Hash })
                {
                    inserted++;
                    if (ComparePictures(r, WithPicture(r.PortChanges, pictures[i].Frame + 1, hash), call.Key).Errors.Count == 0)
                        green.Add($"{call.Key} port {pictures[i].Frame + 1} ({hash[..5]})");
                }
        }
        // two of them by name, green in every test before #489: the trade of week 0 and the shop of week 1
        foreach (var (call, frame) in new[] { ("w0c23", 8087L), ("w1c18", 16138L) })
        {
            var errors = ComparePictures(r, WithPicture(r.PortChanges, frame, Invented), call).Errors;
            output.WriteLine($"{call} port frame {frame}: {(errors.Count > 0 ? "red" : "green")} {string.Join("; ", errors)}");
            if (errors.Count == 0) green.Add($"{call} port {frame}");
        }
        output.WriteLine($"{inserted} pictures inserted");
        Assert.True(inserted > 400, $"only {inserted} pictures inserted");
        Assert.True(green.Count == 0, $"{green.Count} inserted pictures not reported: {string.Join(", ", green.Take(20))}");

        int changed = 0;
        foreach (var o in ComparePictures(r, r.PortChanges).Others)
        {
            var content = r.PortContents[o.Port.Frame];
            foreach (var (what, other) in Altered(content))
            {
                changed++;
                if (Explain(r, o.OriginalIndex, o.Port with { Hash = Invented }, other, o.Before, o.After, o.Extra).Kind is not null)
                    green.Add($"{o.Label} port {o.Port.Frame} ({o.Kind}): {what}");
            }
        }
        output.WriteLine($"{changed} accepted pictures changed");
        Assert.True(changed > 4000, $"only {changed} pictures changed");
        Assert.True(green.Count == 0, $"{green.Count} changed pictures accepted: {string.Join(", ", green.Take(20))}");

        static IEnumerable<(string, Content)> Altered(Content c)
        {
            // colour register 0 to a value no palette holds next to it (the lowest bit of all three components)
            byte[] dac = [.. c.Dac];
            for (int i = 0; i < 3; i++) dac[i] ^= 1;
            yield return ("register 0", c with { Dac = dac });
            if (c.Packed is not { } packed)
            {
                yield return ("a pixel", c with { Pixels = Invented });
                yield break;
            }
            // a pixel in the last row to a colour index that its neighbours in time do not have there
            var pixels = Unpack(packed);
            pixels[^1] ^= 0x55;
            yield return ("the last pixel", ContentOf(pixels, c.Dac, pack: true));
        }
    }

    /// <summary>
    /// Counter-checks to <see cref="Robot_phase_and_the_other_calls_show_no_picture_only_the_port_has"/> for the other direction (#494):
    /// a picture of the port left out is reported – in every call the pictures at a quarter, half and three quarters, the first and the last
    /// one, one that stands for another picture of the original of each kind, both neighbours of every <see cref="MissingPictures"/>, and in the robot
    /// battles every <see cref="BattleOmissionStep"/>-th picture, there also by the battles' own pairing (<see cref="PairBattles"/>).
    /// </summary>
    [GameDataFact]
    public void Robot_phase_and_the_other_calls_report_left_out_pictures()
    {
        var r = Run(SpanScenario);
        var green = new List<string>();
        int calls = 0, battles = 0;
        // the RefEmu run ends within its last call: the port's pictures after its last picture are not compared
        string last = r.OriginalChanges[^1].Label.TrimEnd('k');
        var accepted = ComparePictures(r, r.PortChanges);
        Assert.Empty(accepted.Errors);
        void LeaveOut(Change c, string what)
        {
            calls++;
            if (ComparePictures(r, Without(r.PortChanges, c), c.Label).Errors.Count == 0) green.Add($"{c.Label} port {c.Frame} ({what})");
        }
        foreach (var call in r.PortChanges.Where(c => c.Label.StartsWith('w')).GroupBy(c => c.Label).TakeWhile(g => g.Key != last))
        {
            var pictures = call.ToList();
            foreach (int i in new[] { 0, pictures.Count / 4, pictures.Count / 2, pictures.Count * 3 / 4, pictures.Count - 1 }.Distinct())
                LeaveOut(pictures[i], "in the call");
        }
        foreach (var kind in accepted.Others.Where(o => !o.Extra).GroupBy(o => (o.Kind, o.Label)))
            LeaveOut(kind.ElementAt(kind.Count() / 2).Port, kind.Key.Kind);
        // the other way round: without a picture only the port shows, the call is as the original's own run
        foreach (var o in accepted.Others.Where(o => o.Extra))
            Assert.Empty(ComparePictures(r, Without(r.PortChanges, o.Port), o.Label).Errors);
        foreach (var missing in accepted.OnlyOriginal)
        {
            LeaveOut(missing.Before, "before a known missing picture");
            LeaveOut(missing.After, "after a known missing picture");
            // the repetitions are no free pass: with some phases the original shows the picture, and with none it goes on without the next one too
            int at = r.PortChanges.ToList().IndexOf(missing.After);
            long frame = r.OriginalChanges.Last(c => c.Frame < missing.Known.Frame).Frame;
            var repetitions = MissingRepetitions(r, missing.Known);
            Assert.Contains(repetitions, p => p.Any(x => x.Frame == missing.Known.Frame && x.Hash == r.OriginalChanges.First(c => c.Frame == x.Frame).Hash));
            Assert.DoesNotContain(repetitions, p => GoesAsThePort(p, missing.Before, r.PortChanges[at + 1], frame));
        }
        // the robot battles: the port's pictures from the original's first one of the battle on
        for (int w = 1; w <= 9; w++)
        {
            string label = $"w{w}c18";
            if (r.OriginalChanges.FirstOrDefault(c => c.Label == label + "k") is not { } first) continue;
            var port = r.PortChanges.Where(c => c.Label == label).ToList();
            int from = port.FindLastIndex(c => c.Hash == first.Hash);
            Assert.True(from > 0, $"{label}: the port does not show the first picture of the battle");
            for (int i = from; i < port.Count; i += BattleOmissionStep)
            {
                battles++;
                LeaveOut(port[i], "battle");
                if (PairBattles(r, Without(r.PortChanges, port[i]), _ => { }).Missing.Count == 0) green.Add($"{label} port {port[i].Frame} (battle pairing)");
            }
        }
        output.WriteLine($"{calls} pictures left out, {battles} of them in the battles");
        Assert.True(calls > 500 && battles > 80, $"only {calls} pictures left out, {battles} in the battles");
        Assert.True(green.Count == 0, $"{green.Count} left out pictures not reported: {string.Join(", ", green.Take(20))}");
    }

    /// <summary>Every how many pictures of a robot battle one is left out in <see cref="Robot_phase_and_the_other_calls_report_left_out_pictures"/>.</summary>
    private const int BattleOmissionStep = 23;

    /// <summary>The changes without <paramref name="picture"/>: the port keeps the picture before it.</summary>
    private static List<Change> Without(IReadOnlyList<Change> changes, Change picture)
    {
        var rest = changes.Where(c => c != picture).ToList();
        Assert.True(rest.Count == changes.Count - 1, $"picture {picture.Frame} is there {changes.Count - rest.Count} times");
        return rest;
    }

    /// <summary>
    /// The evidence for (b) of <see cref="Robot_phase_and_the_other_calls_show_no_picture_only_the_port_has"/>: repeated with
    /// <see cref="Phases"/> timer phases, the original itself shows the line in progress further or less far on the same frame, in
    /// each of the three routines that draw on the page shown, and never differs in more than the rule allows the port
    /// (<see cref="LineInProgress"/>).
    /// </summary>
    // Against the RefEmu, 0B9F:080C: the line in progress of the trade's transition over the timer phase
    // Against the RefEmu, 111D:07E2: the line in progress of the catastrophe's columns over the timer phase
    [GameDataFact]
    public void Robot_phase_scenario_line_in_progress_moves_with_the_timer_phase_in_the_original()
    {
        var r = Run(SpanScenario);
        foreach (var (call, from, to) in LineWindows)
        {
            var own = Repeat(r.PictureStarts[from], null, to, pixels: true);
            int most = 0, differ = 0;
            var wrong = new List<string>();
            for (int k = 0; k < Phases; k++)
                foreach (var p in Repeat(r.PictureStarts[from], 0x4000L * k / Phases, to, pixels: true))
                {
                    int i = own.FindIndex(o => o.Frame == p.Frame);
                    if (i <= 0 || i + 1 == own.Count || own[i].Content.Pixels == p.Content.Pixels) continue;
                    var (error, pixels) = LineInProgress(own[i].Content, p.Content, own[i - 1].Content, own[i + 1].Content,
                        Math.Abs(own[i].Interrupts - p.Interrupts));
                    if (error is not null) wrong.Add($"frame {p.Frame}, phase {k}: {error}");
                    differ++;
                    most = Math.Max(most, pixels);
                }
            output.WriteLine($"{call} from frame {from}: {differ} pictures of {Phases} repetitions differ from the original's own run, by up to {most} pixels");
            Assert.True(differ > 20 && most > 10, $"{call}: {differ} pictures differ, by up to {most} pixels");
            Assert.True(wrong.Count == 0, $"{call}: {wrong.Count} pictures differ in more than the line in progress: {string.Join("; ", wrong.Take(10))}");
        }
    }

    /// <summary>A picture of the port that is not the original's but accepted: why (<paramref name="Kind"/>, <paramref name="Text"/>).</summary>
    private sealed record OtherPicture(string Label, int OriginalIndex, Change Port, Change? Before, Change? After, bool Extra, string Kind,
        string Text, KnownPicture? Known);

    /// <summary>A picture of the original the port does not show, accepted (<see cref="MissingPictures"/>), and the port's pictures around it.</summary>
    private sealed record OnlyOriginalPicture(string Label, MissingPicture Known, Change Before, Change After, string Text);

    private sealed record PictureComparison(int Calls, int Paired, List<OnlyOriginalPicture> OnlyOriginal, List<OtherPicture> Others, List<string> Errors);

    /// <summary>
    /// Compares the port's pictures call by call with the original's: the longest common sequence pairs them, every other picture
    /// of the port needs an explanation (<see cref="Explain"/>), and so does every picture of the original left over
    /// (<see cref="ExplainMissing"/>, #494). With <paramref name="only"/> set, only that call.
    /// </summary>
    private static PictureComparison ComparePictures(Runs r, IReadOnlyList<Change> portChanges, string? only = null)
    {
        static string Call(Change c) => c.Label.TrimEnd('k');
        var original = r.OriginalChanges;
        var calls = original.Select((c, i) => (Label: Call(c), Index: i)).Where(x => x.Label.StartsWith('w')).GroupBy(x => x.Label, x => x.Index)
            .Select(g => (Label: g.Key, Indices: g.ToList())).ToList();
        var ports = portChanges.Where(c => c.Label.StartsWith('w')).GroupBy(c => c.Label).ToDictionary(g => g.Key, g => g.ToList());
        var others = new List<OtherPicture>();
        var errors = new List<string>();
        var onlyOriginal = new List<OnlyOriginalPicture>();
        int paired = 0, compared = 0;
        // the calls up to the last one of the RefEmu run are the same ones in the same order
        if (only is null && !ports.Keys.Take(calls.Count).SequenceEqual(calls.Select(c => c.Label)))
            errors.Add($"other calls with pictures: {string.Join(" ", ports.Keys.Take(calls.Count).Except(calls.Select(c => c.Label)))} only in the port, " +
                       $"{string.Join(" ", calls.Select(c => c.Label).Except(ports.Keys))} only in the original");
        foreach (var (label, indices) in calls)
        {
            if ((only is not null && label != only) || !ports.TryGetValue(label, out var b)) continue;
            compared++;
            var pairs = CommonSequence([.. indices.Select(i => original[i].Hash)], [.. b.Select(c => c.Hash)]);
            paired += pairs.Count;
            // the gaps between two pairs, before the first and after the last
            for (int g = 0; g <= pairs.Count; g++)
            {
                var (a0, b0) = g == 0 ? (-1, -1) : pairs[g - 1];
                var (a1, b1) = g == pairs.Count ? (indices.Count, b.Count) : pairs[g];
                long? before = a0 < 0 ? null : b[b0].Frame - original[indices[a0]].Frame;
                long? after = a1 == indices.Count ? null : b[b1].Frame - original[indices[a1]].Frame;
                // the RefEmu run ends within its last call: what the port shows after the original's last picture is not compared
                if (label == calls[^1].Label && g == pairs.Count)
                    while (b1 > b0 + 1 && (before is null || b[b1 - 1].Frame - before > original[indices[^1]].Frame)) b1--;
                int next = a0 + 1;
                void Missing(int from, int to)
                {
                    for (int i = from; i < to; i++)
                    {
                        // the port's pictures around its place: the last one up to it and the first one after it
                        long? shift = before ?? after;
                        int behind = shift is null ? -1 : b.FindIndex(b0 + 1, x => x.Frame - shift >= original[indices[i]].Frame);
                        var (text, known, pb, pa) = ExplainMissing(r, indices[i], behind > 0 ? b[behind - 1] : null, behind < 0 ? null : b[behind]);
                        if (known is null || pb is null || pa is null)
                            errors.Add($"{label} original {original[indices[i]].Frame} ({original[indices[i]].Hash[..5]}): {text}");
                        else onlyOriginal.Add(new OnlyOriginalPicture(label, known, pb, pa, text));
                    }
                }
                for (int j = b0 + 1; j < b1; j++)
                {
                    // the original's picture on the same frame, counted from the pair before or after
                    int at = Enumerable.Range(next, a1 - next).FirstOrDefault(i =>
                        b[j].Frame - original[indices[i]].Frame is var shift && (shift == before || shift == after), -1);
                    bool extra = at < 0;
                    if (!extra)
                    {
                        Missing(next, at);
                        next = at + 1;
                    }
                    // for a picture only the port shows: the original's picture before it (−1 before the first pair of a call)
                    int index = extra ? (a0 < 0 ? -1 : indices[a0]) : indices[at];
                    var (pb, pa) = (j > 0 ? b[j - 1] : null, j + 1 < b.Count ? b[j + 1] : null);
                    var (kind, text, known) = r.PortContents.TryGetValue(b[j].Frame, out var content)
                        ? Explained.GetOrAdd((r, index, b[j], pb, pa, extra), _ => Explain(r, index, b[j], content, pb, pa, extra))
                        : (null, "a picture the port did not show", null);
                    if (kind is null) errors.Add($"{label} port {b[j].Frame} ({b[j].Hash[..5]}): {text}");
                    else others.Add(new OtherPicture(label, index, b[j], pb, pa, extra, kind, text, known));
                }
                Missing(next, a1);
            }
        }
        return new PictureComparison(compared, paired, onlyOriginal, others, errors);
    }

    /// <summary>
    /// The answers of <see cref="Explain"/> for the port's own pictures: the counter-checks compare the same calls again and again with
    /// one picture more or less, and unpacking the pixels of all lines in progress each time took them minutes.
    /// </summary>
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<(Runs, int Index, Change Port, Change? Before, Change? After, bool Extra),
        (string? Kind, string Text, KnownPicture? Known)> Explained = new();

    /// <summary>
    /// Why the port may show <paramref name="content"/> for the original's picture <paramref name="index"/> (or, with
    /// <paramref name="extra"/>, in addition after it); no kind: it may not, and the text says what is wrong.
    /// </summary>
    private static (string? Kind, string Text, KnownPicture? Known) Explain(Runs r, int index, Change port, Content content, Change? before,
        Change? after, bool extra)
    {
        if (index < 0) return (null, "only in the port, before the first picture of the original's call", null);
        var c = r.OriginalChanges[index];
        string error = "only in the port";
        long frame = c.Frame;
        if (extra)
        {
            // the frame it would come on in the original
            var pair = before;
            if (pair is null || pair.Hash != c.Hash) return (null, error, null);
            frame += port.Frame - pair.Frame;
        }
        else
        {
            var o = r.OriginalContents[c.Frame];
            var (pb, pa) = (index > 0 ? r.OriginalContents[r.OriginalChanges[index - 1].Frame] : null,
                index + 1 < r.OriginalChanges.Count ? r.OriginalContents[r.OriginalChanges[index + 1].Frame] : null);
            if (o.Pixels == content.Pixels)
            {
                if (pb is null || pa is null) error = "no picture before or after it";
                else if (StepCutError(pb, pa, o, content, InterruptRegisters) is { } e) error = e;
                else return ("palette steps cut at another register", "", null);
            }
            else if (LineError(r, c, o, content, pb, pa) is { } e) error = e;
            else return ("lines in progress", "", null);
        }
        if (KnownPictures.FirstOrDefault(k => k.Frame == frame && k.Extra == extra) is not { } known)
            return (null, $"{error} (original's frame {frame})", null);
        int shown = Repetitions(r, known).Count(p => Shows(p, frame, port, content));
        return shown == 0
            ? (null, $"{error}; the original does not show it over {PicturePhases} timer phases either (frame {frame})", null)
            : ("known", $"{known.Reason}, frame {frame}: {error}; the original shows it in {shown} of {PicturePhases} timer phases", known);
    }

    /// <summary>
    /// Why the port may leave out the original's picture <paramref name="index"/> between its pictures <paramref name="before"/> and
    /// <paramref name="after"/>; no known place: it may not, and the text says what is wrong.
    /// </summary>
    private static (string Text, MissingPicture? Known, Change? Before, Change? After) ExplainMissing(Runs r, int index, Change? before, Change? after)
    {
        var c = r.OriginalChanges[index];
        const string error = "not shown by the port";
        if (MissingPictures.FirstOrDefault(k => k.Frame == c.Frame) is not { } known) return (error, null, null, null);
        if (before is null || after is null) return ($"{error}, no picture of the port before or after it", null, null, null);
        // the port goes from the original's picture before it to the original's picture after it
        if (before.Hash != r.OriginalChanges[index - 1].Hash || after.Hash != r.OriginalChanges[index + 1].Hash)
            return ($"{error}, and its pictures before and after it are not the original's", null, null, null);
        int without = MissingRepetitions(r, known).Count(p => GoesAsThePort(p, before, after, r.OriginalChanges[index - 1].Frame));
        return without == 0
            ? ($"{error}; the original does not leave it out as the port does over {PicturePhases} timer phases either", null, null, null)
            : ($"{known.Reason}; the original leaves it out in {without} of {PicturePhases} timer phases", known, before, after);
    }

    /// <summary>
    /// True if the repetition shows <paramref name="after"/> as the next picture after <paramref name="before"/> (on the original's frame
    /// <paramref name="frame"/>), as many frames later as the port does.
    /// </summary>
    private static bool GoesAsThePort(List<Picture> repetition, Change before, Change after, long frame)
    {
        int i = repetition.FindIndex(p => p.Frame == frame && p.Hash == before.Hash);
        return i >= 0 && i + 1 < repetition.Count && repetition[i + 1].Hash == after.Hash
            && repetition[i + 1].Frame - frame == after.Frame - before.Frame;
    }

    /// <summary>
    /// Null if <paramref name="original"/> and <paramref name="port"/> have the registers of the step from <paramref name="before"/>
    /// to <paramref name="after"/> up to a cut, the cuts at most <paramref name="registers"/> apart. Unlike <see cref="StepError"/> the
    /// cut may lie within a register (three writes), and only the two pictures compared have the same pixels.
    /// </summary>
    private static string? StepCutError(Content before, Content after, Content original, Content port, int registers)
    {
        if (port.Pixels != original.Pixels) return "other pixels than the original";
        if (Cut(original) is not { } a) return "the original's registers are not a palette step written so far";
        if (Cut(port) is not { } b) return "the port's registers are not the palette step written so far";
        int apart = Math.Max(0, Math.Max(a.Least - b.Most, b.Least - a.Most));
        return apart <= 3 * registers ? null : $"palette step cut {apart / 3.0:F1} registers apart";

        (int Least, int Most)? Cut(Content c)
        {
            int least = 0, most = 768;
            for (int i = 0; i < 768; i++)
            {
                if (c.Dac[i] != before.Dac[i]) least = i + 1;
                if (most == 768 && c.Dac[i] != after.Dac[i]) most = i;
            }
            return least <= most ? (least, most) : null;
        }
    }

    /// <summary>
    /// Null if the port's picture is the original's <paramref name="o"/> with the line in progress further or less far: the same
    /// registers, every differing pixel as in the original's picture after (further) or every one as in the picture before (less
    /// far), and not more of them than the interrupts allow: one interrupt and what the interrupts of this wait's work differ by in
    /// the two runs (effects still sounding after a shorter load pause, A064).
    /// </summary>
    private static string? LineError(Runs r, Change c, Content o, Content port, Content? before, Content? after)
    {
        var a = r.Original.Where(w => w.Label == c.Label).ToList();
        var b = r.Port.Where(w => w.Label == c.Label).ToList();
        int wait = a.FindIndex(w => w.EndFrame >= c.Frame);
        long interrupts = wait < 0 || a.Count != b.Count ? 0 : Math.Abs(a[wait].Work - a[wait].OwnWork - b[wait].Interrupts);
        return LineInProgress(o, port, before, after, interrupts).Error;
    }

    /// <summary>
    /// Compares two pictures of the same drawing; <paramref name="interrupts"/>: instructions by which the interrupts of the two
    /// runs differ. The error (null: only the line in progress differs) and the pixels that differ.
    /// </summary>
    private static (string? Error, int Pixels) LineInProgress(Content o, Content other, Content? before, Content? after, long interrupts)
    {
        if (o.Packed is null || other.Packed is null) return ("other pixels than the original", 0);
        if (!o.Dac.AsSpan().SequenceEqual(other.Dac)) return ("other pixels and other registers than the original", 0);
        byte[] x = Unpack(o.Packed), y = Unpack(other.Packed);
        var differ = Enumerable.Range(0, x.Length).Where(i => x[i] != y[i]).ToList();
        bool As(Content? neighbour) => neighbour?.Packed is { } packed && Unpack(packed) is var z && differ.All(i => y[i] == z[i]);
        if (!As(before) && !As(after)) return ($"{differ.Count} other pixels, not those of the line in progress", differ.Count);
        long most = InterruptPixels + interrupts / PixelInstructions;
        return (differ.Count <= most ? null : $"the line in progress {differ.Count} pixels apart, at most {most} by the interrupts", differ.Count);
    }

    /// <summary>A picture change of a repetition; <paramref name="Interrupts"/>: instructions of the interrupts since its start.</summary>
    private sealed record Picture(long Frame, string Hash, Content Content, long Interrupts);

    /// <summary>
    /// True if the repetition shows the port's picture on <paramref name="frame"/>: the same picture, or the same half-written
    /// palette step cut at most <see cref="ReplayRegisters"/> register apart.
    /// </summary>
    private static bool Shows(List<Picture> repetition, long frame, Change port, Content content)
    {
        int i = repetition.FindIndex(p => p.Frame == frame);
        if (i < 0) return false;
        if (repetition[i].Hash == port.Hash) return true;
        return i > 0 && i + 1 < repetition.Count && repetition[i + 1].Frame == frame + 1
            && StepCutError(repetition[i - 1].Content, repetition[i + 1].Content, repetition[i].Content, content, ReplayRegisters) is null;
    }

    private static readonly System.Collections.Concurrent.ConcurrentDictionary<KnownPicture, List<List<Picture>>> KnownRepetitions = new();

    /// <summary>The original from the start of a known place with <see cref="PicturePhases"/> timer phases (run once).</summary>
    private static List<List<Picture>> Repetitions(Runs r, KnownPicture known) => KnownRepetitions.GetOrAdd(known, k =>
        [.. Enumerable.Range(0, PicturePhases).Select(n => Repeat(r.PictureStarts[k.Start], 0x4000L * k.Ticks + 0x4000L * n / PicturePhases, k.Frame + 6, effect: k.Effect))]);

    private static readonly System.Collections.Concurrent.ConcurrentDictionary<MissingPicture, List<List<Picture>>> KnownMissingRepetitions = new();

    /// <summary>The same for a known missing picture.</summary>
    private static List<List<Picture>> MissingRepetitions(Runs r, MissingPicture known) => KnownMissingRepetitions.GetOrAdd(known, k =>
        [.. Enumerable.Range(0, PicturePhases).Select(n => Repeat(r.PictureStarts[k.Start], 0x4000L * n / PicturePhases, k.Frame + 6))]);

    /// <summary>
    /// The picture changes of the original from <paramref name="snapshot"/> up to <paramref name="to"/>, its next timer interrupt
    /// <paramref name="shift"/> PIT clocks after the start (null: unshifted), as <see cref="BattlePictures"/>, with their contents. With
    /// <paramref name="effect"/> set, the program's own 21A7:0054(0, effect) is called first.
    /// </summary>
    private static List<Picture> Repeat(MachineSnapshot snapshot, long? shift, long to, bool pixels = false, int effect = -1)
    {
        var p = Traders.RefEmu.OriginalProgram.Resume(TestGameData.DosDir, snapshot).CorrectSideChoice();
        var m = p.Machine;
        if (effect >= 0)
        {
            ushort[] registers = [.. m.Cpu.R], segments = [.. m.Cpu.S];
            var (ip, flags) = (m.Cpu.IP, m.Cpu.Flags);
            p.Call(0x21A7, 0x0054, 0, (ushort)effect);
            registers.CopyTo(m.Cpu.R, 0);
            segments.CopyTo(m.Cpu.S, 0);
            (m.Cpu.IP, m.Cpu.Flags) = (ip, flags);
        }
        if (shift is { } s) NextTimerIrq.SetValue(m, m.Now + s);
        long interrupts = m.InterruptInstructions;
        var list = new List<Picture>();
        byte[]? prev = null;
        while (m.FrameNumber <= to && !m.Exited)
        {
            long next = m.FrameNumber + 1;
            m.RunFor(1.0, mm => mm.FrameNumber >= next || mm.Exited);
            var (_, _, px) = m.Vga.RenderFrame();
            var dac = m.Vga.Dac;
            var rgb = new byte[px.Length * 3];
            for (int i = 0; i < px.Length; i++)
                for (int c = 0; c < 3; c++) rgb[3 * i + c] = (byte)(dac[3 * px[i] + c] & 0x3F);
            if (prev is not null && !prev.AsSpan().SequenceEqual(rgb))
                list.Add(new Picture(m.FrameNumber, Convert.ToHexString(SHA1.HashData(rgb))[..12], ContentOf(px, dac, pixels), m.InterruptInstructions - interrupts));
            prev = rgb;
        }
        return list;
    }

    /// <summary>A longest common sequence of the two lists of hashes, as pairs of indices in order.</summary>
    private static List<(int A, int B)> CommonSequence(string[] a, string[] b)
    {
        int start = 0, tail = 0;
        while (start < a.Length && start < b.Length && a[start] == b[start]) start++;
        while (tail < a.Length - start && tail < b.Length - start && a[a.Length - 1 - tail] == b[b.Length - 1 - tail]) tail++;
        int n = a.Length - start - tail, m = b.Length - start - tail;
        var length = new int[n + 1, m + 1];
        for (int i = n - 1; i >= 0; i--)
            for (int j = m - 1; j >= 0; j--)
                length[i, j] = a[start + i] == b[start + j] ? length[i + 1, j + 1] + 1 : Math.Max(length[i + 1, j], length[i, j + 1]);
        var pairs = Enumerable.Range(0, start).Select(i => (i, i)).ToList();
        for (int i = 0, j = 0; i < n && j < m;)
            if (a[start + i] == b[start + j]) pairs.Add((start + i++, start + j++));
            else if (length[i + 1, j] >= length[i, j + 1]) i++;
            else j++;
        pairs.AddRange(Enumerable.Range(0, tail).Select(i => (a.Length - tail + i, b.Length - tail + i)));
        return pairs;
    }
}
