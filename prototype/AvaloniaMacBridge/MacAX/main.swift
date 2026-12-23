// 用法：MacAX <pid> <輸出檔>。從 macOS 的無障礙介面（AX）讀那個程式的視窗樹：
// AXIdentifier 以 P_ 開頭的元素（= Avalonia 探針的 Name）各印一列，底下 4 層也印（看 VoiceOver 在名稱空的時候會往下找到什麼）。
// 需要「輔助使用」權限；沒有的話寫 untrusted、exit 3（系統會跳出要求權限的對話框）。
import ApplicationServices
import Foundation

let args = CommandLine.arguments
guard args.count == 3, let pid = pid_t(args[1]) else { fputs("usage: MacAX <pid> <out>\n", stderr); exit(2) }
let outPath = args[2]
let opts = [kAXTrustedCheckOptionPrompt.takeUnretainedValue() as String: true] as CFDictionary
guard AXIsProcessTrustedWithOptions(opts) else {
    try? "untrusted\n".write(toFile: outPath, atomically: true, encoding: .utf8)
    exit(3)
}

func attr(_ e: AXUIElement, _ n: String) -> CFTypeRef? {
    var v: CFTypeRef?
    return AXUIElementCopyAttributeValue(e, n as CFString, &v) == .success ? v : nil
}
func str(_ e: AXUIElement, _ n: String) -> String? {
    guard let v = attr(e, n) else { return nil }
    if CFGetTypeID(v) == CFStringGetTypeID() { return (v as! String) }
    if CFGetTypeID(v) == CFBooleanGetTypeID() { return CFBooleanGetValue((v as! CFBoolean)) ? "true" : "false" }
    if CFGetTypeID(v) == CFNumberGetTypeID() { return (v as! NSNumber).stringValue }
    if CFGetTypeID(v) == CFAttributedStringGetTypeID() { return (v as! NSAttributedString).string }
    return "<\(CFCopyTypeIDDescription(CFGetTypeID(v)) as String)>"
}
func show(_ s: String?) -> String {
    guard let s, !s.isEmpty else { return "-" }
    var r = ""
    for u in s.unicodeScalars {
        if u.value < 0x21 || u.value > 0x7E || u == "|" { r += String(format: "U+%04X", u.value) } else { r.unicodeScalars.append(u) }
    }
    return r
}
func kids(_ e: AXUIElement) -> [AXUIElement] { (attr(e, kAXChildrenAttribute) as? [AXUIElement]) ?? [] }
func settable(_ e: AXUIElement, _ n: String) -> Bool {
    var b: DarwinBoolean = false
    return AXUIElementIsAttributeSettable(e, n as CFString, &b) == .success && b.boolValue
}
func titleUI(_ e: AXUIElement) -> String {
    guard let v = attr(e, kAXTitleUIElementAttribute), CFGetTypeID(v) == AXUIElementGetTypeID() else { return "-" }
    let t = v as! AXUIElement
    return show(str(t, kAXValueAttribute) ?? str(t, kAXTitleAttribute) ?? str(t, kAXDescriptionAttribute))
}
func row(_ e: AXUIElement, _ tag: String, _ id: String, _ depth: Int) -> String {
    [tag, id, String(depth),
     show(str(e, kAXRoleAttribute)), show(str(e, kAXSubroleAttribute)),
     "title=" + show(str(e, kAXTitleAttribute)), "desc=" + show(str(e, kAXDescriptionAttribute)),
     "value=" + show(str(e, kAXValueAttribute)), "help=" + show(str(e, kAXHelpAttribute)),
     "ph=" + show(str(e, kAXPlaceholderValueAttribute)), "titleui=" + titleUI(e),
     "focusable=" + String(settable(e, kAXFocusedAttribute)), "axid=" + show(str(e, "AXIdentifier"))]
        .joined(separator: "|")
}

var lines: [String] = []
var visited = 0
func sub(_ e: AXUIElement, _ id: String, _ depth: Int) {
    guard depth <= 4 else { return }
    for k in kids(e) { lines.append(row(k, "sub", id, depth)); sub(k, id, depth + 1) }
}
func walk(_ e: AXUIElement, _ depth: Int) {
    visited += 1
    guard depth < 80 else { return }
    if let id = str(e, "AXIdentifier"), id.hasPrefix("P_") {
        lines.append(row(e, "ax", id, 0))
        sub(e, id, 1)
    }
    for k in kids(e) { walk(k, depth + 1) }
}
let app = AXUIElementCreateApplication(pid)
AXUIElementSetMessagingTimeout(app, 10)
let windows = (attr(app, kAXWindowsAttribute) as? [AXUIElement]) ?? []
lines.insert("# MacAX pid \(pid) windows \(windows.count)", at: 0)
for w in windows { walk(w, 0) }
lines.append("# visited \(visited)")
try! (lines.joined(separator: "\n") + "\n").write(toFile: outPath, atomically: true, encoding: .utf8)
