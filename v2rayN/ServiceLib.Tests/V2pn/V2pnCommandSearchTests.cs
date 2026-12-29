namespace ServiceLib.Tests.V2pn;

public class V2pnCommandSearchTests
{
    [Test]
    public async Task CurrentTabSearchStopsAtTheVisiblePageAndReusesLabels()
    {
        var items = Enumerable.Range(0, 10000).Select(i => new ProfileItemModel
        {
            IndexId = i.ToString(), Remarks = $"Сервер {i:D5}"
        }).ToList();
        var calls = 0;
        var search = new V2pnCommandSearch(items, x => { calls++; return x.Remarks; });
        await search.Matches("", 0).Any().Should().BeFalse();
        await calls.Should().BeEqualTo(0);
        await search.Matches("", 38).Count().Should().BeEqualTo(38);
        await calls.Should().BeEqualTo(38);
        await search.Matches("сЕРВЕР 09999", 50).Single().Id.Should().BeEqualTo("9999");
        await search.Matches("Сервер 00001", 50).Single().Id.Should().BeEqualTo("1");
        await search.Matches("missing", 50).Any().Should().BeFalse();
        await calls.Should().BeEqualTo(10000);
    }

    [Test]
    public async Task DeactivatingTwiceCancelsTheOriginalTokenExactlyOnce()
    {
        var scope = new ServiceLib.ViewModels.ActivationCancellation();
        var token = scope.Token;
        var cancelled = 0;
        using var listener = token.Register(() => cancelled++);
        scope.Dispose();
        scope.Dispose();
        await token.IsCancellationRequested.Should().BeTrue();
        await cancelled.Should().BeEqualTo(1);
    }
}
