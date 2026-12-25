using Traders.Core.Menus;
using Xunit.Abstractions;

namespace Traders.Tests.App;

public class HostSessionTests(ITestOutputHelper output)
{
    private const uint Seed = 0x12345678;

    /// <summary>
    /// #505: two games one after the other in a session, the end screens of the second take as many frames as those of the first.
    /// Before the fix the bows of the ranking counted DS:1085 and DS:1089 from 0 through 65536 frames.
    /// </summary>
    [GameDataFact]
    public void End_screens_of_the_second_game_end_like_those_of_the_first()
    {
        var s = new HostSession();
        s.ToMenu(1);
        s.Start(Seed, dialogLast: false, MenuKeys.Enter);
        int first = s.PlayToEnd(endWeek: 0);
        s.ToMenu(2);
        s.Start(Seed, dialogLast: true, MenuKeys.Enter, MenuKeys.N);
        int second = s.PlayToEnd(endWeek: 0);
        output.WriteLine($"end screens: {first} and {second} frames");
        Assert.Equal(first, second);
    }
}
