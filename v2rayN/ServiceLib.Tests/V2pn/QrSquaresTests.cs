namespace ServiceLib.Tests.V2pn;

/// <summary>The code a provider's tab draws for a phone: its squares without the quiet zone.</summary>
public class QrSquaresTests
{
    [Test]
    public async Task ACodeIsASquareWithItsThreeCorners()
    {
        var code = QRCodeUtils.Squares("https://sub.kontur.example/s/5f0c9a7e41d24b0f")!;
        var side = code.GetLength(0);
        await code.GetLength(1).Should().BeEqualTo(side);
        await ((side - 17) % 4).Should().BeEqualTo(0);
        foreach (var (y, x) in new[] { (0, 0), (0, side - 7), (side - 7, 0) })
        {
            await Enumerable.Range(0, 7).All(i => code[y, x + i] && code[y + 6, x + i] && code[y + i, x] && code[y + i, x + 6]).Should().BeTrue();
            await code[y + 1, x + 1].Should().BeFalse();
            await code[y + 3, x + 3].Should().BeTrue();
        }
    }

    [Test]
    public async Task NoCodeForNothingAndForTooMuch()
    {
        await QRCodeUtils.Squares(null).Should().BeNull();
        await QRCodeUtils.Squares("").Should().BeNull();
        await QRCodeUtils.Squares("https://x.example/" + new string('a', 5000)).Should().BeNull();
    }
}
