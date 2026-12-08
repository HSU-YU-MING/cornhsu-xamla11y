import AppKit

final class FixtureButton: NSButton {
    var skipKeyboard = false
    var ignoreReturn = false

    override var acceptsFirstResponder: Bool { !skipKeyboard && super.acceptsFirstResponder }

    override func keyDown(with event: NSEvent) {
        if event.keyCode == 36 || event.keyCode == 76 {
            if !ignoreReturn { performClick(nil) }
            return
        }
        super.keyDown(with: event)
    }
}

final class DialogFixture: NSObject, NSApplicationDelegate {
    let variant: String
    let owner = NSWindow(contentRect: NSRect(x: 240, y: 360, width: 330, height: 130),
                         styleMask: [.titled, .closable], backing: .buffered, defer: false)
    let dialog = NSPanel(contentRect: NSRect(x: 260, y: 380, width: 330, height: 130),
                         styleMask: [.titled], backing: .buffered, defer: false)
    let opener = FixtureButton()
    let other = FixtureButton()
    let close = FixtureButton()
    let primary = FixtureButton()
    var applications = 0

    init(variant: String) { self.variant = variant }

    func applicationDidFinishLaunching(_ notification: Notification) {
        owner.title = "Recording oracle"
        dialog.title = "Settings"
        owner.isReleasedWhenClosed = false
        add(opener, id: "open", title: "Open settings", to: owner, x: 30, action: #selector(openDialog))
        add(other, id: "other", title: "Other", to: owner, x: 180, action: nil)
        add(close, id: "cancel", title: "Close", to: dialog, x: 30, action: #selector(closeDialog))
        let label = variant == "missing-name" ? "" : "Apply"
        add(primary, id: "primary", title: "", to: dialog, x: 180, action: #selector(apply))
        primary.image = NSImage(systemSymbolName: "checkmark", accessibilityDescription: nil)
        primary.imagePosition = .imageOnly
        primary.setAccessibilityLabel(label)
        primary.skipKeyboard = variant == "unreachable"
        primary.ignoreReturn = variant == "activation-failed"
        close.nextKeyView = primary.skipKeyboard ? close : primary
        primary.nextKeyView = close
        owner.makeKeyAndOrderFront(nil)
        owner.makeFirstResponder(opener)
        NSApp.activate(ignoringOtherApps: true)
        print("Settings dialog fixture PID: \(ProcessInfo.processInfo.processIdentifier)")
    }

    func applicationShouldTerminateAfterLastWindowClosed(_ sender: NSApplication) -> Bool { true }

    @objc func openDialog() {
        owner.addChildWindow(dialog, ordered: .above)
        dialog.makeKeyAndOrderFront(nil)
        dialog.makeFirstResponder(close)
    }

    @objc func closeDialog() {
        owner.removeChildWindow(dialog)
        dialog.orderOut(nil)
        owner.makeKeyAndOrderFront(nil)
        owner.makeFirstResponder(variant == "wrong-return" ? other : opener)
    }

    @objc func apply() {
        applications += 1
        print("Apply ran \(applications) time(s)")
    }

    private func add(_ button: FixtureButton, id: String, title: String, to window: NSWindow, x: Int, action: Selector?) {
        button.frame = NSRect(x: x, y: 42, width: 115, height: 32)
        button.title = title
        button.bezelStyle = .rounded
        button.target = self
        button.action = action
        button.setAccessibilityIdentifier(id)
        window.contentView?.addSubview(button)
    }
}

let variant = CommandLine.arguments.dropFirst().first ?? "normal"
let app = NSApplication.shared
let fixture = DialogFixture(variant: variant)
app.setActivationPolicy(.regular)
app.delegate = fixture
app.run()
