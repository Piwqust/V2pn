using v2rayN.Desktop.Common;

namespace v2rayN.Desktop.Views.EditionLooks;

/// <summary>The provider's servers on a globe made of characters ("map" with the look "globe").</summary>
internal sealed class TabGlobeBlock : TabBlock
{
    private readonly TabGlobe _globe;

    public TabGlobeBlock(TabBoard board, V2pnTabBlock spec)
        : base(board, spec)
    {
        _globe = new TabGlobe(Fill, Paint.Text, board) { Margin = Around };
        Child = _globe;
        Avalonia.Automation.AutomationProperties.SetName(this, L.TabMapOf);
    }

    public override void Update(TabSnapshot s) => _globe.Show(s, Board.Instead != null || s.State.Problem ? TabPhase.Off : s.Phase);
}

/// <summary>Which country is where on the ball, read once from V2pn's map: a table by direction, so that looking up needs no angles.</summary>
internal sealed class TabEarth
{
    public const int Sea = 255;
    public const int Ice = 254;
    private const int Side = 512;

    private static readonly Lazy<Task<TabEarth?>> Loading = new(() => Task.Run(() =>
    {
        try
        {
            return new TabEarth(WorldMap.Instance);
        }
        catch (Exception ex)
        {
            Logging.SaveLog("TabEarth", ex);
            return null;
        }
    }));

    private readonly byte[] _faces = new byte[6 * Side * Side];

    private TabEarth(WorldMap map)
    {
        Codes = [.. map.Countries.Keys.Order(StringComparer.Ordinal).Take(Ice)];
        var (width, height) = ((int)map.Width, (int)map.Height);
        var flat = new byte[width * height];
        Array.Fill(flat, (byte)Sea);
        for (var i = 0; i < Codes.Count; i++)
        {
            Fill(flat, width, height, map.Countries[Codes[i]].Path, (byte)i);
        }
        Parallel.For(0, 6, face =>
        {
            for (var v = 0; v < Side; v++)
            {
                for (var u = 0; u < Side; u++)
                {
                    var (a, b) = (((u + 0.5) * 2 / Side) - 1, ((v + 0.5) * 2 / Side) - 1);
                    var (x, y, z) = (face / 2) switch { 0 => (1d, a, b), 1 => (a, 1d, b), _ => (a, b, 1d) };
                    (x, y, z) = face % 2 == 0 ? (x, y, z) : (-x, -y, -z);
                    var lat = Math.Atan2(z, Math.Sqrt((x * x) + (y * y))) * 180 / Math.PI;
                    var at = map.Project(Math.Atan2(y, x) * 180 / Math.PI, lat);
                    var (px, py) = (((int)at.X + width) % width, (int)at.Y);
                    _faces[(((face * Side) + v) * Side) + u] = lat < -66 ? (byte)Ice : lat > 83.4 || py < 0 || py >= height ? (byte)Sea : flat[(py * width) + px];
                }
            }
        });
    }

    public IReadOnlyList<string> Codes { get; }

    public static Task<TabEarth?> LoadAsync() => Loading.Value;

    /// <summary>What lies in a direction from the middle of the ball: the number of a country, <see cref="Ice"/> or <see cref="Sea"/>.</summary>
    public int At(double x, double y, double z)
    {
        var (ax, ay, az) = (Math.Abs(x), Math.Abs(y), Math.Abs(z));
        var (face, most, a, b) = ax >= ay && ax >= az ? (0, x, y, z) : ay >= az ? (2, y, x, z) : (4, z, x, y);
        // The opposite face has both of its own axes turned, and so has the division by a negative number.
        var u = (int)(((a / most) + 1) * Side / 2);
        var v = (int)(((b / most) + 1) * Side / 2);
        return _faces[(((face + (most < 0 ? 1 : 0)) * Side) + Math.Clamp(v, 0, Side - 1)) * Side + Math.Clamp(u, 0, Side - 1)];
    }

    /// <summary>Fills an outline ("M1,2L3,4…Z", many of them) by the lines of the picture, the holes left out.</summary>
    private static void Fill(byte[] flat, int width, int height, string path, byte id)
    {
        var edges = new List<(double X0, double Y0, double X1, double Y1)>();
        (double X, double Y) start = default, last = default;
        var text = path.AsSpan();
        for (var i = 0; i < text.Length;)
        {
            var command = text[i++];
            if (command == 'Z')
            {
                edges.Add((last.X, last.Y, start.X, start.Y));
                continue;
            }
            var end = i;
            while (end < text.Length && text[end] is not ('M' or 'L' or 'Z'))
            {
                end++;
            }
            var pair = text[i..end];
            var comma = pair.IndexOf(',');
            var at = (X: double.Parse(pair[..comma], CultureInfo.InvariantCulture), Y: double.Parse(pair[(comma + 1)..], CultureInfo.InvariantCulture));
            if (command == 'M')
            {
                start = at;
            }
            else
            {
                edges.Add((last.X, last.Y, at.X, at.Y));
            }
            (last, i) = (at, end);
        }
        var crossings = new List<double>[height];
        foreach (var (x0, y0, x1, y1) in edges)
        {
            var (top, bottom) = (Math.Min(y0, y1), Math.Max(y0, y1));
            for (var y = Math.Max(0, (int)Math.Ceiling(top - 0.5)); y < height && y + 0.5 < bottom; y++)
            {
                (crossings[y] ??= []).Add(x0 + ((y + 0.5 - y0) * (x1 - x0) / (y1 - y0)));
            }
        }
        for (var y = 0; y < height; y++)
        {
            if (crossings[y] is not { } row)
            {
                continue;
            }
            row.Sort();
            for (var i = 0; i + 1 < row.Count; i += 2)
            {
                var (from, to) = (Math.Clamp((int)Math.Ceiling(row[i] - 0.5), 0, width), Math.Clamp((int)Math.Ceiling(row[i + 1] - 0.5), 0, width));
                flat.AsSpan((y * width) + from, Math.Max(0, to - from)).Fill(id);
            }
        }
    }
}

/// <summary>
/// The globe. It turns by itself while nothing is connected, flies to the server when something is, and is turned with
/// the mouse; a press on a country connects to the provider's quickest server there.
/// </summary>
internal sealed class TabGlobe : SignControl
{
    private const double High = 7.5;
    private const double Rad = Math.PI / 180;

    /// <summary>The characters of land in the light: where the provider has servers and where it has none.</summary>
    private const string Own = ":=+xoX8%";
    private const string Other = ".,:;!|i?";
    private const string Chosen = "xXX88%%@";

    private readonly TabBoard _board;
    private readonly FontFamily _font;
    private readonly V2pnColor _ground;
    private readonly IBrush _onInk;
    private readonly IBrush _onLamp;
    private readonly bool _dark;
    private readonly SignSheet _land = new();
    private TabEarth? _earth;
    private (double Lon, double Lat, double R, Size Size, int Lit, int Hover, int Own)? _drawn;
    private double _lon = 30;
    private double _lat = 24;
    private double _r;
    private double _last;
    private double _spin;
    private double _free;
    private double _way;
    private (Point From, double Lon, double Lat, bool Moved, Point Last, double At)? _drag;
    private Point? _pointer;
    private TabPhase _phase;
    private IReadOnlyList<TabServer> _servers = [];
    private TabServer? _server;
    private MapPlace? _home;
    private HashSet<string> _own = [];
    private List<(MapPlace Place, TabServer Server)> _spots = [];

    public TabGlobe(TabFill fill, FontFamily font, TabBoard board)
        : base(fill)
    {
        (_board, _font, _ground, _dark) = (board, font, fill.Ground, fill.Ground.Luminance < 0.2);
        (_onInk, _onLamp) = (TabPaint.B(fill.Ground), TabPaint.B(fill.OnAccent));
        _ = LoadAsync();
    }

    private async Task LoadAsync()
    {
        _earth = await TabEarth.LoadAsync();
        Renew();
    }

    public void Show(TabSnapshot s, TabPhase phase)
    {
        if (!ReferenceEquals(_servers, s.Servers))
        {
            _servers = s.Servers;
            _own = [.. _servers.Select(v => v.Code).OfType<string>()];
            _spots = [.. _servers.Where(v => v.Code != "EU").Select(v => (Place: PlaceOf(v), Server: v)).Where(v => v.Place != null).GroupBy(v => (v.Place!.Lat, v.Place.Lon)).Select(g => (g.First().Place!, Best(g.Select(v => v.Server))))];
        }
        if (_phase != phase || _server?.IndexId != s.Server?.IndexId)
        {
            // The way is drawn anew to another server, and grows on to the one it has reached half of.
            _way = phase == TabPhase.Off || _server?.IndexId != s.Server?.IndexId ? 0 : _way;
            Stir();
        }
        (_phase, _server, _home) = (phase, s.Server, s.Home);
        if (!Motion.Enabled || _r <= 0)
        {
            Settle();
        }
        Renew();
    }

    private static TabServer Best(IEnumerable<TabServer> servers) => servers.FirstOrDefault(v => v.Selected) ?? servers.OrderBy(v => v.Delay > 0 ? v.Delay : int.MaxValue).First();

    private static MapPlace? PlaceOf(TabServer? v)
    {
        if (v?.Place is { } place)
        {
            return place;
        }
        if (v?.Code == "EU")
        {
            // A pool "somewhere in Europe": the middle of it, under the pool's own name.
            return new MapPlace(50.5, 10, v.City, v.Code);
        }
        return WorldMap.Instance.Anchor(v?.Code) is { } at && WorldMap.Instance.Unproject(at) is var (lon, lat) ? new MapPlace(lat, lon, v!.City, v.Code) : null;
    }

    // ---- where the ball looks ----

    private double Base => Math.Min(Bounds.Width, Bounds.Height) * 0.485;

    private MapPlace? Target => _phase == TabPhase.Off ? null : PlaceOf(_server);

    private (double Lon, double Lat, double R)? Wanted
    {
        get
        {
            if (_board.Race is { } race)
            {
                var places = race.Lanes.Select(PlaceOf).OfType<MapPlace>().ToList();
                return places.Count == 0 ? null : (Middle(places, p => p.Lon), Middle(places, p => p.Lat), Base * 1.7);
            }
            if (Target is not { } to)
            {
                return null;
            }
            if (_home is not { } from)
            {
                return (to.Lon, to.Lat, Base * 1.5);
            }
            var (a, b) = (Vec(from.Lon, from.Lat), Vec(to.Lon, to.Lat));
            var apart = Math.Acos(Math.Clamp(Dot(a, b), -1, 1));
            var (lon, lat) = LonLat(Between(a, b, 0.5));
            return (lon, lat + 4, Math.Clamp(Bounds.Width * 0.56 / (2 * Math.Sin(Math.Max(apart, 0.12) / 2)), Base, Base * 1.9));
        }
    }

    private static double Middle(List<MapPlace> places, Func<MapPlace, double> of)
    {
        var sorted = places.Select(of).Order().ToList();
        return sorted[sorted.Count / 2];
    }

    private bool Free => _drag != null || Seconds < _free;

    private bool Flying => Wanted is { } want && !Free
        && (Math.Abs(Turn(want.Lon - _lon)) > 0.05 || Math.Abs(want.Lat - _lat) > 0.05 || Math.Abs(want.R - _r) > 0.5);

    private static double Turn(double degrees) => ((((degrees + 180) % 360) + 360) % 360) - 180;

    /// <summary>How far the line to the server goes: the whole way only when the VPN works.</summary>
    private double Reach => _phase == TabPhase.On ? 1 : 0.55;

    protected override int Pace => _earth == null || Bounds.Width <= 0 ? 0
        : _board.Race != null || Flying || Free || (Target != null && _way < Reach) ? 33
        // Beauty alone, a slow turn or the traffic on its way, stops while the person works in another window.
        : Active ? Target != null ? 100 : 120
        : 0;

    private void Settle()
    {
        if (Wanted is { } want)
        {
            (_lon, _lat, _r) = want;
        }
        else if (Bounds.Width > 0)
        {
            _r = Base;
        }
        _way = Target == null ? 0 : 1;
    }

    protected override void OnSizeChanged(SizeChangedEventArgs e)
    {
        Settle();
        base.OnSizeChanged(e);
    }

    protected override void Step()
    {
        var now = Seconds;
        var dt = Math.Clamp(now - _last, 0, 0.15);
        _last = now;
        if (Wanted is { } want && !Free)
        {
            var k = 1 - Math.Exp(-dt * 3.4);
            _lon += Turn(want.Lon - _lon) * k;
            _lat += (want.Lat - _lat) * k;
            _r += (want.R - _r) * k;
        }
        else if (_drag == null)
        {
            _lon += dt * (Free ? _spin : 6);
            _spin *= Math.Exp(-dt * 1.6);
            if (Wanted == null)
            {
                _r += (Base - _r) * (1 - Math.Exp(-dt * 3));
                _lat += Free ? 0 : (24 - _lat) * (1 - Math.Exp(-dt * 1.2));
            }
        }
        _way = Target == null ? 0 : Math.Min(Reach, _way + (dt * 1.3));
    }

    // ---- the ball ----

    private static (double X, double Y, double Z) Vec(double lon, double lat) =>
        (Math.Cos(lat * Rad) * Math.Cos(lon * Rad), Math.Cos(lat * Rad) * Math.Sin(lon * Rad), Math.Sin(lat * Rad));

    private static (double Lon, double Lat) LonLat((double X, double Y, double Z) v) =>
        (Math.Atan2(v.Y, v.X) / Rad, Math.Atan2(v.Z, Math.Sqrt((v.X * v.X) + (v.Y * v.Y))) / Rad);

    private static double Dot((double X, double Y, double Z) a, (double X, double Y, double Z) b) => (a.X * b.X) + (a.Y * b.Y) + (a.Z * b.Z);

    private static (double X, double Y, double Z) Between((double X, double Y, double Z) a, (double X, double Y, double Z) b, double t)
    {
        var w = Math.Acos(Math.Clamp(Dot(a, b), -1, 1));
        if (w < 1e-4)
        {
            return a;
        }
        var (p, q) = (Math.Sin((1 - t) * w) / Math.Sin(w), Math.Sin(t * w) / Math.Sin(w));
        return ((a.X * p) + (b.X * q), (a.Y * p) + (b.Y * q), (a.Z * p) + (b.Z * q));
    }

    /// <summary>East, north and towards the eye, as directions from the middle of the ball.</summary>
    private ((double X, double Y, double Z) East, (double X, double Y, double Z) North, (double X, double Y, double Z) Out) Axes()
    {
        var (sinLon, cosLon, sinLat, cosLat) = (Math.Sin(_lon * Rad), Math.Cos(_lon * Rad), Math.Sin(_lat * Rad), Math.Cos(_lat * Rad));
        return ((-sinLon, cosLon, 0), (-sinLat * cosLon, -sinLat * sinLon, cosLat), (cosLat * cosLon, cosLat * sinLon, sinLat));
    }

    /// <summary>A place on the tile, <paramref name="up"/> radii over the ground, and whether the ball does not hide it.</summary>
    private (Point At, bool Seen) Project((double X, double Y, double Z) v, double up = 0)
    {
        var (east, north, front) = Axes();
        var (x, y, z) = (Dot(v, east), Dot(v, north), Dot(v, front));
        return (new Point((Bounds.Width / 2) + (x * _r * (1 + up)), (Bounds.Height / 2) - (y * _r * (1 + up))), z > 0 || Math.Sqrt((x * x) + (y * y)) * (1 + up) > 1);
    }

    private int Under(Point p)
    {
        var (x, y) = ((p.X - (Bounds.Width / 2)) / _r, ((Bounds.Height / 2) - p.Y) / _r);
        var rest = 1 - (x * x) - (y * y);
        if (_earth == null || rest <= 0)
        {
            return TabEarth.Sea;
        }
        var ((ex, ey, ez), (nx, ny, nz), (ox, oy, oz)) = Axes();
        var z = Math.Sqrt(rest);
        return _earth.At((x * ex) + (y * nx) + (z * ox), (x * ey) + (y * ny) + (z * oy), (x * ez) + (y * nz) + (z * oz));
    }

    /// <summary>The server a press at a point means: the nearest place with one, else the country under it.</summary>
    private (TabServer? Server, string? Code) Meant(Point p)
    {
        var near = _spots.Select(s => (s.Server, Spot: Project(Vec(s.Place.Lon, s.Place.Lat)))).Where(s => s.Spot.Seen)
            .Select(s => (s.Server, Far: Point.Distance(s.Spot.At, p))).Where(s => s.Far < 13).OrderBy(s => s.Far).Select(s => s.Server).FirstOrDefault();
        if (near != null)
        {
            return (near, near.Code);
        }
        var code = Under(p) is var id && _earth != null && id < _earth.Codes.Count ? _earth.Codes[id] : null;
        var there = _servers.Where(v => v.Code != null && v.Code == code).ToList();
        return (there.Count == 0 ? null : Best(there), code);
    }

    // ---- the pointer ----

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        if (e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
        {
            var at = e.GetPosition(this);
            _drag = (at, _lon, _lat, false, at, Seconds);
            _spin = 0;
            e.Pointer.Capture(this);
            e.Handled = true;
        }
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        var at = e.GetPosition(this);
        if (_drag is { } drag)
        {
            var (k, now) = (57 / Math.Max(1, _r), Seconds);
            var moved = drag.Moved || Point.Distance(at, drag.From) > 4;
            if (moved)
            {
                _lon = drag.Lon - ((at.X - drag.From.X) * k);
                _lat = Math.Clamp(drag.Lat + ((at.Y - drag.From.Y) * k), -60, 80);
                _spin = Math.Clamp(-(at.X - drag.Last.X) * k / Math.Max(0.008, now - drag.At), -160, 160);
            }
            (_drag, _pointer) = (drag with { Moved = moved, Last = at, At = now }, null);
        }
        else
        {
            _pointer = at;
            Cursor = new Cursor(Meant(at).Server != null ? StandardCursorType.Hand : StandardCursorType.Arrow);
        }
        Renew();
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        if (_drag is not { } drag)
        {
            return;
        }
        _drag = null;
        e.Pointer.Capture(null);
        if (drag.Moved)
        {
            // It goes on turning for a moment, then comes back to what it was showing.
            _free = Seconds + 4;
        }
        else if (Meant(drag.From).Server is { } server)
        {
            _board.Choose(server.IndexId);
        }
        Renew();
    }

    protected override void OnPointerExited(PointerEventArgs e)
    {
        base.OnPointerExited(e);
        _pointer = null;
        Renew();
    }

    protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e)
    {
        base.OnPointerCaptureLost(e);
        _drag = null;
    }

    // ---- painting ----

    public override void Render(DrawingContext context)
    {
        if (Bounds.Width <= 0 || Bounds.Height <= 0 || _r <= 0)
        {
            return;
        }
        var meant = _pointer is { } p ? Meant(p) : default;
        int Number(string? code) => code == null || _earth == null ? -1 : _earth.Codes.ToList().IndexOf(code);
        var lit = Number(_board.Race is { } r ? r.Lanes.FirstOrDefault(v => v.IndexId == r.First)?.Code : Target == null ? null : _server?.Code);
        var key = (Math.Round(_lon, 2), Math.Round(_lat, 2), Math.Round(_r, 1), Bounds.Size, lit, Number(meant.Code), _own.Count);
        if (_drawn != key)
        {
            _drawn = _earth == null ? null : key;
            Ball(lit, Number(meant.Code));
        }
        _land.CopyTo(Sheet);
        var at = new Point((Bounds.Width - (Sheet.Cols * High * TabSigns.Wide)) / 2, (Bounds.Height - (Sheet.Rows * High)) / 2);

        if (_home is { } home)
        {
            if (_board.Race is { } race)
            {
                foreach (var lane in race.Lanes)
                {
                    if (PlaceOf(lane) is { } end)
                    {
                        Way(home, end, race.Ran(lane.IndexId), null, race.First == null || race.First == lane.IndexId ? SignSheet.Lamp : SignSheet.Quiet, at);
                    }
                }
            }
            else if (Target is { } to)
            {
                Way(home, to, _way, _phase == TabPhase.On && _way >= 1 && Motion.Enabled ? Seconds : null, SignSheet.Lamp, at);
            }
        }
        Sheet.Draw(context, at, High, Tones);
        Marks(context, meant);
    }

    private void Ball(int lit, int hover)
    {
        _land.Size((int)(Bounds.Width / (High * TabSigns.Wide)), (int)(Bounds.Height / High));
        var (cols, rows) = (_land.Cols, _land.Rows);
        var ((ex, ey, ez), (nx, ny, nz), (ox, oy, oz)) = Axes();
        var own = _earth?.Codes.Select(_own.Contains).ToArray() ?? [];
        var coast = TabSignArt.Instance.Coast;
        var cut = _r > (Math.Min(Bounds.Width, Bounds.Height) / 2) + 2;
        var (stepX, stepY) = (High * TabSigns.Wide / 2 / _r, High / 4 / _r);
        var rim = 1 - (High * 0.4 / _r);
        Span<int> ids = stackalloc int[8];
        for (var row = 0; row < rows; row++)
        {
            var top = ((rows / 2d) - row) * High / _r;
            for (var col = 0; col < cols; col++)
            {
                var left = (col - (cols / 2d)) * High * TabSigns.Wide / _r;
                var (land, edge, count, first, mixed) = (0, 0, 0, -1, false);
                for (var i = 0; i < 8; i++)
                {
                    var (x, y) = (left + (((i % 2) + 0.5) * stepX), top - (((i / 2) + 0.5) * stepY));
                    var rest = 1 - (x * x) - (y * y);
                    ids[i] = TabEarth.Sea;
                    if (rest <= 0)
                    {
                        continue;
                    }
                    var z = Math.Sqrt(rest);
                    if (rest < 1 - (rim * rim))
                    {
                        edge |= 1 << i;
                    }
                    ids[i] = _earth?.At((x * ex) + (y * nx) + (z * ox), (x * ey) + (y * ny) + (z * oy), (x * ez) + (y * nz) + (z * oz)) ?? TabEarth.Sea;
                    if (ids[i] != TabEarth.Sea)
                    {
                        land |= 1 << i;
                        count++;
                        first = first < 0 ? ids[i] : first;
                        mixed |= ids[i] != first;
                    }
                }
                var (sign, tone) = (' ', SignSheet.Quiet);
                var (mx, my) = (left + stepX, top - (2 * stepY));
                if (edge != 0)
                {
                    (sign, tone) = (coast[edge], SignSheet.Ink);
                }
                else if (count > 0)
                {
                    // Light from the upper left: on a dark tile what is lit is dense, on a pale one what is in the shade.
                    var light = Math.Clamp((((mx * -0.5) + (my * 0.5) + (Math.Sqrt(Math.Max(0, 1 - (mx * mx) - (my * my))) * 0.75)) * 0.85) + 0.05, 0, 0.999);
                    light = _dark ? light : 0.999 - light;
                    var mine = first < own.Length && own[first];
                    tone = first == lit ? SignSheet.Lamp : mine ? SignSheet.Ink : SignSheet.Quiet;
                    var ramp = first == lit ? Chosen : first == hover || mine ? Own : Other;
                    sign = ramp[(int)(light * ramp.Length)];
                    if (count < 8 || mixed)
                    {
                        // A coast or a border: the character of the part that is this country's.
                        var part = 0;
                        for (var i = 0; i < 8; i++)
                        {
                            part |= ids[i] == first ? 1 << i : 0;
                        }
                        sign = coast[part];
                    }
                    else if (first == hover && first != lit)
                    {
                        sign = TabSignArt.Instance.Darker(sign, 8);
                    }
                }
                else if (Sea(mx, my, (ex, ey, ez), (nx, ny, nz), (ox, oy, oz)))
                {
                    (sign, tone) = ('.', SignSheet.Faint);
                }
                // A ball larger than its tile melts away at the edges.
                if (cut && sign != ' ')
                {
                    var far = Math.Min(Math.Min(col + 1, cols - col) / 9d, Math.Min(row + 1, rows - row) / 5d);
                    sign = far < 1 && ((col * 7919) + (row * 104729)) % 97 / 97d > far ? ' ' : sign;
                }
                _land.Put(col, row, sign, tone);
            }
        }
        // Where the servers are: a small ring on clean ground.
        foreach (var (place, _) in _spots)
        {
            var (spot, seen) = Project(Vec(place.Lon, place.Lat));
            if (seen)
            {
                var (x, y) = ((int)((spot.X - ((Bounds.Width - (cols * High * TabSigns.Wide)) / 2)) / (High * TabSigns.Wide)), (int)((spot.Y - ((Bounds.Height - (rows * High)) / 2)) / High));
                _land.Put(x - 1, y, ' ');
                _land.Put(x + 1, y, ' ');
                _land.Put(x, y, 'O');
            }
        }
    }

    /// <summary>The sea is a net of meridians and parallels: without it a turning ball would not look as if it turned.</summary>
    private bool Sea(double x, double y, (double X, double Y, double Z) e, (double X, double Y, double Z) n, (double X, double Y, double Z) o)
    {
        var rest = 1 - (x * x) - (y * y);
        if (rest <= 0)
        {
            return false;
        }
        var z = Math.Sqrt(rest);
        var (lon, lat) = LonLat(((x * e.X) + (y * n.X) + (z * o.X), (x * e.Y) + (y * n.Y) + (z * o.Y), (x * e.Z) + (y * n.Z) + (z * o.Z)));
        var wide = High * TabSigns.Wide * 30 / _r;
        static double Off(double degrees) => Math.Abs((((degrees % 20) + 30) % 20) - 10);
        return Off(lon) * Math.Cos(lat * Rad) < wide || Off(lat) < wide * 1.6;
    }

    /// <summary>A way over the ground from one place to another, as far as it has grown; with <paramref name="flow"/> the traffic runs along it.</summary>
    private void Way(MapPlace from, MapPlace to, double grown, double? flow, byte tone, Point at)
    {
        const int Parts = 260;
        var (a, b) = (Vec(from.Lon, from.Lat), Vec(to.Lon, to.Lat));
        var lift = Math.Min(0.3, 0.07 + (Math.Acos(Math.Clamp(Dot(a, b), -1, 1)) * 0.16));
        var cells = new Dictionary<(int X, int Y), (int Bits, double T)>();
        for (var i = 0; i <= Parts * grown; i++)
        {
            var t = (double)i / Parts;
            var (p, seen) = Project(Between(a, b, t), Math.Sin(Math.PI * t) * lift);
            if (!seen)
            {
                continue;
            }
            var (x, y) = ((p.X - at.X) / (High * TabSigns.Wide), (p.Y - at.Y) / High);
            var cell = ((int)Math.Floor(x), (int)Math.Floor(y));
            var bit = 1 << (((int)((y - Math.Floor(y)) * 4) * 2) + (int)((x - Math.Floor(x)) * 2));
            cells[cell] = cells.TryGetValue(cell, out var was) ? (was.Bits | bit, was.T) : (bit, t);
        }
        // The way is read over the land: the cells beside it are cleared first.
        foreach (var (x, y) in cells.Keys)
        {
            Sheet.Put(x - 1, y, ' ');
            Sheet.Put(x + 1, y, ' ');
        }
        foreach (var ((x, y), (bits, t)) in cells)
        {
            var near = flow is { } now ? (((t * 3) - (now * 0.55)) % 1 + 1) % 1 : 1;
            Sheet.Put(x, y, near > 0.93 ? '@' : near > 0.82 ? 'O' : near > 0.74 ? 'o' : TabSignArt.Instance.Coast[bits], tone);
        }
    }

    private void Marks(DrawingContext context, (TabServer? Server, string? Code) meant)
    {
        var marks = new List<(Point At, string Text, bool Strong, bool Pin, Point? Other)>();
        void Add(MapPlace? place, string text, bool strong, MapPlace? from = null)
        {
            if (place != null && Project(Vec(place.Lon, place.Lat)) is (var at, true))
            {
                // The label stands on the side away from the other end, or it would lie on the way between them.
                marks.Add((at, text, strong, true, from == null ? null : Project(Vec(from.Lon, from.Lat)).At));
            }
        }
        if (_board.Race is { } race)
        {
            foreach (var lane in race.Lanes.Where(v => race.Answer(v.IndexId) > 0).OrderBy(v => race.Answer(v.IndexId)))
            {
                Add(PlaceOf(lane), $"{lane.City} {race.Answer(lane.IndexId)}", race.First == lane.IndexId);
            }
        }
        else if (Target is { } to)
        {
            Add(to, _server!.City, true, _home);
        }
        Add(_home, L.TabYou, false, _board.Race == null ? Target : null);
        if (_pointer is { } pointer && meant.Code is { } code && (Target == null || code != _server?.Code))
        {
            var name = WorldMap.Instance.Get(code)?.Name ?? meant.Server?.City ?? code;
            marks.Insert(0, (pointer, meant.Server is { } server ? $"{name}, {TabSay.Ping(server.Delay)}" : string.Format(L.TabNoServersIn, name), false, false, null));
        }

        var taken = new List<Rect>();
        foreach (var (at, words, strong, pin, other) in marks.OrderByDescending(m => m.Strong))
        {
            if (at.X < 4 || at.Y < 8 || at.X > Bounds.Width - 4 || at.Y > Bounds.Height - 8)
            {
                continue;
            }
            var brush = Tones[strong ? SignSheet.Lamp : SignSheet.Ink];
            if (pin)
            {
                context.DrawEllipse(TabPaint.B(_ground), null, at, 7, 7);
                context.DrawEllipse(brush, null, at, 4.5, 4.5);
            }
            var text = new FormattedText(words, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, new Typeface(_font, FontStyle.Normal, FontWeight.SemiBold), 13, strong ? _onLamp : _onInk);
            var wide = text.Width + 16;
            var (left, right, y) = (at.X - 11 - wide, at.X + 11, at.Y - 11);
            var x = right + wide < Bounds.Width ? right : Math.Max(2, left);
            if (other is { } end && end.X > at.X)
            {
                // No room on the other side either: under the point or over it, away from the way.
                (x, y) = left > 2 ? (left, y) : (Math.Clamp(at.X - 14, 2, Math.Max(2, Bounds.Width - wide - 2)), end.Y <= at.Y ? at.Y + 12 : at.Y - 34);
            }
            var box = new Rect(x, Math.Clamp(y, 2, Math.Max(2, Bounds.Height - 24)), wide, 22);
            if (taken.Any(t => t.Intersects(box)))
            {
                continue;
            }
            taken.Add(box);
            context.DrawRectangle(brush, null, new RoundedRect(box, 11));
            context.DrawText(text, new Point(box.X + 8, box.Y + ((22 - text.Height) / 2)));
        }
    }
}
