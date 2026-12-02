using Traders.Core.Field;
using Traders.Core.Phases;
using Traders.Core.Robots.Combat;
using Traders.Core.Robots.Combat.Helpers;
using Traders.Core.Robots.Combat.Hits;
using Traders.Core.Sound;
using Traders.Core.State;

namespace Traders.Tests.Phases;

/// <summary>
/// The sound requests of the robot battle (R11 lane kampf, task b): <see cref="SoundRequests.Combat"/> plays the 21A7:0054
/// requests inside the command lists of the battle helpers, lane zug and lane treffer in list order on the sound control
/// before the event goes on; the move sound 0EDE:23BA (a shared <see cref="FieldEvent"/>) goes through
/// <see cref="SoundRequests.Field"/>. Expected: the same calls of <see cref="ProgramSound.Effect"/> made directly on a second
/// sound control.
/// </summary>
public class CombatSoundRequestsTests
{
    private static ProgramSound NewSound()
    {
        var d = new Dgroup();
        d.Set(SoundControl.SoundOn, (ushort)1);
        d.Set(SoundControl.CurrentPiece, (ushort)0xFFFF);
        var sound = new ProgramSound(d, new StubSoundHost());
        sound.SelectEffects();
        return sound;
    }

    /// <summary>Counter-check: a list's sound left out, the hits' sounds not taken or the order changed → red.</summary>
    [Fact]
    public void Sounds_in_the_battle_lists_reach_the_sound_control_in_order()
    {
        var sound = NewSound();
        var passed = new List<CombatEvent>();
        var output = SoundRequests.Combat(passed.Add, sound);
        CombatEvent[] events =
        [
            new(CombatEventKind.Commands, [], Commands:
            [
                new CombatCommand(CombatCommandKind.FillRect, 1, 2, 3, 4, 5), new CombatCommand(CombatCommandKind.Sound, 2, 0x3D),
                new CombatCommand(CombatCommandKind.ShowObject, 4, 1), new CombatCommand(CombatCommandKind.Sound, 0, 0x3C),
            ]),
            new(CombatEventKind.FadeIn, []),
            new(CombatEventKind.Hits, [], Hits:
            [
                new HitCommand(HitCommandKind.Sound, 0, 0x44), new HitCommand(HitCommandKind.Blit8, 1, 2, 3, 4, 5),
                new HitCommand(HitCommandKind.Sound, 2, 0),
            ]),
        ];
        foreach (var e in events) output(e);
        Assert.Equal(events, passed);

        var expected = NewSound();
        foreach (var (a, b) in new[] { (2, 0x3D), (0, 0x3C), (0, 0x44), (2, 0) }) expected.Effect(a, b);
        Assert.Equal(expected.Commands, sound.Commands);
        Assert.Equal(4, sound.Commands.Count(c => c.Kind is SoundCommandKind.Effect or SoundCommandKind.SpeakerEffect));

        var field = new List<FieldEvent>();
        var move = NewSound();
        SoundRequests.Field(field.Add, move)(new FieldEvent(FieldEventKind.Sound, 1, 0x47));
        var moveExpected = NewSound();
        moveExpected.Effect(1, 0x47);
        Assert.Equal(moveExpected.Commands, move.Commands);
        Assert.Single(field);
    }

    [Fact]
    public void Without_a_sound_control_the_receiver_is_unchanged()
    {
        Action<CombatEvent> output = _ => { };
        Assert.Same(output, SoundRequests.Combat(output, null));
    }
}
