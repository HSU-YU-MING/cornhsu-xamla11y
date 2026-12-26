using System.Diagnostics;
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
    /// working-directory 路上有連結（2026-12-26，照 XamlContrast 2.6.1 的 F205）：PR 可以把那個資料夾（或上面任何一層）換成連結，
    /// 整次稽核就從連結的目標開始，而 CLI 啟動時目前目錄已經是解析過的路徑，看不出來 —— 所以只有 Action 這一格查得到。
    /// 拒絕：step 自己不失敗、exit=2 交給最後的 Enforce gate；註記要在 ::stop-commands:: 之前才會生效。
    /// </summary>
    [FolderLinkFact]
    public void AWorkingDirectoryThroughALinkIsRefusedBeforeTheAuditRuns()
    {
        const string Error = "::error title=XamlA11y::working-directory goes through a symbolic link or junction (app)";
        var linked = RunStep("Run audit", new() { ["working-directory"] = "app/sub" }, prepareTemp: temp =>
        {
            var workspace = Path.GetDirectoryName(temp)!;
            Directory.CreateDirectory(Path.Combine(workspace, "real", "sub"));
            Assert.True(FolderLink.Make(Path.Combine(workspace, "app"), Path.Combine(workspace, "real")), "could not create a folder link");
        });
        Assert.True(linked.Exit == 0, linked.ToString());   // step 自己不失敗：exit=2 交給最後的 Enforce gate
        Assert.Contains(Error, linked.Stdout, StringComparison.Ordinal);
        Assert.DoesNotContain("::stop-commands::", linked.Stdout, StringComparison.Ordinal);   // 稽核根本沒跑
        Assert.Equal("", linked.Calls);
        Assert.Equal("exit=2\n", linked.Output);

        var real = RunStep("Run audit", new() { ["working-directory"] = "app/sub" }, prepareTemp: temp =>
            Directory.CreateDirectory(Path.Combine(Path.GetDirectoryName(temp)!, "app", "sub")));
        Assert.DoesNotContain("::error", real.Stdout, StringComparison.Ordinal);
        Assert.Equal("exit=0\n", real.Output);

        var dot = RunStep("Run audit");   // 預設 "."
        Assert.DoesNotContain("::error", dot.Stdout, StringComparison.Ordinal);
        Assert.Equal("exit=0\n", dot.Output);
    }

    /// <summary>
    /// working-directory 寫成 workspace 底下的絕對路徑（github.workspace 加 /app）也要查；Windows 上前綴不分大小寫。
    /// 照字面比前綴會被 ..、重複斜線繞過，所以逐段走、.. 退一層（XamlContrast 提交後的安全審查抓了兩輪，這裡一開始就照最後那一版）。
    /// </summary>
    [FolderLinkFact]
    public void AnAbsoluteWorkingDirectoryInsideTheWorkspaceIsCheckedToo()
    {
        using var ws = new Folder();
        Directory.CreateDirectory(Path.Combine(ws.Root, "real", "sub"));
        using var link = new FolderLink(Path.Combine(ws.Root, "app"), Path.Combine(ws.Root, "real"));
        Assert.True(link.Made, "could not create a folder link");
        var abs = Path.Combine(ws.Root, "app", "sub");
        var env = new Dictionary<string, string> { ["GITHUB_WORKSPACE"] = ws.Root };
        if (OperatingSystem.IsWindows()) { env["RUNNER_OS"] = "Windows"; abs = abs.ToUpperInvariant(); }

        var linked = RunStep("Run audit", new() { ["working-directory"] = abs }, jobEnv: env);
        Assert.Contains("::error title=XamlA11y::working-directory goes through a symbolic link or junction (app)", linked.Stdout,
            StringComparison.OrdinalIgnoreCase);   // 路徑照輸入的寫法印（Windows 上那一段是大寫）
        Assert.Equal("exit=2\n", linked.Output);

        // 照字面寫得不一樣、走到的是同一個連結：.. 繞回來、重複的斜線、. 那一段
        foreach (var shape in new[] { "real/../app/sub", "real//..//app//sub", "./app/./sub", Path.Combine(ws.Root, "real", "..", "app", "sub") })
        {
            var r = RunStep("Run audit", new() { ["working-directory"] = shape }, jobEnv: env);
            Assert.True(r.Output == "exit=2\n", $"{shape}:\n{r}");
        }

        var real = RunStep("Run audit", new() { ["working-directory"] = Path.Combine(ws.Root, "real", "sub") }, jobEnv: env);
        Assert.DoesNotContain("::error", real.Stdout, StringComparison.Ordinal);
        Assert.Equal("exit=0\n", real.Output);

        using var elsewhere = new Folder();   // 真的在 workspace 外面：不歸這一格管
        var outside = RunStep("Run audit", new() { ["working-directory"] = elsewhere.Root }, jobEnv: env);
        Assert.Equal("exit=0\n", outside.Output);
    }

    /// <summary>
    /// step 寫了 `working-directory:` 的話，runner 在腳本開始之前就切進那個資料夾，上面那道連結檢查變成「先用、後查」
    /// （連結指到網路分享時，Windows runner 在檢查之前就連出去了；XamlContrast 2.6.0 發版後的自動安全審查抓到的）。
    /// 這裡的 harness 不照 `working-directory:` 切資料夾，所以先後在行為上跑不出差別 —— 只能釘住寫法：
    /// Run audit 不准有那一行，資料夾由腳本在檢查之後自己 cd 進去。
    /// </summary>
    [Fact]
    public void TheAuditStepEntersTheWorkingDirectoryOnlyAfterTheLinkCheck()
    {
        Assert.DoesNotMatch(new Regex(@"^      working-directory:", RegexOptions.Multiline), Step("Run audit"));
        var script = RunScript("Run audit");
        var check = script.IndexOf("if [ -L \"$p\" ]", StringComparison.Ordinal);
        var enter = script.IndexOf("cd -- \"$XA_WORKDIR\"", StringComparison.Ordinal);
        Assert.True(check > 0 && enter > check, "the cd into working-directory must come after the link walk");

        string? pwd = null;
        var real = RunStep("Run audit", new() { ["working-directory"] = "app/sub" },
            prepareTemp: temp => Directory.CreateDirectory(Path.Combine(Path.GetDirectoryName(temp)!, "app", "sub")),
            inspectTemp: temp => pwd = File.ReadAllText(Path.Combine(temp, "xa-pwd")).Trim());
        Assert.Equal("exit=0\n", real.Output);
        Assert.EndsWith("/app/sub", pwd, StringComparison.Ordinal);   // 稽核照舊在 working-directory 裡跑

        var missing = RunStep("Run audit", new() { ["working-directory"] = "no/such/folder" });
        Assert.True(missing.Exit == 0, missing.ToString());   // 同連結那一格：step 不失敗，exit=2 交給 Enforce gate
        Assert.Contains("::error title=XamlA11y::working-directory does not exist or cannot be entered", missing.Stdout, StringComparison.Ordinal);
        Assert.DoesNotContain("::stop-commands::", missing.Stdout, StringComparison.Ordinal);
        Assert.Equal("exit=2\n", missing.Output);
    }

    /// <summary>一個 step（`    - name: …`）到下一個 step 之間的內容。</summary>
    private static string Step(string name)
    {
        var m = Regex.Match(Read("action.yml"), $@"^    - name: {Regex.Escape(name)}\n(?<body>(?:(?!    - name: ).*\n)*)", RegexOptions.Multiline);
        Assert.True(m.Success, $"action.yml has no step `{name}`");
        return m.Groups["body"].Value;
    }

    /// <summary>step 的 `run: |` 內容（去掉 8 格縮排）。</summary>
    private static string RunScript(string step)
    {
        var m = Regex.Match(Step(step), @"^      run: \|\n(?<body>(?:(?:        .*)?\n)*)", RegexOptions.Multiline);
        Assert.True(m.Success, $"step `{step}` has no run: | block");
        return string.Join("\n", m.Groups["body"].Value.Split('\n').Select(l => l.Length >= 8 ? l[8..] : l.TrimStart()));
    }

    /// <summary>action.yml 每個 input 的預設值（沒寫是空字串）。</summary>
    private static Dictionary<string, string> InputDefaults()
    {
        var yaml = Read("action.yml");
        var block = yaml[yaml.IndexOf("inputs:", StringComparison.Ordinal)..yaml.IndexOf("\nruns:", StringComparison.Ordinal)];
        var result = new Dictionary<string, string>();
        string? current = null;
        foreach (var line in block.Split('\n'))
        {
            if (Regex.Match(line, @"^  ([a-z][a-z-]*):\s*$") is { Success: true } input) result[current = input.Groups[1].Value] = "";
            else if (current is not null && Regex.Match(line, @"^    default:\s*'(.*)'\s*$") is { Success: true } d) result[current] = d.Groups[1].Value;
        }
        return result;
    }

    /// <summary>bash：Linux/macOS 用 PATH 上的；Windows 用 Git Bash（從 PATH 上的 git.exe 反推，避開 System32 的 WSL 啟動器）。照 XamlContrast。</summary>
    private static string BashPath()
    {
        if (!OperatingSystem.IsWindows()) return "bash";
        foreach (var dir in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
            if (File.Exists(Path.Combine(dir, "git.exe")))
                foreach (var relative in new[] { @"..\bin", "", @"..\..\bin" }) // Git\cmd、Git\bin、Git\mingw64\bin
                    if (Path.GetFullPath(Path.Combine(dir, relative, "bash.exe")) is var bash && File.Exists(bash)) return bash;
        var fallback = Path.Combine(Environment.GetEnvironmentVariable("ProgramW6432") ?? @"C:\Program Files", "Git", "bin", "bash.exe");
        return File.Exists(fallback) ? fallback : throw new InvalidOperationException("Git Bash not found; this test needs it");
    }

    private sealed record StepRun(int Exit, string Stdout, string Stderr, string Output, string Calls)
    {
        public override string ToString() => $"exit {Exit}\n--- stdout\n{Stdout}\n--- stderr\n{Stderr}\n--- calls\n{Calls}";
    }

    /// <summary>
    /// 用 runner 的方式（bash -eo pipefail）跑一個 step 的 run 區塊（照 XamlContrast 的 harness）。env 照那個 step 的 env: 區塊給：
    /// 沒指定的 input 用 action.yml 的預設值。xamla11y 換成 stub：參數一行一筆記到 $RUNNER_TEMP/calls、目前目錄記到 $RUNNER_TEMP/xa-pwd、回 0。
    /// workspace 是一個新的暫存資料夾（GITHUB_WORKSPACE 與 bash 的起始目錄），$RUNNER_TEMP 是它底下的 _temp。
    /// ⚠ harness 不照 step 的 `working-directory:` 切資料夾 —— 所以那一行在不在由 <see cref="TheAuditStepEntersTheWorkingDirectoryOnlyAfterTheLinkCheck"/> 看寫法。
    /// <paramref name="jobEnv"/>：呼叫端在 workflow／job 層設的環境變數（composite 的 step 會繼承）。
    /// <paramref name="inspectTemp"/>：bash 結束之後、暫存目錄刪掉之前看一眼 $RUNNER_TEMP。
    /// </summary>
    private static StepRun RunStep(string step, Dictionary<string, string>? inputs = null, Action<string>? prepareTemp = null,
        Action<string>? inspectTemp = null, Dictionary<string, string>? jobEnv = null)
    {
        var values = InputDefaults();
        foreach (var (k, v) in inputs ?? []) values[k] = v;

        using var dir = new Folder();
        try
        {
            string Unix(string p) => p.Replace('\\', '/');
            var temp = Directory.CreateDirectory(Path.Combine(dir.Root, "_temp")).FullName;
            var output = Path.Combine(temp, "github_output");
            File.WriteAllText(output, "");
            const string Stub = """
                xamla11y() { printf '%s|' "$@" >> "$RUNNER_TEMP/calls"; printf '\n' >> "$RUNNER_TEMP/calls"; pwd > "$RUNNER_TEMP/xa-pwd"; return 0; }

                """;
            var script = Path.Combine(temp, "step.sh");
            File.WriteAllText(script, Stub + RunScript(step));
            prepareTemp?.Invoke(temp);

            var psi = new ProcessStartInfo(BashPath())
            {
                WorkingDirectory = dir.Root,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardOutputEncoding = System.Text.Encoding.UTF8, // 中文 Windows 的預設是 Big5
                StandardErrorEncoding = System.Text.Encoding.UTF8,
                UseShellExecute = false,
            };
            foreach (var a in new[] { "--noprofile", "--norc", "-eo", "pipefail", Unix(script) }) psi.ArgumentList.Add(a);
            psi.Environment["RUNNER_TEMP"] = Unix(temp);
            psi.Environment["GITHUB_OUTPUT"] = Unix(output);
            psi.Environment["HOME"] = Unix(dir.Root);
            psi.Environment["GITHUB_WORKSPACE"] = dir.Root; // 跑測試的 runner 自己的那個不能漏進來
            foreach (var (k, v) in jobEnv ?? []) psi.Environment[k] = v;
            foreach (Match m in Regex.Matches(Step(step), @"^        (?<v>[A-Z_]+): \$\{\{ inputs\.(?<i>[a-z-]+) \}\}$", RegexOptions.Multiline))
                psi.Environment[m.Groups["v"].Value] = values[m.Groups["i"].Value];
            using var p = Process.Start(psi)!;
            var stdout = p.StandardOutput.ReadToEndAsync();
            var stderr = p.StandardError.ReadToEndAsync();
            Assert.True(p.WaitForExit(30_000), "bash did not finish within 30 seconds");
            inspectTemp?.Invoke(temp);
            var calls = Path.Combine(temp, "calls");
            return new StepRun(p.ExitCode, stdout.Result, stderr.Result, File.ReadAllText(output).Replace("\r\n", "\n"),
                File.Exists(calls) ? File.ReadAllText(calls).Replace("\r\n", "\n") : "");
        }
        finally
        {
            // Windows 上整棵樹一起刪的時候碰到 junction 會被拒絕存取（見 FolderLink），先單獨拆掉
            foreach (var d in Directory.EnumerateDirectories(dir.Root))
                if (new DirectoryInfo(d).LinkTarget is not null) Directory.Delete(d);
        }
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
