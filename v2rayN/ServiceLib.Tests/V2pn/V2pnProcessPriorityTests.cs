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
    public async Task DiskAndMemoryBelowNormal_AreRaisedToNormal()
    {
        // As the sign-in task with priority 7 leaves them: disk 1 (low), memory 2.
        await V2pnProcessPriority.RaiseDiskTo(0).Should().BeEqualTo(2);
        await V2pnProcessPriority.RaiseDiskTo(1).Should().BeEqualTo(2);
        await V2pnProcessPriority.RaiseMemoryTo(1).Should().BeEqualTo(5);
        await V2pnProcessPriority.RaiseMemoryTo(2).Should().BeEqualTo(5);
        await V2pnProcessPriority.RaiseMemoryTo(4).Should().BeEqualTo(5);
    }

    [Test]
    public async Task DiskAndMemoryAtNormalOrAbove_AreLeftAlone()
    {
        await V2pnProcessPriority.RaiseDiskTo(2).Should().BeNull();
        await V2pnProcessPriority.RaiseDiskTo(3).Should().BeNull();
        await V2pnProcessPriority.RaiseDiskTo(-1).Should().BeNull();
        await V2pnProcessPriority.RaiseMemoryTo(5).Should().BeNull();
        await V2pnProcessPriority.RaiseMemoryTo(0).Should().BeNull();
    }

    [Test]
    public async Task ATaskWithoutThePriority_IsWrittenAgain()
    {
        const string arg = "<Arguments>--autostart</Arguments>";
        await V2pnAutostart.TaskIsCurrent(Global.AutoRunName, $"<Task>{arg}<Settings><Priority>4</Priority></Settings></Task>").Should().BeTrue();
        // Written before 1.7.1: no <Priority>, so Task Scheduler takes 7.
        await V2pnAutostart.TaskIsCurrent(Global.AutoRunName, $"<Task>{arg}<Settings></Settings></Task>").Should().BeFalse();
        await V2pnAutostart.TaskIsCurrent(Global.AutoRunName, $"<Task>{arg}<Settings><Priority>7</Priority></Settings></Task>").Should().BeFalse();
        await V2pnAutostart.TaskIsCurrent(Global.AutoRunName, "<Task><Settings><Priority>4</Priority></Settings></Task>").Should().BeFalse();
        await V2pnAutostart.TaskIsCurrent("V2pnAutoRun_0123", $"<Task>{arg}<Priority>4</Priority></Task>").Should().BeFalse();
        await V2pnAutostart.TaskIsCurrent(null, string.Empty).Should().BeFalse();
    }

    [Test]
    public async Task ThePriorityChecked_IsTheTemplates()
    {
        const string arg = "<Arguments>--autostart</Arguments>";
        // A template with another priority makes a task with that one current, and the old one stale.
        await V2pnAutostart.TaskIsCurrent(Global.AutoRunName, $"{arg}<Priority>5</Priority>", "<Priority>5</Priority>").Should().BeTrue();
        await V2pnAutostart.TaskIsCurrent(Global.AutoRunName, $"{arg}<Priority>4</Priority>", "<Priority>5</Priority>").Should().BeFalse();
        // A template that names none asks nothing of the task's priority.
        await V2pnAutostart.TaskIsCurrent(Global.AutoRunName, arg, null).Should().BeTrue();
    }

    [Test]
    public async Task TheTaskTemplate_NamesTheNormalClass()
    {
        // Without <Priority> Task Scheduler uses 7 (below normal) and the cores V2pn starts inherit it.
        var template = EmbedUtils.GetEmbedText(Global.TaskXmlTemplateFileName);
        await template.Should().Contain("<Priority>4</Priority>");
    }
}
