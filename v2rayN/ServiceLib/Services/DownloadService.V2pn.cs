namespace ServiceLib.Services;

public partial class DownloadService
{
    /// <summary>
    /// V2pn: the panel headers (<see cref="SubPanelHeaders"/>) of the first successful response, when
    /// <see cref="Handler"/> was made by <see cref="KeepResponseHeaders"/>. A subscription fetches its main link
    /// before any extra links, so they describe the main one.
    /// </summary>
    public IReadOnlyDictionary<string, string>? ResponseHeaders => (Handler as ResponseHeadersHandler)?.Headers;

    /// <summary>V2pn: the status code of the last HTTP response, successful or not (with <see cref="KeepResponseHeaders"/>).</summary>
    public int? LastStatus => (Handler as ResponseHeadersHandler)?.LastStatus;

    /// <summary>V2pn: a safe error code from the current subscription download.</summary>
    public string? LastError { get; private set; }

    private void ReportStringFailure(Exception error)
    {
        if (Handler is ResponseHeadersHandler)
        {
            var detail = V2pnNetworkIssue.Detail(error);
            // The alternate downloader can mask an earlier certificate failure with a timeout.
            if (LastError == null || detail == V2pnNetworkIssue.Tls)
            {
                LastError = detail;
            }
            Logging.SaveLog($"V2pn: subscription download failed ({LastError ?? error.GetType().Name})");
            return;
        }

        Logging.SaveLog(_tag, error);
        Error?.Invoke(this, new ErrorEventArgs(error));
        if (error.InnerException != null)
        {
            Error?.Invoke(this, new ErrorEventArgs(error.InnerException));
        }
    }

    /// <summary>V2pn: whether a panel refused this device (Remnawave's HWID device limit), from any answer.</summary>
    public EV2pnDeviceRefusal DeviceRefusal => (Handler as ResponseHeadersHandler)?.DeviceRefusal ?? EV2pnDeviceRefusal.None;

    /// <summary>V2pn: wraps a handler so the service built on it keeps the response headers and status.</summary>
    public static HttpMessageHandler KeepResponseHeaders(HttpMessageHandler inner) => new ResponseHeadersHandler(inner);

    private sealed class ResponseHeadersHandler(HttpMessageHandler inner) : DelegatingHandler(inner)
    {
        public IReadOnlyDictionary<string, string>? Headers { get; private set; }

        public int? LastStatus { get; private set; }

        public EV2pnDeviceRefusal DeviceRefusal { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var response = await base.SendAsync(request, cancellationToken).ConfigureAwait(false);
            LastStatus = (int)response.StatusCode;
            // Remnawave says it in headers, with 200 and no servers or with 404: kept whatever the status.
            if (V2pnDevice.Refusal(response.Headers) is not EV2pnDeviceRefusal.None and var refusal)
            {
                DeviceRefusal = refusal;
            }
            if (Headers == null && response.IsSuccessStatusCode)
            {
                Headers = SubPanelHeaders.Collect(response);
            }
            return response;
        }
    }
}
