using System.Text;
using XamlA11y.Core.Analysis;
using XamlA11y.Core.Report;

namespace XamlA11y.Tests;

/// <summary>掃哪些檔案：資料夾、副檔名、連結、編碼、別的 XAML 方言、讀不懂的檔。</summary>
public sealed class ScanTests
{
    /// <summary>剛好到門檻的算過。</summary>
    [Theory]
    [InlineData("50", 0)]
    [InlineData("50.1", 3)]
    public void Half_of_the_files_could_be_parsed(string min, int exit)
    {
        using var f = new Folder().Add("A.xaml", Kit.Window("<Button Content=\"x\"/>")).Add("B.xaml", "<Window");
        Assert.Equal(exit, f.Run("audit", f.Root, "--min-coverage", min).Exit);
    }

    [Fact]
    public void Design_time_attributes_do_not_exist_at_run_time()
    {
        const string d = "xmlns:d=\"http://schemas.microsoft.com/expression/blend/2008\" xmlns:mc=\"http://schemas.openxmlformats.org/markup-compatibility/2006\" mc:Ignorable=\"d\"";
        var r = Kit.AuditNs(d, $"<Button d:Content=\"Save\">{Kit.Icon}</Button><TextBox d:AutomationProperties.Name=\"x\"/><Button Content=\"x\" d:IsTabStop=\"False\"/>");
        Assert.Equal(["input-no-name", "missing-name"], r.Findings.Select(f => f.Kind.Slug).Order());
    }

    [Fact]
    public void A_source_folder_called_Packages_is_scanned_and_a_NuGet_one_is_not()
    {
        using var p = new Folder()
            .Add("Views/Packages/A.xaml", Kit.Window("<TextBox/>"))
            .Add("packages/Some.Package.1.0.0/Some.Package.1.0.0.nupkg", "")
            .Add("packages/Some.Package.1.0.0/B.xaml", Kit.Window("<TextBox/>"));
        Assert.Equal("Views/Packages/A.xaml", Assert.Single(p.Audit().Findings).File);
    }

    [Theory]
    [InlineData("Views\\Old")]
    [InlineData("./Views/Old")]
    [InlineData("/views/old/")]
    public void Excluded_files_are_counted(string exclude)
    {
        using var p = new Folder().Add("Views/Old/A.xaml", Kit.Window("<TextBox/>")).Add("Main.xaml", Kit.Window("<Button Content=\"ok\"/>"));
        var (exit, output, _) = p.Run("audit", p.Root, "--exclude", exclude);
        Assert.Equal(0, exit);
        Assert.Contains("excluded: 1 XAML file(s)", output);
    }

    [Fact]
    public void A_percent_sign_in_a_path_is_just_a_percent_sign()
    {
        using var p = new Folder().Add("rt%41/A%41.xaml", Kit.Window("<TextBox/>"));
        Assert.Equal("rt%41/A%41.xaml", Assert.Single(p.Audit().Findings).File);
    }

    [Theory]
    [InlineData("windows-1252")]
    [InlineData("gb2312")]
    public void Legacy_encodings_that_the_file_declares_are_read(string encoding)
    {
        using var p = new Folder();
        System.Text.Encoding.RegisterProvider(System.Text.CodePagesEncodingProvider.Instance);
        File.WriteAllBytes(p.At("Main.xaml"), System.Text.Encoding.GetEncoding(encoding).GetBytes($"<?xml version=\"1.0\" encoding=\"{encoding}\"?>" + Kit.Window("<Button/>")));
        var r = p.Audit();
        Assert.Empty(r.ParseErrors);
        Assert.Single(r.Findings);
    }

    [Fact]
    public void A_file_that_cannot_be_parsed_says_why()
    {
        using var p = new Folder().Add("Main.xaml", Kit.Window("<Button Content=\"x\"/>")).Add("Bad.xaml", $"<Window {Kit.Ns} Title=\"a\" Title=\"b\"/>");
        Assert.Contains("'Title'", p.Run("audit", p.Root).Out, StringComparison.Ordinal);
    }

    /// <summary>
    /// 一份 XAML 最多 8 MiB（語料最大的一份約 1 MiB，理由寫在 SafeXml.MaxBytes）：剛好 8 MiB 照讀，多一個位元組就是讀不懂的那一種，
    /// 說為什麼、算進 parseErrors；只有那一份時 exit 3。⚠ 0.6.0 沒有上限，多大都整份讀進記憶體。
    /// </summary>
    [Fact]
    public void A_xaml_file_over_8_MiB_is_a_parse_error_that_says_why()
    {
        const int cap = 8 * 1024 * 1024;
        var window = Kit.Window("<Button/>");
        using var p = new Folder()
            .Add("Exact.xaml", window + new string(' ', cap - System.Text.Encoding.UTF8.GetByteCount(window)))
            .Add("Over.xaml", window + new string(' ', cap - System.Text.Encoding.UTF8.GetByteCount(window) + 1));
        Assert.Equal(cap, new FileInfo(p.At("Exact.xaml")).Length);
        var r = p.Audit();
        Assert.Equal(["Over.xaml"], r.ParseErrors);
        Assert.Single(r.Findings);                        // Exact.xaml 照讀：沒有名稱的那顆鈕
        var run = p.Run("audit", p.Root);
        Assert.Contains("larger than 8 MiB", run.Out + run.Err, StringComparison.Ordinal);

        File.Delete(p.At("Exact.xaml"));
        Assert.Equal(3, p.Run("audit", p.Root).Exit);
    }

    [Fact]
    public void Linked_files_are_not_read()
    {
        using var outside = new Folder().Add("Outside.xaml", Kit.Window("<Button/>"));
        using var p = new Folder().Add("Main.xaml", Kit.Window("<Button Content=\"x\"/>"));
        try { File.CreateSymbolicLink(p.At("Link.xaml"), outside.At("Outside.xaml")); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return; }      // Windows 沒有開發人員模式就不能建
        var r = p.Audit();
        Assert.Equal(1, r.Files);
        Assert.Empty(r.Findings);
    }

    [Theory]
    [InlineData("obj")]
    [InlineData("OBJ")]
    [InlineData("bin")]
    [InlineData("node_modules")]
    [InlineData(".git")]
    public void Build_output_is_not_scanned(string directory)
    {
        using var p = new Folder().Add("Main.xaml", Kit.Window("<Button Content=\"x\"/>")).Add(directory + "/Copy.xaml", Kit.Window("<Button/>"));
        Assert.Equal(1, p.Audit().Files);
    }

    [Fact]
    public void A_file_without_marks_is_what_its_neighbours_are()
    {
        const string wpf = "<Page xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\" xmlns:l=\"clr-namespace:A\"><Button/></Page>";
        const string winui = "<Page xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\" xmlns:l=\"using:A\"><Button/></Page>";
        const string plain = "<Page xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\"><Button/></Page>";
        using var p = new Folder().Add("W/A.xaml", wpf).Add("W/B.xaml", plain).Add("U/A.xaml", winui).Add("U/B.xaml", plain).Add("U/Deep/C.xaml", plain);
        var r = p.Audit();
        Assert.Equal(["U/A.xaml", "U/B.xaml", "U/Deep/C.xaml"], r.Foreign.Select(f => f.File).Order(StringComparer.Ordinal));
        // ⚠ 這五個檔裡的 <Button/> 都沒有名稱，所以五筆都報 —— WPF 那兩個走 WPF 的規則、
        //   WinUI 那三個走「只跑名稱」那一支。**判成哪個方言不能再靠「有沒有 finding」來看**，
        //   要看 NamesOnly（WinUI 的檔只跑了名稱，其餘十三種沒跑）。
        Assert.Equal(5, r.Findings.Count);
        Assert.Equal(["U/A.xaml", "U/B.xaml", "U/Deep/C.xaml"], r.NamesOnly.Order(StringComparer.Ordinal));
    }

    /// <summary>
    /// ⚠ 坑 106：**兩種記號都有的時候，答案不是 WPF，是「說不出來」。**
    ///
    /// 舊的寫法回「WPF，而且有記號」，而有記號就不進鄰居投票 —— 所以一個貨真價實的
    /// WinUI 頁只要多宣告一個沒在用的 <c>clr-namespace:</c>，就會被用 WPF 的規則判，
    /// 而且鄰居全是 WinUI 也救不回來。這跟坑 99 是同一個形狀。
    ///
    /// 實查：`powertoys` 的 `Views/NewPlusPage.xaml` 正是這一種，它上面真的開了兩筆火，
    /// 兩筆都是誤報（其中一筆報 `<Button x:Uid="…">` 的名稱是圖示字元，而 `x:Uid` 正是
    /// WinUI 從 .resw 帶名稱進來的那條路，我們看不到那份資源）。修完 278/314 個檔是外來的
    /// （原本 277），findings 9 → 7，其餘一筆都沒變。
    /// </summary>
    [Fact]
    public void Both_namespace_marks_at_once_means_undecidable_not_wpf()
    {
        // 兩種都有的那一個檔（真實世界的形狀：WinUI 頁多宣告了一個沒在用的 clr-namespace:）
        const string both = "<Page xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\" " +
                            "xmlns:c=\"using:A.Controls\" xmlns:local=\"clr-namespace:A.ViewModels\"><Button/></Page>";
        const string winui = "<Page xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\" xmlns:l=\"using:A\"><Button/></Page>";
        const string wpf = "<Page xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\" xmlns:l=\"clr-namespace:A\"><Button/></Page>";

        // 鄰居是 WinUI → 跟著 WinUI（⚠ 不是「整個不稽核」：名稱那四組會跑，見下面那兩行）
        using (var p = new Folder().Add("U/Page.xaml", both).Add("U/Other.xaml", winui))
        {
            var r = p.Audit();
            Assert.Equal(["U/Other.xaml", "U/Page.xaml"], r.Foreign.Select(f => f.File).Order(StringComparer.Ordinal));
            // ⚠ 兩個檔都判成 WinUI，所以兩個都只跑名稱（那兩個 <Button/> 的確沒有名稱）
            Assert.Equal(["U/Other.xaml", "U/Page.xaml"], r.NamesOnly.Order(StringComparer.Ordinal));
        }

        // 鄰居是 WPF → 留在 WPF（⚠ 這個方向也要測：不然「全部放過」也會讓上面那一條綠）
        using (var p = new Folder().Add("W/Page.xaml", both).Add("W/Other.xaml", wpf))
        {
            var r = p.Audit();
            Assert.Empty(r.Foreign);
            Assert.Empty(r.NamesOnly);          // 留在 WPF → 十四種規則全跑，不是「只跑名稱」
            Assert.Equal(2, r.Findings.Count);
        }

        // 沒有鄰居可問 → 還是 WPF。那是「預設」，不是「判定」
        using (var p = new Folder().Add("Page.xaml", both))
        {
            var r = p.Audit();
            Assert.Empty(r.Foreign);
            Assert.Empty(r.NamesOnly);
            Assert.Single(r.Findings);
        }
    }

    [Fact] // ⚠ .axaml 是 Avalonia 的慣用副檔名。只收 .xaml 的時候，一個真正的 Avalonia 專案
           // 在這支工具眼裡是「找不到 XAML 檔」—— 而那句話跟「你把路徑打錯了」長得一模一樣。
           // 憲法第 2 條要分開的兩件事裡，「工具沒看到」也包括「工具沒去找」
    public void Avalonias_own_file_extension_is_scanned_and_named()
    {
        using var p = new Folder().Add("Views/MainWindow.axaml", "<Window xmlns=\"https://github.com/avaloniaui\"><Button Content=\"x\"/></Window>");
        var r = p.Audit();

        Assert.Equal(["Views/MainWindow.axaml"], r.Foreign.Select(f => f.File));
        Assert.Equal(1, r.Files);
        // 點名了，但一條規則都沒套：這裡的名稱規則是對 WPF 實查出來的
        Assert.Empty(r.Findings);
    }

    [Fact] // 一個 WPF 專案不會有 .axaml，所以多收這個副檔名不該動到 WPF 的答案
    public void Adding_the_avalonia_extension_does_not_change_a_wpf_project()
    {
        const string wpf = "<Window xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\"><Button Content=\"x\"/></Window>";
        using var p = new Folder().Add("MainWindow.xaml", wpf);
        var r = p.Audit();

        Assert.Empty(r.Foreign);
        Assert.Equal(1, r.Files);
    }

    [Theory]
    [InlineData("Views/MainWindow.axaml")]
    [InlineData("Views/MainWindow.xaml")]
    public void Both_extensions_count_as_xaml_files(string path)
    {
        using var p = new Folder().Add(path, "<Window xmlns=\"https://github.com/avaloniaui\"><Button Content=\"x\"/></Window>");
        Assert.Equal(1, p.Audit().Files);
    }

    [Theory] // ⚠ 坑 99：根元素帶前綴的時候 root.Name.NamespaceName 是 clr-namespace: 那一個，
             // 所以原本三個 Contains 一個都不中 → 判成 WPF 而且 Marked，鄰居投票也救不回來。
             // 真的在語料上開火、而且開在 fail 級：imageglass 兩筆 finding（含一筆會擋別人 PR 的
             // input-no-name）全部來自 <ui:PhControl> 根的 .axaml，報告裡一個字都沒提 Avalonia
             // —— 假紅燈，憲法唯一不容忍的方向。
             // ⚠ 兩個 InlineData 的內容逐字相同，只差根元素的前綴：差別只能是前綴造成的。
             // 自訂根元素（UserControl 的子類別當基底頁面）在 Avalonia 很常見，不是邊角案例：
             // 語料 55 個專案裡宣告 avaloniaui 預設命名空間的 2222 個檔，61 個根元素帶前綴。
    [InlineData("<Window xmlns=\"https://github.com/avaloniaui\" xmlns:c=\"clr-namespace:A\"><TextBox/></Window>")]
    [InlineData("<c:BaseWindow xmlns=\"https://github.com/avaloniaui\" xmlns:c=\"clr-namespace:A\"><TextBox/></c:BaseWindow>")]
    public void The_declared_default_namespace_names_the_dialect_whatever_prefix_the_root_carries(string xaml)
    {
        using var p = new Folder().Add("Views/Page.axaml", xaml);
        var r = p.Audit();

        Assert.Equal(["Views/Page.axaml"], r.Foreign.Select(f => f.File));
        Assert.Equal("Avalonia", r.Foreign[0].Dialect);
        Assert.Empty(r.Findings);   // 點名、不稽核
    }

    [Fact] // 另一半：根元素的**前綴**綁到框架的命名空間，而這個檔沒有宣告預設 xmlns。
           // ⚠ 語料 55 個專案、8321 個 XAML 檔裡這種寫法 **0 個**，所以這一條不是實查逼出來的 ——
           //   留著的理由是方向：少了它，這種檔會被當成 WPF 稽核，而那是**假紅燈**那一邊。
           //   而且它一個位元都不放寬（根元素真的就住在那個框架的命名空間裡）。
           // ⚠ 沒有這條測試的話，DialectOf 的第一行是**沒人守的**：不帶前綴的根元素兩行都會中，
           //   所以拿掉第一行照樣全綠（2026-12-16 實際變異過，3381 條一條都沒紅）。
    public void A_root_whose_own_prefix_is_the_framework_namespace_is_named_too()
    {
        using var p = new Folder().Add("Views/Page.axaml", "<av:Window xmlns:av=\"https://github.com/avaloniaui\"><TextBox/></av:Window>");
        var r = p.Audit();

        Assert.Equal(["Views/Page.axaml"], r.Foreign.Select(f => f.File));
        Assert.Equal("Avalonia", r.Foreign[0].Dialect);
        Assert.Empty(r.Findings);
    }

    [Theory]
    [InlineData("<Window")]
    [InlineData("")]
    [InlineData("\0\0\0")]
    [InlineData("<!DOCTYPE x [<!ENTITY a SYSTEM \"file:///etc/passwd\">]><x>&a;</x>")]
    public void Unparseable_files_are_listed(string content)
    {
        using var p = Kit.Good().Add("Good2.xaml", Kit.Window("<Button Content=\"ok\"/>")).Add("Broken.xaml", content);
        var (exit, output, _) = p.Run("audit", p.Root);
        Assert.Equal(0, exit);
        Assert.Contains("could not parse Broken.xaml", output);
    }
}
