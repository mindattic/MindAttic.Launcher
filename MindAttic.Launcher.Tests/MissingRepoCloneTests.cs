using MindAttic.Launcher.Models;
using MindAttic.Launcher.Services;
using NUnit.Framework;

namespace MindAttic.Launcher.Tests;

[TestFixture]
public sealed class MissingRepoCloneTests
{
    private string workspace = "";
    private readonly List<(string Script, IReadOnlyList<string> Args, TimeSpan Timeout)> runs = [];

    [SetUp]
    public void SetUp()
    {
        workspace = Path.Combine(Path.GetTempPath(), "MindAtticMissingRepoCloneTests", TestContext.CurrentContext.Test.ID);
        Directory.CreateDirectory(workspace);
        runs.Clear();
    }

    [TearDown]
    public void TearDown()
    {
        try { if (Directory.Exists(workspace)) Directory.Delete(workspace, recursive: true); }
        catch { /* best-effort cleanup */ }
    }

    /// <summary>Fake clone-repo.ps1: records the call and, when <paramref name="exit"/> is 0, makes the repo folder.</summary>
    private MissingRepoClone Subject(int? exit = 0, bool makeFolder = true, string owner = "mindattic", int minutes = 30) =>
        new(new SetupConfig(owner, "wip", workspace), minutes, (script, args, onLine, timeout) =>
        {
            runs.Add((script, args, timeout));
            onLine("Cloning...");
            if (exit == 0 && makeFolder)
            {
                var repo = args[1][(args[1].IndexOf('/') + 1)..];
                Directory.CreateDirectory(Path.Combine(args[3], repo, ".git"));
            }
            return exit;
        });

    private void MakeScript(string folder = AgentStandard.AgencyDirName)
    {
        var dir = Path.Combine(workspace, folder);
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "clone-repo.ps1"), "# fake");
    }

    private Project Registered(string name) => new()
    {
        Name = name, RepoUrl = $"https://github.com/mindattic/{name}.git", Path = Path.Combine(workspace, name)
    };

    [Test]
    public void NotCloned_offers_tagged_repos_with_no_folder_and_no_roster_entry()
    {
        Directory.CreateDirectory(Path.Combine(workspace, "OnDisk", ".git"));
        var settings = new AppSettings { Projects = [Registered("InRoster")] };
        var tagged = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            { "mindattic/Missing", "mindattic/OnDisk", "mindattic/InRoster", "someoneelse/Missing2" };

        var missing = Subject().NotCloned(settings, tagged);

        Assert.That(missing.Select(p => p.Name), Is.EqualTo(new[] { "Missing" }));
        Assert.That(missing[0].Path, Is.EqualTo(Path.Combine(workspace, "Missing")));
        Assert.That(missing[0].RepoUrl, Is.EqualTo("https://github.com/mindattic/Missing"));
        Assert.That(missing[0].Description, Is.EqualTo(MissingRepoClone.NotClonedNote));
    }

    [Test]
    public void NotCloned_knows_none_without_a_tagged_set() =>
        Assert.That(Subject().NotCloned(new AppSettings(), null), Is.Empty);

    [Test]
    public void NotCloned_counts_an_empty_folder_as_not_on_this_machine()
    {
        Directory.CreateDirectory(Path.Combine(workspace, "Empty"));
        var tagged = new HashSet<string> { "mindattic/Empty" };
        Assert.That(Subject().NotCloned(new AppSettings(), tagged).Select(p => p.Name), Is.EqualTo(new[] { "Empty" }));
    }

    [Test]
    public void CloneArguments_go_through_clone_repo_with_the_setup_topic_and_no_launcher_restart()
    {
        var args = Subject().CloneArguments(Registered("MindAttic.Foo"));
        Assert.That(args, Is.EqualTo(new[]
        {
            "-Repo", "mindattic/MindAttic.Foo", "-WorkspaceRoot", workspace, "-Topic", "wip", "-NoRestartLauncher"
        }));
    }

    [Test]
    public void Clone_runs_the_workspace_clone_repo_script_with_the_settings_timeout()
    {
        MakeScript();
        var subject = Subject(minutes: 7);

        var error = subject.Clone(Registered("Foo"), _ => { });

        Assert.That(error, Is.Null);
        Assert.That(runs, Has.Count.EqualTo(1));
        Assert.That(runs[0].Script, Is.EqualTo(Path.Combine(workspace, "MindAttic.Agency", "clone-repo.ps1")));
        Assert.That(runs[0].Timeout, Is.EqualTo(TimeSpan.FromMinutes(7)));
    }

    [Test]
    public void Clone_falls_back_to_the_workspace_copy_when_Agency_lacks_the_script()
    {
        Directory.CreateDirectory(Path.Combine(workspace, AgentStandard.AgencyDirName));
        MakeScript(AgentStandard.CopyDirName);

        Assert.That(Subject().Clone(Registered("Foo"), _ => { }), Is.Null);
        Assert.That(runs.Single().Script, Is.EqualTo(Path.Combine(workspace, "mindattic-agent-standard", "clone-repo.ps1")));
    }

    [Test]
    public void ScriptPath_prefers_Agency_when_both_have_the_script()
    {
        MakeScript(AgentStandard.CopyDirName);
        MakeScript();

        Assert.That(Subject().ScriptPath, Is.EqualTo(Path.Combine(workspace, "MindAttic.Agency", "clone-repo.ps1")));
    }

    [Test]
    public void Clone_streams_the_script_output()
    {
        MakeScript();
        var lines = new List<string>();
        Subject().Clone(Registered("Foo"), lines.Add);
        Assert.That(lines, Is.EqualTo(new[] { "Cloning..." }));
    }

    [Test]
    public void Clone_reports_a_missing_script_without_running_anything()
    {
        Assert.That(Subject().Clone(Registered("Foo"), _ => { }), Does.Contain("clone-repo.ps1 not found"));
        Assert.That(runs, Is.Empty);
    }

    [TestCase(1, "exit 1")]
    [TestCase(null, "stopped")]
    public void Clone_reports_a_failed_or_timed_out_script(int? exit, string expected)
    {
        MakeScript();
        Assert.That(Subject(exit).Clone(Registered("Foo"), _ => { }), Does.Contain(expected));
    }

    [Test]
    public void Clone_reports_a_script_that_succeeded_but_left_nothing()
    {
        MakeScript();
        Assert.That(Subject(makeFolder: false).Clone(Registered("Foo"), _ => { }), Does.Contain("still empty"));
    }

    [Test]
    public void FindForPath_prefers_the_registered_project_and_skips_the_GitHub_fetch()
    {
        var registered = Registered("Foo");
        var fetched = false;
        var found = Subject().FindForPath(registered.Path, new AppSettings { Projects = [registered] },
            () => { fetched = true; return null; });
        Assert.That(found, Is.SameAs(registered));
        Assert.That(fetched, Is.False);
    }

    [Test]
    public void FindForPath_finds_a_tagged_repo_not_on_this_machine()
    {
        var found = Subject().FindForPath(Path.Combine(workspace, "Bar"), new AppSettings(),
            () => new HashSet<string> { "mindattic/Bar" });
        Assert.That(found?.Name, Is.EqualTo("Bar"));
    }

    [Test]
    public void FindForPath_leaves_a_path_that_is_already_there_or_not_on_the_roster()
    {
        Directory.CreateDirectory(Path.Combine(workspace, "Here", ".git"));
        var subject = Subject();
        Assert.That(subject.FindForPath(Path.Combine(workspace, "Here"), new AppSettings(), () => new HashSet<string> { "mindattic/Here" }), Is.Null);
        Assert.That(subject.FindForPath(Path.Combine(workspace, "Nope"), new AppSettings(), () => new HashSet<string>()), Is.Null);
    }

    [Test]
    public void CanClone_needs_a_GitHub_remote()
    {
        var project = Registered("Foo");
        Assert.That(MissingRepoClone.CanClone(project), Is.True);
        project.RepoUrl = null;
        Assert.That(MissingRepoClone.CanClone(project), Is.False);
    }
}
