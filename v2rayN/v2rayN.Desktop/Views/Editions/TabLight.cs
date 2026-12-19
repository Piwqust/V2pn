using v2rayN.Desktop.Common;

namespace v2rayN.Desktop.Views.EditionLooks;

/// <summary>
/// What passes over the whole of a tab: the light that spreads from the switch when the VPN goes on or off
/// (tab.look.off), and a drawing that flies away (an "ascii" block with the look "fly").
/// </summary>
internal sealed class TabLight : Control
{
    private const double High = 13;
    private const double Spreads = 0.95;
    private const double Flies = 1.9;

    /// <summary>The front of the light: characters this far ahead of the edge and behind it.</summary>
    private const double Ahead = 26;
    private const double Behind = 130;

    private readonly SignSheet _sheet = new();
    private (Control Old, Point From, double Far, IBrush[] Tones, Action Done)? _light;
    private (TabAscii Art, Point From, double High, IBrush[] Tones)? _flight;
    private TimeSpan? _lightSince;
    private TimeSpan? _flightSince;
    private TimeSpan _now;
    private bool _running;

    public TabLight()
    {
        IsHitTestVisible = false;
        ClipToBounds = true;
        TextOptions.SetTextRenderingMode(this, TextRenderingMode.Antialias);
    }

    /// <summary>The tab as it was lies over the new one, and a hole grows in it from <paramref name="from"/>; <paramref name="done"/> takes it away.</summary>
    public void Shine(Control old, Point from, TabFill now, Action done)
    {
        End();
        var far = new[] { default, new Point(Bounds.Width, 0), new Point(0, Bounds.Height), new Point(Bounds.Width, Bounds.Height) }.Max(p => Point.Distance(p, from)) + Ahead;
        (_light, _lightSince) = ((old, from, far, TabSigns.Tones(now), done), null);
        Go();
    }

    /// <summary>The light is where it was going, at once.</summary>
    public void End()
    {
        if (_light is { } light)
        {
            _light = null;
            light.Old.Clip = null;
            light.Done();
        }
    }

    public void Fly(TabAscii art, TabFill fill)
    {
        if (_flight != null || art.TranslatePoint(art.Place.At, this) is not { } from)
        {
            return;
        }
        (_flight, _flightSince) = ((art, from, art.Place.High, TabSigns.Tones(fill)), null);
        art.Away = true;
        Go();
    }

    private void Go()
    {
        InvalidateVisual();
        if (!_running && TopLevel.GetTopLevel(this) is { } top)
        {
            _running = true;
            top.RequestAnimationFrame(Frame);
        }
    }

    private void Frame(TimeSpan now)
    {
        _now = now;
        if (_light is { } light)
        {
            _lightSince ??= now;
            var radius = Radius(light.Far);
            light.Old.Clip = new CombinedGeometry(GeometryCombineMode.Exclude, new RectangleGeometry(new Rect(Bounds.Size)), new EllipseGeometry { Center = light.From, RadiusX = radius, RadiusY = radius });
            if ((now - _lightSince.Value).TotalSeconds >= Spreads)
            {
                End();
            }
        }
        if (_flight is { } flight)
        {
            _flightSince ??= now;
            if ((now - _flightSince.Value).TotalSeconds >= Flies)
            {
                _flight = null;
                flight.Art.Away = false;
            }
        }
        InvalidateVisual();
        if ((_light != null || _flight != null) && TopLevel.GetTopLevel(this) is { } top)
        {
            top.RequestAnimationFrame(Frame);
            return;
        }
        _running = false;
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        End();
        _flight?.Art.Away = false;
        (_flight, _running) = (null, false);
    }

    /// <summary>In steps of a row: the edge moves as characters do.</summary>
    private double Radius(double far)
    {
        var t = _lightSince is { } since ? Math.Clamp((_now - since).TotalSeconds / Spreads, 0, 1) : 0;
        var k = t < 0.5 ? 2 * t * t : 1 - (Math.Pow(2 - (2 * t), 2) / 2);
        return Math.Round(k * far / High) * High;
    }

    public override void Render(DrawingContext context)
    {
        if (_light is { } light)
        {
            Front(context, light.From, Radius(light.Far), light.Tones);
        }
        if (_flight is { } flight)
        {
            Flight(context, flight.Art, flight.From, flight.High, flight.Tones);
        }
    }

    private void Front(DrawingContext context, Point from, double radius, IBrush[] tones)
    {
        const double Wide = High * TabSigns.Wide;
        _sheet.Size((int)Math.Ceiling(Bounds.Width / Wide), (int)Math.Ceiling(Bounds.Height / High));
        for (var y = 0; y < _sheet.Rows; y++)
        {
            for (var x = 0; x < _sheet.Cols; x++)
            {
                var d = Point.Distance(new Point((x + 0.5) * Wide, (y + 0.5) * High), from) - radius;
                if (d is < -Behind or > Ahead)
                {
                    continue;
                }
                var thick = d > 0 ? 1 - (d / Ahead) : 1 + (d / Behind);
                if (Random.Shared.NextDouble() < thick * 0.8)
                {
                    _sheet.Put(x, y, TabSigns.Noise, d > -34 ? SignSheet.Lamp : Random.Shared.Next(2) == 0 ? SignSheet.Ink : SignSheet.Quiet);
                }
            }
        }
        _sheet.Draw(context, default, High, tones);
    }

    private void Flight(DrawingContext context, TabAscii art, Point from, double high, IBrush[] tones)
    {
        var t = _flightSince is { } since ? (_now - since).TotalSeconds / Flies : 0;
        var go = Math.Pow(t, 1.8) * 1.12;
        var wide = high * TabSigns.Wide;
        var at = new Point(from.X + (go * (Bounds.Width - from.X + 80)), from.Y - (go * (from.Y + (art.Rows * high) + 60)) + (Math.Sin(t * 7) * 10 * (1 - t)));
        _sheet.Size(art.Cols, art.Rows);
        for (var y = 0; y < art.Rows; y++)
        {
            for (var x = 0; x < art.Cols; x++)
            {
                // All of it glows in the air: it passes over tiles of every colour.
                _sheet.Put(x, y, art.At(x, y), SignSheet.Lamp);
            }
        }
        _sheet.Draw(context, new Point(Math.Round(at.X / wide) * wide, Math.Round(at.Y / high) * high), high, tones);
        // Dashes stay behind for a moment, as after a paper plane in a drawing.
        for (var back = 0.03; back < 0.3; back += 0.03)
        {
            var was = t - back;
            if (was > 0)
            {
                var gone = Math.Pow(was, 1.8) * 1.12;
                TabSigns.Draw(context, "--", new Point(from.X + (gone * (Bounds.Width - from.X + 80)), from.Y + (art.Rows * high * 0.8) - (gone * (from.Y + (art.Rows * high) + 60))), high * 1.6, tones[SignSheet.Lamp]);
            }
        }
    }
}
