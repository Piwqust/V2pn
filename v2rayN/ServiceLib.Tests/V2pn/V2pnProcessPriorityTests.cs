namespace ServiceLib.Tests.V2pn;

/// <summary>V2pn started by the sign-in task ran below normal; it now raises itself to normal and leaves higher classes alone.</summary>
public class V2pnProcessPriorityTests
{
    [Test]
    public async Task BelowNormalAndIdle_AreRaisedToNormal()
    {
        await V2pnProcessPriority.RaiseTo(ProcessPriorityClass.BelowNormal).Should().BeEqualTo(ProcessPriorityClass.Normal);
        await V2pnProcessPriority.RaiseTo(ProcessPriorityClass.Idle).Should().BeEqualTo(ProcessPriorityClass.Normal);
    }

    [Test]
    public async Task NormalAndHigher_AreLeftAlone()
    {
        await V2pnProcessPriority.RaiseTo(ProcessPriorityClass.Normal).Should().BeNull();
        await V2pnProcessPriority.RaiseTo(ProcessPriorityClass.AboveNormal).Should().BeNull();
        await V2pnProcessPriority.RaiseTo(ProcessPriorityClass.High).Should().BeNull();
        await V2pnProcessPriority.RaiseTo(ProcessPriorityClass.RealTime).Should().BeNull();
    }

    [Test]
    public async Task TheTaskTemplate_NamesTheNormalClass()
    {
        // Without <Priority> Task Scheduler uses 7 (below normal) and the cores V2pn starts inherit it.
        var template = EmbedUtils.GetEmbedText(Global.TaskXmlTemplateFileName);
        await template.Should().Contain("<Priority>4</Priority>");
    }
}
