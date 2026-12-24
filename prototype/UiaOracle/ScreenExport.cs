using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Xml.Linq;
using XamlA11y.Core.Analysis;
using XamlA11y.Core.Recording;
using XamlA11y.Core.Rules;
using XamlA11y.Core.Xaml;
using XamlMarkup = XamlA11y.Core.Xaml.Markup;

namespace UiaOracle;

/// <summary>
/// 產出端的第一段：把真實專案的每一個畫面開成真的 WPF 視窗，讀平台回報的無障礙名稱，寫成共用畫面格式
/// （XamlAudit 的 schemas/screen.schema.json，格式版本 1）。
///
/// 只匯出 accessibility 一段。文字量測、資源查找、前景與背景色、焦點截圖都還沒有人做，那幾段就整段不寫 ——
/// 共用格式第 1.9 條：產出端可以只量得到一部分，缺的那幾段由對應的工具各自回「沒量到」。寫一個空殼
/// 反而會讓那幾支工具以為量過了。
///
/// ⚠ 這支程式讀的是別人的 XAML，載入前會先清理（見 WindowCheck 的 Cleaner）。清理會動到畫面：
/// 名稱來自繫結或載不到的資源時，Cleaner 會塞一個字面值進去讓形狀不變。那種元素量到的名稱是我們自己塞的，
/// 一律回 notObserved —— 把它寫成 observed 就是把「我沒看到」寫成「看到了，有名稱」，憲法第 2 條擋的正是這個。
///
/// 退出碼：0 匯出成功；1 自己寫出來的檔案過不了自己的 schema（產出端的 bug）；2 輸入有問題；
/// 3 一份都沒寫，或寫出來的每一個控制項都沒量到（量到 0 筆不能回 0，踩坑 30）。
/// </summary>
internal static partial class WindowCheck
{
    [GeneratedRegex("^[A-Za-z0-9][A-Za-z0-9._-]{0,79}$")]
    private static partial Regex NodeIdRegex();

    private sealed class ExportTally
    {
        public int Screens, Controls, Observed, Substituted, Tainted, NotInTree, Ambiguous, LineBreaks, NotLoadable, Invalid;
        // 拿位置型 id 的控制項：情境清單指名不到它們（見下面 Positional 那一段）。
        public int Positional;
        public int LookupFound, LookupNotFound, LookupUnknown, LookupNone, LookupNotInTree, LookupEnvironmentIncomplete, LookupStyleSkipped;
        // 屬性元素形式寫出來的鍵：記下來了，但刻意不解析（LookupCapture.cs 檔頭講為什麼）。
        public int LookupPropertyElement;
        public string LookupWhy = "";
        public int Traces, Steps, Incomplete, Hoisted, WalkSame, WalkDiffer, WalkPartial, FocusOnly;
        public int FocusObserved, FocusInvisible, FocusNotObserved, FocusRead, FocusBlind, FocusCaret;
        public int ColourMeasured, ColourUnresolved, ColourDisagree, ColourUnowned, ColourSeeThrough, ColourUnexplained, ColourThemeless;
        public int TextMeasured, TextUnowned, TextSeveral, TextInlines, TextFontless, TextTainted, TextNotDrawn, TextLineBreaks, TextDisagree, TextRuns;
    }

    /// <summary>uiaoracle export-screen &lt;專案資料夾&gt; &lt;manifest.json&gt; &lt;輸出資料夾&gt; [--focus] [--colours] [--text] [--lookups]</summary>
    public static int ExportScreens(string[] args)
    {
        var root = args[0];
        var verbose = Environment.GetEnvironmentVariable("ORACLE_VERBOSE") is not null;
        JsonObject manifest;
        string appCommit, exporterVersion;
        JsonNode tools;
        try
        {
            using var input = File.OpenRead(args[1]);
            manifest = JsonNode.Parse(input) as JsonObject ?? throw new InvalidDataException("the manifest is not a JSON object");
            tools = manifest["tools"] ?? throw new InvalidDataException("the manifest has no tools: the four tool versions cannot be measured, only told");
            appCommit = (string?)manifest["appCommit"] ?? GitHead(root);
            exporterVersion = (string?)manifest["exporterVersion"] ?? "uiaoracle-0.1";
        }
        catch (Exception ex) when (ex is IOException or JsonException or InvalidDataException or UnauthorizedAccessException)
        {
            Console.Error.WriteLine("manifest: " + ex.Message);
            return 2;
        }

        Directory.CreateDirectory(args[2]);
        var project = Project.Load(root, []);
        var audit = Auditor.Run(project);
        var inputs = new JsonArray();
        foreach (var doc in project.Docs.OrderBy(d => d.File, StringComparer.Ordinal))
        {
            var path = doc.File.Replace('\\', '/');
            if (path.Contains(':') || path.Split('/').Any(part => part is "." or ".." || part.Length == 0))
            {
                Console.Error.WriteLine("skipped an input whose path the format cannot carry: " + path);
                continue;
            }
            inputs.Add(new JsonObject { ["path"] = path, ["sha256"] = Sha256(doc.FullPath) });
        }
        if (inputs.Count == 0) { Console.Error.WriteLine("no XAML in " + root); return 2; }

        var fingerprint = new JsonObject
        {
            ["appCommit"] = appCommit,
            ["exporterVersion"] = exporterVersion,
            ["inputs"] = inputs,
            ["tools"] = tools.DeepClone(),
        };
        try
        {
            using var check = new MemoryStream(JsonSerializer.SerializeToUtf8Bytes(fingerprint));
            ScreenRecording.ReadFingerprint(check);
        }
        catch (Exception ex) when (ex is InvalidDataException or JsonException)
        {
            Console.Error.WriteLine("the fingerprint this run would carry is not valid: " + ex.Message);
            return 2;
        }

        // 焦點框那一段是選用的：它會多開一輪渲染、而且每個控制項寫一張真 App 畫面的 PNG 進 CI 的 artifact，
        // 所以要明講才做。（不搶焦點 —— 螢幕外、沒 Activate 的視窗也量得到，見 FocusCapture 的註解。）
        var extra = args[3..];
        var wantFocus = extra.Contains("--focus");
        var wantColours = extra.Contains("--colours");
        var wantText = extra.Contains("--text");
        var wantLookups = extra.Contains("--lookups");
        var code = wantLookups ? WindowCheck.CodeEnvironment(project.Root) : new WindowCheck.ResourceEnvironment(false, "not asked for");
        if (extra.Any(a => a is not ("--focus" or "--colours" or "--text" or "--lookups")) || extra.Distinct().Count() != extra.Length)
        {
            Console.Error.WriteLine("the extra options are --focus, --colours, --text and --lookups, each at most once");
            return 2;
        }

        var apps = project.Docs.Where(d => XamlFiles.IsApplication(d.Root, d.File)).ToList();
        var scenarios = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var t = new ExportTally();
        foreach (var group in project.Docs.GroupBy(d => AppFor(d, apps)))
        {
            var cleaner = new Cleaner(project);
            cleaner.LoadApp(group.Key, verbose);
            // 程式碼有沒有碰資源：一個專案算一次。不完整的話，查找一律 Unknown（不能說 NotFound）。
            foreach (var doc in group) OneScreen(project, audit, cleaner, doc, fingerprint, args[2], scenarios, t, verbose, wantFocus, wantColours, wantText, wantLookups, code);
        }

        Console.WriteLine($"screens: {t.Screens} written, {t.NotLoadable} windows not loadable; controls {t.Controls}: "
            + $"observed {t.Observed}, not observed {t.Controls - t.Observed} (names we substituted {t.Substituted}, "
            + $"touched {t.Tainted}, not in the UIA tree {t.NotInTree}, two readings disagree {t.Ambiguous})");
        if (t.Positional > 0)
            Console.WriteLine($"  !! {t.Positional} of {t.Controls} control(s) have no x:Name, so this run gave them a "
                + "positional id (nXX). The scenario list cannot name them: an unrelated XAML edit renumbers them, "
                + "and the other producer's fallback (lineNN) does not match these either. "
                + "Add x:Name to the ones the scenario list has to name.");
        Console.WriteLine($"operation: {t.Traces} keyboard trace(s), {t.Steps} step(s); {t.Incomplete} did not close the focus cycle, "
            + $"{t.Hoisted} carry data-driven controls whose Tab position the sandbox decides; "
            + $"against the static walk {t.WalkSame} agree, {t.WalkDiffer} differ, {t.WalkPartial} not compared "
            + $"(the static walk says it is partial); {t.FocusOnly} focus stop(s) the static scan had not judged");
        if (t.Traces > 0 && t.Traces == t.Incomplete + t.Hoisted)
            Console.WriteLine("  not one focus cycle closed, so every screen is marked incomplete: the consumer will not trust them (exit 3 there)");
        if (wantFocus)
        {
            Console.WriteLine($"focus: {t.FocusObserved} control(s) measured, {t.FocusInvisible} draw no focus indicator; "
                + $"{t.FocusNotObserved} not measured (not rendered, not focusable, focus did not land); "
                + $"{t.FocusCaret} not read (a text entry whose only indicator may be the caret, which the capture cannot see); "
                + $"{t.FocusRead} not trusted on {t.FocusBlind} screen(s) where no control showed an indicator at all");
            if (t.FocusBlind > 0)
                Console.WriteLine("  a screen with no positive control cannot tell 「nothing was drawn」 from 「we could not see it」: its focus is readFailed");
        }
        if (wantColours)
        {
            Console.WriteLine($"colour: {t.ColourMeasured} control(s) measured, {t.ColourUnresolved} unresolved "
                + $"(of which {t.ColourDisagree} because their own text runs disagree); "
                + $"{t.ColourUnowned} rendered text run(s) belong to no exported control");
            if (t.ColourThemeless > 0)
                Console.WriteLine($"  {t.ColourThemeless} screen(s) reference a paint resource the sandbox could not find: every colour on them is readFailed, because what was drawn is ours and not the project's");
            if (t.ColourUnexplained > 0)
                Console.WriteLine($"  {t.ColourUnexplained} run(s) whose pair does not explain the picture (a colour emoji, a neighbour's text in the same box, or text the same colour as its background)");
            if (t.ColourSeeThrough > 0)
                Console.WriteLine($"  {t.ColourSeeThrough} run(s) sit where the window painted no background: what is behind the text is not in the capture");
        }
        if (wantText)
        {
            Console.WriteLine($"text: {t.TextMeasured} control(s) measured; not measured — "
                + $"{t.TextSeveral} carry more than one text (the format holds one set of font values per control), "
                + $"{t.TextInlines} are built from inlines (their .Text is empty, so a width would be 0 and the control would always fit), "
                + $"{t.TextTainted} carry a literal we substituted, {t.TextNotDrawn} were not drawn, "
                + $"{t.TextLineBreaks} contain a line break, {t.TextDisagree} measure two different widths, {t.TextRuns} draw glyphs that do not cover the whole string; "
                + $"{t.TextUnowned} rendered text run(s) belong to no exported control");
            if (t.TextFontless > 0)
                Console.WriteLine($"  {t.TextFontless} screen(s) declare a font this sandbox cannot carry (a path or a pack:// uri): no text on them is measured, because WPF would silently draw another font and the width would be that font's");
        }
        if (t.LineBreaks > 0) Console.WriteLine($"  {t.LineBreaks} accessible name(s) contain a line break, which the format cannot carry: reported as not observed");
        if (wantLookups)
        {
            var decided = t.LookupFound + t.LookupNotFound;
            Console.WriteLine($"resource lookups: {decided} decided ({t.LookupFound} found, {t.LookupNotFound} not found), "
                + $"{t.LookupUnknown} unknown (of those, {t.LookupNotInTree} on controls that were not in the tree); "
                + $"{t.LookupNone} control(s) reached no lookup");
            if (t.LookupStyleSkipped > 0)
                Console.WriteLine($"  {t.LookupStyleSkipped} control(s) had their style's keys left out: the style chain is ambiguous or reaches outside the project");
            // 這一行要印：它是「我看到有一次查找，但我不讀那種寫法」—— 跟「沒有查找」必須分得開。
            if (t.LookupPropertyElement > 0)
                Console.WriteLine($"  {t.LookupPropertyElement} key(s) were written as a property element (<X.Prop><StaticResource …/></X.Prop>) and are reported unknown, not resolved");
            // 不能安靜地退讓：為什麼整批變成 Unknown 一定要印出來。
            if (t.LookupEnvironmentIncomplete > 0)
                Console.WriteLine($"  {t.LookupEnvironmentIncomplete} screen(s) could not be asked whether a key is missing — {t.LookupWhy}");
        }

        if (t.Invalid > 0) { Console.Error.WriteLine($"{t.Invalid} written screen(s) failed the shared schema — that is a bug in this exporter"); return 1; }
        if (t.Screens == 0) { Console.Error.WriteLine("no screen was written"); return 3; }
        if (t.Observed == 0) { Console.Error.WriteLine("not one control was measured"); return 3; }
        return 0;
    }

    /// <summary>
    /// 固定案例：匯出端把每一種情況寫成什麼，一個案例一份 facts/export-*.txt。
    /// 這幾條守的是「我們自己塞進去、自己擺出來的東西不能當成量到的」—— 清理或焦點那邊改壞了，這裡就紅。
    /// 宣告順序就是跑的順序（命令列給的順序不算），這樣輸出每次都一樣。
    /// </summary>
    private static readonly (string Name, Func<int> Run)[] ExportCases =
    [
        ("names", () => InFixture("names", CheckNames)),
        ("walk", () => InFixture("walk", CheckWalk)),
        ("focus", () => InFixture("focus", CheckFocus, "--focus")),
        ("colour", () => InFixture("colour", CheckColour, "--colours")),
        ("text", () => InFixture("text", CheckText, "--text")),
        // 兩份同樣的 XAML，差一個碰 MergedDictionaries 的 .cs。乾淨那份敢寫 NotFound，
        // 有那個 .cs 的那份整批變 Unknown —— 正向對照寫進固定案例，不是寫在註解裡。
        ("lookups", () => InFixture("lookups", d => CheckLookups(d, "export-lookups.txt"), "--lookups")),
        ("lookups-code", () => InFixture("lookups-code", d => CheckLookups(d, "export-lookups-code.txt"), "--lookups")),
    ];

    /// <summary>
    /// 跑固定案例。<paramref name="only"/> 是空的就全部跑（發版前的本機關卡）；指名的話只跑那幾個 ——
    /// CI 只跑得動不靠像素的那幾個，哪些、為什麼寫在 CLAUDE.md 與 ci.yml。
    /// ⚠ **名字打錯一律 exit 2**，不可以當成「沒有符合的案例」靜靜跑完 0 個然後綠：
    /// 那個綠燈長得跟「七個案例都過了」一模一樣，而 CI 的那一行正是最容易打錯字的地方。
    /// </summary>
    public static int CheckExport(string[] only)
    {
        var unknown = only.Where(n => !ExportCases.Any(c => c.Name == n)).ToArray();
        if (unknown.Length > 0)
        {
            Console.Error.WriteLine($"no such fixed case: {string.Join(", ", unknown)} — "
                + $"the cases are {string.Join(", ", ExportCases.Select(c => c.Name))}");
            return 2;
        }
        return ExportCases.Where(c => only.Length == 0 || only.Contains(c.Name)).Sum(c => c.Run());
    }

    private static int InFixture(string fixture, Func<string, int> compare, params string[] extra)
    {
        var dir = Path.Combine(AppContext.BaseDirectory, "fixtures", fixture);
        var outDir = Path.Combine(Path.GetTempPath(), "uiaoracle-export-" + Guid.NewGuid().ToString("N")[..12]);
        try
        {
            var code = ExportScreens([dir, Path.Combine(dir, "manifest.json"), outDir, .. extra]);
            if (code != 0) { Console.WriteLine($"fixtures/{fixture}: the exporter returned {code}"); return 1; }
            return compare(outDir);
        }
        finally { try { Directory.Delete(outDir, true); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
    }

    private static List<string[]> Facts(string name) =>
        [.. File.ReadLines(Path.Combine(AppContext.BaseDirectory, "facts", name))
            .Where(line => line.Length > 0 && !line.StartsWith('#')).Select(line => line.Split('|'))];

    /// <summary>名稱的每一種來源（facts/export-names.txt）。</summary>
    private static int CheckNames(string outDir)
    {
        ScreenRecording screen;
        using (var written = File.OpenRead(Path.Combine(outDir, "MainWindow.json"))) screen = ScreenRecording.Read(written);
        var expected = Facts("export-names.txt");
        var wrong = 0;
        if (expected.Count != screen.Controls.Length)
        {
            Console.WriteLine($"  WRONG {screen.Controls.Length} control(s) exported, {expected.Count} expected");
            wrong++;
        }
        foreach (var parts in expected)
        {
            var control = screen.Controls.FirstOrDefault(c => c.Id == parts[0]);
            if (control is null) { Console.WriteLine($"  WRONG {parts[0]}: not exported"); wrong++; continue; }
            var got = control.Accessibility switch
            {
                null => "(no accessibility section)||",
                { State: "observed" } a => $"observed|{a.Role}|{a.Name}",
                var other => $"{other.State}||",
            };
            var want = $"{parts[1]}|{parts[2]}|{parts[3]}";
            if (got != want) { Console.WriteLine($"  WRONG {parts[0]}: {got} — expected {want}"); wrong++; }
        }
        Console.WriteLine($"export-names: {expected.Count} controls, {wrong} WRONG");
        return wrong;
    }

    /// <summary>
    /// 合成顏色（facts/export-colour.txt）：量到的那一組，以及量不到的三種原因各自記成什麼。
    /// 守的是「算出來的顏色要解釋得了畫面」：QuillNest 的 CalendarView 有 55 個控制項，
    /// 筆刷解析成全透明之後量起來是白疊白 1.00:1 —— 交出去就是 55 筆憑空捏造的 finding。
    /// </summary>
    private static int CheckColour(string outDir)
    {
        var wrong = 0;
        var expected = Facts("export-colour.txt");
        var screens = new Dictionary<string, JsonObject>(StringComparer.Ordinal);
        foreach (var parts in expected)
        {
            if (parts is not ["control", var scenario, var id, var state, var fore, var back])
            {
                Console.WriteLine("  WRONG export-colour.txt: " + string.Join("|", parts));
                wrong++;
                continue;
            }
            if (!screens.TryGetValue(scenario, out var screen))
            {
                var file = Path.Combine(outDir, scenario + ".json");
                if (!File.Exists(file)) { Console.WriteLine($"  WRONG {scenario}: not exported"); wrong++; continue; }
                using var written = File.OpenRead(file);
                screens[scenario] = screen = JsonNode.Parse(written) as JsonObject
                    ?? throw new InvalidDataException(scenario + " is not a JSON object");
            }
            var control = (screen["controls"] as JsonArray)?.OfType<JsonObject>().FirstOrDefault(c => (string?)c["id"] == id);
            if (control is null) { Console.WriteLine($"  WRONG {scenario}/{id}: not exported"); wrong++; continue; }
            var got = control["colourMeasurement"] is not JsonObject ink
                ? "(no colour section)|-|-"
                : $"{(string?)ink["state"]}|{(string?)ink["foreground"] ?? "-"}|{(string?)ink["background"] ?? "-"}";
            var want = $"{state}|{fore}|{back}";
            if (got != want) { Console.WriteLine($"  WRONG {scenario}/{id}: {got} — expected {want}"); wrong++; }
        }
        Console.WriteLine($"export-colour: {expected.Count} controls, {wrong} WRONG");
        return wrong;
    }

    /// <summary>
    /// 焦點框（facts/export-focus.txt）：看不看得見，以及沒有正向對照的時候整個畫面都不可信。
    /// 守的是坑 2：沙箱哪一天看不到焦點框，每個控制項都會變成「0 個像素」，而那是整批捏造的 finding。
    /// </summary>
    private static int CheckFocus(string outDir)
    {
        var wrong = 0;
        var expected = Facts("export-focus.txt");
        // 這一段直接讀寫出來的 JSON，不走 ScreenRecording：消費端的模型目前只收 focus 的 state，
        // capture 與 positiveControl 它還沒有欄位可以放，從那裡讀就什麼都比不到。
        var screens = new Dictionary<string, JsonObject>(StringComparer.Ordinal);
        foreach (var parts in expected)
        {
            if (parts is not ["control", var scenario, var id, var state, var visible, var positive])
            {
                Console.WriteLine("  WRONG export-focus.txt: " + string.Join("|", parts));
                wrong++;
                continue;
            }
            if (!screens.TryGetValue(scenario, out var screen))
            {
                var file = Path.Combine(outDir, scenario + ".json");
                if (!File.Exists(file)) { Console.WriteLine($"  WRONG {scenario}: not exported"); wrong++; continue; }
                using var written = File.OpenRead(file);
                screens[scenario] = screen = JsonNode.Parse(written) as JsonObject
                    ?? throw new InvalidDataException(scenario + " is not a JSON object");
            }
            var control = (screen["controls"] as JsonArray)?.OfType<JsonObject>().FirstOrDefault(c => (string?)c["id"] == id);
            if (control is null) { Console.WriteLine($"  WRONG {scenario}/{id}: not exported"); wrong++; continue; }
            var got = control["focus"] is not JsonObject measured
                ? "(no focus section)|-|-"
                : measured["capture"] is JsonObject capture
                    ? $"{(string?)measured["state"]}|{((bool?)capture["indicatorVisible"]).ToString()!.ToLowerInvariant()}|"
                        + $"{(string?)measured["positiveControl"]?["capture"]?["focusedControl"]}"
                    : $"{(string?)measured["state"]}|-|-";
            var want = $"{state}|{visible}|{positive}";
            if (got != want) { Console.WriteLine($"  WRONG {scenario}/{id}: {got} — expected {want}"); wrong++; }
        }
        Console.WriteLine($"export-focus: {expected.Count} controls, {wrong} WRONG");
        return wrong;
    }

    /// <summary>
    /// 資源查找（facts/export-lookups.txt、export-lookups-code.txt）：每一次查找解析到什麼。
    /// 守的是這一段唯一真正危險的事 —— **什麼時候才敢寫 NotFound**（XamlKeys 拿它擋版）。
    /// 兩份固定案例的 XAML 一模一樣，差別只有一個碰 MergedDictionaries 的 .cs；
    /// 乾淨那份的 NoSuchBrush 是 NotFound，有 .cs 那份同一個鍵是 Unknown。
    /// </summary>
    private static int CheckLookups(string outDir, string facts)
    {
        var wrong = 0;
        var expected = Facts(facts);
        var screens = new Dictionary<string, JsonObject>(StringComparer.Ordinal);
        // ⚠ 這一關本來只走 facts 的每一行 —— 固定案例的 XAML 多一個控制項、facts 忘了列，
        //   它就靜靜跳過，而綠燈長得跟「全部對過了」一樣。CheckNames 早就有這個對帳，這裡補上。
        var listed = expected.Where(p => p is ["control", _, _, _]).Select(p => (p[1], p[2])).ToHashSet();
        foreach (var parts in expected)
        {
            if (parts is not ["control", var scenario, var id, var want])
            {
                Console.WriteLine($"  WRONG {facts}: " + string.Join("|", parts));
                wrong++;
                continue;
            }
            if (!screens.TryGetValue(scenario, out var screen))
            {
                var file = Path.Combine(outDir, scenario + ".json");
                if (!File.Exists(file)) { Console.WriteLine($"  WRONG {scenario}: not exported"); wrong++; continue; }
                using var written = File.OpenRead(file);
                screens[scenario] = screen = JsonNode.Parse(written) as JsonObject
                    ?? throw new InvalidDataException(scenario + " is not a JSON object");
            }
            var control = (screen["controls"] as JsonArray)?.OfType<JsonObject>().FirstOrDefault(c => (string?)c["id"] == id);
            if (control is null) { Console.WriteLine($"  WRONG {scenario}/{id}: not exported"); wrong++; continue; }

            // 整段不在、空陣列、有幾筆：三件不同的事，facts 要分得開。
            var got = control["resourceLookups"] is not JsonArray keys ? "(no section)"
                : keys.Count == 0 ? "(no lookup)"
                : string.Join(" ", keys.OfType<JsonObject>().Select(k => $"{(string?)k["key"]}={(string?)k["result"]?["state"]}"));
            if (got != want) { Console.WriteLine($"  WRONG {scenario}/{id}: {got} — expected {want}"); wrong++; }
        }
        foreach (var (scenario, screen) in screens)
            foreach (var id in (screen["controls"] as JsonArray ?? []).OfType<JsonObject>().Select(c => (string?)c["id"]).OfType<string>())
                if (!listed.Contains((scenario, id)))
                {
                    Console.WriteLine($"  WRONG {scenario}/{id}: exported but not listed in {facts}");
                    wrong++;
                }
        Console.WriteLine($"{facts[..^4]}: {expected.Count} controls, {wrong} WRONG");
        return wrong;
    }

    /// <summary>
    /// 文字量測（facts/export-text.txt）：量到的那幾種，以及量不到的兩種各自記成什麼。
    /// 守的是四件事：字型有沒有被帶到畫面上（Cleaner 原本整個丟掉）、「被切掉」是觀測不是推論、
    /// 可用寬度是祖先交集不是元素自己的寬，以及**高度那兩格是兩件事** ——
    /// actualHeight 是文字自己的高度、availableHeight 是看得到多高，相等不代表放得下。
    /// </summary>
    private static int CheckText(string outDir)
    {
        var wrong = 0;
        var expected = Facts("export-text.txt");
        var screens = new Dictionary<string, JsonObject>(StringComparer.Ordinal);
        foreach (var parts in expected)
        {
            if (parts is not ["control", var scenario, var id, var state, var need, var have,
                var textHigh, var canSee, var lines, var clipped, var runs])
            {
                Console.WriteLine("  WRONG export-text.txt: " + string.Join("|", parts));
                wrong++;
                continue;
            }
            if (!screens.TryGetValue(scenario, out var screen))
            {
                var file = Path.Combine(outDir, scenario + ".json");
                if (!File.Exists(file)) { Console.WriteLine($"  WRONG {scenario}: not exported"); wrong++; continue; }
                using var written = File.OpenRead(file);
                screens[scenario] = screen = JsonNode.Parse(written) as JsonObject
                    ?? throw new InvalidDataException(scenario + " is not a JSON object");
            }
            var control = (screen["controls"] as JsonArray)?.OfType<JsonObject>().FirstOrDefault(c => (string?)c["id"] == id);
            if (control is null) { Console.WriteLine($"  WRONG {scenario}/{id}: not exported"); wrong++; continue; }
            var got = control["text"] is not JsonObject measured
                ? "(no text section)|-|-|-|-|-|-|-"
                : $"measured|{Num(measured["requiredWidth"])}|{Num(measured["actualWidth"])}|"
                    + $"{Num(measured["actualHeight"])}|{Num(measured["availableHeight"])}|"
                    + $"{(int?)measured["lineCount"]}|"
                    + $"{((bool?)measured["clipped"]).ToString()!.ToLowerInvariant()}|"
                    + string.Join("+", (measured["resolvedFontRuns"] as JsonArray ?? []).OfType<JsonObject>()
                        .Select(r => $"{(string?)r["family"]}:{(int?)r["utf16Length"]}"));
            var want = $"{state}|{need}|{have}|{textHigh}|{canSee}|{lines}|{clipped}|{runs}";
            if (got != want) { Console.WriteLine($"  WRONG {scenario}/{id}: {got} — expected {want}"); wrong++; }
        }
        Console.WriteLine($"export-text: {expected.Count} controls, {wrong} WRONG");
        return wrong;
    }

    /// <summary>量到的寬度照 facts 的寫法印：整數不帶小數點，不然表上要寫 60 還是 60.00 會變成猜。</summary>
    private static string Num(JsonNode? value)
    {
        var d = (double?)value;
        return d is null ? "-" : d == Math.Truncate(d.Value) ? ((long)d.Value).ToString() : d.Value.ToString("0.##");
    }

    /// <summary>鍵盤軌跡（facts/export-walk.txt）：一圈走完了沒有，每一步的焦點歸給誰。</summary>
    private static int CheckWalk(string outDir)
    {
        var wrong = 0;
        var screens = new List<(string Scenario, string Want, List<string> Steps)>();
        foreach (var parts in Facts("export-walk.txt"))
        {
            if (parts is ["screen", var scenario, var state, var wait]) screens.Add((scenario, $"{state}|{wait}", []));
            else if (parts is ["step", ..] && screens.Count > 0) screens[^1].Steps.Add(string.Join("|", parts[1..]));
            else { Console.WriteLine("  WRONG export-walk.txt: " + string.Join("|", parts)); wrong++; }
        }

        var total = 0;
        foreach (var (scenario, want, steps) in screens)
        {
            total += steps.Count;
            var file = Path.Combine(outDir, scenario + ".json");
            if (!File.Exists(file)) { Console.WriteLine($"  WRONG {scenario}: not exported"); wrong++; continue; }
            ScreenRecording screen;
            using (var written = File.OpenRead(file)) screen = ScreenRecording.Read(written);
            if (screen.Operation is not { } operation) { Console.WriteLine($"  WRONG {scenario}: no operation section"); wrong++; continue; }

            var got = $"{operation.State}|{Bool(operation.Wait.Satisfied)}";
            if (got != want) { Console.WriteLine($"  WRONG {scenario}: {got} — expected {want}"); wrong++; }
            if (operation.Steps.Length != steps.Count)
            {
                Console.WriteLine($"  WRONG {scenario}: {operation.Steps.Length} step(s), {steps.Count} expected");
                wrong++;
            }
            for (var i = 0; i < Math.Min(operation.Steps.Length, steps.Count); i++)
            {
                var step = operation.Steps[i];
                var line = $"{step.Id}|{step.Key}|{step.Action}|{step.State}|{Bool(step.Succeeded)}|{Where(step.FocusBefore)}|{Where(step.FocusAfter)}";
                if (line != steps[i]) { Console.WriteLine($"  WRONG {scenario}: {line} — expected {steps[i]}"); wrong++; }
            }
        }
        Console.WriteLine($"export-walk: {screens.Count} screens, {total} steps, {wrong} WRONG");
        return wrong;

        static string Bool(bool? value) => value is null ? "null" : value.Value ? "true" : "false";
        static string Where(OperationFocus focus) => focus.FocusedControl ?? focus.State;
    }
    private static void OneScreen(Project project, AuditResult audit, Cleaner cleaner, XamlDoc doc, JsonObject fingerprint,
        string outDir, HashSet<string> scenarios, ExportTally t, bool verbose, bool wantFocus, bool wantColours, bool wantText,
        bool wantLookups, WindowCheck.ResourceEnvironment code)
    {
        if (XamlFiles.IsApplication(doc.Root, doc.File) || doc.Root.Name.LocalName == "ResourceDictionary") return;
        // 匯出端的分母就是靜態掃描判過的那些元素：兩邊看的是同一批，對不上才對得出東西來。
        var judged = audit.Judgements.Where(j => j.Check is "control-names" or "input-names" or "list-names"
            && j.File == doc.File && j.Verdict is Verdict.Pass or Verdict.Finding).ToList();
        if (judged.Count == 0) return;

        var ids = new Dictionary<XElement, string>();
        var used = new HashSet<string>(StringComparer.Ordinal);
        foreach (var j in judged)
        {
            if (ids.ContainsKey(j.Element)) continue;
            // x:Name 是專案自己給的、改 XAML 才會變，比位置穩：拿不到才退回位置。
            //
            // ⚠ 退回位置的那些**情境清單指名不到**：`expectations.json` 的 requiredControls 與 controls
            //   都是用 id 指名的，而 n<序號> 會隨一段無關的 XAML 編輯重新編號（XamlFit 的 baseline 鍵
            //   刻意不含行號，同一個理由）。第二支產出端（XamlFit 的 CorpusRender）退回的是 line<行號>，
            //   所以兩支的退路還**互相對不起來** —— 2026-12-09 拿 Cornea 實跑：61 個控制項裡 32 個
            //   （52.5%）拿位置型 id。所以這裡要數出來、印出來：指名不到不能是靜默的。
            //   XamlAudit 的 1.8 因此定了「要寫進情境清單的控制項必須有 x:Name」。
            var name = XamlMarkup.NameOf(j.Element);
            var named = name is not null && NodeIdRegex().IsMatch(name) && used.Add(name);
            if (!named) t.Positional++;
            ids[j.Element] = named ? name! : Unique("n" + ids.Count, used);
        }

        var scenario = Scenario(doc.File, scenarios);
        var missing = new HashSet<string>(StringComparer.Ordinal);
        var loaded = TryLoad(cleaner, doc, ids, missing, out var error);
        List<Node> nodes = [];
        FocusTrace? trace = null;
        Dictionary<string, JsonObject>? focus = null;
        Dictionary<string, JsonObject>? colours = null;
        Dictionary<string, JsonObject>? text = null;
        Dictionary<string, JsonArray>? lookups = null;
        // combination 說的是「在哪一格量的」，不是量出來的值：視窗沒畫出來的時候，那一格還是我們要的那一格。
        double width = 1200, height = 900, scale = 1;
        string language = "en-us", theme = SystemParameters.HighContrast ? "high-contrast" : "default";
        if (loaded is null)
        {
            t.NotLoadable++;
            if (verbose) Console.WriteLine($"  not loadable {doc.File}: {error}");
        }
        else
        {
            var window = loaded.Window;
            try
            {
                window.WindowStartupLocation = WindowStartupLocation.Manual;
                (window.Left, window.Top) = (-20000, 0);
                if (double.IsNaN(window.Width) || window.Width <= 0) window.Width = width;
                if (double.IsNaN(window.Height) || window.Height <= 0) window.Height = height;
                (window.ShowActivated, window.ShowInTaskbar) = (false, false);
                window.Show();
                UiaOracle.Host.Pump();
                // 焦點軌跡要在 CaptureTree 之前：CaptureTree 會一頁一頁切頁籤，切完視窗已經不是剛打開的樣子，
                // 而使用者按第一下 Tab 的時候看到的就是剛打開的那一頁。
                trace = TraceFocus(loaded, used, t);
                CaptureTree(window, new WindowInteropHelper(window).Handle, nodes);
                // 焦點框排在 CaptureTree 之後：它會把焦點搬來搬去，而 CaptureTree 要的是剛打開的那一棵樹。
                if (wantFocus) focus = CaptureFocus(loaded, ids, outDir, scenario, t);
                if (wantColours) colours = CaptureColours(loaded, t);
                if (wantText) text = CaptureText(loaded, t);
                if (wantLookups) lookups = CaptureLookups(project, loaded, ids.Select(p => (p.Key, p.Value)), code, t);
                if (window.ActualWidth > 0 && window.ActualHeight > 0) (width, height) = (window.ActualWidth, window.ActualHeight);
                scale = VisualTreeHelper.GetDpi(window).DpiScaleX;
                language = window.Language.IetfLanguageTag;
            }
            catch (Exception ex)
            {
                nodes.Clear();
                t.NotLoadable++;
                if (verbose) Console.WriteLine($"  capture failed {doc.File}: {ex.GetBaseException().Message.Split('\n')[0]}");
            }
            finally { try { window.Close(); } catch (Exception) { /* 關不掉就算了 */ } }
        }

        if (verbose && loaded is { } shown)
            Console.WriteLine($"  {doc.File} substituted=[{string.Join(",", shown.Substituted)}] tainted=[{string.Join(",", shown.Tainted)}]");
        var byId = nodes.ToLookup(n => n.Id, StringComparer.Ordinal);
        var controls = new JsonArray();
        foreach (var (element, id) in ids.OrderBy(p => p.Value, StringComparer.Ordinal))
        {
            t.Controls++;
            var control = new JsonObject { ["id"] = id, ["accessibility"] = Accessibility(cleaner, loaded, element, id, byId, t) };
            // 量不到的那一段整段不寫（格式 1.9），不是寫一個空的進去。
            if (focus is not null && focus.TryGetValue(id, out var measured)) control["focus"] = measured;
            if (colours is not null && colours.TryGetValue(id, out var ink)) control["colourMeasurement"] = ink;
            if (text is not null && text.TryGetValue(id, out var measuredText)) control["text"] = measuredText;
            if (lookups is not null && lookups.TryGetValue(id, out var keys)) control["resourceLookups"] = keys;
            controls.Add(control);
        }

        var screen = new JsonObject
        {
            ["screenFormatVersion"] = 1,
            ["runId"] = Guid.NewGuid().ToString("N"),
            ["combination"] = new JsonObject
            {
                ["platform"] = "windows",
                ["language"] = NodeIdRegex().IsMatch(language) ? language : "und",
                ["theme"] = theme,
                ["size"] = new JsonObject { ["width"] = width, ["height"] = height },
                ["scenario"] = scenario,
                ["controlState"] = "default",
                ["scale"] = scale,
                ["translationMode"] = "real",
            },
            ["fingerprint"] = fingerprint.DeepClone(),
            ["controls"] = controls,
        };
        if (trace is { } recorded)
        {
            screen["operation"] = recorded.Operation;
            t.Traces++;
            if (recorded.Hoisted) t.Hoisted++;
            else if (!recorded.Complete) t.Incomplete++;
            else
            {
                var (match, why, predicted, observed) = CompareCycle(project, doc, ids, recorded.Order);
                if (match == WalkMatch.Same) t.WalkSame++;
                else if (match == WalkMatch.Differs) t.WalkDiffer++;
                else t.WalkPartial++;
                if (verbose || match == WalkMatch.Differs)
                {
                    var verdict = match switch
                    {
                        WalkMatch.Same => "walk ok",
                        WalkMatch.Differs => "WALK DIFFERS",
                        _ => "static walk is partial, not compared",
                    };
                    Console.WriteLine($"  {verdict} {doc.File}{(why is null ? "" : " — " + why)}");
                    Console.WriteLine($"    static   {predicted}");
                    Console.WriteLine($"    observed {observed}");
                }
            }
        }

        var file = Path.Combine(outDir, scenario + ".json");
        File.WriteAllText(file, screen.ToJsonString(new JsonSerializerOptions
        {
            WriteIndented = true,
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        }));
        // 自己寫的東西要過自己的讀取器。產出端寫得出消費端讀不進去的檔案，比少寫一段還糟。
        try
        {
            using var written = File.OpenRead(file);
            ScreenRecording.Read(written);
            t.Screens++;
        }
        catch (Exception ex) when (ex is InvalidDataException or JsonException)
        {
            t.Invalid++;
            Console.Error.WriteLine($"  {scenario}: {ex.Message}");
        }
    }

    private static JsonObject Accessibility(Cleaner cleaner, Loaded? loaded, XElement element, string id, ILookup<string, Node> byId, ExportTally t)
    {
        var notObserved = new JsonObject { ["state"] = "notObserved" };
        if (loaded is null) return notObserved;
        // 清理動到了它（樣式套不上、範本被拿掉）：量到的不是這個專案會畫出來的樣子。
        if (loaded.Tainted.Contains(id) || cleaner.IsTainted(element)) { t.Tainted++; return notObserved; }

        var found = byId[id].Where(n => n.Type.Length > 0).DistinctBy(n => (n.Name, n.Type)).ToList();
        if (found.Count == 0) { t.NotInTree++; return notObserved; }
        // 頁籤切過好幾輪，同一個 id 讀到兩種名稱：哪一個是真的講不出來。
        if (found.Count > 1) { t.Ambiguous++; return notObserved; }
        var (name, role) = (found[0].Name, found[0].Type);
        if (name.Contains('\r') || name.Contains('\n')) { t.LineBreaks++; return notObserved; }
        // 名稱真的就是 Cleaner 塞的那個字面值：讀到的是我們自己塞的東西，不是專案的名稱。
        // 名稱是別的（空字串也算）就不受影響 —— TextBox 的 Text 本來就不會變成它的名稱，
        // 那個空名稱是真的量到的。把這種也擋掉會讓真的問題消失（CLAUDE.md：不要為了保守改成不知道）。
        if (loaded.Substituted.Contains(id) && name.Trim() == "value") { t.Substituted++; return notObserved; }
        t.Observed++;
        return new JsonObject { ["state"] = "observed", ["name"] = name, ["role"] = role };
    }

    private static string Unique(string wanted, HashSet<string> used)
    {
        for (var n = 0; ; n++)
        {
            var id = n == 0 ? wanted : wanted + "-" + n;
            if (used.Add(id)) return id;
        }
    }

    /// <summary>情境名字從檔案路徑來：格式只收 [A-Za-z0-9._-]，而且同一個專案裡不能撞名。</summary>
    private static string Scenario(string file, HashSet<string> taken)
    {
        var name = file.Replace('\\', '/');
        if (name.EndsWith(".xaml", StringComparison.OrdinalIgnoreCase)) name = name[..^5];
        var slug = new string([.. name.Select(c => char.IsAsciiLetterOrDigit(c) || c is '.' or '-' or '_' ? c : '-')]);
        while (slug.Contains("--", StringComparison.Ordinal)) slug = slug.Replace("--", "-", StringComparison.Ordinal);
        // 太長就留尾巴：檔名比它在哪個資料夾下面重要。留 72 個字，後面還要接去重的編號。
        if (slug.Length > 72) slug = slug[^72..];
        slug = slug.Trim('-', '.', '_');
        if (slug.Length == 0 || !char.IsAsciiLetterOrDigit(slug[0])) slug = "s" + slug;
        return Unique(slug, taken);
    }

    private static string Sha256(string path)
    {
        using var stream = File.OpenRead(path);
        return Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(stream));
    }

    private static string GitHead(string root)
    {
        var info = new ProcessStartInfo("git") { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false };
        foreach (var a in (string[])["-C", root, "rev-parse", "HEAD"]) info.ArgumentList.Add(a);
        using var git = Process.Start(info) ?? throw new InvalidDataException("git did not start");
        var head = git.StandardOutput.ReadToEnd().Trim();
        git.WaitForExit();
        return git.ExitCode == 0 && head.Length == 40
            ? head
            : throw new InvalidDataException("no appCommit in the manifest and " + root + " is not a git checkout");
    }
}
