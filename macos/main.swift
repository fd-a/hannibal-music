// Hannibal Music: a photoreal turntable on your Mac desktop that plays and controls Spotify / Apple Music.
// Its window is only as big as the player, so clicks anywhere else still reach the desktop and widgets.
import Cocoa
import WebKit
import ServiceManagement

final class ClickWebView: WKWebView {
    override func acceptsFirstMouse(for event: NSEvent?) -> Bool { true }
}

final class AppDelegate: NSObject, NSApplicationDelegate, WKScriptMessageHandler {
    // bundled files (player page + now-playing script) live in the app's Resources folder
    let res = Bundle.main.resourceURL!
    // optional settings: ~/Library/Application Support/Hannibal Music/settings.json
    //   {"left": 16, "top": 40, "engraving": "YOUR NAME", "albumArt": "color" | "bw"}
    let support = URL(fileURLWithPath: NSHomeDirectory() + "/Library/Application Support/Hannibal Music")
    // Apple Music artwork is cached here
    let cache = URL(fileURLWithPath: NSHomeDirectory() + "/Library/Caches/HannibalMusic")
    var win: NSWindow!
    var web: ClickWebView!
    var polling = false
    var again = false
    var nextPoll: DispatchWorkItem?

    // position on screen, in points from the top-left corner; window.json can override it without a rebuild
    var left: CGFloat = 16, top: CGFloat = 40
    var engraving: String? = nil    // nil = default text; "" = nothing engraved
    var artMode = "color"           // album art: "color" (default) or "bw"
    var moving = false
    var settingsURL: URL { support.appendingPathComponent("settings.json") }
    let w: CGFloat = 360, h: CGFloat = 301
    // empty margin around the turntable (same as PAD in config.js) so its soft shadow is never cut at the window edge.
    // left/top in settings.json stay the turntable's own corner; clicks pass through everywhere outside hitBox.
    let pad: CGFloat = 20
    let hitBox = NSRect(x: 0, y: 0, width: 344, height: 294)   // chassis + caption, from the turntable's top-left corner

    func applicationDidFinishLaunching(_ note: Notification) {
        try? FileManager.default.createDirectory(at: cache, withIntermediateDirectories: true)
        if let data = try? Data(contentsOf: settingsURL),
           let j = try? JSONSerialization.jsonObject(with: data) as? [String: Any] {
            if let l = (j["left"] as? NSNumber)?.doubleValue { left = CGFloat(l) }
            if let t = (j["top"] as? NSNumber)?.doubleValue { top = CGFloat(t) }
            if let e = j["engraving"] as? String { engraving = Self.clean(e) }
            if let a = j["albumArt"] as? String, a == "bw" { artMode = "bw" }
        }
        let scr = NSScreen.screens.first?.frame ?? NSRect(x: 0, y: 0, width: 1470, height: 956)
        let rect = NSRect(x: scr.minX + left - pad, y: scr.maxY - top - h - pad, width: w + 2 * pad, height: h + 2 * pad)
        win = NSWindow(contentRect: rect, styleMask: [.borderless], backing: .buffered, defer: false)
        win.isOpaque = false
        win.backgroundColor = .clear
        win.hasShadow = false
        win.level = NSWindow.Level(rawValue: Int(CGWindowLevelForKey(.desktopIconWindow)) + 1)
        win.collectionBehavior = [.canJoinAllSpaces, .stationary, .ignoresCycle, .fullScreenNone]
        win.acceptsMouseMovedEvents = true
        win.ignoresMouseEvents = true

        let cfg = WKWebViewConfiguration()
        cfg.userContentController.add(self, name: "cmd")
        if let e = engraving, let d = try? JSONSerialization.data(withJSONObject: [e]), let js = String(data: d, encoding: .utf8) {
            // passed as a JSON string and shown with textContent, so any text is safe
            cfg.userContentController.addUserScript(WKUserScript(source: "window.VP_ENGRAVING = \(js)[0];", injectionTime: .atDocumentStart, forMainFrameOnly: true))
        }
        cfg.userContentController.addUserScript(WKUserScript(source: "window.VP_ART_MODE = \"\(artMode == "bw" ? "bw" : "color")\";", injectionTime: .atDocumentStart, forMainFrameOnly: true))
        web = ClickWebView(frame: NSRect(x: 0, y: 0, width: w + 2 * pad, height: h + 2 * pad), configuration: cfg)
        web.setValue(false, forKey: "drawsBackground")
        let page = res.appendingPathComponent("VinylPlayer")
        web.loadFileURL(page.appendingPathComponent("index.html"), allowingReadAccessTo: page)
        win.contentView = web
        win.orderFrontRegardless()
        // clicks: only the turntable itself takes them; the shadow margin lets them through to the desktop.
        // Event-driven (no timer): a few comparisons per mouse move, and the window flag changes only at the edge.
        NSEvent.addGlobalMonitorForEvents(matching: [.mouseMoved, .leftMouseDragged, .rightMouseDown, .leftMouseDown]) { [weak self] _ in self?.updateHit() }
        NSEvent.addLocalMonitorForEvents(matching: [.mouseMoved, .mouseExited]) { [weak self] e in self?.updateHit(); return e }
        updateHit()

        for name in ["com.spotify.client.PlaybackStateChanged", "com.apple.Music.playerInfo"] {
            DistributedNotificationCenter.default().addObserver(forName: Notification.Name(name), object: nil, queue: .main) { [weak self] _ in
                DispatchQueue.main.asyncAfter(deadline: .now() + 0.15) { self?.poll() }
            }
        }
        poll()
    }

    func run(_ exe: String, _ args: [String]) -> String {
        let p = Process()
        p.executableURL = URL(fileURLWithPath: exe)
        p.arguments = args
        var env = ProcessInfo.processInfo.environment; env["HM_CACHE"] = cache.path; p.environment = env
        let pipe = Pipe()
        p.standardOutput = pipe
        p.standardError = FileHandle.nullDevice
        do { try p.run() } catch { return "" }
        let data = pipe.fileHandleForReading.readDataToEndOfFile()
        p.waitUntilExit()
        return String(data: data, encoding: .utf8) ?? ""
    }

    func poll() {
        if polling { again = true; return }
        polling = true
        let script = res.appendingPathComponent("nowplaying.sh").path
        DispatchQueue.global(qos: .utility).async {
            var out = self.run("/bin/bash", [script])
            // Apple Music artwork comes back as a cached file name: hand it to the page as a data URL
            var f = out.trimmingCharacters(in: .whitespacesAndNewlines).components(separatedBy: "\u{1F}")
            if f.count > 5, f[5].range(of: "^cover-[0-9A-Fa-f]{1,32}\\.jpg$", options: .regularExpression) != nil, let d = try? Data(contentsOf: self.cache.appendingPathComponent(f[5])) {
                f[5] = "data:image/jpeg;base64," + d.base64EncodedString(); out = f.joined(separator: "\u{1F}")
            }
            DispatchQueue.main.async {
                self.polling = false
                // Spotify/Music announce every change themselves (see observers), so polling is only a slow safety net
                let state = out.split(separator: "\u{1F}", omittingEmptySubsequences: false)
                var delay = state.count > 1 && state[1] == "playing" ? 5.0 : (state.first.map { $0.hasPrefix("none") } ?? true) ? 15.0 : 10.0
                if self.again { self.again = false; delay = 0.2 }
                self.nextPoll?.cancel()
                let item = DispatchWorkItem { [weak self] in self?.poll() }
                self.nextPoll = item
                DispatchQueue.main.asyncAfter(deadline: .now() + delay, execute: item)
                guard let data = try? JSONSerialization.data(withJSONObject: [out]),
                      let json = String(data: data, encoding: .utf8) else { return }
                self.web.evaluateJavaScript("window.update && window.update(\(json)[0])", completionHandler: nil)
            }
        }
    }

    func userContentController(_ ucc: WKUserContentController, didReceive message: WKScriptMessage) {
        guard let body = message.body as? [String: Any], let cmd = body["cmd"] as? String else { return }
        if cmd == "engrave" { editEngraving(); return }
        if cmd == "menu" { showMenu(); return }
        if cmd == "moveby" {   // move mode: the page sends how far the mouse moved, in points (y grows downward)
            let dx = (body["value"] as? NSNumber)?.doubleValue ?? 0, dy = (body["value2"] as? NSNumber)?.doubleValue ?? 0
            guard dx.isFinite, dy.isFinite, abs(dx) < 4000, abs(dy) < 4000 else { return }
            var f = win.frame; f.origin.x += CGFloat(dx); f.origin.y -= CGFloat(dy); win.setFrameOrigin(f.origin); return
        }
        if cmd == "moveend" { moving = false; savePosition(); updateHit(); return }
        let app = (body["app"] as? String) == "music" ? "Music" : "Spotify"
        let action: String
        switch cmd {
        case "playpause": action = "playpause"
        case "next": action = "next track"
        case "prev": action = "previous track"
        case "seek":
            let v = (body["value"] as? NSNumber)?.doubleValue ?? 0
            guard v.isFinite, v >= 0, v < 36000 else { return }
            action = String(format: "set player position to %.2f", locale: Locale(identifier: "en_US_POSIX"), v)
        case "volume":
            let v = (body["value"] as? NSNumber)?.doubleValue ?? -1
            guard v.isFinite, v >= 0, v <= 100 else { return }
            action = "set sound volume to \(Int(v.rounded()))"
        default: return
        }
        DispatchQueue.global(qos: .userInitiated).async {
            _ = self.run("/usr/bin/osascript", ["-e", "tell application \"\(app)\" to \(action)"])
            DispatchQueue.main.asyncAfter(deadline: .now() + 0.25) { self.poll() }
        }
    }
}

extension AppDelegate {
    // plain text, no control characters, at most 24 characters (Arabic, English, numbers...)
    static func clean(_ s: String) -> String {
        let kept = s.unicodeScalars.filter { !CharacterSet.controlCharacters.contains($0) && $0.properties.generalCategory != .format }
        return String(String(String.UnicodeScalarView(kept)).trimmingCharacters(in: .whitespacesAndNewlines).prefix(24))
    }

    // ---------- right-click menu ----------
    func showMenu() {
        let m = NSMenu()
        m.addItem(withTitle: "Move", action: #selector(startMove), keyEquivalent: "").target = self
        m.addItem(withTitle: "Edit engraving…", action: #selector(editEngravingItem), keyEquivalent: "").target = self
        let art = NSMenu()
        for (title, mode) in [("Color", "color"), ("Black & white", "bw")] {
            let it = art.addItem(withTitle: title, action: #selector(setArt(_:)), keyEquivalent: "")
            it.target = self; it.representedObject = mode; it.state = artMode == mode ? .on : .off
        }
        m.addItem(withTitle: "Album art", action: nil, keyEquivalent: "").submenu = art
        let login = m.addItem(withTitle: "Start at login", action: #selector(toggleLogin), keyEquivalent: "")
        login.target = self; login.state = SMAppService.mainApp.status == .enabled ? .on : .off
        m.addItem(.separator())
        m.addItem(withTitle: "Quit Hannibal Music", action: #selector(quit), keyEquivalent: "").target = self
        NSApp.activate(ignoringOtherApps: true)
        m.popUp(positioning: nil, at: NSEvent.mouseLocation, in: nil)
    }
    @objc func startMove() { moving = true; updateHit(); web.evaluateJavaScript("window.setMoveMode && window.setMoveMode(true)", completionHandler: nil) }
    @objc func setArt(_ sender: NSMenuItem) {
        artMode = (sender.representedObject as? String) == "bw" ? "bw" : "color"
        writeSettings(["albumArt": artMode])
        web.evaluateJavaScript("window.setArtMode && window.setArtMode(\"\(artMode)\")", completionHandler: nil)
    }
    // take clicks only while the mouse is over the turntable or its caption (or while moving it)
    func updateHit() {
        guard let win = win else { return }
        let p = NSEvent.mouseLocation, f = win.frame
        let x = p.x - f.minX - pad, y = f.maxY - p.y - pad          // from the turntable's top-left corner
        let inside = moving || hitBox.contains(NSPoint(x: x, y: y))
        if win.ignoresMouseEvents == inside { win.ignoresMouseEvents = !inside }
    }
    @objc func editEngravingItem() { editEngraving() }
    @objc func quit() { NSApp.terminate(nil) }
    @objc func toggleLogin() {
        do {
            if SMAppService.mainApp.status == .enabled { try SMAppService.mainApp.unregister() } else { try SMAppService.mainApp.register() }
        } catch {
            let a = NSAlert(); a.messageText = "Start at login"
            a.informativeText = "macOS did not allow it: \(error.localizedDescription)\nYou can add Hannibal Music in System Settings › General › Login Items."
            NSApp.activate(ignoringOtherApps: true); a.runModal()
        }
    }

    // after a move: remember where the player is (points from the screen's top-left corner)
    func savePosition() {
        let scr = NSScreen.screens.first?.frame ?? NSRect(x: 0, y: 0, width: 1470, height: 956)
        left = win.frame.minX + pad - scr.minX; top = scr.maxY - win.frame.maxY + pad
        writeSettings(["left": Double(left), "top": Double(top)])
    }
    func writeSettings(_ changes: [String: Any]) {
        var j = ((try? JSONSerialization.jsonObject(with: Data(contentsOf: settingsURL))) as? [String: Any]) ?? [:]
        for (k, v) in changes { j[k] = v }
        try? FileManager.default.createDirectory(at: support, withIntermediateDirectories: true)
        if let d = try? JSONSerialization.data(withJSONObject: j, options: [.prettyPrinted]) { try? d.write(to: settingsURL, options: .atomic) }
    }

    // double-click on the engraving: a small text box, saved to settings.json so it survives restarts
    func editEngraving() {
        let alert = NSAlert()
        alert.messageText = "Engraving"
        alert.informativeText = "Text engraved on the turntable (up to 24 characters). Leave it empty to show nothing."
        let field = NSTextField(frame: NSRect(x: 0, y: 0, width: 260, height: 24))
        field.stringValue = engraving ?? "HANNIBAL MUSIC"
        field.placeholderString = "Your name, a number, anything"
        alert.accessoryView = field
        alert.addButton(withTitle: "Save")
        alert.addButton(withTitle: "Cancel")
        alert.window.initialFirstResponder = field
        NSApp.activate(ignoringOtherApps: true)
        guard alert.runModal() == .alertFirstButtonReturn else { return }
        let text = Self.clean(field.stringValue)
        engraving = text
        writeSettings(["engraving": text])
        if let d = try? JSONSerialization.data(withJSONObject: [text]), let js = String(data: d, encoding: .utf8) {
            web.evaluateJavaScript("window.setEngraving && window.setEngraving(\(js)[0])", completionHandler: nil)
        }
    }
}

let app = NSApplication.shared
let delegate = AppDelegate()
app.delegate = delegate
app.setActivationPolicy(.accessory)
app.run()
