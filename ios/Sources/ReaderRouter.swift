import SwiftUI

/// Full-screen reader routing with a horizontal push/pop style transition.
/// Kept above the tab bar so dismissing a reader slides it out to the right
/// without hiding/re-showing the floating tab bar.
@MainActor
final class ReaderRouter: ObservableObject {
    struct OnlineRequest: Identifiable {
        let id = UUID()
        let aid: String
        let title: String
    }

    struct PDFRequest: Identifiable {
        let id = UUID()
        let url: URL
    }

    @Published var online: OnlineRequest?
    @Published var pdf: PDFRequest?

    func openOnline(aid: String, title: String) {
        withAnimation(.easeInOut(duration: 0.28)) {
            online = OnlineRequest(aid: aid, title: title)
        }
    }

    func closeOnline() {
        withAnimation(.easeInOut(duration: 0.28)) {
            online = nil
        }
    }

    func openPDF(_ url: URL) {
        withAnimation(.easeInOut(duration: 0.28)) {
            pdf = PDFRequest(url: url)
        }
    }

    func closePDF() {
        withAnimation(.easeInOut(duration: 0.28)) {
            pdf = nil
        }
    }
}
