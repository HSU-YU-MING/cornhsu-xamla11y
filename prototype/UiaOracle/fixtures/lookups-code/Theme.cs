// 這個檔案存在的唯一目的：讓資源環境變成「不能斷言完整」。
// 換主題幾乎都是這樣做的，而沙箱不跑 code-behind —— 它加進來的鍵我們看不到，
// 所以「查不到」不能說成 NotFound。整份 lookups-code 的查找都該是 Unknown。
namespace Fixture;

internal static class Theme
{
    public static void Apply(System.Windows.Application app, System.Uri source)
    {
        app.Resources.MergedDictionaries.Add(new System.Windows.ResourceDictionary { Source = source });
    }
}
