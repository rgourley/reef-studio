// Reef Studio screensaver for macOS: the page that is built into the bundle, in a web view, with ?saver.
// Build on a Mac with `sh screensaver/mac/build.sh` (needs the Xcode command line tools: xcode-select --install).
import ScreenSaver
import WebKit

@objc(ReefSaverView)
final class ReefSaverView: ScreenSaverView {
    private var web: WKWebView?

    override init?(frame: NSRect, isPreview: Bool) {
        super.init(frame: frame, isPreview: isPreview)
        setUp()
    }

    required init?(coder: NSCoder) {
        super.init(coder: coder)
        setUp()
    }

    private func setUp() {
        wantsLayer = true
        layer?.backgroundColor = NSColor.black.cgColor
        let config = WKWebViewConfiguration()
        config.mediaTypesRequiringUserActionForPlayback = .all
        let w = WKWebView(frame: bounds, configuration: config)
        w.autoresizingMask = [.width, .height]
        w.setValue(false, forKey: "drawsBackground")
        addSubview(w)
        web = w
        // macOS keeps old screensaver processes alive after they stop; quit so the reef does not keep rendering unseen
        DistributedNotificationCenter.default().addObserver(forName: NSNotification.Name("com.apple.screensaver.willstop"), object: nil, queue: .main) { _ in
            if !self.isPreview { exit(0) }
        }
    }

    private func load() {
        guard let web = web, let page = Bundle(for: ReefSaverView.self).url(forResource: "index", withExtension: "html"),
              var parts = URLComponents(url: page, resolvingAgainstBaseURL: false) else { return }
        parts.query = "saver"
        if let url = parts.url { web.loadFileURL(url, allowingReadAccessTo: page.deletingLastPathComponent()) }
    }

    override func startAnimation() {
        super.startAnimation()
        load()
    }

    override func stopAnimation() {
        super.stopAnimation()
        web?.loadHTMLString("", baseURL: nil)
    }

    override var hasConfigureSheet: Bool { false }
    override var configureSheet: NSWindow? { nil }
}
