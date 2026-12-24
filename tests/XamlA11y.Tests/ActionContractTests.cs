using System.Text.RegularExpressions;

namespace XamlA11y.Tests;

/// <summary>
/// action.yml 的契約（照三件套）：inputs 的集合、每個 input 都寫在兩份 README 裡、第三方 action 釘 SHA、最後一步才擋，
/// 以及「四支可以放在同一個 job」：檔名、工具資料夾、artifact 名稱都有自己的名字。
/// </summary>
public class ActionContractTests
{
    private static readonly string[] Inputs =
    [
        "root", "working-directory", "version", "config", "baseline", "fail-on", "min-coverage", "comment", "upload-report", "sarif", "artifact-name",
    ];

    /// <summary>三件套都有的輸入：合併的 Action 要能直接分派。XamlContrast 沒有 config（它找 root 旁的檔案）。</summary>
    private static readonly string[] Shared =
    [
        "root", "working-directory", "version", "baseline", "fail-on", "min-coverage", "comment", "upload-report", "sarif", "artifact-name",
    ];

    internal static string RepoRoot()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
            if (File.Exists(Path.Combine(dir.FullName, "XamlA11y.slnx"))) return dir.FullName;
        throw new InvalidOperationException("repository root not found");
    }

    private static string Read(string relative) => File.ReadAllText(Path.Combine(RepoRoot(), relative)).Replace("\r\n", "\n");

    private static List<string> Declared(string yaml)
    {
        var block = yaml[yaml.IndexOf("inputs:", StringComparison.Ordinal)..yaml.IndexOf("\nruns:", StringComparison.Ordinal)];
        return [.. Regex.Matches(block, @"^  ([a-z][a-z-]*):\s*$", RegexOptions.Multiline).Select(m => m.Groups[1].Value)];
    }

    [Fact]
    public void The_inputs_are_the_documented_ones() => Assert.Equal(Inputs, Declared(Read("action.yml")));

    /// <summary>
    /// README 講四支的 Action 輸入時要講實話：共有的是哪幾個（就是 <see cref="Shared"/>），而且不是同一組。
    /// ⚠ 0.6.0 寫「same action inputs」／「Action 輸入都一樣」，可是 XamlContrast 沒有 config、多了 strict-palette 與 share-stats。
    /// </summary>
    [Theory]
    [InlineData("README.md", "same action inputs", "XamlContrast has no `config` input")]
    [InlineData("README.zh-Hant.md", "Action 輸入都一樣", "XamlContrast 沒有 `config`")]
    public void The_readme_says_which_action_inputs_the_four_share(string readme, string old, string truth)
    {
        var text = Read(readme);
        Assert.DoesNotContain(old, text, StringComparison.Ordinal);
        var at = text.IndexOf(truth, StringComparison.Ordinal);
        Assert.True(at > 0, $"{readme} does not say how the inputs differ");
        var paragraph = text[text.LastIndexOf("\n\n", at, StringComparison.Ordinal)..text.IndexOf("\n\n", at, StringComparison.Ordinal)];
        Assert.All(Shared, i => Assert.Contains($"`{i}`", paragraph, StringComparison.Ordinal));
    }

    [Fact]
    public void The_inputs_the_family_shares_are_all_there() => Assert.Empty(Shared.Except(Declared(Read("action.yml"))));

    [Theory]
    [InlineData("README.md")]
    [InlineData("README.zh-Hant.md")]
    public void Every_input_is_documented(string readme) => Assert.All(Inputs, i => Assert.Contains($"`{i}`", Read(readme)));

    [Theory]
    [InlineData("action.yml")]
    [InlineData(".github/workflows/ci.yml")]
    [InlineData(".github/workflows/release.yml")]
    public void Third_party_actions_are_pinned_to_commit_shas(string file)
    {
        var uses = Regex.Matches(Read(file), @"^\s+(?:- )?uses:\s*(\S+)", RegexOptions.Multiline).Select(m => m.Groups[1].Value)
            .Where(u => u != "./" && !u.StartsWith("HSU-YU-MING/", StringComparison.Ordinal)).ToList();
        Assert.NotEmpty(uses);
        Assert.All(uses, u => Assert.Matches("^[^@]+@[0-9a-f]{40}$", u));
    }

    [Fact]
    public void The_shape_matches_the_family()
    {
        var yaml = Read("action.yml");
        Assert.Contains("- name: Validate inputs", yaml);
        Assert.Contains("::stop-commands::", yaml);
        Assert.Contains("args+=(-- \"$XA_ROOT\")", yaml);
        Assert.Contains("xamla11y audit \"${args[@]}\"", yaml);
        Assert.Contains("sed '$d'", yaml);                                     // PR 留言截在整行上
        Assert.EndsWith("run: exit \"$XA_EXIT\"", yaml.TrimEnd());
        foreach (Match block in Regex.Matches(yaml, @"run: \|((?:\n(?: {8}|\s*$).*)+)", RegexOptions.Multiline))
            Assert.DoesNotContain("${{ inputs.", block.Groups[1].Value);       // inputs 只經由 env 進 shell
    }

    [Fact]
    public void Nothing_collides_with_the_other_three_in_one_job()
    {
        var yaml = Read("action.yml");
        foreach (var other in (string[])["xamlcontrast", "xamlkeys", "xamlfit"])
            Assert.DoesNotMatch($@"RUNNER_TEMP/{other}|default: '{other}|{other}-tool", yaml);
        Assert.Contains("$RUNNER_TEMP/xamla11y-tool", yaml);
        Assert.Contains("default: 'xamla11y-report'", yaml);
    }

    /// <summary>
    /// 三件套的 repo 在旁邊時（維護者的機器）：真的比它們的 inputs，抓漂移。
    /// ⚠ 不在旁邊（CI 只 checkout 這一個 repo）就是**略過、說為什麼**，不是默默 return 算通過 ——
    ///   以前 CI 上這三條每次都是綠的，看起來像比過了，其實一次都沒比。
    /// </summary>
    [SisterRepoFact("XamlContrast")]
    public void XamlContrast_still_has_the_shared_inputs() => SisterHasTheSharedInputs("XamlContrast");

    [SisterRepoFact("XamlKeys")]
    public void XamlKeys_still_has_the_shared_inputs() => SisterHasTheSharedInputs("XamlKeys");

    [SisterRepoFact("XamlFit")]
    public void XamlFit_still_has_the_shared_inputs() => SisterHasTheSharedInputs("XamlFit");

    internal static string SisterAction(string repo) => Path.Combine(RepoRoot(), "..", repo, "action.yml");

    private static void SisterHasTheSharedInputs(string repo) =>
        Assert.Empty(Shared.Except(Declared(File.ReadAllText(SisterAction(repo)).Replace("\r\n", "\n"))));

    /// <summary>
    /// 工具在 $RUNNER_TEMP 底下的空資料夾裡裝，不在 workspace 裡：dotnet tool install 讀目前資料夾往上每一層的 nuget.config，
    /// 而 workspace 是被稽核的 repo，PR 帶進來的 nuget.config 可以換掉套件來源。⚠ 0.6.0 在 workspace 裡裝。
    /// CI 那邊反過來守：本機來源寫進使用者層級的設定，workspace 放一份 &lt;clear/&gt; 加不存在的來源。
    /// </summary>
    [Fact]
    public void The_tool_is_installed_outside_the_workspace()
    {
        var yaml = Read("action.yml");
        var install = yaml[yaml.IndexOf("- name: Install XamlA11y", StringComparison.Ordinal)..yaml.IndexOf("- name: Run audit", StringComparison.Ordinal)];
        var cd = install.IndexOf("cd -- \"$cwd\"", StringComparison.Ordinal);
        Assert.True(cd > 0, "the install step does not change into its own folder");
        Assert.Contains("cwd=\"$RUNNER_TEMP/", install, StringComparison.Ordinal);
        Assert.True(cd < install.IndexOf("dotnet tool install --tool-path", StringComparison.Ordinal), "dotnet tool install runs before the cd");
        Assert.DoesNotContain("working-directory:", install, StringComparison.Ordinal);

        var ci = Read(".github/workflows/ci.yml");
        Assert.Contains("dotnet nuget add source \"$feed\" --name ci --configfile \"$cfgArg\"", ci, StringComparison.Ordinal);
        Assert.Contains("<clear /><add key=\"nowhere\" value=\"https://nowhere.invalid/v3/index.json\" />", ci, StringComparison.Ordinal);
        Assert.DoesNotContain("value=\"ci-feed\"", ci, StringComparison.Ordinal);
    }

    [Fact]
    public void The_csproj_version_is_not_a_real_version()
    {
        Assert.Contains("<Version>0.0.0-dev</Version>", Read("src/XamlA11y.Cli/XamlA11y.Cli.csproj"));
        var release = Read(".github/workflows/release.yml");
        Assert.Equal(2, Regex.Matches(release, Regex.Escape("-p:Version=\"$XA_VERSION\"")).Count);   // build 與 pack
        Assert.Equal(3, Regex.Matches(release, Regex.Escape("XA_VERSION: ${{ steps.version.outputs.version }}")).Count);
    }

    /// <summary>
    /// 工作流程的 `run:` 裡不能有 `${{ }}`：那是在 shell 看到腳本之前做的文字代換，tag 名、input 這種外面來的值就成了指令。
    /// 一律經由 `env:` 進 shell。⚠ 0.6.0 的 release.yml 把 tag 來的版本號直接寫在三個 `run:` 裡。
    /// </summary>
    [Theory]
    [InlineData(".github/workflows/release.yml")]
    [InlineData(".github/workflows/ci.yml")]
    [InlineData("action.yml")]
    public void No_expression_is_spliced_into_a_shell_script(string file)
    {
        var lines = Read(file).Split('\n');
        var inBlock = -1;
        for (var i = 0; i < lines.Length; i++)
        {
            var line = lines[i];
            var indent = line.Length - line.TrimStart().Length;
            if (inBlock >= 0 && (line.Trim().Length == 0 || indent > inBlock))
            {
                Assert.False(line.Contains("${{", StringComparison.Ordinal), $"{file}:{i + 1}: ${{ }} inside a run: block");
                continue;
            }
            inBlock = -1;
            if (Regex.Match(line, @"^(\s*)(?:- )?run:\s*(.*)$") is { Success: true } run)
            {
                if (run.Groups[2].Value is "|" or ">") inBlock = run.Groups[1].Length;
                else Assert.False(run.Groups[2].Value.Contains("${{", StringComparison.Ordinal), $"{file}:{i + 1}: ${{ }} in a run: line");
            }
        }
    }
}

/// <summary>旁邊沒有那個姊妹 repo（CI）就略過並寫明原因，不讓一條沒比的測試算成通過。</summary>
internal sealed class SisterRepoFactAttribute : FactAttribute
{
    public SisterRepoFactAttribute(string repo)
    {
        if (!File.Exists(ActionContractTests.SisterAction(repo)))
            Skip = $"{repo} is not checked out next to this repository (only on a maintainer's machine); its action.yml was not compared";
    }
}
