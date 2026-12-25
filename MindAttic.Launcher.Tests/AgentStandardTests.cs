using MindAttic.Launcher.Services;
using NUnit.Framework;

namespace MindAttic.Launcher.Tests;

[TestFixture]
public sealed class AgentStandardTests
{
    private string workspace = "";

    [SetUp]
    public void SetUp() => workspace = Path.Combine(Path.GetTempPath(), "MindAttic.Launcher.Tests", Guid.NewGuid().ToString("N"));

    [TearDown]
    public void TearDown()
    {
        if (Directory.Exists(workspace)) Directory.Delete(workspace, true);
    }

    [TestCase(true, true, AgentStandard.AgencyDirName)]
    [TestCase(false, true, AgentStandard.CopyDirName)]
    [TestCase(false, false, AgentStandard.AgencyDirName)]
    public void PathTo_takes_the_workspace_copy_only_when_Agency_lacks_the_file(bool inAgency, bool inCopy, string expected)
    {
        if (inAgency) Write(AgentStandard.AgencyDirName);
        if (inCopy) Write(AgentStandard.CopyDirName);

        Assert.That(AgentStandard.PathTo(workspace, "kickstart.ps1"), Is.EqualTo(Path.Combine(workspace, expected, "kickstart.ps1")));
    }

    private void Write(string folder)
    {
        Directory.CreateDirectory(Path.Combine(workspace, folder));
        File.WriteAllText(Path.Combine(workspace, folder, "kickstart.ps1"), "# fake");
    }
}
