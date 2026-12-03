using MindAttic.Launcher.Services;
using NUnit.Framework;

namespace MindAttic.Launcher.Tests;

[TestFixture]
public sealed class SetupConfigTests
{
    private const string Workspace = @"D:\Projects\MindAttic";
    private string dir = "";
    private string file = "";

    [SetUp]
    public void SetUp()
    {
        dir = Path.Combine(Path.GetTempPath(), "MindAtticSetupConfigTests", TestContext.CurrentContext.Test.ID);
        Directory.CreateDirectory(dir);
        file = Path.Combine(dir, "setup.json");
    }

    [TearDown]
    public void TearDown()
    {
        try { if (Directory.Exists(dir)) Directory.Delete(dir, recursive: true); }
        catch { /* best-effort cleanup */ }
    }

    [Test]
    public void Load_reads_owner_topic_and_workspace()
    {
        File.WriteAllText(file, """{ "gitHubOwner": "someone", "Topic": "active", "Workspace": "E:\\Work\\" }""");
        Assert.That(SetupConfig.Load(file, Workspace), Is.EqualTo(new SetupConfig("someone", "active", @"E:\Work")));
    }

    [Test]
    public void Load_without_a_file_is_the_defaults() =>
        Assert.That(SetupConfig.Load(file, Workspace), Is.EqualTo(new SetupConfig("mindattic", "wip", Workspace)));

    [Test]
    public void Load_fills_missing_or_blank_fields_with_the_defaults()
    {
        File.WriteAllText(file, """{ "Topic": "  " , "Workspace": "E:\\Work" }""");
        Assert.That(SetupConfig.Load(file, Workspace), Is.EqualTo(new SetupConfig("mindattic", "wip", @"E:\Work")));
    }

    [Test]
    public void Load_treats_a_malformed_file_as_the_defaults()
    {
        File.WriteAllText(file, "{ not json");
        Assert.That(SetupConfig.Load(file, Workspace), Is.EqualTo(new SetupConfig("mindattic", "wip", Workspace)));
    }
}
