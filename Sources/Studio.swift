import AppKit
import SwiftUI

fileprivate extension Color {
    init(hex: String) {
        self.init(nsColor: NSColor(hex: hex))
    }
}

/// Design tokens for the Daylight Desk Atelier (light) and Night Guard (dark) themes.
struct Palette {
    let isDark: Bool
    let canvas: Color
    let surface: Color
    let surfaceAlt: Color
    let stageTop: Color
    let stageBottom: Color
    let border: Color
    let ink: Color
    let ink2: Color
    let ink3: Color
    let accent: Color
    let accentBtnFg: Color
    let accentSoft: Color
    let accentBorder: Color
    let accentInk: Color
    let ok: Color
    let danger: Color
    let dangerSoft: Color
    let segBg: Color
    let segActive: Color
    let kbdBg: Color
    let kbdBorder: Color

    static let light = Palette(
        isDark: false,
        canvas: Color(hex: "F3F2EE"),
        surface: Color(hex: "FFFFFF"),
        surfaceAlt: Color(hex: "F7F6F2"),
        stageTop: Color(hex: "FAF9F5"),
        stageBottom: Color(hex: "F0EEE8"),
        border: Color(hex: "1C1917").opacity(0.085),
        ink: Color(hex: "1C1917"),
        ink2: Color(hex: "57534E"),
        ink3: Color(hex: "78716C"),
        accent: Color(hex: "D99116"),
        accentBtnFg: Color(hex: "FFFFFF"),
        accentSoft: Color(hex: "FEF7E7"),
        accentBorder: Color(hex: "EAB338"),
        accentInk: Color(hex: "8C5705"),
        ok: Color(hex: "16A34A"),
        danger: Color(hex: "DC2626"),
        dangerSoft: Color(hex: "FEF2F2"),
        segBg: Color(hex: "EAE8E1"),
        segActive: Color(hex: "FFFFFF"),
        kbdBg: Color(hex: "FFFFFF"),
        kbdBorder: Color(hex: "DCD9CF")
    )

    static let dark = Palette(
        isDark: true,
        canvas: Color(hex: "171615"),
        surface: Color(hex: "201F1D"),
        surfaceAlt: Color(hex: "282624"),
        stageTop: Color(hex: "232220"),
        stageBottom: Color(hex: "1A1917"),
        border: Color.white.opacity(0.09),
        ink: Color(hex: "F5F4F0"),
        ink2: Color(hex: "B8B3AA"),
        ink3: Color(hex: "8F8980"),
        accent: Color(hex: "EAB338"),
        accentBtnFg: Color(hex: "171615"),
        accentSoft: Color(hex: "EAB338").opacity(0.16),
        accentBorder: Color(hex: "EAB338").opacity(0.55),
        accentInk: Color(hex: "FAD375"),
        ok: Color(hex: "22C55E"),
        danger: Color(hex: "F87171"),
        dangerSoft: Color(hex: "F87171").opacity(0.16),
        segBg: Color(hex: "141312"),
        segActive: Color(hex: "2B2926"),
        kbdBg: Color(hex: "2B2926"),
        kbdBorder: Color(hex: "423E38")
    )
}

fileprivate struct ChipButtonStyle: ButtonStyle {
    let palette: Palette
    var active = false
    var softActive = false

    func makeBody(configuration: Configuration) -> some View {
        BodyView(configuration: configuration, palette: palette, active: active, softActive: softActive)
    }

    private struct BodyView: View {
        @Environment(\.isEnabled) private var isEnabled
        let configuration: Configuration
        let palette: Palette
        let active: Bool
        let softActive: Bool

        private var colors: (bg: Color, fg: Color, stroke: Color) {
            if active {
                return softActive
                    ? (palette.accentSoft, palette.accentInk, palette.accentBorder)
                    : (palette.accent, palette.accentBtnFg, Color.clear)
            }
            return (softActive ? palette.surface : palette.surfaceAlt, palette.ink2, palette.border)
        }

        var body: some View {
            let c = colors
            configuration.label
                .font(.system(size: 12, weight: active ? .semibold : .medium))
                .lineLimit(1)
                .fixedSize()
                .padding(.horizontal, 10.5)
                .frame(height: 27)
                .foregroundStyle(c.fg)
                .background(RoundedRectangle(cornerRadius: 8).fill(c.bg))
                .overlay(RoundedRectangle(cornerRadius: 8).stroke(c.stroke, lineWidth: 1))
                .opacity(!isEnabled ? 0.42 : (configuration.isPressed ? 0.74 : 1))
                .contentShape(RoundedRectangle(cornerRadius: 8))
        }
    }
}

fileprivate enum ToolButtonTone {
    case neutral, accentSoft, dangerSoft
}

fileprivate struct ToolButtonStyle: ButtonStyle {
    let palette: Palette
    var tone: ToolButtonTone = .neutral
    var fullWidth = false

    func makeBody(configuration: Configuration) -> some View {
        BodyView(configuration: configuration, palette: palette, tone: tone, fullWidth: fullWidth)
    }

    private struct BodyView: View {
        @Environment(\.isEnabled) private var isEnabled
        let configuration: Configuration
        let palette: Palette
        let tone: ToolButtonTone
        let fullWidth: Bool

        private var colors: (bg: Color, fg: Color, border: Color) {
            switch tone {
            case .neutral: return (palette.surfaceAlt, palette.ink, palette.border)
            case .accentSoft: return (palette.accentSoft, palette.accentInk, palette.accentBorder)
            case .dangerSoft: return (palette.dangerSoft, palette.danger, palette.danger.opacity(0.22))
            }
        }

        var body: some View {
            let c = colors
            configuration.label
                .font(.system(size: 12, weight: .medium))
                .lineLimit(1)
                .padding(.horizontal, 10)
                .frame(maxWidth: fullWidth ? .infinity : nil)
                .frame(height: 28)
                .foregroundStyle(c.fg)
                .background(RoundedRectangle(cornerRadius: 8).fill(c.bg))
                .overlay(RoundedRectangle(cornerRadius: 8).stroke(c.border, lineWidth: 1))
                .opacity(!isEnabled ? 0.42 : (configuration.isPressed ? 0.74 : 1))
                .contentShape(RoundedRectangle(cornerRadius: 8))
        }
    }
}

fileprivate struct SegmentOption<T: Hashable>: Identifiable {
    let value: T
    let label: String
    var id: T { value }
}

fileprivate struct SegmentedControl<T: Hashable>: View {
    @Binding var selection: T
    let options: [SegmentOption<T>]
    let palette: Palette
    var compact = false

    var body: some View {
        HStack(spacing: 3) {
            ForEach(options) { item in
                let on = selection == item.value
                Button { selection = item.value } label: {
                    Text(item.label)
                        .font(.system(size: compact ? 11.5 : 12.5, weight: on ? .semibold : .medium))
                        .foregroundStyle(on ? palette.ink : palette.ink2)
                        .lineLimit(1)
                        .frame(maxWidth: .infinity)
                        .frame(height: compact ? 26 : 29)
                        .background(
                            RoundedRectangle(cornerRadius: 7)
                                .fill(on ? palette.segActive : Color.clear)
                                .shadow(color: Color.black.opacity(on && !palette.isDark ? 0.06 : 0), radius: 2, y: 1)
                        )
                        .contentShape(Rectangle())
                }
                .buttonStyle(.plain)
            }
        }
        .padding(3)
        .background(RoundedRectangle(cornerRadius: 9).fill(palette.segBg))
    }
}

/// Drives the big preview.
final class Stage: ObservableObject {
    let anim = Animator()
    @Published var act = Act.idle
    @Published var bones = false
    var cue: Act?
    static weak var shown: Stage?          // for filming the window
    init() { Stage.shown = self }
    var gait: Float { act == .run ? 2.7 : 1.5 }
    func play(_ a: Act) { act = a; cue = a; anim.play(a, restart: true) }
}

struct StageView: NSViewRepresentable {
    let stage: Stage, model: Model
    final class Host: NSView {
        let cat = CatView(frame: .zero), sparks = SparkView(frame: .zero), powers = Powers(); var lit = false, link: CADisplayLink?, last: CFTimeInterval = 0, stage: Stage!, model: Model!
        override init(frame: NSRect) { super.init(frame: frame); addSubview(sparks); addSubview(cat) }
        required init?(coder: NSCoder) { fatalError() }
        override func layout() { super.layout(); cat.frame = bounds; sparks.frame = bounds }
        override func viewDidMoveToWindow() {
            link?.invalidate(); link = nil; last = 0
            if window != nil { link = displayLink(target: self, selector: #selector(tick(_:))); link?.add(to: .main, forMode: .common) }
        }
        override func mouseDragged(with e: NSEvent) { stage.anim.heading = wrapAngle(stage.anim.heading + Float(e.deltaX) * 0.014) }
        override func acceptsFirstMouse(for event: NSEvent?) -> Bool { true }
        override var mouseDownCanMoveWindow: Bool { false }
        @objc func tick(_ l: CADisplayLink) {
            let now = l.timestamp, dt = last == 0 ? 1 / 60.0 : max(0.001, min(0.05, now - last)); last = now
            stage.anim.gait = stage.gait
            if stage.anim.finished { stage.anim.play(stage.act, restart: true) }
            stage.anim.step(Float(dt)); cat.render(stage.anim, model.current, bones: stage.bones)
            // The preview runs on the spot, so its trail is carried backwards instead.
            let s = model.current, a = stage.anim, k = bounds.width / CGFloat(canvasW), h = CGFloat(a.heading), v: CGFloat = a.act == .run ? 420 : 0, feet = CGPoint(x: 120 * k, y: 58 * k)
            powers.step(dt, s.animal == .picture ? .none : s.power, style: s, feet: feet, k: k, act: a.act, cue: stage.cue, paw: CGPoint(x: feet.x + cos(h) * 33 * k, y: feet.y + sin(h) * 14 * k), drift: CGVector(dx: -cos(h) * v * k, dy: -sin(h) * v * 0.42 * k)); stage.cue = nil
            if !powers.empty || lit { lit = !powers.empty; sparks.show(powers.sparks(s, k: k), bounds) }
        }
    }
    func makeNSView(context: Context) -> Host { let h = Host(frame: .zero); h.stage = stage; h.model = model; return h }
    func updateNSView(_ v: Host, context: Context) {}
}

/// Left-aligned rows that wrap.
struct Flow: Layout {
    var gap: CGFloat = 6
    private func place(_ w: CGFloat, _ s: Subviews) -> (CGSize, [CGRect]) {
        var rows: [[(Int, CGSize)]] = [[]], x: CGFloat = 0
        for (i, v) in s.enumerated() {
            let z = v.sizeThatFits(.unspecified)
            if x + z.width > w, x > 0 { rows.append([]); x = 0 }
            rows[rows.count - 1].append((i, z))
            x += z.width + gap
        }
        var out = [CGRect](repeating: .zero, count: s.count), y: CGFloat = 0
        for r in rows {
            var px: CGFloat = 0
            let h = r.map(\.1.height).max() ?? 0
            for (i, z) in r {
                out[i] = CGRect(x: px, y: y, width: z.width, height: z.height)
                px += z.width + gap
            }
            y += h + gap
        }
        return (CGSize(width: w, height: max(0, y - gap)), out)
    }
    func sizeThatFits(proposal p: ProposedViewSize, subviews: Subviews, cache: inout ()) -> CGSize { place(p.width ?? 480, subviews).0 }
    func placeSubviews(in b: CGRect, proposal: ProposedViewSize, subviews: Subviews, cache: inout ()) {
        for (i, r) in place(b.width, subviews).1.enumerated() { subviews[i].place(at: CGPoint(x: b.minX + r.minX, y: b.minY + r.minY), proposal: .init(r.size)) }
    }
}

enum Thumbs {
    private static var cache: [String: NSImage] = [:]
    private static var headCache: [String: NSImage] = [:]
    static func image(_ s: Style) -> NSImage {
        let key = "\(s)"; if let i = cache[key] { return i }
        if cache.count > 150 { cache.removeAll() }
        let crop = s.animal == .picture ? CGRect(x: 52, y: 40, width: 136, height: 136) : CGRect(x: 52, y: 38, width: 142, height: 142)
        let i = Still.image(s, heading: -2.2, scale: 1.4, crop: crop).map { NSImage(cgImage: $0, size: NSSize(width: 72, height: 72)) } ?? NSImage()
        cache[key] = i; return i
    }
    static func head(_ s: Style) -> NSImage {
        let key = "\(s)"; if let i = headCache[key] { return i }
        if headCache.count > 60 { headCache.removeAll() }
        let i = Still.head(s, px: 64).map { NSImage(cgImage: $0, size: NSSize(width: 26, height: 26)) } ?? NSImage()
        headCache[key] = i; return i
    }
}

fileprivate enum StyleFilter: String, Identifiable {
    case all, cat, pet, hero, sticker, custom
    var id: String { rawValue }
    func matches(_ s: Style) -> Bool {
        switch self {
        case .all: return true
        case .custom: return !s.isBuiltin
        case .sticker: return s.animal == .picture
        case .hero: return s.animal != .picture && s.power != .none
        case .cat: return s.animal == .cat && s.power == .none
        case .pet: return s.animal != .cat && s.animal != .picture && s.power == .none
        }
    }
}

fileprivate struct FilterChip: Identifiable {
    let filter: StyleFilter
    let label: String
    var id: StyleFilter { filter }
}

struct Studio: View {
    @ObservedObject var model: Model
    @StateObject var stage = Stage()
    @Environment(\.colorScheme) private var colorScheme
    @State private var tab = CommandLine.arguments.contains("--cursortab") ? 1 : 0
    @State private var filter = StyleFilter.all
    @State private var confirmDelete: Style?

    private var isDark: Bool {
        switch model.theme {
        case "dark": return true
        case "light": return false
        default: return colorScheme == .dark
        }
    }
    private var palette: Palette { isDark ? .dark : .light }
    private var preferredScheme: ColorScheme? {
        switch model.theme {
        case "light": return .light
        case "dark": return .dark
        default: return nil
        }
    }
    private var appVersion: String {
        Bundle.main.infoDictionary?["CFBundleShortVersionString"] as? String ?? "1.3"
    }
    private var activeFilter: StyleFilter {
        (filter == .custom && model.custom.isEmpty) ? .all : filter
    }
    private var allStyles: [Style] { model.custom.reversed() + Style.builtins }
    private var shownStyles: [Style] { allStyles.filter { activeFilter.matches($0) } }

    var body: some View {
        let p = palette
        VStack(spacing: 0) {
            topBar(p)
            Rectangle().fill(p.border).frame(height: 1)

            HStack(alignment: .top, spacing: 16) {
                VStack(spacing: 12) {
                    stageCard(p)
                    actionCard(p)
                }
                .frame(maxWidth: .infinity, maxHeight: .infinity)

                inspectorCard(p)
            }
            .padding(.horizontal, 18)
            .padding(.vertical, 14)
            .frame(maxWidth: .infinity, maxHeight: .infinity)

            Rectangle().fill(p.border).frame(height: 1)
            gallery(p)
        }
        .frame(minWidth: 900, minHeight: 700)
        .background(p.canvas.ignoresSafeArea())
        .preferredColorScheme(preferredScheme)
        .tint(p.accent)
        .onChange(of: model.custom.isEmpty) { _, empty in
            if empty && filter == .custom { filter = .all }
        }
        .confirmationDialog("确定要删除“\(confirmDelete?.name ?? "")”吗？", isPresented: Binding(get: { confirmDelete != nil }, set: { if !$0 { confirmDelete = nil } })) {
            Button("删除样式", role: .destructive) {
                if let s = confirmDelete { model.remove(s) }
                confirmDelete = nil
            }
        } message: { Text("删除后无法恢复。") }
    }

    private func topBar(_ p: Palette) -> some View {
        HStack(spacing: 10) {
            ZStack {
                RoundedRectangle(cornerRadius: 8)
                    .fill(p.accentSoft)
                    .overlay(RoundedRectangle(cornerRadius: 8).stroke(p.accentBorder, lineWidth: 1))
                Image(nsImage: Thumbs.head(model.current))
                    .resizable()
                    .interpolation(.high)
                    .aspectRatio(contentMode: .fit)
                    .frame(width: 26, height: 26)
            }
            .frame(width: 32, height: 32)
            .accessibilityHidden(true)

            Text("猫咪光标")
                .font(.system(size: 16, weight: .semibold))
                .foregroundStyle(p.ink)

            Text("v\(appVersion)")
                .font(.system(size: 11.5, weight: .medium))
                .monospacedDigit()
                .foregroundStyle(p.ink3)
                .padding(.horizontal, 7)
                .padding(.vertical, 2)
                .background(RoundedRectangle(cornerRadius: 6).fill(p.surfaceAlt))
                .overlay(RoundedRectangle(cornerRadius: 6).stroke(p.border, lineWidth: 1))

            Spacer()

            HStack(spacing: 7) {
                Circle()
                    .fill(model.enabled ? p.ok : p.ink3)
                    .frame(width: 7, height: 7)
                Text(model.enabled ? "运行中" : "已暂停")
                    .font(.system(size: 12.5, weight: .medium))
                    .foregroundStyle(model.enabled ? p.ink : p.ink3)
                Toggle("猫咪光标开关", isOn: $model.enabled)
                    .labelsHidden()
                    .toggleStyle(.switch)
                    .tint(p.accent)
                    .accessibilityLabel("猫咪光标开关")
            }
        }
        .padding(.horizontal, 20)
        .padding(.top, 4)
        .padding(.bottom, 10)
        .background(p.surface.ignoresSafeArea(edges: .top))
    }

    private func stageCard(_ p: Palette) -> some View {
        let isPic = model.current.animal == .picture
        let bonesOn = stage.bones && !isPic
        return ZStack {
            RadialGradient(
                colors: [p.stageTop, p.stageBottom],
                center: UnitPoint(x: 0.5, y: 0.45),
                startRadius: 10,
                endRadius: 290
            )
            Ellipse()
                .fill(
                    RadialGradient(
                        colors: [Color.black.opacity(p.isDark ? 0.28 : 0.11), Color.clear],
                        center: .center,
                        startRadius: 8,
                        endRadius: 145
                    )
                )
                .frame(width: 280, height: 96)
                .offset(y: 74)
                .allowsHitTesting(false)

            StageView(stage: stage, model: model)
                .frame(width: 436, height: 400)
                .offset(y: -20)
        }
        .frame(maxWidth: .infinity, minHeight: 280, maxHeight: .infinity)
        .clipped()
        .overlay(alignment: .topLeading) {
            HStack(spacing: 6) {
                Text(model.current.name)
                    .font(.system(size: 12.5, weight: .semibold))
                    .foregroundStyle(p.ink)
                    .lineLimit(1)
                    .padding(.horizontal, 10)
                    .padding(.vertical, 4)
                    .background(RoundedRectangle(cornerRadius: 8).fill(p.surface))
                    .overlay(RoundedRectangle(cornerRadius: 8).stroke(p.border, lineWidth: 1))

                Text(stage.act.label)
                    .font(.system(size: 11.5, weight: .medium))
                    .foregroundStyle(p.accentInk)
                    .lineLimit(1)
                    .padding(.horizontal, 8)
                    .padding(.vertical, 4)
                    .background(RoundedRectangle(cornerRadius: 8).fill(p.accentSoft))
            }
            .padding(.leading, 14)
            .padding(.top, 12)
            .allowsHitTesting(false)
        }
        .overlay(alignment: .topTrailing) {
            Button { stage.bones.toggle() } label: {
                HStack(spacing: 5) {
                    Image(systemName: "figure.walk")
                        .font(.system(size: 11, weight: .medium))
                    Text("显示骨骼")
                }
            }
            .buttonStyle(ChipButtonStyle(palette: p, active: bonesOn, softActive: true))
            .disabled(isPic)
            .accessibilityLabel("显示骨骼")
            .padding(.trailing, 14)
            .padding(.top, 12)
        }
        .overlay(alignment: .bottomTrailing) {
            HStack(spacing: 5) {
                Image(systemName: "arrow.left.and.right")
                    .font(.system(size: 10.5))
                Text("按住左右拖动可旋转")
                    .font(.system(size: 11.5))
            }
            .foregroundStyle(p.ink3)
            .padding(.trailing, 14)
            .padding(.bottom, 10)
            .allowsHitTesting(false)
        }
        .clipShape(RoundedRectangle(cornerRadius: 14))
        .overlay(RoundedRectangle(cornerRadius: 14).stroke(p.border, lineWidth: 1))
    }

    private func actionCard(_ p: Palette) -> some View {
        VStack(alignment: .leading, spacing: 8) {
            HStack {
                Text("动作预览")
                    .font(.system(size: 12, weight: .semibold))
                    .foregroundStyle(p.ink3)
                Spacer()
                Text("点击试看并触发对应反馈")
                    .font(.system(size: 11.5))
                    .foregroundStyle(p.ink3)
            }
            Flow(gap: 6) {
                ForEach(Act.allCases) { a in
                    Button(a.label) {
                        stage.play(a)
                        model.sound(a)
                    }
                    .buttonStyle(ChipButtonStyle(palette: p, active: stage.act == a))
                }
            }
        }
        .padding(.horizontal, 13)
        .padding(.vertical, 10)
        .frame(maxWidth: .infinity, alignment: .leading)
        .background(RoundedRectangle(cornerRadius: 12).fill(p.surface))
        .overlay(RoundedRectangle(cornerRadius: 12).stroke(p.border, lineWidth: 1))
    }

    private func inspectorCard(_ p: Palette) -> some View {
        VStack(spacing: 0) {
            SegmentedControl(
                selection: $tab,
                options: [
                    SegmentOption(value: 0, label: "外观样式"),
                    SegmentOption(value: 1, label: "光标设置")
                ],
                palette: p
            )
            .padding(10)
            Rectangle().fill(p.border).frame(height: 1)
            ScrollView {
                Group {
                    if tab == 0 {
                        StyleEditor(model: model, palette: p)
                    } else {
                        CursorSettings(model: model, palette: p)
                    }
                }
                .padding(14)
            }
        }
        .frame(width: 326)
        .frame(maxHeight: .infinity)
        .background(RoundedRectangle(cornerRadius: 14).fill(p.surface))
        .clipShape(RoundedRectangle(cornerRadius: 14))
        .overlay(RoundedRectangle(cornerRadius: 14).stroke(p.border, lineWidth: 1))
    }

    private var filterChips: [FilterChip] {
        var list: [FilterChip] = [
            FilterChip(filter: .all, label: "全部 \(allStyles.count)"),
            FilterChip(filter: .cat, label: "猫咪"),
            FilterChip(filter: .pet, label: "萌宠"),
            FilterChip(filter: .hero, label: "英雄"),
            FilterChip(filter: .sticker, label: "贴纸")
        ]
        if !model.custom.isEmpty {
            list.append(FilterChip(filter: .custom, label: "我的 \(model.custom.count)"))
        }
        return list
    }

    private func gallery(_ p: Palette) -> some View {
        let curFilter = activeFilter
        let list = shownStyles
        return VStack(alignment: .leading, spacing: 8) {
            HStack(spacing: 8) {
                Text("样式列表")
                    .font(.system(size: 13.5, weight: .semibold))
                    .foregroundStyle(p.ink)

                HStack(spacing: 2) {
                    ForEach(filterChips) { item in
                        let on = curFilter == item.filter
                        Button { filter = item.filter } label: {
                            Text(item.label)
                                .font(.system(size: 11.5, weight: on ? .semibold : .regular))
                                .foregroundStyle(on ? p.accentInk : p.ink3)
                                .padding(.horizontal, 8)
                                .padding(.vertical, 3.5)
                                .background(RoundedRectangle(cornerRadius: 6).fill(on ? p.accentSoft : Color.clear))
                                .contentShape(RoundedRectangle(cornerRadius: 6))
                        }
                        .buttonStyle(.plain)
                    }
                }
                .padding(.leading, 4)

                Spacer()

                Button {
                    filter = .all
                    model.add(.random())
                } label: {
                    HStack(spacing: 5) {
                        Image(systemName: "sparkles").font(.system(size: 11.5))
                        Text("随机生成")
                    }
                }
                .buttonStyle(ToolButtonStyle(palette: p, tone: .accentSoft))

                Button {
                    filter = .all
                    model.duplicate()
                } label: {
                    HStack(spacing: 5) {
                        Image(systemName: "doc.on.doc").font(.system(size: 11.5))
                        Text("复制样式")
                    }
                }
                .buttonStyle(ToolButtonStyle(palette: p, tone: .neutral))

                if !model.current.isBuiltin {
                    Button { confirmDelete = model.current } label: {
                        HStack(spacing: 5) {
                            Image(systemName: "trash").font(.system(size: 11.5))
                            Text("删除")
                        }
                    }
                    .buttonStyle(ToolButtonStyle(palette: p, tone: .dangerSoft))
                }
            }
            .padding(.horizontal, 20)
            .padding(.top, 10)

            ScrollViewReader { sc in
                ScrollView(.horizontal, showsIndicators: false) {
                    HStack(spacing: 8) {
                        ForEach(list) { s in
                            let selected = s.id == model.selected
                            Button { model.selected = s.id } label: {
                                ZStack(alignment: .topTrailing) {
                                    VStack(spacing: 3) {
                                        Image(nsImage: Thumbs.image(s))
                                            .resizable()
                                            .interpolation(.high)
                                            .aspectRatio(contentMode: .fit)
                                            .frame(width: 66, height: 62)
                                        Text(s.name)
                                            .font(.system(size: 11.5, weight: selected ? .semibold : .medium))
                                            .foregroundStyle(selected ? p.accentInk : p.ink)
                                            .lineLimit(1)
                                            .truncationMode(.tail)
                                            .frame(maxWidth: .infinity)
                                    }
                                    .padding(.vertical, 7)
                                    .padding(.horizontal, 6)

                                    if !s.isBuiltin {
                                        Circle()
                                            .fill(p.accent)
                                            .frame(width: 6, height: 6)
                                            .padding(.top, 6)
                                            .padding(.trailing, 6)
                                            .help("自定义样式")
                                    }
                                }
                                .frame(width: 84)
                                .background(RoundedRectangle(cornerRadius: 11).fill(selected ? p.accentSoft : p.surfaceAlt))
                                .overlay(RoundedRectangle(cornerRadius: 11).stroke(selected ? p.accentBorder : p.border, lineWidth: selected ? 1.5 : 1))
                                .contentShape(RoundedRectangle(cornerRadius: 11))
                            }
                            .buttonStyle(.plain)
                            .id(s.id)
                            .accessibilityLabel(s.name)
                            .accessibilityAddTraits(selected ? .isSelected : [])
                        }
                    }
                    .padding(.horizontal, 20)
                    .padding(.bottom, 14)
                }
                .onAppear {
                    let first = CommandLine.arguments.contains("--film") ? "voltpaw" : model.selected
                    DispatchQueue.main.async { sc.scrollTo(first, anchor: .center) }
                }
                .onChange(of: model.selected) { _, n in
                    if !activeFilter.matches(model.current) { filter = .all }
                    DispatchQueue.main.async {
                        withAnimation(.easeInOut(duration: 0.2)) { sc.scrollTo(n, anchor: .center) }
                    }
                }
            }
        }
        .background(p.surface.ignoresSafeArea(edges: .bottom))
    }
}

struct StyleEditor: View {
    @ObservedObject var model: Model
    let palette: Palette

    private func bind<T>(_ k: WritableKeyPath<Style, T>) -> Binding<T> {
        Binding(get: { model.current[keyPath: k] }, set: { v in model.edit { $0[keyPath: k] = v } })
    }

    private func sectionHeader(_ title: String) -> some View {
        VStack(alignment: .leading, spacing: 8) {
            Rectangle().fill(palette.border).frame(height: 1)
                .padding(.top, 4)
            Text(title)
                .font(.system(size: 11.5, weight: .semibold))
                .foregroundStyle(palette.ink3)
        }
    }

    private func pickerRow<Selection: Hashable, Content: View>(
        _ title: String,
        selection: Binding<Selection>,
        @ViewBuilder content: () -> Content
    ) -> some View {
        HStack(spacing: 8) {
            Text(title)
                .font(.system(size: 12.5, weight: .medium))
                .foregroundStyle(palette.ink)
            Spacer(minLength: 8)
            Picker(title, selection: selection, content: content)
                .labelsHidden()
                .pickerStyle(.menu)
                .frame(width: 162)
        }
    }

    private func colorRow(_ title: String, _ k: WritableKeyPath<Style, String>) -> some View {
        let hex = model.current[keyPath: k].uppercased()
        return HStack(spacing: 8) {
            Text(title)
                .font(.system(size: 12.5, weight: .medium))
                .foregroundStyle(palette.ink)
            Spacer(minLength: 8)
            Text("#\(hex)")
                .font(.system(size: 11.5, weight: .medium, design: .monospaced))
                .monospacedDigit()
                .foregroundStyle(palette.ink2)
                .padding(.horizontal, 7)
                .padding(.vertical, 3)
                .background(RoundedRectangle(cornerRadius: 6).fill(palette.surfaceAlt))
                .overlay(RoundedRectangle(cornerRadius: 6).stroke(palette.border, lineWidth: 1))
            ColorPicker(
                title,
                selection: Binding(
                    get: { Color(nsColor: NSColor(hex: model.current[keyPath: k])) },
                    set: { c in
                        let h = NSColor(c).hex
                        model.edit { $0[keyPath: k] = h }
                    }
                ),
                supportsOpacity: false
            )
            .labelsHidden()
        }
    }

    private func sliderRow(
        _ title: String,
        _ k: WritableKeyPath<Style, Float>,
        _ range: ClosedRange<Float>,
        format: (Float) -> String
    ) -> some View {
        let val = model.current[keyPath: k]
        return VStack(alignment: .leading, spacing: 4) {
            HStack {
                Text(title)
                    .font(.system(size: 12.5, weight: .medium))
                    .foregroundStyle(palette.ink)
                Spacer()
                Text(format(val))
                    .font(.system(size: 11.5, weight: .medium))
                    .monospacedDigit()
                    .foregroundStyle(palette.ink2)
                    .padding(.horizontal, 6)
                    .padding(.vertical, 1.5)
                    .background(RoundedRectangle(cornerRadius: 5).fill(palette.surfaceAlt))
            }
            Slider(value: bind(k), in: range)
                .controlSize(.small)
                .accessibilityLabel(title)
        }
    }

    var body: some View {
        let s = model.current
        let pic = s.animal == .picture
        VStack(alignment: .leading, spacing: 10) {
            HStack(spacing: 8) {
                Text("名称")
                    .font(.system(size: 12.5, weight: .medium))
                    .foregroundStyle(palette.ink)
                    .frame(width: 60, alignment: .leading)
                TextField("名称", text: bind(\.name))
                    .textFieldStyle(.roundedBorder)
            }

            if s.isBuiltin {
                HStack(alignment: .top, spacing: 6) {
                    Image(systemName: "info.circle.fill")
                        .font(.system(size: 12))
                        .foregroundStyle(palette.accentInk)
                        .padding(.top, 1)
                    Text("修改任意项将自动另存为你的专属样式。")
                        .font(.system(size: 11.5))
                        .foregroundStyle(palette.accentInk)
                        .fixedSize(horizontal: false, vertical: true)
                }
                .padding(.horizontal, 10)
                .padding(.vertical, 7)
                .frame(maxWidth: .infinity, alignment: .leading)
                .background(RoundedRectangle(cornerRadius: 8).fill(palette.accentSoft))
                .overlay(RoundedRectangle(cornerRadius: 8).stroke(palette.accentBorder.opacity(0.45), lineWidth: 1))
            }

            pickerRow("角色类型", selection: Binding(get: { s.animal }, set: { a in
                model.edit {
                    let old = $0.animal
                    if $0.word == old.word { $0.word = a.word }
                    $0.animal = a
                    if a == .fox { $0.fluff = 2.4 } else if old == .fox { $0.fluff = 1 }
                }
            })) {
                ForEach(Animal.allCases) { Text($0.label).tag($0) }
            }

            if pic {
                pictureSection(s)
            } else {
                coatSection(s)
                faceSection(s)
                bodySection(s)
                gearSection(s)
            }

            stickerSection(s)
        }
        .font(.system(size: 12.5))
        .frame(maxWidth: .infinity, alignment: .leading)
    }

    @ViewBuilder
    private func pictureSection(_ s: Style) -> some View {
        sectionHeader("图片与表情")
        HStack(spacing: 8) {
            Text("表情符号")
                .font(.system(size: 12.5, weight: .medium))
                .foregroundStyle(palette.ink)
            Spacer()
            TextField("🐸", text: Binding(get: { s.emoji }, set: { v in
                model.edit {
                    $0.emoji = v.last.map(String.init) ?? ""
                    $0.imageFile = nil
                }
            }))
            .textFieldStyle(.roundedBorder)
            .frame(width: 56)
            Button("表情列表") { NSApp.orderFrontCharacterPalette(nil) }
                .buttonStyle(ChipButtonStyle(palette: palette))
        }
        Button { model.choosePicture() } label: {
            HStack(spacing: 6) {
                Image(systemName: "photo").font(.system(size: 12))
                Text("使用自定义图片…")
            }
        }
        .buttonStyle(ToolButtonStyle(palette: palette, tone: .neutral, fullWidth: true))
    }

    @ViewBuilder
    private func coatSection(_ s: Style) -> some View {
        sectionHeader("毛色与花纹")
        pickerRow("花纹", selection: bind(\.pattern)) {
            ForEach(Pattern.allCases) { Text($0.label).tag($0) }
        }
        colorRow("主毛色", \.fur)
        if s.pattern != .solid || s.animal == .bear { colorRow("辅毛色", \.fur2) }
        colorRow("耳廓内侧", \.inner)
    }

    @ViewBuilder
    private func faceSection(_ s: Style) -> some View {
        sectionHeader("面部细节")
        colorRow("眼睛颜色", \.eye)
        colorRow("瞳孔颜色", \.pupil)
        sliderRow("眼睛大小", \.eyeSize, 0.6...1.4) { String(format: "%.2f×", $0) }
        sliderRow("瞳孔大小", \.pupilSize, 0.3...0.95) { String(format: "%.2f×", $0) }
        if s.animal == .cat || s.animal == .bunny || s.animal == .bear {
            HStack {
                Text("显示鼻子")
                    .font(.system(size: 12.5, weight: .medium))
                    .foregroundStyle(palette.ink)
                Spacer()
                Toggle("显示鼻子", isOn: bind(\.nose))
                    .labelsHidden()
                    .toggleStyle(.switch)
                    .controlSize(.small)
                    .tint(palette.accent)
            }
        }
    }

    @ViewBuilder
    private func bodySection(_ s: Style) -> some View {
        sectionHeader("体型比例")
        sliderRow("胖瘦", \.chub, 0.8...1.35) { String(format: "%.2f×", $0) }
        sliderRow("头部大小", \.head, 0.8...1.25) { String(format: "%.2f×", $0) }
        sliderRow("耳朵大小", \.ears, 0.5...1.5) { String(format: "%.2f×", $0) }
        sliderRow("尾巴长度", \.tail, 0.4...1.3) { String(format: "%.2f×", $0) }
        if s.animal != .bunny && s.animal != .bear {
            sliderRow("尾巴蓬松度", \.fluff, 0.8...3) { String(format: "%.1f×", $0) }
        }
    }

    @ViewBuilder
    private func gearSection(_ s: Style) -> some View {
        sectionHeader("配饰与超能力")
        pickerRow("佩戴配饰", selection: bind(\.accessory)) {
            ForEach(Accessory.allCases) { Text($0.label).tag($0) }
        }
        if s.accessory != .none || s.pattern.rawValue >= 6 {
            colorRow("配饰颜色", \.accessoryColor)
        }
        pickerRow("超能力", selection: bind(\.power)) {
            ForEach(Power.allCases) { Text($0.label).tag($0) }
        }
    }

    @ViewBuilder
    private func stickerSection(_ s: Style) -> some View {
        sectionHeader("贴纸与气泡")
        colorRow("描边颜色", \.outline)
        sliderRow("描边粗细", \.outlineWidth, 0...2) { String(format: "%.1f px", $0) }
        HStack(spacing: 8) {
            Text("叫声台词")
                .font(.system(size: 12.5, weight: .medium))
                .foregroundStyle(palette.ink)
                .frame(width: 60, alignment: .leading)
            TextField("喵！", text: Binding(get: { s.word }, set: { v in model.edit { $0.word = String(v.prefix(10)) } }))
                .textFieldStyle(.roundedBorder)
        }
        colorRow(s.power == .none ? "爱心与星星" : "特效颜色", \.accent)
    }
}

private struct ReactionItem: Identifiable {
    let trigger: String
    let action: String
    var id: String { trigger }
}

struct CursorSettings: View {
    @ObservedObject var model: Model
    let palette: Palette

    private static let reactions: [ReactionItem] = [
        ReactionItem(trigger: "点击", action: "伸爪轻拍"),
        ReactionItem(trigger: "拖拽", action: "双爪拉动"),
        ReactionItem(trigger: "滚轮", action: "蜷团打滚"),
        ReactionItem(trigger: "调音量", action: "张嘴叫一声"),
        ReactionItem(trigger: "轻晃", action: "呼噜转圈"),
        ReactionItem(trigger: "猛摇", action: "转圈晕倒"),
        ReactionItem(trigger: "启动中", action: "歪头等待"),
        ReactionItem(trigger: "静置", action: "坐下入睡")
    ]

    private func sectionHeader(_ title: String) -> some View {
        VStack(alignment: .leading, spacing: 8) {
            Rectangle().fill(palette.border).frame(height: 1)
                .padding(.top, 4)
            Text(title)
                .font(.system(size: 11.5, weight: .semibold))
                .foregroundStyle(palette.ink3)
        }
    }

    private func sliderRow(
        _ title: String,
        value: Binding<Double>,
        range: ClosedRange<Double>,
        readout: String,
        accessibilityLabel: String? = nil,
        disabled: Bool = false,
        onEditingChanged: @escaping (Bool) -> Void = { _ in }
    ) -> some View {
        VStack(alignment: .leading, spacing: 4) {
            HStack {
                Text(title)
                    .font(.system(size: 12.5, weight: .medium))
                    .foregroundStyle(palette.ink)
                Spacer()
                Text(readout)
                    .font(.system(size: 11.5, weight: .medium))
                    .monospacedDigit()
                    .foregroundStyle(palette.ink2)
                    .padding(.horizontal, 6)
                    .padding(.vertical, 1.5)
                    .background(RoundedRectangle(cornerRadius: 5).fill(palette.surfaceAlt))
            }
            Slider(value: value, in: range, onEditingChanged: onEditingChanged)
                .controlSize(.small)
                .accessibilityLabel(accessibilityLabel ?? title)
        }
        .disabled(disabled)
        .opacity(disabled ? 0.45 : 1)
    }

    private func switchRow(
        _ title: String,
        subtitle: String,
        isOn: Binding<Bool>,
        disabled: Bool = false
    ) -> some View {
        HStack(alignment: .center, spacing: 10) {
            VStack(alignment: .leading, spacing: 2) {
                Text(title)
                    .font(.system(size: 12.5, weight: .medium))
                    .foregroundStyle(palette.ink)
                Text(subtitle)
                    .font(.system(size: 11))
                    .foregroundStyle(palette.ink3)
                    .fixedSize(horizontal: false, vertical: true)
            }
            Spacer(minLength: 4)
            Toggle(title, isOn: isOn)
                .labelsHidden()
                .toggleStyle(.switch)
                .controlSize(.small)
                .tint(palette.accent)
        }
        .disabled(disabled)
        .opacity(disabled ? 0.45 : 1)
    }

    private func keycap(_ label: String) -> some View {
        Text(label)
            .font(.system(size: 11, weight: .medium))
            .foregroundStyle(palette.ink)
            .padding(.horizontal, 5.5)
            .padding(.vertical, 2)
            .background(RoundedRectangle(cornerRadius: 5).fill(palette.kbdBg))
            .overlay(RoundedRectangle(cornerRadius: 5).stroke(palette.kbdBorder, lineWidth: 1))
    }

    private var plusSign: some View {
        Text("+")
            .font(.system(size: 11))
            .foregroundStyle(palette.ink3)
    }

    var body: some View {
        VStack(alignment: .leading, spacing: 11) {
            appearanceSection
            pointerSection
            audioAndLoginSection
            reactionsSection
        }
        .font(.system(size: 12.5))
        .frame(maxWidth: .infinity, alignment: .leading)
    }

    @ViewBuilder
    private var appearanceSection: some View {
        sliderRow(
            "光标大小",
            value: $model.size,
            range: 36...150,
            readout: "\(Int(model.size.rounded())) px",
            accessibilityLabel: "大小"
        )
        sliderRow(
            "不透明度",
            value: $model.opacity,
            range: 0.3...1,
            readout: "\(Int((model.opacity * 100).rounded()))%"
        )

        sectionHeader("界面主题")
        SegmentedControl(
            selection: $model.theme,
            options: [
                SegmentOption(value: "light", label: "晴日暖白"),
                SegmentOption(value: "dark", label: "暗夜护眼"),
                SegmentOption(value: "system", label: "跟随系统")
            ],
            palette: palette,
            compact: true
        )
    }

    @ViewBuilder
    private var pointerSection: some View {
        sectionHeader("指针与智能避让")
        switchRow("隐藏系统默认箭头", subtitle: "仅替换普通箭头，保留输入与缩放指针", isOn: $model.hidePointer)
        switchRow("点击位置显示小圆点", subtitle: "方便精准定位点击热区", isOn: $model.showDot, disabled: !model.hidePointer)
        switchRow("打字时自动避让", subtitle: "键入文字时轻柔淡出不遮挡内容", isOn: $model.hideTyping)
        switchRow("长时间离开时自动打盹", subtitle: "静置后坐下并在 40 秒后入睡省电", isOn: $model.naps)
    }

    @ViewBuilder
    private var audioAndLoginSection: some View {
        sectionHeader("音效与启动")
        switchRow(
            "开启互动音效",
            subtitle: "点击轻拍、滚轮打滚与专属叫声",
            isOn: Binding(get: { model.sounds }, set: { model.sounds = $0; model.sound(.meow) })
        )
        sliderRow(
            "音效音量",
            value: $model.soundVolume,
            range: 0.05...1,
            readout: "\(Int((model.soundVolume * 100).rounded()))%",
            accessibilityLabel: "音效音量",
            disabled: !model.sounds,
            onEditingChanged: { editing in
                if !editing { model.sound(.meow) }
            }
        )
        switchRow(
            "开机自动启动",
            subtitle: "登录 macOS 后静默驻留菜单栏",
            isOn: Binding(get: { model.atLogin }, set: { model.atLogin = $0 })
        )
        if let e = model.loginError {
            Text(e)
                .font(.system(size: 11.5))
                .foregroundStyle(palette.danger)
        }
    }

    @ViewBuilder
    private var reactionsSection: some View {
        sectionHeader("互动反应速查")
        LazyVGrid(
            columns: [GridItem(.flexible(), spacing: 6), GridItem(.flexible(), spacing: 6)],
            spacing: 6
        ) {
            ForEach(Self.reactions) { item in
                HStack(spacing: 4) {
                    Text(item.trigger)
                        .font(.system(size: 11.5))
                        .foregroundStyle(palette.ink3)
                    Spacer(minLength: 2)
                    Text(item.action)
                        .font(.system(size: 11.5, weight: .medium))
                        .foregroundStyle(palette.ink)
                        .lineLimit(1)
                }
                .padding(.horizontal, 8)
                .padding(.vertical, 5)
                .background(RoundedRectangle(cornerRadius: 7).fill(palette.surfaceAlt))
            }
        }

        HStack(spacing: 4) {
            Text("全局开关")
                .font(.system(size: 11.5))
                .foregroundStyle(palette.ink3)
            Spacer(minLength: 4)
            HStack(spacing: 3) {
                keycap("Control")
                plusSign
                keycap("Option")
                plusSign
                keycap("Command")
                plusSign
                keycap("C")
            }
        }
        .padding(.top, 2)
    }
}
