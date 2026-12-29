namespace ServiceLib.Tests.V2pn;

public class V2pnSubscriptionCommitTests
{
    private const string Id = "subscription";
    private const string OriginalUrl = "https://provider.invalid/list";
    private static readonly SubscriptionChoices Choices = new(OwnAutoconnect: true, SetOrder: true,
        OwnSort: "name", PartnerConnectionOff: true, ProviderRules: true);

    private sealed class Profile : IDisposable
    {
        private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("v2pn-subscription-test-");
        public string FileName => Path.Combine(_root.FullName, "test.db");
        public SQLiteConnection Db { get; }
        public SubInfoManager Manager { get; }
        public bool AbortBeforeCommit { get; set; }
        public int Changes { get; private set; }
        public int Reloads { get; private set; }

        public Profile()
        {
            Db = new SQLiteConnection(FileName, false);
            Db.CreateTable<SubItem>();
            Db.CreateTable<SubInfoItem>();
            Db.Insert(new SubItem { Id = Id, Remarks = "old", Url = OriginalUrl, UpdateTime = 45 });
            Db.Insert(new SubInfoItem { Id = Id, OwnSort = "ping", Download = 10 });
            Manager = new SubInfoManager(write =>
            {
                Db.RunInTransaction(() =>
                {
                    write(Db);
                    if (AbortBeforeCommit) throw new IOException("Synthetic commit failure");
                });
                return Task.CompletedTask;
            });
            Manager.Changed += _ => Changes++;
            Manager.ConnectionSettingsChanged += _ => Reloads++;
        }

        public SubItem Edit()
        {
            var draft = Db.Find<SubItem>(Id)!;
            draft.Remarks = "new";
            return draft;
        }

        public void Dispose()
        {
            Db.Dispose();
            _root.Delete(true);
        }
    }

    [Test]
    public async Task RejectedProviderWriteRollsBackSubscriptionAndRetryCommitsOnce()
    {
        using var profile = new Profile();
        var manager = profile.Manager;
        await manager.RecordAttemptAsync(Id, EV2pnSubUpdateResult.Failed, "previous");
        var oldCache = manager.Get(Id)!;
        var draft = profile.Edit();
        profile.Db.Execute("CREATE TRIGGER reject_info BEFORE INSERT ON SubInfoItem BEGIN SELECT RAISE(ABORT, 'rejected'); END");
        await (await manager.SaveEditAsync(draft, Choices)).Should().BeEqualTo(-1);
        using (var read = new SQLiteConnection(profile.FileName, SQLiteOpenFlags.ReadOnly, false))
        {
            await read.Find<SubItem>(Id)!.Remarks.Should().BeEqualTo("old");
            await read.Find<SubInfoItem>(Id)!.ProviderRules.Should().BeFalse();
        }
        await ReferenceEquals(oldCache, manager.Get(Id)).Should().BeTrue();
        await oldCache.PartnerConnectionOff.Should().BeFalse();
        await profile.Changes.Should().BeEqualTo(1);
        await profile.Reloads.Should().BeEqualTo(0);

        profile.Db.Execute("DROP TRIGGER reject_info");
        await (await manager.SaveEditAsync(draft, Choices)).Should().BeEqualTo(0);
        await profile.Db.Find<SubItem>(Id)!.Remarks.Should().BeEqualTo("new");
        var saved = profile.Db.Find<SubInfoItem>(Id)!;
        await saved.OwnAutoconnect.Should().BeTrue();
        await saved.OwnSort.Should().BeEqualTo("alphabet");
        await saved.PartnerConnectionOff.Should().BeTrue();
        await saved.ProviderRules.Should().BeTrue();
        await saved.LastResultDetail.Should().BeEqualTo("previous");
        await manager.Get(Id)!.ProviderRules.Should().BeTrue();
        await oldCache.ProviderRules.Should().BeFalse();
        await profile.Changes.Should().BeEqualTo(2);
        await profile.Reloads.Should().BeEqualTo(1);
        await (await manager.SaveEditAsync(draft, Choices)).Should().BeEqualTo(0);
        await profile.Changes.Should().BeEqualTo(2);
        await profile.Reloads.Should().BeEqualTo(1);
    }

    [Test]
    public async Task FailureAfterBothWritesDoesNotPublishEitherRowOrNotifyTheUi()
    {
        using var profile = new Profile { AbortBeforeCommit = true };
        await (await profile.Manager.SaveEditAsync(profile.Edit(), Choices)).Should().BeEqualTo(-1);
        await profile.Db.Find<SubItem>(Id)!.Remarks.Should().BeEqualTo("old");
        await profile.Db.Find<SubInfoItem>(Id)!.OwnSort.Should().BeEqualTo("ping");
        await (profile.Manager.Get(Id) == null).Should().BeTrue();
        await profile.Changes.Should().BeEqualTo(0);
        await profile.Reloads.Should().BeEqualTo(0);
    }

    [Test]
    public async Task FailedObserverCannotUndoCommitOrTriggerASecondSave()
    {
        using var profile = new Profile();
        profile.Manager.Changed += _ => throw new InvalidOperationException("Synthetic UI error");
        await (await profile.Manager.SaveEditAsync(profile.Edit(), Choices)).Should().BeEqualTo(0);
        await profile.Db.Find<SubInfoItem>(Id)!.OwnAutoconnect.Should().BeTrue();
        await profile.Reloads.Should().BeEqualTo(1);
    }

    [Test]
    public async Task BackgroundDownloadAndEditorDoNotOverwriteEachOthersFields()
    {
        using var profile = new Profile();
        var draft = profile.Edit();
        profile.Db.Execute("UPDATE SubInfoItem SET Download = ?, PartnerConnectionOff = 1", 150);
        await profile.Manager.RecordAttemptAsync(Id, EV2pnSubUpdateResult.Ok, null, OriginalUrl);
        var time = profile.Db.Find<SubItem>(Id)!.UpdateTime;
        await (time > 45).Should().BeTrue();
        await (await profile.Manager.SaveEditAsync(draft, new(SetOrder: true))).Should().BeEqualTo(0);
        var info = profile.Db.Find<SubInfoItem>(Id)!;
        await info.Download.Should().BeEqualTo(150L);
        await info.PartnerConnectionOff.Should().BeTrue();
        await (info.OwnSort == null).Should().BeTrue();
        await profile.Db.Find<SubItem>(Id)!.UpdateTime.Should().BeEqualTo(time);
        await profile.Manager.RecordAttemptAsync(Id, EV2pnSubUpdateResult.Ok, null, OriginalUrl);
        await profile.Db.Find<SubItem>(Id)!.Remarks.Should().BeEqualTo("new");
        await profile.Reloads.Should().BeEqualTo(0);
    }

    [Test]
    public async Task StaleDownloadAndDeletedSubscriptionStayDiscarded()
    {
        using var profile = new Profile();
        var draft = profile.Edit();
        profile.Db.Execute("UPDATE SubItem SET Url = ?", "https://new.invalid/list");
        await profile.Manager.RecordAttemptAsync(Id, EV2pnSubUpdateResult.Ok, null, OriginalUrl);
        await profile.Db.Find<SubItem>(Id)!.UpdateTime.Should().BeEqualTo(45L);
        await profile.Changes.Should().BeEqualTo(0);
        profile.Db.Delete<SubItem>(Id);
        await (await profile.Manager.SaveEditAsync(draft, Choices)).Should().BeEqualTo(-1);
        await (profile.Db.Find<SubItem>(Id) == null).Should().BeTrue();
        await profile.Changes.Should().BeEqualTo(0);
        await profile.Reloads.Should().BeEqualTo(0);
    }
}
