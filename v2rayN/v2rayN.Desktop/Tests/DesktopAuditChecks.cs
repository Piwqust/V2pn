#:project ../v2rayN.Desktop.csproj
#:property PublishAot=false

using System.Reflection;

var desktop = Assembly.Load("V2pn");
var linkType = desktop.GetType("v2rayN.Desktop.Common.ExternalLink", throwOnError: true)!;
var normalize = linkType.GetMethod("Normalize", BindingFlags.Static | BindingFlags.NonPublic)!;
var links = new (string? Input, string? Expected)[]
{
    (null, null),
    ("", null),
    ("https://example.org/renew", "https://example.org/renew"),
    (" HTTP://example.org/help ", "http://example.org/help"),
    ("tg://resolve?domain=example", "tg://resolve?domain=example"),
    ("tg:resolve?domain=example", "tg:resolve?domain=example"),
    ("tg:", null),
    ("file:///C:/Windows", null),
    (@"\\server\share", null),
    ("ftp://example.org/", null),
    ("https://user@example.org/", null),
    ("https://", null),
    ("https:example.org", null),
    ("https://example.org/a b", null),
    (@"https://example.org\file", null),
};
foreach (var (input, expected) in links)
{
    Expect(expected, (string?)normalize.Invoke(null, [input]), $"External link \"{input}\"");
}

var burstType = desktop.GetType("v2rayN.Desktop.Common.UiErrorBurst", throwOnError: true)!;
var record = burstType.GetMethod("Record")!;
var first = new InvalidOperationException("first");
var second = new InvalidOperationException("second");
var burst = NewBurst();
Expect((true, false, 1), Record(burst, first, 0), "The first failure is shown");
Expect((false, false, 2), Record(burst, first, 100), "A double click keeps the app running");
Expect((false, false, 1), Record(burst, second, 200), "A different error resets the repeated count");
Expect((true, false, 1), Record(burst, first, 5000), "The notice throttle expires");

burst = NewBurst();
for (var i = 0; i < 19; i++)
{
    Expect((i == 0, false, i + 1), Record(burst, first, 100 * i), $"Repeated failure {i + 1}");
}
Expect((false, true, 20), Record(burst, first, 1900), "A sustained burst requests shutdown");
Expect((false, false, 0), Record(burst, second, 2000), "Shutdown is requested once");

burst = NewBurst();
for (var i = 0; i < 19; i++)
{
    Record(burst, i % 2 == 0 ? first : second, 100 * i);
}
Expect((false, true, 1), Record(burst, second, 1900), "Alternating failures still trigger shutdown");

burst = NewBurst();
for (var i = 0; i < 19; i++)
{
    Record(burst, first, 100 * i);
}
Expect((false, false, 20), Record(burst, first, 2000), "The oldest failure leaves the window");

Console.WriteLine($"Passed {links.Length} external-link cases and 4 UI error scenarios.");

object NewBurst() => Activator.CreateInstance(burstType, nonPublic: true)!;

(bool, bool, int) Record(object target, Exception error, int milliseconds) =>
    ((bool, bool, int))record.Invoke(target, [error, TimeSpan.FromMilliseconds(milliseconds)])!;

static void Expect<T>(T expected, T actual, string name)
{
    if (!EqualityComparer<T>.Default.Equals(expected, actual))
    {
        throw new InvalidOperationException($"{name}. Expected {expected}, got {actual}.");
    }
}
