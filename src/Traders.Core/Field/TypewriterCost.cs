namespace Traders.Core.Field;

/// <summary>
/// Computing time of the typewriter 0A69:0288(x, y, w, lines, count, colour, wait) with 0A69:0243 and 0A69:01AD (#429): the
/// own instructions of the three routines with strlen 0000:42E5, split at the frame boundaries of a typed character (the flip
/// of 21FD:060D and the delay 21FD:0185). The routines it calls – 0A96:001B and 0525 (output), 21FD:060D (5 before its flip,
/// 3 after it), 21A7:0054, 21FD:0245, 21FD:0185 – are charged where the caller handles them.
/// </summary>
// [ORIGINAL] 0A69:0288 instruction count: push, mov, push, xor, jmp (5), per test cmp, jl (2), per line 27 with the call of
// 0243 and add, inc (2), pop, pop bp, retf (3). 0243: a null line 7; else 14 with the call of strlen 0000:42E5 (16 for a
// segment ≠ 0, 18 for segment 0), 12 with the call of 01AD, add, pop bp, retf (3). 01AD: push, mov, push, mov, or, jz, xor,
// jmp (8); per test 7 with strlen; per character 19 with the calls of 0A96:001B, 0525 and 21FD:060D, cmp, jz (2), for a
// non-blank mov, push, mov, push, call 21A7:0054, pop, pop (7), call 21FD:0245 (1), mov, cwd, push, push, call 21FD:0185 (5),
// pop, pop, inc (3); after the last test cmp, jng (2) and, with a final wait ≤ 0, pop, pop, retf (3)
public static class TypewriterCost
{
    /// <summary>0288 up to its first loop test, the test included.</summary>
    public const long Entry = 5 + 2;

    /// <summary>A line of 0288 up to the call of 0243.</summary>
    public const long Line = 27;

    /// <summary>A null line: 0243 (7), add, inc and the next test of 0288.</summary>
    public const long NullLine = 7 + 2 + 2;

    /// <summary>strlen 0000:42E5 for a text in <paramref name="segment"/>.</summary>
    public static long Strlen(ushort segment) => segment != 0 ? 16 : 18;

    /// <summary>0243 up to the call of 01AD and the entry of 01AD up to its first test.</summary>
    public static long LineStart(ushort segment) => 14 + Strlen(segment) + 12 + 8;

    /// <summary>A character up to the call of 21FD:060D (its loop test included), 060D before its flip included.</summary>
    public static long BeforeFlip(ushort segment) => 7 + Strlen(segment) + 19 + 5;

    /// <summary>21FD:060D after its flip and the blank test.</summary>
    public const long AfterFlip = 3 + 2;

    /// <summary>The key click call around 21A7:0054 (its own count is the sound's).</summary>
    public const long ClickBefore = 5, ClickAfter = 2;

    /// <summary>The call of 21FD:0245 (its body is the pause check's) and the call of 21FD:0185.</summary>
    public const long PauseCall = 1, DelayCall = 5;

    /// <summary>After 21FD:0185: pop, pop, inc.</summary>
    public const long AfterDelay = 3;

    /// <summary>The end of a line: the last test of 01AD, cmp, jng, pop, pop, retf (final wait ≤ 0), 0243's add, pop, retf, add, inc and the next test of 0288.</summary>
    public static long LineEnd(ushort segment) => 7 + Strlen(segment) + 2 + 3 + 3 + 2 + 2;

    /// <summary>The return of 0288.</summary>
    public const long Exit = 3;
}
