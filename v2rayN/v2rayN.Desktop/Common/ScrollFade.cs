using Avalonia.Controls.Primitives;

namespace v2rayN.Desktop.Common;

/// <summary>
/// Nothing is cut off with a hard edge: where a scrolling area holds more past one of its edges, the content fades
/// out into that edge, and the fade is gone once there is nothing more to scroll to. For every ScrollViewer (pages,
/// popups, lists, drop-downs, long text boxes) and for the rows of every DataGrid, without anything to set on them.
/// </summary>
internal static class ScrollFade
{
    // How far in from an edge the content starts to fade (less in an area too short for two of them).
    private const double Length = 32;

    // What an element's mask was built from: scrolling in the middle of a list changes none of it.
    private static readonly AttachedProperty<(bool Vertical, double Start, double End, double Size, double Length)> AppliedProperty =
        AvaloniaProperty.RegisterAttached<Visual, (bool, double, double, double, double)>("ScrollFadeApplied", typeof(ScrollFade));

    public static void Install()
    {
        ScrollViewer.OffsetProperty.Changed.AddClassHandler<ScrollViewer>((view, _) => Update(view));
        ScrollViewer.ExtentProperty.Changed.AddClassHandler<ScrollViewer>((view, _) => Update(view));
        ScrollViewer.ViewportProperty.Changed.AddClassHandler<ScrollViewer>((view, _) => Update(view));
        TemplatedControl.TemplateAppliedEvent.AddClassHandler<DataGrid>(Follow);
    }

    private static void Update(ScrollViewer view)
    {
        if (view.Presenter is not { } content)
        {
            return;
        }
        // Up and down is what nearly everything scrolls; sideways counts only where there is nothing up or down. A
        // one-line text box scrolls sideways under the caret and stays as it is.
        if (view.Extent.Height - view.Viewport.Height > 0.5)
        {
            Apply(content, true, view.Offset.Y, view.Extent.Height - view.Viewport.Height - view.Offset.Y, view.Viewport.Height);
        }
        else if (view.TemplatedParent is not TextBox)
        {
            Apply(content, false, view.Offset.X, view.Extent.Width - view.Viewport.Width - view.Offset.X, view.Viewport.Width);
        }
        else
        {
            Apply(content, true, 0, 0, view.Viewport.Height);
        }
    }

    // A DataGrid scrolls its rows itself; its scroll bar says how much is hidden above and below.
    private static void Follow(DataGrid grid, TemplateAppliedEventArgs e)
    {
        if (e.NameScope.Find<ScrollBar>("PART_VerticalScrollbar") is not { } bar || e.NameScope.Find<Control>("PART_RowsPresenter") is not { } rows)
        {
            return;
        }
        void Update()
        {
            var scrolls = bar.IsVisible && bar.Maximum > 0.5;
            Apply(rows, true, scrolls ? bar.Value : 0, scrolls ? bar.Maximum - bar.Value : 0, rows.Bounds.Height);
        }
        bar.PropertyChanged += (_, c) =>
        {
            if (c.Property == RangeBase.ValueProperty || c.Property == RangeBase.MaximumProperty || c.Property == Visual.IsVisibleProperty)
            {
                Update();
            }
        };
        rows.PropertyChanged += (_, c) =>
        {
            if (c.Property == Visual.BoundsProperty)
            {
                Update();
            }
        };
    }

    // before and after: how much is hidden past the leading and the trailing edge.
    private static void Apply(Visual content, bool vertical, double before, double after, double length)
    {
        var size = Math.Min(Length, length / 3);
        // The fade comes in with the first pixels scrolled out of sight, not all at once.
        var start = size > 0 ? Math.Round(Math.Clamp(before / size, 0, 1), 2) : 0;
        var end = size > 0 ? Math.Round(Math.Clamp(after / size, 0, 1), 2) : 0;
        var state = start == 0 && end == 0 ? default : (vertical, start, end, size, Math.Round(length));
        if (content.GetValue(AppliedProperty) == state)
        {
            return;
        }
        content.SetValue(AppliedProperty, state);
        if (state == default)
        {
            content.OpacityMask = null;
            return;
        }

        // The mask's alpha is the content's: clear at an edge with more behind it, solid a fade's length in.
        static Color Edge(double hidden) => Color.FromArgb((byte)Math.Round(255 * (1 - hidden)), 0, 0, 0);
        content.OpacityMask = new LinearGradientBrush
        {
            StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
            EndPoint = new RelativePoint(vertical ? 0 : 1, vertical ? 1 : 0, RelativeUnit.Relative),
            GradientStops =
            {
                new GradientStop(Edge(start), 0),
                new GradientStop(Colors.Black, size / length),
                new GradientStop(Colors.Black, 1 - (size / length)),
                new GradientStop(Edge(end), 1),
            },
        };
    }
}
