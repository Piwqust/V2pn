using v2rayN.Desktop.Common;

namespace v2rayN.Desktop.Views.EditionLooks;

/// <summary>
/// The way to a site as five things on one wire ("diag" with the look "chain"): what has answered lights up and the
/// current goes on to the next; where it breaks the wire is torn, and what is behind it stays in the dark.
/// </summary>
internal sealed class TabChain(TabFill fill) : SignControl(fill)
{
    /// <summary>The least characters between two things.</summary>
    private const int Wire = 9;

    /// <summary>How long the current goes from one thing to the next, in seconds.</summary>
    public const double Reaches = 0.4;

    private int _passed = -1;
    private int? _failed;
    private bool _running;
    private double _since;

    /// <param name="passed">How many have answered; -1 before anything was asked.</param>
    /// <param name="failed">The one that did not.</param>
    public void Show(int passed, int? failed, bool running)
    {
        if (_passed != passed)
        {
            _since = Seconds;
        }
        (_passed, _failed, _running) = (passed, failed, running);
        Renew();
    }

    protected override int Pace => _running || (_passed > 0 && Seconds - _since < Reaches) ? 60 : _passed > 0 && Active ? 90 : 0;

    public override void Render(DrawingContext context)
    {
        var stations = TabSignArt.Instance.Chain;
        var rows = stations.Max(s => s.Rows);
        var high = Math.Min(Bounds.Height / rows, Bounds.Width / TabSigns.Wide / stations.Length / (stations.Max(s => s.Cols) + Wire));
        if (high < 2)
        {
            return;
        }
        Sheet.Size((int)(Bounds.Width / (high * TabSigns.Wide)), rows);
        var (part, middle, now) = ((double)Sheet.Cols / stations.Length, rows / 2, Seconds);
        int Left(int i) => (int)Math.Round((part * (i + 0.5)) - (stations[i].Cols / 2d));
        for (var i = 0; i < stations.Length; i++)
        {
            var (station, left) = (stations[i], Left(i));
            var behind = _failed is { } broken && i > broken;
            var here = _running && i == _passed;
            var lines = station.Art.Split('\n');
            for (var y = 0; y < lines.Length; y++)
            {
                for (var x = 0; x < lines[y].Length; x++)
                {
                    Sheet.Put(left + x, y, lines[y][x], behind ? SignSheet.Faint : SignSheet.Ink);
                }
            }
            // The glass burns where the answer has come and blinks where it is awaited; at the break it goes out in crosses.
            if (_failed == i || (i < _passed && !behind) || (here && (int)(now / 0.16) % 2 == 0))
            {
                foreach (var span in station.Lit)
                {
                    for (var x = span[1]; x < span[2]; x++)
                    {
                        Sheet.Put(left + x, span[0], _failed == i ? (x + span[0]) % 2 == 0 ? 'x' : ' ' : Sheet[left + x, span[0]], SignSheet.Lamp);
                    }
                }
            }
            if (i + 1 < stations.Length)
            {
                Line(i, left + station.Cols + 1, Left(i + 1) - 1, middle, now);
            }
        }
        Sheet.Draw(context, new Point((Bounds.Width - (Sheet.Cols * high * TabSigns.Wide)) / 2, (Bounds.Height - (rows * high)) / 2), high, Tones);
    }

    /// <summary>The wire from thing <paramref name="i"/> to the next one.</summary>
    private void Line(int i, int from, int to, int y, double now)
    {
        var torn = _failed == i + 1;
        var alive = i < _passed && (_failed is not { } broken || i < broken);
        var reach = !alive ? 0 : i == _passed - 1 && Motion.Enabled && !torn ? Math.Clamp((now - _since) / Reaches, 0, 1) : 1;
        for (var x = from; x < to; x++)
        {
            var k = (x - from + 0.5) / (to - from);
            if (torn && Math.Abs(k - 0.5) < 0.2)
            {
                continue;
            }
            var lit = k <= reach;
            var run = (((x - (now * 16)) % 8) + 8) % 8;
            Sheet.Put(x, y, !lit ? '-' : run < 1 ? '@' : run < 2 ? 'o' : '=', lit ? SignSheet.Lamp : SignSheet.Quiet);
        }
        if (torn)
        {
            var middle = (from + to) / 2;
            foreach (var (dx, dy, sign) in new[] { (0, 0, 'X'), (-2, -1, '\\'), (2, -1, '/'), (-2, 1, '/'), (2, 1, '\\'), (0, -2, '\''), (0, 2, '.') })
            {
                Sheet.Put(middle + dx, y + dy, sign, SignSheet.Lamp);
            }
        }
    }
}
