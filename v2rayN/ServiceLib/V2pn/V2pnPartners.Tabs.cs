namespace ServiceLib;

/// <summary>What V2pn can say about the tab a provider's button asks for, before the person answers.</summary>
public enum V2pnTabOfferState
{
    /// <summary>The signed index has it, and the link's subscription, when there is one, is the provider's.</summary>
    Ready,

    /// <summary>No index could be had: no network, or neither V2pn's site nor the release page answered.</summary>
    NoIndex,

    /// <summary>The index has no such provider (it was taken out, or never was in it).</summary>
    Unknown,

    /// <summary>The provider is listed, its term ran out.</summary>
    Expired,

    /// <summary>The provider is listed, it has no tab of its own.</summary>
    NoTab,

    /// <summary>The link names the provider and carries a subscription from a site that is not its own.</summary>
    Foreign,
}

/// <param name="Listing">What the signed index says of the provider; null in <see cref="V2pnTabOfferState.NoIndex"/> and <see cref="V2pnTabOfferState.Unknown"/>.</param>
/// <param name="Installed">Its tab is in the window already.</param>
public sealed record V2pnTabOffer(V2pnTabOfferState State, V2pnPartnerListing? Listing = null, bool Installed = false);

/// <summary>How asking for a new version of an installed tab ended.</summary>
public enum V2pnTabUpdate
{
    /// <summary>The one here is the newest.</summary>
    Latest,

    /// <summary>The new one is in place.</summary>
    Updated,

    /// <summary>It could not be asked or downloaded; the one here stays.</summary>
    Failed,
}

// A provider's own tab as something the person installs (the button on a provider's or V2pn's site): what it is and how
// large, asked before anything of it is downloaded (OfferTabAsync); the download with its progress (InstallTabAsync); a
// new version, which waits beside the old one while the tab is open and takes its place at the next start, or at once
// when the person asks (UpdateTabAsync); and deleting it (RemoveTabAsync). Trust is the same as for any partner: the pack
// is the one the signed index names, byte for byte.
public sealed partial class V2pnPartners
{
    /// <summary>New versions that wait for the next start: partners/.next/&lt;id&gt;.</summary>
    private const string WaitingFolder = ".next";

    /// <summary>
    /// How long the other sources get once one has answered for a provider a person waits for: GitHub does not answer from
    /// every network, and nobody should look at a spinner until it times out.
    /// </summary>
    public static readonly TimeSpan OtherSources = TimeSpan.FromSeconds(1.5);

    private readonly ConcurrentDictionary<string, V2pnPartnerZip> _waiting = new(StringComparer.Ordinal);

    /// <summary>
    /// The tab a provider's button asks for, by the signed index asked now (or within the last minute). Downloads nothing
    /// of the provider and records nothing.
    /// </summary>
    /// <param name="subscriptionUrl">The subscription the button carries; null or empty for a button with the tab alone.</param>
    public async Task<V2pnTabOffer> OfferTabAsync(string? partnerId, string? subscriptionUrl = null, CancellationToken cancellationToken = default)
    {
        if (!V2pnPartnerTrust.ValidId(partnerId))
        {
            return new V2pnTabOffer(V2pnTabOfferState.Unknown);
        }
        await LoadAsync();
        await _gate.WaitAsync(cancellationToken);
        try
        {
            if (_index == null || Now() - _indexAsked >= LinkIndexInterval)
            {
                _indexAsked = Now();
                await RefreshIndexAsync(cancellationToken, partnerId);
            }
        }
        finally
        {
            _gate.Release();
        }
        if (_index is not { } index)
        {
            return new V2pnTabOffer(V2pnTabOfferState.NoIndex);
        }
        if (index.Get(partnerId) is not { } listing)
        {
            return new V2pnTabOffer(V2pnTabOfferState.Unknown);
        }
        var installed = _edition.IsFrom(listing.Id) && Get(listing.Id) != null;
        var state = listing.Until < Today() ? V2pnTabOfferState.Expired
            : listing.Tab == null ? V2pnTabOfferState.NoTab
            : subscriptionUrl.IsNotEmpty() && !V2pnPartnerTrust.DomainAllowed(listing, subscriptionUrl) ? V2pnTabOfferState.Foreign
            : V2pnTabOfferState.Ready;
        return new V2pnTabOffer(state, listing, installed);
    }

    /// <summary>The provider's mark for the question: from its pack when that is here, else the small picture the index names. Null without one.</summary>
    public async Task<byte[]?> TabMarkAsync(V2pnPartnerListing listing, CancellationToken cancellationToken = default)
    {
        try
        {
            if (Get(listing.Id) is { } kept && kept.AssetPath(kept.Pack.Mark) is { } file && File.Exists(file))
            {
                return await File.ReadAllBytesAsync(file, cancellationToken);
            }
            if (listing.Tab?.Mark is not { } mark)
            {
                return null;
            }
            foreach (var source in SourcesFor(listing))
            {
                var picture = await GetBytesAsync($"{source}/latest/download/{mark.Name}", V2pnPartnerTrust.MaxMarkBytes, cancellationToken);
                if (picture != null && V2pnPartnerTrust.AssetMatches(mark, picture))
                {
                    return V2pnPartnerSlots.Check(V2pnPartnerSlots.Mark, picture).Problem == V2pnPartnerSlots.Problem.None ? picture : null;
                }
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Logging.SaveLog($"{Tag}: {listing.Id} mark", ex);
        }
        return null;
    }

    /// <summary>
    /// Downloads the tab of <paramref name="listing"/> (the one the person said yes to), checks it, and from then on the
    /// person comes from that provider: its tab is in the title bar, subscription or not. Null when it could not be had;
    /// nothing is recorded then.
    /// </summary>
    /// <param name="progress">Told how many bytes are here; from any thread.</param>
    public async Task<V2pnPartner?> InstallTabAsync(V2pnPartnerListing listing, Action<long>? progress = null, CancellationToken cancellationToken = default)
    {
        await LoadAsync();
        await _gate.WaitAsync(cancellationToken);
        try
        {
            var partner = Get(listing.Id) is { } kept && kept.Listing.Zip.Sha256 == listing.Zip.Sha256
                ? kept
                : await DownloadAsync(listing, cancellationToken, progress: progress);
            if (partner == null)
            {
                // The provider may have published a new one since the question: the newer index names it. What the tab may
                // do has to be what the person was shown.
                _indexAsked = Now();
                await RefreshIndexAsync(cancellationToken, listing.Id);
                if (_index?.Get(listing.Id) is not { Tab: not null } again || again.Zip.Sha256 == listing.Zip.Sha256 || again.Until < Today()
                    || !again.Grants.Order().SequenceEqual(listing.Grants.Order()) || !again.Domains.Order().SequenceEqual(listing.Domains.Order()))
                {
                    return null;
                }
                partner = await DownloadAsync(again, cancellationToken, progress: progress);
                if (partner == null)
                {
                    return null;
                }
            }
            _errors.TryRemove(partner.Id, out _);
            DropWaiting(partner.Id);
            _partners[partner.Id] = partner;
            _edition.RecordSignIn(partner.Id);
            Logging.SaveLog($"{Tag}: the tab of {partner.Id} is installed ({partner.Listing.Zip.Size} bytes, {partner.Listing.Signer.ToString().ToLowerInvariant()}-signed listing)");
            Changed?.Invoke();
            return partner;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Logging.SaveLog($"{Tag}: installing the tab of {listing.Id}", ex);
            return null;
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>
    /// The provider whose own tab a subscription lives in, whichever tab is open; null for a subscription of V2pn's own list.
    /// </summary>
    public V2pnPartner? TabOf(string? subscriptionUrl) => _partners.Values.FirstOrDefault(p =>
        p.Pack.Tab != null && !IsDebug(p.Id) && _edition.IsFrom(p.Id) && V2pnPartnerTrust.DomainAllowed(p.Listing, subscriptionUrl));

    /// <summary>A newer version of the tab is here and takes its place at the next start.</summary>
    public bool HasWaitingTab(string? partnerId) => partnerId != null && _waiting.ContainsKey(partnerId);

    /// <summary>The person asked for the newest version of an installed tab: checked, downloaded and put in place now, open or not.</summary>
    public async Task<V2pnTabUpdate> UpdateTabAsync(string partnerId, CancellationToken cancellationToken = default)
    {
        await LoadAsync();
        var before = Get(partnerId)?.Listing.Zip.Sha256;
        await RefreshAsync(forceIndex: true, cancellationToken);
        await _gate.WaitAsync(cancellationToken);
        try
        {
            if (_index?.Get(partnerId) is { } listing && HasWaitingTab(partnerId))
            {
                if (TakeWaiting(listing) is not { } updated)
                {
                    return V2pnTabUpdate.Failed;
                }
                _partners[partnerId] = updated;
                Changed?.Invoke();
                return V2pnTabUpdate.Updated;
            }
            var now = Get(partnerId)?.Listing.Zip.Sha256;
            return now != null && now != before ? V2pnTabUpdate.Updated
                : IndexError == null && now != null && _index?.Get(partnerId)?.Zip.Sha256 == now ? V2pnTabUpdate.Latest
                : V2pnTabUpdate.Failed;
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>
    /// The person deleted the tab: its files go and nothing says any more that they came from the provider. Its
    /// subscriptions are not touched: from now on they are like any other in V2pn's own list.
    /// </summary>
    public async Task RemoveTabAsync(string partnerId)
    {
        if (IsDebug(partnerId))
        {
            RemoveDebugPartner(partnerId, V2pnPartnerGone.Unlinked);
            return;
        }
        await LoadAsync();
        await _gate.WaitAsync();
        try
        {
            _partners.TryRemove(partnerId, out var partner);
            _errors.TryRemove(partnerId, out _);
            _edition.Leave(partnerId);
            DropWaiting(partnerId);
            DeleteQuietly(partner?.Folder ?? Path.Combine(_root(), partnerId));
            Logging.SaveLog($"{Tag}: the tab of {partnerId} is deleted");
        }
        finally
        {
            _gate.Release();
        }
        Changed?.Invoke();
    }

    /// <summary>The sources in the order their packs are asked: the one whose index named the pack first.</summary>
    private IEnumerable<string> SourcesFor(V2pnPartnerListing listing)
    {
        // The hub keeps the zips of its index, a release those of its own.
        var first = _servedBy.GetValueOrDefault(listing.Signer);
        return Sources.OrderBy(s => s == first ? 0 : 1);
    }

    private string WaitingPath(string id) => Path.Combine(_root(), WaitingFolder, id);

    private void DropWaiting(string id)
    {
        if (_waiting.TryRemove(id, out _))
        {
            DeleteQuietly(WaitingPath(id));
        }
    }

    /// <summary>
    /// Puts the version that waits in the place of the kept one, checked again first. Null, with the kept one untouched,
    /// when it no longer passes.
    /// </summary>
    private V2pnPartner? TakeWaiting(V2pnPartnerListing listing)
    {
        var waiting = WaitingPath(listing.Id);
        _waiting.TryRemove(listing.Id, out _);
        try
        {
            if (!Directory.Exists(waiting) || ReadFolder(waiting, listing, out _) == null)
            {
                DeleteQuietly(waiting);
                return null;
            }
            var target = Path.Combine(_root(), listing.Id);
            for (var attempt = 1; ; attempt++)
            {
                try
                {
                    if (Directory.Exists(target))
                    {
                        Directory.Delete(target, true);
                    }
                    Directory.Move(waiting, target);
                    break;
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException && attempt < 10)
                {
                    // A virus scanner has one of the files open for a moment.
                    Thread.Sleep(50 * attempt);
                }
            }
            var partner = ReadFolder(target, listing, out var error);
            Logging.SaveLog(partner != null ? $"{Tag}: {listing.Id}: the version that waited is in place" : $"{Tag}: {listing.Id}: {error}");
            return partner;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Logging.SaveLog($"{Tag}: {listing.Id}: the version that waited", ex);
            return null;
        }
    }
}
