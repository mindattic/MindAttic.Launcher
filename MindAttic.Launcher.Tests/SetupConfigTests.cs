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
        Assert.That(SetupConfig.Load(file, Workspace, NoEnvironment), Is.EqualTo(new SetupConfig("someone", "active", @"E:\Work")));
    }

    [Test]
    public void Load_without_a_file_is_the_defaults() =>
        Assert.That(SetupConfig.Load(file, Workspace, NoEnvironment), Is.EqualTo(new SetupConfig("mindattic", "wip", Workspace)));

    [Test]
    public void Load_fills_missing_or_blank_fields_with_the_defaults()
    {
        File.WriteAllText(file, """{ "Topic": "  " , "Workspace": "E:\\Work" }""");
        Assert.That(SetupConfig.Load(file, Workspace, NoEnvironment), Is.EqualTo(new SetupConfig("mindattic", "wip", @"E:\Work")));
    }

    [Test]
    public void Load_treats_a_malformed_file_as_the_defaults()
    {
        File.WriteAllText(file, "{ not json");
        Assert.That(SetupConfig.Load(file, Workspace, NoEnvironment), Is.EqualTo(new SetupConfig("mindattic", "wip", Workspace)));
    }

    [Test]
    public void Load_reads_the_temp_folder_and_keeps_a_drive_root_slash()
    {
        File.WriteAllText(file, """{ "TempFolder": "T:\\" }""");
        var setup = SetupConfig.Load(file, Workspace, NoEnvironment);
        Assert.That(setup.TempFolder, Is.EqualTo(@"T:\"));
        Assert.That(setup.AppsRoot, Is.EqualTo(@"T:\MindAttic\Apps"));
    }

    [Test]
    public void Load_without_a_temp_folder_is_R()
    {
        var setup = SetupConfig.Load(file, Workspace, NoEnvironment);
        Assert.That(setup.TempFolder, Is.EqualTo(@"R:\"));
        Assert.That(setup.AppsRoot, Is.EqualTo(@"R:\MindAttic\Apps"));
    }

    [Test]
    public void Environment_variables_win_over_the_file()
    {
        File.WriteAllText(file, """{ "Workspace": "E:\\Work", "TempFolder": "T:\\" }""");
        var env = new Dictionary<string, string?>
        {
            [SetupConfig.WorkspaceVariable] = @"C:\Projects\MindAttic\",
            [SetupConfig.TempVariable] = @"S:\Scratch\"
        };
        var setup = SetupConfig.Load(file, Workspace, name => env.GetValueOrDefault(name));
        Assert.That(setup.Workspace, Is.EqualTo(@"C:\Projects\MindAttic"));
        Assert.That(setup.TempFolder, Is.EqualTo(@"S:\Scratch"));
    }

    [Test]
    public void Blank_environment_variables_fall_through_to_the_file()
    {
        File.WriteAllText(file, """{ "Workspace": "E:\\Work", "TempFolder": "T:\\Temp" }""");
        var setup = SetupConfig.Load(file, Workspace, _ => "  ");
        Assert.That(setup.Workspace, Is.EqualTo(@"E:\Work"));
        Assert.That(setup.TempFolder, Is.EqualTo(@"T:\Temp"));
    }

    [Test]
    public void Release_folder_defaults_to_temp_apps()
    {
        File.WriteAllText(file, """{ "TempFolder": "T:\\" }""");
        var setup = SetupConfig.Load(file, Workspace, NoEnvironment);
        Assert.That(setup.ReleaseFolder, Is.EqualTo(@"T:\Apps"));
        Assert.That(setup.ReleaseAppFolder("MindAttic.Launcher"), Is.EqualTo(@"T:\Apps\MindAttic.Launcher"));
    }

    [Test]
    public void Release_folder_without_a_file_is_R_Apps() =>
        Assert.That(SetupConfig.Load(file, Workspace, NoEnvironment).ReleaseFolder, Is.EqualTo(@"R:\Apps"));

    [Test]
    public void Release_folder_reads_the_file()
    {
        File.WriteAllText(file, """{ "TempFolder": "T:\\", "ReleaseFolder": "F:\\Builds\\" }""");
        Assert.That(SetupConfig.Load(file, Workspace, NoEnvironment).ReleaseFolder, Is.EqualTo(@"F:\Builds"));
    }

    [Test]
    public void Release_environment_variable_wins_over_the_file()
    {
        File.WriteAllText(file, """{ "ReleaseFolder": "F:\\Builds" }""");
        var setup = SetupConfig.Load(file, Workspace, name => name == SetupConfig.ReleaseVariable ? @"G:\" : null);
        Assert.That(setup.ReleaseFolder, Is.EqualTo(@"G:\"));
    }

    [Test]
    public void ReleaseAppFolder_requires_a_repo() =>
        Assert.Throws<ArgumentException>(() => SetupConfig.Load(file, Workspace, NoEnvironment).ReleaseAppFolder(" "));

    [TestCase(@"R:", @"R:\")]
    [TestCase(@" R:\ ", @"R:\")]
    [TestCase(@"D:\Projects\MindAttic\", @"D:\Projects\MindAttic")]
    [TestCase(@"D:/Projects/MindAttic/", @"D:/Projects/MindAttic")]
    public void NormalizeFolder_drops_the_trailing_separator_except_on_a_drive_root(string input, string expected) =>
        Assert.That(SetupConfig.NormalizeFolder(input), Is.EqualTo(expected));

    private static string? NoEnvironment(string name) => null;
}
