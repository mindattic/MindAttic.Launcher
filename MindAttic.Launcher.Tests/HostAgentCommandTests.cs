using MindAttic.Launcher.Commands;
using MindAttic.Launcher.Interop;
using MindAttic.Launcher.Models;
using MindAttic.Launcher.Services;
using MindAttic.Vault.Settings;
using NUnit.Framework;

namespace MindAttic.Launcher.Tests;

[TestFixture]
public sealed class HostAgentCommandTests
{
    private string tempRoot = "";

    [SetUp]
    public void SetUp()
    {
        tempRoot = Path.Combine(Path.GetTempPath(), "MindAttic.Launcher.Tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempRoot);
    }

    [TearDown]
    public void TearDown()
    {
        try { Directory.Delete(tempRoot, true); } catch (IOException) { }
    }

    private AgentProviderRegistry Registry(params AgentProvider[] providers)
    {
        var store = new SettingsStore(new JsonSettingsStore<AppSettings>(Path.Combine(tempRoot, "settings")));
        var s = new AppSettings();
        foreach (var p in providers) s.AgentProviders.Add(p);
        store.Save(s);
        return new AgentProviderRegistry(store);
    }

    private static Project Proj(string path) => new() { Name = "Demo", Path = path };

    [Test]
    public void Path_wins_over_name()
    {
        var r = HostAgentCommand.ResolveRoot(@"C:\x", "Demo", _ => Proj(@"C:\other"));
        Assert.Multiple(() =>
        {
            Assert.That(r.Error, Is.Null);
            Assert.That(r.WorkingDir, Is.EqualTo(@"C:\x"));
            Assert.That(r.Project, Is.Null);
        });
    }

    [Test]
    public void Known_name_roots_at_the_project()
    {
        var r = HostAgentCommand.ResolveRoot(null, "Demo", _ => Proj(@"C:\other"));
        Assert.Multiple(() =>
        {
            Assert.That(r.WorkingDir, Is.EqualTo(@"C:\other"));
            Assert.That(r.Project, Is.Not.Null);
        });
    }

    [Test]
    public void Unknown_name_returns_1()
    {
        var r = HostAgentCommand.ResolveRoot(null, "Nope", _ => null);
        Assert.Multiple(() =>
        {
            Assert.That(r.ExitCode, Is.EqualTo(1));
            Assert.That(r.Error, Does.Contain("Nope"));
        });
    }

    [Test]
    public void Neither_name_nor_path_returns_64()
    {
        Assert.That(HostAgentCommand.ResolveRoot(" ", "", _ => null).ExitCode, Is.EqualTo(64));
    }

    [Test]
    public void Unknown_provider_returns_4_instead_of_falling_back()
    {
        var reg = Registry(new AgentProvider { Key = "Claude", Name = "C", RunCommand = "claude" });
        var r = HostAgentCommand.ResolveProvider("Bogus", reg);
        Assert.Multiple(() =>
        {
            Assert.That(r.ExitCode, Is.EqualTo(4));
            Assert.That(r.Provider, Is.Null);
        });
    }

    [Test]
    public void No_provider_resolves_to_the_first_listed_and_a_known_key_to_itself()
    {
        var reg = Registry(
            new AgentProvider { Key = "Claude", Name = "C", RunCommand = "claude" },
            new AgentProvider { Key = "Codex", Name = "X", RunCommand = "codex" });
        Assert.Multiple(() =>
        {
            Assert.That(HostAgentCommand.ResolveProvider(null, reg).Provider!.Key, Is.EqualTo("Claude"));
            Assert.That(HostAgentCommand.ResolveProvider("codex", reg).Provider!.Key, Is.EqualTo("Codex"));
        });
    }

    [Test]
    public void Blank_RunCommand_returns_2()
    {
        var r = HostAgentCommand.ResolveCommand(new AgentProvider { Key = "X", Name = "X", RunCommand = "   " });
        Assert.Multiple(() =>
        {
            Assert.That(r.ExitCode, Is.EqualTo(2));
            Assert.That(r.Parts, Is.Null);
            Assert.That(r.Error, Does.Contain("empty RunCommand"));
        });
    }

    [Test]
    public void Title_falls_back_from_title_to_name_to_the_path_folder()
    {
        var sep = Path.DirectorySeparatorChar;
        Assert.Multiple(() =>
        {
            Assert.That(HostAgentCommand.ResolveTitle("T", "N", "x"), Is.EqualTo("T"));
            Assert.That(HostAgentCommand.ResolveTitle(null, "N", "x"), Is.EqualTo("N"));
            Assert.That(HostAgentCommand.ResolveTitle(" ", "", $"C:{sep}a{sep}Folder"), Is.EqualTo("Folder"));
            Assert.That(HostAgentCommand.ResolveTitle(null, null, $"C:{sep}a{sep}Folder{sep}"), Is.EqualTo("Folder"));
        });
    }

    [Test]
    public void Title_falls_back_to_General_for_the_workspace_root_itself()
    {
        // M.LNCH-T92: a path-rooted, non-project tab (the General Prompt, no --name) at the MindAttic
        // workspace root must not show the root folder's literal name ("MindAttic") as its title —
        // every other non-project path still falls back to its own folder name (see above).
        var root = ExePath.WorkspaceRoot;
        var sep = Path.DirectorySeparatorChar;
        Assert.Multiple(() =>
        {
            Assert.That(HostAgentCommand.ResolveTitle(null, null, root), Is.EqualTo("General"));
            Assert.That(HostAgentCommand.ResolveTitle(null, null, root + sep), Is.EqualTo("General"));
            Assert.That(HostAgentCommand.ResolveTitle(null, null, root.ToUpperInvariant()), Is.EqualTo("General"));
            // An explicit --title or --name still wins, same as any other path.
            Assert.That(HostAgentCommand.ResolveTitle("General [Claude]", null, root), Is.EqualTo("General [Claude]"));
        });
    }

    [Test]
    public void Pane_resumes_the_conversation_on_its_login_as_direct_claude()
    {
        var pane = HostAgentCommand.BuildPane("Demo", tempRoot, "Demo", "Claude", ["dotnet", "--flag"], "abc", "/status",
            @"C:\Users\me\.claude-accounts\a@b.com", "a@b.com", null);
        Assert.Multiple(() =>
        {
            Assert.That(pane["Command"]!.AsArray().Skip(1).Select(n => n!.GetValue<string>()), Is.EqualTo(new[] { "--flag", "--resume", "abc" }));
            Assert.That(pane["Directory"]!.GetValue<string>(), Is.EqualTo(tempRoot));
            Assert.That(pane["ConfigDir"]!.GetValue<string>(), Is.EqualTo(@"C:\Users\me\.claude-accounts\a@b.com"));
            Assert.That(pane["Email"]!.GetValue<string>(), Is.EqualTo("a@b.com"));
            Assert.That(pane["DirectClaude"]!.GetValue<bool>(), Is.True);
            Assert.That(pane.ContainsKey("AgentId"), Is.False);
        });
    }

    [Test]
    public void Pane_without_resume_appends_the_prompt_last_and_a_blank_one_adds_nothing()
    {
        var prompted = HostAgentCommand.BuildPane("Demo", tempRoot, null, "Claude", ["dotnet"], null, "/status", null, null, "agt-1");
        var blank = HostAgentCommand.BuildPane("Demo", tempRoot, null, "Codex", ["dotnet", "-x"], null, "  ", null, null, null);
        Assert.Multiple(() =>
        {
            Assert.That(prompted["Command"]!.AsArray().Skip(1).Select(n => n!.GetValue<string>()), Is.EqualTo(new[] { "/status" }));
            Assert.That(prompted["AgentId"]!.GetValue<string>(), Is.EqualTo("agt-1"));
            Assert.That(blank["Command"]!.AsArray().Skip(1).Select(n => n!.GetValue<string>()), Is.EqualTo(new[] { "-x" }));
            Assert.That(blank["DirectClaude"]!.GetValue<bool>(), Is.False);
        });
    }

    [Test]
    public void Pull_skips_a_non_repo_without_pulling_or_printing()
    {
        var pulled = false;
        var lines = new List<string>();
        HostAgentCommand.PullBeforeLaunch(tempRoot, "T", _ => { pulled = true; return (true, "x"); }, lines.Add, lines.Add);
        Assert.Multiple(() =>
        {
            Assert.That(pulled, Is.False);
            Assert.That(lines, Is.Empty);
        });
    }

    [Test]
    public void Pull_stays_quiet_after_the_banner_on_no_upstream_but_warns_on_real_failure()
    {
        Directory.CreateDirectory(Path.Combine(tempRoot, ".git"));
        var info = new List<string>();
        var warn = new List<string>();
        const string noUpstream = "There is no tracking information for the current branch.";
        Assume.That(GitService.IsNoUpstream(noUpstream), Is.True);

        HostAgentCommand.PullBeforeLaunch(tempRoot, "T", _ => (false, noUpstream), info.Add, warn.Add);
        Assert.Multiple(() =>
        {
            Assert.That(info, Is.EqualTo(new[] { "Pulling the latest T..." }));
            Assert.That(warn, Is.Empty);
        });

        HostAgentCommand.PullBeforeLaunch(tempRoot, "T", _ => (false, "boom\nline2"), info.Add, warn.Add);
        Assert.That(warn, Has.Count.EqualTo(3));
    }
}
