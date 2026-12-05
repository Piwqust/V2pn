using Avalonia.Collections;

namespace v2rayN.Desktop.Common;

/// <summary>
/// A stack that puts into the tree only what was asked for. XAML gives it its children through <see cref="Held"/>:
/// they exist, their names are registered and bindings made to them from code work, but until <see cref="Realize"/>
/// they are not styled, not laid out and nothing has to be torn down when the window closes. Settings holds eleven
/// pages and shows one; building them all made it open and close slower for no one's benefit.
/// </summary>
public sealed class DeferredStack : StackPanel
{
    public AvaloniaList<Control> Held { get; } = [];

    /// <summary>Puts <paramref name="child"/> into the stack, in its place among those already there.</summary>
    public void Realize(Control child)
    {
        if (Children.Contains(child))
        {
            return;
        }
        var at = 0;
        foreach (var held in Held)
        {
            if (held == child)
            {
                Children.Insert(at, child);
                return;
            }
            if (Children.Contains(held))
            {
                at++;
            }
        }
    }

    public void RealizeAll()
    {
        foreach (var child in Held)
        {
            Realize(child);
        }
    }
}
