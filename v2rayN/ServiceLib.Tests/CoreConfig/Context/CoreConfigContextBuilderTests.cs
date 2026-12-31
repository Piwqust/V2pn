namespace ServiceLib.Tests.CoreConfig.Context;

public class CoreConfigContextBuilderTests
{
    [Test]
    public async Task ResolveNodeAsync_DirectCycleDependency_ShouldFailWithCycleError()
    {
        var config = CoreConfigTestFactory.CreateConfig();
        CoreConfigTestFactory.BindAppManagerConfig(config);

        var groupAId = NewId("group-a");
        var groupBId = NewId("group-b");
        var groupA = CoreConfigTestFactory.CreatePolicyGroupNode(ECoreType.Xray, groupAId, "group-a", [groupBId]);
        var groupB = CoreConfigTestFactory.CreatePolicyGroupNode(ECoreType.Xray, groupBId, "group-b", [groupAId]);

        await UpsertProfilesAsync(groupA, groupB);

        var context = CoreConfigTestFactory.CreateContext(config, groupA, ECoreType.Xray);
        context.AllProxiesMap.Clear();

        var (_, validatorResult) = await CoreConfigContextBuilder.ResolveNodeAsync(context, groupA, false);

        await validatorResult.Success.Should().BeFalse();
        await validatorResult.Errors.Should().Contain(ContainsCycleDependencyMessage);
        await context.AllProxiesMap.Should().NotContainKey(groupA.IndexId);
        await context.AllProxiesMap.Should().NotContainKey(groupB.IndexId);
    }

    [Test]
    public async Task ResolveNodeAsync_IndirectCycleDependency_ShouldFailWithCycleError()
    {
        var config = CoreConfigTestFactory.CreateConfig();
        CoreConfigTestFactory.BindAppManagerConfig(config);

        var groupAId = NewId("group-a");
        var groupBId = NewId("group-b");
        var groupCId = NewId("group-c");
        var groupA = CoreConfigTestFactory.CreatePolicyGroupNode(ECoreType.Xray, groupAId, "group-a", [groupBId]);
        var groupB = CoreConfigTestFactory.CreatePolicyGroupNode(ECoreType.Xray, groupBId, "group-b", [groupCId]);
        var groupC = CoreConfigTestFactory.CreatePolicyGroupNode(ECoreType.Xray, groupCId, "group-c", [groupAId]);

        await UpsertProfilesAsync(groupA, groupB, groupC);

        var context = CoreConfigTestFactory.CreateContext(config, groupA, ECoreType.Xray);
        context.AllProxiesMap.Clear();

        var (_, validatorResult) = await CoreConfigContextBuilder.ResolveNodeAsync(context, groupA, false);

        await validatorResult.Success.Should().BeFalse();
        await validatorResult.Errors.Should().Contain(ContainsCycleDependencyMessage);
        await context.AllProxiesMap.Should().NotContainKey(groupA.IndexId);
        await context.AllProxiesMap.Should().NotContainKey(groupB.IndexId);
        await context.AllProxiesMap.Should().NotContainKey(groupC.IndexId);
    }

    [Test]
    public async Task ResolveNodeAsync_CycleWithValidBranch_ShouldSkipCycleAndKeepValidChild()
    {
        var config = CoreConfigTestFactory.CreateConfig();
        CoreConfigTestFactory.BindAppManagerConfig(config);

        var groupAId = NewId("group-a");
        var groupBId = NewId("group-b");
        var leafId = NewId("leaf");
        var groupA = CoreConfigTestFactory.CreatePolicyGroupNode(ECoreType.Xray, groupAId, "group-a", [groupBId, leafId]);
        var groupB = CoreConfigTestFactory.CreatePolicyGroupNode(ECoreType.Xray, groupBId, "group-b", [groupAId]);
        var leaf = CoreConfigTestFactory.CreateSocksNode(ECoreType.Xray, leafId, "leaf");

        await UpsertProfilesAsync(groupA, groupB, leaf);

        var context = CoreConfigTestFactory.CreateContext(config, groupA, ECoreType.Xray);
        context.AllProxiesMap.Clear();

        var (_, validatorResult) = await CoreConfigContextBuilder.ResolveNodeAsync(context, groupA, false);

        await validatorResult.Success.Should().BeTrue();
        await validatorResult.Errors.Should().BeEmpty();
        await validatorResult.Warnings.Should().Contain(ContainsCycleDependencyMessage);

        await context.AllProxiesMap.Should().ContainKey(leaf.IndexId);
        await context.AllProxiesMap.Should().ContainKey(groupA.IndexId);
        await context.AllProxiesMap.Should().NotContainKey(groupB.IndexId);
        await groupA.GetProtocolExtra().ChildItems.Should().BeEqualTo(leaf.IndexId);
    }

    /// <summary>V2pn: the always-connected mode has to find another server when the one the tunnel goes through is dead.</summary>
    [Test]
    [Arguments(true, true, true)]
    [Arguments(true, false, false)]
    [Arguments(false, true, false)]
    public async Task Build_WithAlwaysConnectedInVpnMode_ProtectsTheNamesOfOtherServers(bool tun, bool mode, bool there)
    {
        var config = CoreConfigTestFactory.CreateConfig();
        config.TunModeItem.EnableTun = tun;
        config.V2pnAlwaysOnItem = new() { Enabled = mode };
        CoreConfigTestFactory.BindAppManagerConfig(config);
        var own = CoreConfigTestFactory.CreateSocksNode(ECoreType.Xray, NewId("own"), "own");
        var other = CoreConfigTestFactory.CreateSocksNode(ECoreType.Xray, NewId("other"), "other");
        other.Address = $"{Guid.NewGuid():N}.example.net";
        await UpsertProfilesAsync(own, other);

        var result = await CoreConfigContextBuilder.Build(config, own);

        await result.Context.ProtectDomainList.Contains(other.Address).Should().BeEqualTo(there);
    }

    /// <summary>V2pn: a pin goes through its stand-in while the mode is on, and through its own server again without it.</summary>
    [Test]
    [Arguments(true)]
    [Arguments(false)]
    public async Task Build_APinWithAStandIn_GoesThroughItOnlyInTheAlwaysConnectedMode(bool mode)
    {
        var config = CoreConfigTestFactory.CreateConfig();
        CoreConfigTestFactory.BindAppManagerConfig(config);
        var selected = CoreConfigTestFactory.CreateSocksNode(ECoreType.Xray, NewId("own"), "own");
        var germany = CoreConfigTestFactory.CreateSocksNode(ECoreType.Xray, NewId("de"), NewId("Germany"));
        var other = CoreConfigTestFactory.CreateSocksNode(ECoreType.Xray, NewId("de2"), NewId("Germany 2"));
        await UpsertProfilesAsync(selected, germany, other);
        await SQLiteHelper.Instance.ReplaceAsync(new RoutingItem { Id = NewId("routing"), Remarks = "r", IsActive = true, Enabled = true, RuleSet = "[]" });
        var pin = new V2pnPin { Id = "p", Name = "Claude", Programs = ["claude.exe"], ServerId = germany.IndexId, ServerName = germany.Remarks };
        config.RoutingBasicItem.V2pnPins = [pin];
        config.V2pnAlwaysOnItem = new() { Enabled = mode };
        var route = (await V2pnOwnRoutes.AllAsync(config, null, _ => "DE")).Single();
        await (route is { Name: "Claude", StandIn: false } && route.ServerId == germany.IndexId).Should().BeTrue();
        V2pnOwnRoutes.Keep(config.V2pnAlwaysOnItem, route, other.IndexId);

        var context = (await CoreConfigContextBuilder.Build(config, selected)).Context;

        var used = mode ? other : germany;
        var rule = JsonUtils.Deserialize<List<RulesItem>>(context.RoutingItem!.RuleSet)![0];
        await rule.OutboundTag.Should().BeEqualTo(V2pnPins.TagPrefix + used.IndexId);
        await context.AllProxiesMap[$"remark:{rule.OutboundTag}"].IndexId.Should().BeEqualTo(used.IndexId);
        var users = V2pnOwnRoutes.Users(context);
        await (users == null).Should().BeEqualTo(!mode);
        if (mode)
        {
            await users!.ContainsKey(V2pnOwnRoutes.Tag((await V2pnOwnRoutes.AllAsync(config, null, _ => "DE")).Single())).Should().BeTrue();
        }
    }

    private static string NewId(string prefix)
    {
        return $"{prefix}-{Guid.NewGuid():N}";
    }

    private static bool ContainsCycleDependencyMessage(string message)
    {
        return message.Contains("cycle dependency", StringComparison.OrdinalIgnoreCase)
               || message.Contains("循环依赖", StringComparison.Ordinal)
               || message.Contains("循環依賴", StringComparison.Ordinal)
               || message.Contains("циклическую зависимость", StringComparison.OrdinalIgnoreCase);
    }

    private static async Task UpsertProfilesAsync(params ProfileItem[] profiles)
    {
        TestDatabase.Initialize();
        foreach (var profile in profiles)
        {
            await SQLiteHelper.Instance.ReplaceAsync(profile);
        }
    }
}
