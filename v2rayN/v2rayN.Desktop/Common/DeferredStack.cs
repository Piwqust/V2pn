using Avalonia.Collections;
using Avalonia.LogicalTree;

namespace v2rayN.Desktop.Common;

/// <summary>
/// A stack whose children join the tree the first time they are visible. XAML gives it its children through
/// <see cref="Held"/>: they exist, their names are registered and bindings made to them from code work, but until
/// shown they are not styled, not laid out and there is nothing to tear down when the window closes. Settings holds
/// eleven pages and shows one, the server editor the fields of every protocol and transport and shows one of each:
/// building them all made those windows several times slower to open for no one's benefit.
/// Code that looks for something among a window's controls goes through <see cref="Descendants"/>, which finds the
/// children still held as well. It is styled as a plain StackPanel.
/// </summary>
public sealed class DeferredStack : StackPanel
{
    private bool _watching;

    public AvaloniaList<Control> Held { get; } = [];

    protected override Type StyleKeyOverride => typeof(StackPanel);

    // By now XAML has filled the children in, IsVisible included.
    public override void EndInit()
    {
        base.EndInit();
        if (_watching)
        {
            return;
        }
        _watching = true;
        foreach (var child in Held)
        {
            // Subscribing reports the value there is now: the visible ones join at once.
            child.GetObservable(IsVisibleProperty).Subscribe(visible =>
            {
                if (visible)
                {
                    Realize(child);
                }
            });
        }
    }

    // In its place among those already in the tree.
    private void Realize(Control child)
    {
        var at = 0;
        foreach (var held in Held)
        {
            if (held == child)
            {
                if (!Children.Contains(child))
                {
                    Children.Insert(at, child);
                }
                return;
            }
            if (Children.Contains(held))
            {
                at++;
            }
        }
    }

    /// <summary>
    /// The logical descendants of <paramref name="root"/> in their order, with the children a DeferredStack among
    /// them still holds.
    /// </summary>
    public static IEnumerable<ILogical> Descendants(ILogical root)
    {
        IEnumerable<ILogical> children = root is DeferredStack deferred ? deferred.Held : root.LogicalChildren;
        foreach (var child in children)
        {
            yield return child;
            foreach (var descendant in Descendants(child))
            {
                yield return descendant;
            }
        }
    }
}
