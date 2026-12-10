// 資源查找：這次執行，這個控制項引用的資源鍵真的解析到東西了嗎。
//
// 為什麼值得量：靜態掃描看得到「有人引用了這個鍵」與「我們找得到的字典裡有沒有這個鍵」，
// 看不到「這個 App 真的跑起來的時候那一次查找解析到什麼」。XamlKeys 的畫面入口（xamlkeys screen）
// 早就寫好，但到今天沒有任何產出端寫過 resourceLookups 那一段。
//
// ⚠ 這一段跟顏色、文字那兩段有一個關鍵差別：**它有一個會擋版的狀態。**
// XamlKeys 把 NotFound 收成 RecordedViolation（擋版），Found 與 Unknown 都只計數。
// 所以這裡最危險的錯誤不是漏報，是捏造一筆 NotFound —— 那會讓一個綠燈變紅燈，
// 而紅燈的原因是我們自己的沙箱少了一份字典。
//
// 實查過、反過來做就會說謊的四件事：
//
//   1. 沙箱的資源環境不等於專案的。Cleaner 的 LoadDictionary 遇到 Source 在這個專案裡找不到的字典
//      （指到別的組件、產生出來的檔案），**原本默默往下走**，一行紀錄都沒有；主題解析失敗也只在
//      verbose 印一行。那表示「這個鍵查不到」完全分不出是專案缺還是我們缺。
//      現在記進 Cleaner.UnloadedDictionaries，有一個，那次執行的查找就全部回 Unknown。
//
//   2. 程式碼也會塞資源。換主題幾乎都是 code-behind 幹的（MergedDictionaries.Add、Resources[k] = v、
//      SetResourceReference）。那些鍵在 XAML 裡看不到，而沙箱不跑 code-behind。
//      專案裡只要有一個檔案碰這些 API，資源環境就不是我們能斷言完整的 —— 一樣全部 Unknown。
//      這是坑 20「沒人合併的資源字典」的同一條，只是這次方向相反：那邊怕說「套不到」，這邊怕說「找不到」。
//
//   3. 搬過範本的畫面不能算。Cleaner 為了量得到範本裡的名稱會把 DataTemplate 搬到合成宿主（坑 78）。
//      WPF 的資源查找是沿著樹往上走的，位置被我們改過，查找路徑就不是真的那一條 —— 全部 Unknown。
//
//   4. 查找的單位是「某一次查找」，不是「那個鍵」。同一個鍵在淺色查到、深色查不到時要指著深色那一次
//      （XamlKeys 的 RecordedViolation 刻意不跨主題合併）。所以這裡一個控制項一組，不去重成全域清單。
//
// 範圍：元素自己的屬性，加上套在它身上的**樣式鏈的 Setter 與自訂範本**。
// 第一版只收了自己的屬性 —— 實跑 Cornea 的結果是 61 個控制項、0 次查找，因為真的 App 的筆刷
// 幾乎都寫在樣式裡。那樣不說謊（全部記成「這次沒走到任何查找」），但也什麼都沒交。
//
// 樣式那一半有一條線不能越過：`ChainsOf` 可能回好幾條鏈（同名鍵多個定義、答案不一致），
// 或鏈的某一段在專案外（`Unknown`）。那種時候「這個控制項會不會查這個鍵」本身就不確定，
// 把它記成一次查找、而且可能記成 NotFound，就是替別人填答案。所以只有**剛好一條、而且完整**
// 的鏈才收樣式的鍵；其餘只收元素自己的屬性，並且計數印出來。
//
// 屬性元素形式（<Button.Background><StaticResource …/></Button.Background>）**收，但一律記 Unknown**。
//
// 以前整個不收。那句「少收不會說謊」對了一半：沒收到的鍵變成 KeyNeverObserved，那確實只是 gap。
// 但一個控制項的**所有**資源引用都寫成屬性元素的時候，它拿到的是空陣列 —— 而空陣列在 XamlKeys
// 那邊是 NoLookupReached，意思是「這次執行這個控制項一次查找都沒走到」。**那是一句斷言，不是 gap**，
// 而且是假的。2026-12-10 在語料裡找到這個形狀：xamlbehaviors 的 CheckBox 唯一的資源引用就是
// <CheckBox.Style><StaticResource ResourceKey="CheckBoxStyle"/></CheckBox.Style>。
//
// ⚠ 所以這裡只做「不要再斷言」，**不做解析**：鍵記下來、狀態一律 Unknown，絕不呼叫 TryFindResource。
//   理由是語料實查的分佈（scripts/corpus-markup-shape.mjs，49 個公開專案、6088 個 XAML 檔）——
//   資源標記當成子元素的寫法有五種意思，而「真的是這個控制項的一次屬性查找」只有四筆：
//
//     <Window.FontFamily><StaticResource …/>        真的是一次屬性查找        4 筆 / 3 個專案
//     <Setter.Value><StaticResource …/>             樣式 Setter 的值          0 筆（4325 個 Setter.Value 裡）
//     <X.Resources><StaticResource x:Key=…/>        資源**定義**（別名）      2 筆 —— 不是查找，排除
//     <ModelVisual3D.Children><StaticResource …/>   往集合裡塞元素            4 筆 / 1 個專案
//     <DiscreteObjectKeyFrame.Value><StaticResource…/> 動畫關鍵影格的值        4 筆 / 1 個專案
//
//   要分對這五種才敢解析，而分錯的代價是**捏造一筆 NotFound**（擋版）—— 檔頭第二段講的那個最危險
//   的錯誤。為四筆語料證據去冒那個險不划算。Unknown 永遠不擋版，所以這條路沒有假紅燈。
//
// ⚠ Setter.Value 那一格是 0，但這裡還是收了它（PropertyElementKeys(setter)）。它在是因為**形狀一樣**，
//   不是因為語料要求 —— 收它不會多出任何風險（一律 Unknown），而固定案例守得住。不要因為「語料是 0」
//   就把它拿掉：真 App 的筆刷都在 ControlTemplate 裡，而範本那條路走的是每一層的 attribute，
//   所以 0 是「這個洞剛好很小」，不是「沒有人用樣式」。
//
// ⚠ 只看屬性元素的**直接子元素**，不往下遞迴。<StackPanel.Children> 底下是別人的控制項，
//   它們的查找是它們自己的 —— 往下走就是把別人的鍵記到這個控制項頭上。

using System.IO;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Media;
using System.Xml.Linq;
using XamlA11y.Core.Analysis;
using XamlA11y.Core.Xaml;

namespace UiaOracle;

internal static partial class WindowCheck
{
    /// <summary>這次執行，沙箱的資源環境能不能拿來斷言「這個鍵不存在」。</summary>
    /// <param name="Complete">true 才可以寫 NotFound。false 的時候每一次查找都是 Unknown。</param>
    /// <param name="Why">不完整的理由，印在摘要裡 —— 不能是「安靜地退讓」。</param>
    internal sealed record ResourceEnvironment(bool Complete, string Why);

    /// <summary>
    /// 專案層級的那一半：程式碼有沒有碰資源。一個專案算一次，所以跟畫面無關。
    /// 找到的是「碰過」不是「碰壞」—— 我們只需要知道「不能斷言完整」。
    /// </summary>
    internal static ResourceEnvironment CodeEnvironment(string root)
    {
        // 這五個是真的會改變查找結果的 API。FindResource／TryFindResource 只是讀，
        // 但出現它們通常代表鍵名是在程式碼裡組出來的，靜態與沙箱都看不到。
        string[] markers = ["MergedDictionaries", "SetResourceReference", ".Resources[", "FindResource", "Application.LoadComponent"];
        IEnumerable<string> files;
        try
        {
            files = Directory.EnumerateFiles(root, "*.cs", SearchOption.AllDirectories)
                .Concat(Directory.EnumerateFiles(root, "*.vb", SearchOption.AllDirectories))
                // 建置產物不算。⚠ 一定要對「相對於專案根」的路徑判斷：固定案例自己就住在
                // bin/Release/.../fixtures 底下，拿絕對路徑比會把整個固定案例濾掉（實際踩過，
                // check-export 跟手跑同一個資料夾得到相反的答案）。
                .Where(f => !Skip(Path.GetRelativePath(root, f)));
        }
        catch (Exception ex) { return new ResourceEnvironment(false, "could not read the project's source files: " + ex.GetBaseException().Message.Split('\n')[0]); }

        foreach (var file in files)
        {
            string text;
            try { text = File.ReadAllText(file); } catch (Exception) { return new ResourceEnvironment(false, "could not read " + Path.GetFileName(file)); }
            // 註解裡、字串裡提到也算。坑 20 的同一條做法（「程式碼提到檔名的當成看得到」）：
            // 多算會讓結果變成 Unknown，那是安全的方向；少算會讓我們敢說 NotFound，那不是。
            var code = text;
            foreach (var marker in markers)
                if (code.Contains(marker, StringComparison.Ordinal))
                    return new ResourceEnvironment(false, $"{Path.GetFileName(file)} uses {marker.TrimStart('.')}, so code adds or replaces resources this sandbox never runs");
        }
        return new ResourceEnvironment(true, "");
    }

    private static bool Skip(string relative)
    {
        var parts = relative.Split([Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar]);
        return parts.Any(p => p.Equals("obj", StringComparison.OrdinalIgnoreCase) || p.Equals("bin", StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    /// 屬性元素形式寫出來的資源鍵：<c>&lt;Button.Background&gt;&lt;StaticResource ResourceKey="Foo"/&gt;&lt;/…&gt;</c>。
    ///
    /// ⚠ 只看屬性元素的**直接子元素**（見檔頭）。<c>.Resources</c> 排除：那裡面是資源**定義**，
    ///   把定義記成查找是記錯了種類，不只是記多了。
    /// </summary>
    private static IEnumerable<string> PropertyElementKeys(XElement owner)
    {
        foreach (var property in owner.Elements())
        {
            var local = property.Name.LocalName;
            var dot = local.IndexOf('.');
            if (dot < 0) continue;                                   // 不是屬性元素，是子控制項
            if (local.AsSpan(dot + 1).SequenceEqual("Resources")) continue;
            foreach (var child in property.Elements())
                if (IsResourceMarkup(child.Name.LocalName) && (string?)child.Attribute("ResourceKey") is { Length: > 0 } key)
                    if (!key.Contains('\r') && !key.Contains('\n'))
                        yield return key;
        }
    }

    /// <summary>標籤名是不是資源標記。前綴已經被 LocalName 去掉了（<c>ui:StaticResource</c> 也算）。</summary>
    private static bool IsResourceMarkup(string local) => local is
        "StaticResource" or "DynamicResource" or "ThemeResource"
        or "StaticResourceExtension" or "DynamicResourceExtension" or "ThemeResourceExtension";

    /// <summary>
    /// 一個畫面的資源查找。回 null 表示這個畫面整段不寫（格式第 1.9 條：整段不在 ≠ 採集失敗）。
    /// </summary>
    private static Dictionary<string, JsonArray>? CaptureLookups(
        Project project, Loaded loaded, IEnumerable<(XElement Element, string Id)> ids, ResourceEnvironment code, ExportTally t)
    {
        // 這個畫面自己的兩道：沙箱少載了字典，或我們搬過範本。
        var why = code.Complete ? "" : code.Why;
        if (loaded.UnloadedDictionaries.Count > 0)
            why = "the sandbox could not load " + string.Join(", ", loaded.UnloadedDictionaries.Order(StringComparer.Ordinal).Take(3));
        else if (loaded.Hoisted.Count > 0)
            why = "templates were hoisted, so the lookup path up the tree is not the app's";
        var complete = why.Length == 0;
        if (!complete) t.LookupEnvironmentIncomplete++;

        var live = new Dictionary<string, FrameworkElement>(StringComparer.Ordinal);
        foreach (var element in VisualDescendants(loaded.Window).OfType<FrameworkElement>())
            if (AutomationProperties.GetAutomationId(element) is { Length: > 0 } id)
                live.TryAdd(id, element);

        var result = new Dictionary<string, JsonArray>(StringComparer.Ordinal);
        foreach (var (element, id) in ids)
        {
            // 同一個元素上同一個鍵引用兩次（Background 與 BorderBrush 都用它）是兩次查找，
            // 但結果一定一樣，所以去重；跨控制項不去重（上面第 4 條）。
            var markup = element.Attributes().Select(a => a.Value).ToList();
            // 屬性元素形式的鍵**分開收**：它們一律 Unknown，不走下面那段解析（見檔頭）。
            var unread = PropertyElementKeys(element).ToList();
            // 樣式鏈：剛好一條、而且沒有看不到的段落，才算得準。
            var chains = project.Styles.ChainsOf(element);
            if (chains is [{ Unknown: null } chain])
            {
                foreach (var setter in chain.Styles.SelectMany(st => st.Setters.Values))
                {
                    markup.AddRange(setter.Attributes().Select(a => a.Value));
                    // <Setter Property="Background"><Setter.Value><StaticResource …/></Setter.Value></Setter>
                    unread.AddRange(PropertyElementKeys(setter));
                }
                // 自訂範本裡的查找也是這個控制項的（範本零件的筆刷就長在那裡）。
                if (project.Styles.TemplateOfChain(chain) is { Kind: TemplateKind.Custom, Template: { } tmpl })
                {
                    markup.AddRange(tmpl.DescendantsAndSelf().SelectMany(e => e.Attributes()).Select(a => a.Value));
                    // ⚠ 範本的每一層都要問一次：<Path.Data><StaticResource …/></Path.Data> 長在範本裡面
                    //   （語料實查：wpfsamples 的 ThumbViewer 就是這樣寫的）。
                    unread.AddRange(tmpl.DescendantsAndSelf().SelectMany(PropertyElementKeys));
                }
            }
            else if (chains.Count > 0) t.LookupStyleSkipped++;

            var keys = markup
                .Select(Markup.ResourceKey)
                .OfType<string>()
                .Where(k => !k.Contains('\r') && !k.Contains('\n'))   // 格式的 key 不收換行
                .Distinct(StringComparer.Ordinal)
                .Order(StringComparer.Ordinal)
                .ToList();

            // 屬性元素的鍵：同一個鍵兩種寫法都出現過的話，解析得出來的那一筆才算，這裡不重複寫。
            var unreadKeys = unread
                .Distinct(StringComparer.Ordinal)
                .Where(k => !keys.Contains(k, StringComparer.Ordinal))
                .Order(StringComparer.Ordinal)
                .ToList();

            var array = new JsonArray();
            foreach (var key in keys)
            {
                string state;
                // 這個控制項不在視覺樹裡（沒渲染）：查找根本沒機會發生 —— 也算 Unknown，
                // 而且要跟「環境不完整」分開數，不然摘要的數字加不起來。
                if (!live.TryGetValue(id, out var target)) { state = "Unknown"; t.LookupUnknown++; t.LookupNotInTree++; }
                else
                {
                    object? found;
                    try { found = target.TryFindResource(key); }
                    catch (Exception) { found = null; }   // 鍵是物件、查找自己丟例外：我們不知道
                    if (found is not null) { state = "Found"; t.LookupFound++; }
                    else if (complete) { state = "NotFound"; t.LookupNotFound++; }
                    else { state = "Unknown"; t.LookupUnknown++; }
                }
                array.Add(new JsonObject { ["key"] = key, ["result"] = new JsonObject { ["state"] = state } });
            }
            // 讀不懂寫法的那些：記下鍵、狀態 Unknown。這一筆的作用就是讓陣列不是空的 ——
            // 空陣列會被讀成「一次查找都沒走到」，而那是假的。
            foreach (var key in unreadKeys)
            {
                array.Add(new JsonObject { ["key"] = key, ["result"] = new JsonObject { ["state"] = "Unknown" } });
                t.LookupUnknown++;
                t.LookupPropertyElement++;
            }

            // 空陣列是有意義的：「這個控制項這次執行一次查找都沒走到」（XamlKeys 的 NoLookupReached），
            // 跟「這支匯出端不記查找」（整段不在）是兩件事。
            result[id] = array;
            if (array.Count == 0) t.LookupNone++;
        }

        if (!complete) t.LookupWhy = why;
        return result;
    }
}
