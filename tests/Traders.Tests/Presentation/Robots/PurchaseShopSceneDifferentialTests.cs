using Xunit.Abstractions;
using Xunit.Sdk;
using H = Traders.Tests.Robots.Purchase.RobotShopFrameHarness;
using T = Traders.Tests.Robots.Purchase.RobotShopFrameDifferentialTests;

namespace Traders.Tests.Presentation.Robots;

/// <summary>
/// The purchase screen of 1C68:00A5 (scene <see cref="Traders.Presentation.Robots.PurchaseShopScene"/>, lane kauf part 3) picture
/// by picture against the original: <see cref="H"/> compares VRAM, display start, DAC and the command list at every retrace and at
/// the return of 1C68:006B in all its runs (the core's tests in <see cref="T"/> and <c>RobotShopCycle2DifferentialTests</c> as
/// well). Here a human who walks to every counter and buys from each kind of item (stock, type, parts: all twelve drawing
/// routines of 1C68), and counter-tests of the comparison (an item panel left out, a wrong type picture, a wrong part bar).
/// </summary>
public class PurchaseShopSceneDifferentialTests(ITestOutputHelper output)
{
    /// <summary>
    /// Stock 1 and 6, a type (8), parts of all three pairs (12, 19, 26), stock 1 again after stepping left past it (wraps to item
    /// 3); item 0 is the exit's (0FA3).
    /// </summary>
    private static readonly H.Wish[] EveryCounter = [new(1), new(6), new(8), new(12), new(19), new(26), new(1, Left: 1)];

    // [DIFFERENTIAL] 1C68:0B75
    // [DIFFERENTIAL] 1C68:0D8C
    // [DIFFERENTIAL] 1C68:0DEA
    // [DIFFERENTIAL] 1C68:0E67
    // [DIFFERENTIAL] 1C68:0E87
    // [DIFFERENTIAL] 1C68:0EF6
    // [DIFFERENTIAL] 1C68:0F41
    // [DIFFERENTIAL] 1C68:0FA3
    // [DIFFERENTIAL] 1C68:0FE9
    // [DIFFERENTIAL] 1C68:1061
    // [DIFFERENTIAL] 1C68:10A3
    // [DIFFERENTIAL] 1C68:10DC
    // [DIFFERENTIAL] 1C68:129F
    // [DIFFERENTIAL] 1C68:1372
    // [DIFFERENTIAL] 1C68:1422
    [GameDataFact]
    public void A_human_at_every_counter_is_drawn_like_the_original()
    {
        var r = H.Run(new H.Script(H.Cycle1, 1, [new H.Seat(2, EveryCounter)], []));
        T.Report(output, r);
        output.WriteLine($"{r.PicturesCompared} pictures compared, {r.DistinctPictures} distinct");
        Assert.True(r.DistinctPictures > 50, $"only {r.DistinctPictures} distinct pictures");
        foreach (string routine in new[] { "0B75", "0D8C", "0DEA", "0E87", "0EF6", "0F41", "0FE9", "1061", "10A3", "10DC", "1372", "1422" })
            Assert.Contains(r.Events, e => e.StartsWith($"1C68:{routine}("));
    }

    [GameDataTheory]
    [InlineData(nameof(H.Mutation.SkipItemPanel))]
    [InlineData(nameof(H.Mutation.NextTypePicture))]
    [InlineData(nameof(H.Mutation.PartBarOfPairBefore))]
    public void A_wrong_drawing_is_detected(string mutation)
    {
        var m = Enum.Parse<H.Mutation>(mutation);
        Assert.ThrowsAny<XunitException>(() => H.Run(new H.Script(H.Cycle1, 1, [new H.Seat(2, [new(8), new(13)])], []), m));
    }
}
