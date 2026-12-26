import AppKit
import Combine
import ServiceManagement

private struct FailableStyle: Decodable {
    let value: Style?
    init(from decoder: Decoder) throws {
        let c = try decoder.singleValueContainer()
        value = (try? c.decode(Style.self))?.sanitized()
    }
}

final class Model: ObservableObject {
    /// Tests set CATCURSOR_DIR and get their own settings, so they never touch the real ones.
    private let d = ProcessInfo.processInfo.environment["CATCURSOR_DIR"] == nil ? UserDefaults.standard : UserDefaults(suiteName: "local.catcursor.test")!
    private let file = Store.folder.appendingPathComponent("styles.json")
    @Published var custom: [Style] = [] { didSet { scheduleSave() } }
    @Published var selected: String { didSet { d.set(selected, forKey: "selected"); changed() } }
    @Published var enabled: Bool { didSet { d.set(enabled, forKey: "enabled"); onToggle?(enabled) } }
    @Published var size: Double { didSet { d.set(Self.clamp(size, 36...150, fallback: 72), forKey: "size") } }
    @Published var opacity: Double { didSet { d.set(Self.clamp(opacity, 0.3...1, fallback: 1), forKey: "opacity") } }
    @Published var hidePointer: Bool { didSet { d.set(hidePointer, forKey: "hidePointer") } }
    @Published var showDot: Bool { didSet { d.set(showDot, forKey: "showDot") } }
    @Published var hideTyping: Bool { didSet { d.set(hideTyping, forKey: "hideTyping") } }
    @Published var naps: Bool { didSet { d.set(naps, forKey: "naps") } }
    @Published var sounds: Bool { didSet { d.set(sounds, forKey: "sounds") } }
    @Published var soundVolume: Double { didSet { d.set(Self.clamp(soundVolume, 0.05...1, fallback: 0.5), forKey: "soundVolume") } }
    private static let validThemes = ["light", "dark", "system"]
    @Published var theme: String { didSet { let v = Self.validThemes.contains(theme) ? theme : "light"; d.set(v, forKey: "theme"); onTheme?(v) } }
    @Published var loginError: String?
    var onToggle: ((Bool) -> Void)?, onStyle: (() -> Void)?, onTheme: ((String) -> Void)?
    private var saving: DispatchWorkItem?

    static func clamp(_ v: Double, _ r: ClosedRange<Double>, fallback: Double) -> Double {
        v.isFinite ? min(max(v, r.lowerBound), r.upperBound) : fallback
    }

    init() {
        d.register(defaults: ["selected": "midnight", "enabled": true, "size": 72, "opacity": 1, "hidePointer": true, "showDot": true, "hideTyping": true, "naps": true, "sounds": true, "soundVolume": 0.5, "theme": "light"])
        selected = d.string(forKey: "selected") ?? "midnight"; enabled = d.bool(forKey: "enabled")
        size = Self.clamp(d.double(forKey: "size"), 36...150, fallback: 72)
        opacity = Self.clamp(d.double(forKey: "opacity"), 0.3...1, fallback: 1)
        hidePointer = d.bool(forKey: "hidePointer"); showDot = d.bool(forKey: "showDot"); hideTyping = d.bool(forKey: "hideTyping"); naps = d.bool(forKey: "naps")
        sounds = d.bool(forKey: "sounds"); soundVolume = Self.clamp(d.double(forKey: "soundVolume"), 0.05...1, fallback: 0.5)
        let savedTheme = d.string(forKey: "theme") ?? "light"
        theme = Self.validThemes.contains(savedTheme) ? savedTheme : "light"
        if let x = try? Data(contentsOf: file) {
            if let decoded = try? JSONDecoder().decode([FailableStyle].self, from: x) {
                let valid = decoded.compactMap(\.value)
                if valid.count < decoded.count {
                    try? FileManager.default.copyItem(at: file, to: Store.folder.appendingPathComponent("styles-unreadable-\(Int(Date().timeIntervalSince1970)).json"))
                }
                custom = valid
            } else {
                try? FileManager.default.copyItem(at: file, to: Store.folder.appendingPathComponent("styles-unreadable-\(Int(Date().timeIntervalSince1970)).json"))
            }
        }
    }
    var all: [Style] { Style.builtins + custom }
    var current: Style { custom.first { $0.id == selected } ?? Style.builtins.first { $0.id == selected } ?? Style.builtins[0] }

    /// Changing a built-in style makes a copy first, so the originals always stay.
    func edit(_ change: (inout Style) -> Void) {
        var s = current; let old = s; change(&s)
        guard s != old else { return }
        if s.isBuiltin { s.id = UUID().uuidString; if s.name == old.name { s.name = "我的\(old.name)" }; custom.append(s); selected = s.id }
        else if let i = custom.firstIndex(where: { $0.id == s.id }) { custom[i] = s; changed() }
    }
    func add(_ s: Style) { custom.append(s); selected = s.id }
    func duplicate() {
        var s = current; s.id = UUID().uuidString
        var baseName = s.name
        while baseName.hasPrefix("我的") || baseName.hasPrefix("My ") {
            baseName = baseName.hasPrefix("我的") ? String(baseName.dropFirst(2)) : String(baseName.dropFirst(3))
        }
        s.name = "我的\(baseName)"; add(s)
    }
    func remove(_ s: Style) { custom.removeAll { $0.id == s.id }; if selected == s.id { selected = "midnight" } }

    func choosePicture() {
        let p = NSOpenPanel(); p.allowedContentTypes = [.png, .jpeg, .gif, .webP, .heic, .tiff]; p.message = "请选择一张图片（透明背景的 PNG 效果最佳）"
        guard p.runModal() == .OK, let u = p.url else { return }
        let name = UUID().uuidString + "." + u.pathExtension
        do { try FileManager.default.copyItem(at: u, to: Store.folder.appendingPathComponent(name)); edit { $0.animal = .picture; $0.imageFile = name } }
        catch { NSAlert(error: error).runModal() }
    }

    var atLogin: Bool {
        get { SMAppService.mainApp.status == .enabled }
        set {
            objectWillChange.send(); loginError = nil
            let approvalMsg = "请在“系统设置 › 通用 › 登录项”中允许猫咪光标开机启动。"
            do {
                if newValue {
                    try SMAppService.mainApp.register()
                    if SMAppService.mainApp.status == .requiresApproval { loginError = approvalMsg }
                } else {
                    try SMAppService.mainApp.unregister()
                }
            } catch {
                loginError = (newValue && SMAppService.mainApp.status == .requiresApproval) ? approvalMsg : error.localizedDescription
            }
        }
    }
    func sound(_ a: Act) { if sounds { Sounds.shared.play(a, current.animal, volume: soundVolume) } }
    private func changed() { onStyle?() }
    private func scheduleSave() {
        saving?.cancel(); let w = DispatchWorkItem { [weak self] in self?.save() }; saving = w
        DispatchQueue.main.asyncAfter(deadline: .now() + 0.4, execute: w)
    }
    func save() { if let x = try? JSONEncoder().encode(custom) { try? x.write(to: file, options: .atomic) } }
}
