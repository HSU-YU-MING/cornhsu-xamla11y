import ApplicationServices
import Foundation

// Read native observations from a test application that is already running.
let args = CommandLine.arguments
guard args.count == 3, let pid = pid_t(args[1]), pid > 0 else {
    fputs("usage: swift observe.swift <pid> <accessibility-identifier>\n", stderr)
    exit(2)
}

guard AXIsProcessTrusted() else {
    fputs("Accessibility access is required for the observation process.\n", stderr)
    exit(3)
}

struct ReadError: Error {
    let attribute: String
    let status: AXError
}

func read(_ element: AXUIElement, _ attribute: String) throws -> CFTypeRef? {
    var value: CFTypeRef?
    let status = AXUIElementCopyAttributeValue(element, attribute as CFString, &value)
    if status == .noValue { return nil }
    guard status == .success else { throw ReadError(attribute: attribute, status: status) }
    return value
}

func string(_ element: AXUIElement, _ attribute: String) throws -> String? {
    do { return try read(element, attribute) as? String }
    catch let error as ReadError where error.status == .attributeUnsupported { return nil }
}

struct ElementIdentity: Hashable {
    let element: AXUIElement

    static func == (left: Self, right: Self) -> Bool { CFEqual(left.element, right.element) }
    func hash(into hasher: inout Hasher) { hasher.combine(CFHash(element)) }
}

func find(_ root: AXUIElement, identifier: String) throws -> AXUIElement? {
    var pending = [root]
    var seen = Set<ElementIdentity>()
    while let node = pending.popLast() {
        if !seen.insert(ElementIdentity(element: node)).inserted { continue }
        guard seen.count <= 10_000 else { throw ReadError(attribute: "tree", status: .failure) }
        if try string(node, kAXIdentifierAttribute) == identifier { return node }
        do {
            let children = try read(node, kAXChildrenAttribute) as? [AXUIElement] ?? []
            pending.append(contentsOf: children.reversed())
        } catch let error as ReadError where error.status == .attributeUnsupported {
            continue
        }
    }
    return nil
}

do {
    let app = AXUIElementCreateApplication(pid)
    guard let node = try find(app, identifier: args[2]) else {
        throw ReadError(attribute: kAXIdentifierAttribute, status: .noValue)
    }
    let focusValue = try read(app, kAXFocusedUIElementAttribute)
    var focused: String?
    if let focusValue, CFGetTypeID(focusValue) == AXUIElementGetTypeID() {
        focused = try string(focusValue as! AXUIElement, kAXIdentifierAttribute)
    }
    let attributes: [(String, String)] = [
        ("role", kAXRoleAttribute), ("title", kAXTitleAttribute), ("description", kAXDescriptionAttribute)
    ]
    var result: [String: Any] = ["identifier": args[2], "focusedIdentifier": focused.map { $0 as Any } ?? NSNull()]
    for (key, attribute) in attributes {
        result[key] = try string(node, attribute).map { $0 as Any } ?? NSNull()
    }
    let json = try JSONSerialization.data(withJSONObject: result, options: [.prettyPrinted, .sortedKeys])
    FileHandle.standardOutput.write(json)
    print()
} catch {
    fputs("AX observation failed: \(error)\n", stderr)
    exit(3)
}
