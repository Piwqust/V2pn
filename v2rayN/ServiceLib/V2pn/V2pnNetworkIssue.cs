using System.Net.Sockets;
using System.Security.Authentication;

namespace ServiceLib;

// Keep only facts supplied by the transport. Localized exception text can include
// a subscription URL, username or hostname and must never become a status or a log line.
internal static class V2pnNetworkIssue
{
    internal const string Timeout = "timeout";
    internal const string Tls = "tls";
    internal const string Dns = "dns";

    internal static string? Detail(Exception error)
    {
        string? found = null;
        for (Exception? e = error; e != null; e = e.InnerException)
        {
            switch (e)
            {
                case AuthenticationException:
                // .NET also says "secure connection" when the connection broke during the handshake (an IOException inside).
                // That is what a dead server looks like: a core takes the local connection first and drops it when the
                // server does not answer. Only a certificate or an alert is a fault of TLS itself.
                case HttpRequestException { HttpRequestError: HttpRequestError.SecureConnectionError, InnerException: null }:
                    return Tls;
                case TimeoutException or OperationCanceledException:
                case SocketException { SocketErrorCode: SocketError.TimedOut }:
                    found = Timeout;
                    break;
                case HttpRequestException { HttpRequestError: HttpRequestError.NameResolutionError }:
                case SocketException { SocketErrorCode: SocketError.HostNotFound or SocketError.NoData or SocketError.TryAgain }:
                    found ??= Dns;
                    break;
            }
        }
        return found;
    }

    internal static string? Safe(string? detail) => detail switch
    {
        Timeout or Tls or Dns => detail,
        ['H', 'T', 'T', 'P', ' ', >= '1' and <= '5', >= '0' and <= '9', >= '0' and <= '9'] => detail,
        _ => null
    };

    internal static string? CheckMessage(AvailabilityCheckResult result)
    {
        var ru = System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "ru";
        return result.State switch
        {
            AvailabilityState.TlsFailed => ru ? "Не удалось установить защищённое соединение с проверочным сайтом (TLS)."
                : "Could not establish a secure connection to the check site (TLS).",
            AvailabilityState.TimedOut => ru ? "Истекло время проверки подключения." : "The connection check timed out.",
            AvailabilityState.NoResponse when result.PrimaryFailure == AvailabilityState.TimedOut =>
                ru ? "Время проверки истекло. Второй сайт тоже не ответил." : "The check timed out. A second site did not respond either.",
            _ => null
        };
    }
}
