namespace Traders.Core;

/// <summary>
/// Port of the game's own random generator at 21FD:01BA (T.EXE b73a2170...).
/// <code>
/// int random(int n) {            // Turbo C, far
///   if (n == 0) { seed = time(NULL); return 0; }   // re-seed from the clock
///   seed = seed * 0xBB40E62DUL + 1;
///   return (unsigned long)(seed >> 8) % (unsigned long)(unsigned)(n + 1);
/// }
/// </code>
/// Seed lives at DS:10D2 (32 bit) and starts at 1. The result range is 0..n inclusive.
/// The clock value for re-seeding is an explicit input so games can be replayed.
/// </summary>
// [ORIGINAL] 21FD:01BA – random(n), finding docs/routines/21FD_01BA_random.md
public sealed class OriginalRandom
{
    public const uint Multiplier = 0xBB40E62Du;
    public const uint InitialSeed = 1;

    private readonly IClockInput _clock;

    public OriginalRandom(IClockInput clock, uint seed = InitialSeed)
    {
        _clock = clock;
        Seed = seed;
    }

    /// <summary>Generator state as stored at DS:10D2.</summary>
    public uint Seed { get; set; }

    /// <summary>Number of calls so far (diagnostics for differential tests).</summary>
    public long Calls { get; private set; }

    /// <summary>
    /// Number of draws that may have decided something: all but those of <see cref="NextUndecided"/>. The battle needs it to prove that it only
    /// repeats itself (<see cref="Robots.Combat.BattleCycle"/>, #559); nothing else depends on it.
    /// </summary>
    public long Decisions { get; private set; }

    /// <summary>The same draw as <see cref="Next"/>, for a number no state of the game depends on (a spark, a piece of debris).</summary>
    public short NextUndecided(short n)
    {
        long decisions = Decisions;
        short value = Next(n);
        Decisions = decisions;
        return value;
    }

    /// <summary>A number drawn with <see cref="NextUndecided"/> has decided something after all.</summary>
    public void Decide() => Decisions++;

    /// <summary>Exactly reproduces <c>random(n)</c>; <paramref name="n"/> is the original 16-bit int argument.</summary>
    public short Next(short n)
    {
        Calls++;
        Decisions++;
        if (n == 0)
        {
            Seed = unchecked((uint)_clock.TimeSeconds());
            return 0;
        }
        Seed = unchecked(Seed * Multiplier + 1u);
        uint divisor = unchecked((ushort)(n + 1)); // n+1 computed in 16 bit, zero-extended
        uint value = (Seed >> 8) % divisor;         // LUMOD; divisor 0 would be a DOS divide error
        return unchecked((short)value);
    }

    /// <summary>
    /// Instructions of <c>random(n)</c> (21FD:01BA, n ≠ 0) for the generator state <paramref name="seed"/> before the call, its
    /// return included (computing time, #429).
    /// </summary>
    // [ORIGINAL] 21FD:01BA instruction count: 28 of its own; LXMUL 0000:4F4E 14, one more when the seed's high word is not 0;
    // LXRSH 0000:5058 (8 bits) 10; LUMOD 0000:4FA0: 24 when the dividend's high word is 0 (div), otherwise 35 and per bit of the
    // shift-subtract loop 0000:4FEE 7 (remainder's high word below the divisor's), 11 (above), 10 (equal, low word below) or
    // 13 (equal, subtracted)
    public static long Cost(uint seed, short n)
    {
        if (n == 0) throw new ArgumentOutOfRangeException(nameof(n), "random(0) re-seeds from the clock (not counted)");
        long c = 28 + 14 + ((seed >> 16) != 0 ? 1 : 0) + 10;
        uint dividend = unchecked(seed * Multiplier + 1u) >> 8;
        uint divisor = unchecked((ushort)(n + 1));
        if ((dividend >> 16) == 0) return c + 24;
        c += 35;
        ushort bp = (ushort)(divisor >> 16), bx = (ushort)divisor;
        uint remainder = 0;
        for (int i = 0; i < 32; i++)
        {
            remainder = (remainder << 1) | (dividend >> 31);
            dividend <<= 1;
            ushort di = (ushort)(remainder >> 16), si = (ushort)remainder;
            if (di < bp) c += 7;
            else if (di > bp) { c += 11; remainder -= divisor; }
            else if (si < bx) c += 10;
            else { c += 13; remainder -= divisor; }
        }
        return c;
    }
}

/// <summary>
/// Source of the value Turbo C's <c>time()</c> returned. Live games read the real clock in the
/// host; replays and tests feed recorded values. The core never reads the system clock itself.
/// </summary>
public interface IClockInput
{
    int TimeSeconds();
}

/// <summary>Clock input that replays recorded values (and fails loudly if they run out).</summary>
public sealed class RecordedClock(IEnumerable<int> values) : IClockInput
{
    private readonly Queue<int> _values = new(values);

    public int TimeSeconds() =>
        _values.Count > 0 ? _values.Dequeue() : throw new InvalidOperationException("No recorded clock value left.");
}
