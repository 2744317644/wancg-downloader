import PDFKit
import SwiftUI

extension Notification.Name {
    static let downloadsChanged = Notification.Name("wnacg.downloadsChanged")
}

private enum LocalLibraryDateFormat {
    private static let formatter: DateFormatter = {
        let formatter = DateFormatter()
        formatter.locale = Locale(identifier: "en_US_POSIX")
        formatter.dateFormat = "yyyy-MM-dd"
        return formatter
    }()

    static func string(from date: Date) -> String {
        formatter.string(from: date)
    }
}

struct FilesView: View {
    @State private var entries: [LocalManga] = []
    @EnvironmentObject private var readerRouter: ReaderRouter
    @State private var zipSheet: LocalManga?
    @State private var pendingDelete: LocalManga?
    @State private var searchText = ""

    private let columns = Array(
        repeating: GridItem(.flexible(), spacing: 10),
        count: 3
    )

    private var visibleEntries: [LocalManga] {
        let query = searchText.trimmingCharacters(in: .whitespacesAndNewlines)
        guard !query.isEmpty else { return entries }
        return entries.filter {
            $0.title.localizedCaseInsensitiveContains(query)
        }
    }

    var body: some View {
        NavigationStack {
            Group {
                if entries.isEmpty {
                    ContentUnavailableView(
                        "还没有下载的漫画",
                        systemImage: "books.vertical",
                        description: Text("在“下载”页完成 ZIP / PDF 后会出现在这里")
                    )
                } else if visibleEntries.isEmpty {
                    ContentUnavailableView(
                        "没有匹配的漫画",
                        systemImage: "magnifyingglass",
                        description: Text("换个关键词试试")
                    )
                } else {
                    ScrollView {
                        LazyVGrid(columns: columns, spacing: 16) {
                            ForEach(visibleEntries) { entry in
                                mangaCard(entry)
                            }
                        }
                        .padding(.horizontal, 16)
                        .padding(.top, 8)
                        .padding(.bottom, 8)
                    }
                    .floatingTabBarContentInset()
                }
            }
            .background(AppBackground())
            .navigationTitle("漫画库")
            .navigationBarTitleDisplayMode(.inline)
            .seamlessNavigationBar()
            .searchable(
                text: $searchText,
                placement: .navigationBarDrawer(displayMode: .always),
                prompt: "搜索漫画"
            )
            .toolbar {
                ToolbarItem(placement: .topBarTrailing) {
                    Button {
                        load()
                    } label: {
                        Image(systemName: "arrow.clockwise")
                    }
                }
            }
            .sheet(item: $zipSheet) { entry in
                LocalZipSheet(entry: entry) { deleted in
                    delete(deleted)
                }
            }
            .alert(
                "删除这部漫画？",
                isPresented: Binding(
                    get: { pendingDelete != nil },
                    set: { if !$0 { pendingDelete = nil } }
                ),
                presenting: pendingDelete
            ) { entry in
                Button("取消", role: .cancel) {
                    pendingDelete = nil
                }
                Button("删除", role: .destructive) {
                    delete(entry)
                }
            } message: { _ in
                Text("会同时删除这部作品的 ZIP 和 PDF 文件，且无法恢复。")
            }
            .onAppear(perform: load)
            .onReceive(
                NotificationCenter.default.publisher(for: .downloadsChanged)
            ) { _ in
                load()
            }
        }
    }

    private func mangaCard(_ entry: LocalManga) -> some View {
        LocalMangaCard(entry: entry)
            .contentShape(Rectangle())
            .onTapGesture {
                open(entry)
            }
            .contextMenu {
                if let pdf = entry.pdfURL {
                    Button {
                        readerRouter.openPDF(pdf)
                    } label: {
                        Label("打开 PDF", systemImage: "doc.richtext")
                    }
                    ShareLink(item: pdf) {
                        Label("分享 PDF", systemImage: "square.and.arrow.up")
                    }
                }
                if let zip = entry.zipURL {
                    if entry.pdfURL == nil {
                        Button {
                            zipSheet = entry
                        } label: {
                            Label("打开 ZIP", systemImage: "doc.zipper")
                        }
                    }
                    ShareLink(item: zip) {
                        Label("分享 ZIP", systemImage: "square.and.arrow.up")
                    }
                }
                Button(role: .destructive) {
                    pendingDelete = entry
                } label: {
                    Label("删除漫画", systemImage: "trash")
                }
            }
    }

    private func open(_ entry: LocalManga) {
        if let pdf = entry.pdfURL {
            readerRouter.openPDF(pdf)
        } else if entry.zipURL != nil {
            zipSheet = entry
        }
    }

    private func load() {
        entries = LocalLibrary.scan()
    }

    private func delete(_ entry: LocalManga) {
        if let pdf = entry.pdfURL {
            try? FileManager.default.removeItem(at: pdf)
        }
        if let zip = entry.zipURL {
            try? FileManager.default.removeItem(at: zip)
        }
        pendingDelete = nil
        load()
        NotificationCenter.default.post(name: .downloadsChanged, object: nil)
    }
}

private struct LocalMangaCard: View {
    let entry: LocalManga
    @State private var image: UIImage?
    @State private var pages: Int?

    var body: some View {
        VStack(alignment: .leading, spacing: 6) {
            Color.clear
                .aspectRatio(3.0 / 4.0, contentMode: .fit)
                .overlay {
                    ZStack {
                        RoundedRectangle(cornerRadius: 10, style: .continuous)
                            .fill(Color.primary.opacity(0.05))

                        if let image {
                            Image(uiImage: image)
                                .resizable()
                                .interpolation(.low)
                                .scaledToFill()
                        } else {
                            Image(systemName: "book.closed")
                                .font(.title3)
                                .foregroundStyle(Color.primary.opacity(0.18))
                        }
                    }
                }
                .clipped()
            .clipShape(RoundedRectangle(cornerRadius: 10, style: .continuous))
            .overlay(
                RoundedRectangle(cornerRadius: 10, style: .continuous)
                    .stroke(Color.primary.opacity(0.08), lineWidth: 1)
            )

            Text(entry.title)
                .font(.subheadline)
                .foregroundStyle(Color.primary.opacity(0.92))
                .lineLimit(2, reservesSpace: true)
                .multilineTextAlignment(.leading)

            HStack(spacing: 4) {
                if let pages {
                    Text("\(pages)P")
                }
                Text(LocalLibraryDateFormat.string(from: entry.date))
            }
            .font(.caption)
            .foregroundStyle(.secondary)
            .lineLimit(1)
        }
        .frame(maxWidth: .infinity, alignment: .leading)
        .task(id: entry.id) {
            let info = await LocalLibraryCache.shared.info(for: entry)
            guard !Task.isCancelled else { return }
            image = info.cover
            pages = info.pages
        }
    }
}

private struct LocalZipSheet: View {
    let entry: LocalManga
    let onDelete: (LocalManga) -> Void
    @Environment(\.dismiss) private var dismiss

    var body: some View {
        NavigationStack {
            VStack(spacing: 14) {
                Image(systemName: "doc.zipper")
                    .font(.system(size: 42))
                    .foregroundStyle(.blue)
                Text(entry.title)
                    .font(.headline)
                    .multilineTextAlignment(.center)
                Text("这是只下载了 ZIP 的漫画，还没有生成 PDF。")
                    .font(.caption)
                    .foregroundStyle(.secondary)
                    .multilineTextAlignment(.center)

                if let zip = entry.zipURL {
                    ShareLink(item: zip) {
                        Label("分享 / 存储 ZIP", systemImage: "square.and.arrow.up")
                            .font(.subheadline.bold())
                            .frame(maxWidth: .infinity)
                            .padding(.vertical, 12)
                    }
                    .buttonStyle(.borderedProminent)
                    .tint(.mint)
                    .foregroundStyle(.black)
                    .padding(.top, 4)
                }

                Button(role: .destructive) {
                    onDelete(entry)
                    dismiss()
                } label: {
                    Label("删除这部漫画", systemImage: "trash")
                }
                .padding(.top, 6)

                Spacer()
            }
            .padding(24)
            .navigationTitle("ZIP 漫画")
            .navigationBarTitleDisplayMode(.inline)
            .toolbar {
                ToolbarItem(placement: .topBarTrailing) {
                    Button("完成") { dismiss() }
                }
            }
        }
    }
}

private let selectionAnnotationMarker = "wnacg.page.selection"

@MainActor
private final class PDFEditorModel: ObservableObject {
    let url: URL
    let document: PDFDocument?
    @Published var currentPageIndex = 0
    @Published private(set) var pageCount = 0
    @Published var errorMessage: String?

    init(url: URL) {
        self.url = url
        let document = PDFDocument(url: url)
        self.document = document
        pageCount = document?.pageCount ?? 0
    }

    func deletePages(_ indexes: Set<Int>) -> Bool {
        guard let document else {
            errorMessage = "无法打开 PDF。"
            return false
        }
        let valid = indexes.filter {
            $0 >= 0 && $0 < document.pageCount
        }
        guard !valid.isEmpty else { return false }
        guard valid.count < document.pageCount else {
            errorMessage = "不能删除全部页面。"
            return false
        }

        clearSelectionAnnotations()
        for index in valid.sorted(by: >) {
            document.removePage(at: index)
        }
        pageCount = document.pageCount
        currentPageIndex = min(currentPageIndex, max(0, pageCount - 1))

        guard let data = document.dataRepresentation() else {
            errorMessage = "无法重新生成 PDF 数据。"
            return false
        }
        do {
            try data.write(to: url, options: .atomic)
            return true
        } catch {
            errorMessage = error.localizedDescription
            return false
        }
    }

    private func clearSelectionAnnotations() {
        guard let document else { return }
        for pageIndex in 0..<document.pageCount {
            guard let page = document.page(at: pageIndex) else { continue }
            for annotation in page.annotations
            where annotation.contents == selectionAnnotationMarker {
                page.removeAnnotation(annotation)
            }
        }
    }
}

struct PDFPreviewView: View {
    let url: URL
    let onClose: () -> Void
    @StateObject private var model: PDFEditorModel
    @State private var isEditing = false
    @State private var selectedPages: Set<Int> = []
    @State private var showDeleteConfirmation = false
    /// Single tap on a PDF page toggles immersive full-screen chrome, matching
    /// the online reader.
    @State private var chromeHidden = false
    @State private var scrollProgress: Double = 0

    init(url: URL, onClose: @escaping () -> Void) {
        self.url = url
        self.onClose = onClose
        _model = StateObject(wrappedValue: PDFEditorModel(url: url))
    }

    var body: some View {
        ZStack(alignment: .top) {
            Group {
                if let document = model.document {
                    PDFKitView(
                        document: document,
                        currentPageIndex: $model.currentPageIndex,
                        isEditing: isEditing,
                        selectedPages: $selectedPages,
                        scrollProgress: $scrollProgress,
                        onSwipeExit: onClose,
                        onToggleChrome: {
                            withAnimation(.easeInOut(duration: 0.2)) {
                                chromeHidden.toggle()
                            }
                        }
                    )
                    .id(model.pageCount)
                    .ignoresSafeArea()
                } else {
                    ContentUnavailableView(
                        "无法打开 PDF",
                        systemImage: "doc.richtext",
                        description: Text("文件可能已损坏")
                    )
                    .frame(maxWidth: .infinity, maxHeight: .infinity)
                    .background(Color.black)
                }
            }
            .overlay(alignment: .bottom) {
                if isEditing, model.pageCount > 0 {
                    editBar
                        .padding(.horizontal, 16)
                        .padding(.bottom, 24)
                        .transition(.move(edge: .bottom).combined(with: .opacity))
                }
            }
            .animation(.easeInOut(duration: 0.2), value: isEditing)

            if !isEditing {
                PDFProgressHUD(
                    progress: scrollProgress,
                    pageCount: model.pageCount
                )
                .padding(.bottom, 24)
                .opacity(chromeHidden ? 0 : 1)
                .allowsHitTesting(false)
                .animation(.easeInOut(duration: 0.2), value: chromeHidden)
                .frame(maxHeight: .infinity, alignment: .bottom)
            }

            pdfChrome()
                .ignoresSafeArea(edges: .top)
                .opacity(chromeHidden ? 0 : 1)
                .allowsHitTesting(!chromeHidden)
                .animation(.easeInOut(duration: 0.2), value: chromeHidden)
        }
        .background(Color.black.ignoresSafeArea())
        .toolbar(.hidden, for: .navigationBar)
        .statusBarHidden(true)
        .preferredColorScheme(.dark)
        .alert("删除选中的页？", isPresented: $showDeleteConfirmation) {
            Button("取消", role: .cancel) {}
            Button("删除", role: .destructive) {
                if model.deletePages(selectedPages) {
                    selectedPages.removeAll()
                    NotificationCenter.default.post(
                        name: .downloadsChanged, object: nil
                    )
                }
            }
        } message: {
            Text(
                "共 \(selectedPages.count) 页，此操作会直接覆盖保存当前 PDF。"
            )
        }
        .alert(
            "编辑失败",
            isPresented: Binding(
                get: { model.errorMessage != nil },
                set: { if !$0 { model.errorMessage = nil } }
            )
        ) {
            Button("好", role: .cancel) {}
        } message: {
            Text(model.errorMessage ?? "")
        }
    }

    /// Floating chrome over the PDF, matching the online reader: close on the
    /// left, page counter pill in the middle, edit key on the right.
    private func pdfChrome() -> some View {
        HStack(spacing: 10) {
            Button {
                onClose()
            } label: {
                pdfChromeCircle("xmark")
            }
            .buttonStyle(.plain)
            .contentShape(Circle())
            .accessibilityLabel("关闭阅读")

            Spacer(minLength: 0)

            if model.document != nil {
                Text("\(model.pageCount)P")
                    .font(.caption.weight(.semibold))
                    .monospacedDigit()
                    .foregroundStyle(.white)
                    .padding(.horizontal, 12)
                    .padding(.vertical, 8)
                    .contentShape(Capsule())
                    .glassEffect(.regular, in: Capsule())
            }

            Button {
                withAnimation(.easeInOut(duration: 0.2)) {
                    isEditing.toggle()
                    if !isEditing {
                        selectedPages.removeAll()
                        chromeHidden = false
                    }
                }
            } label: {
                pdfChromeCircle(isEditing ? "checkmark" : "pencil")
            }
            .buttonStyle(.plain)
            .contentShape(Circle())
            .disabled(model.document == nil || model.pageCount == 0)
            .accessibilityLabel(isEditing ? "完成编辑" : "编辑")
        }
        .frame(maxWidth: .infinity)
        .padding(.horizontal, 24)
        .padding(.top, 48)
        .zIndex(2)
    }

    private func pdfChromeCircle(_ systemName: String) -> some View {
        Image(systemName: systemName)
            .font(.subheadline.weight(.semibold))
            .foregroundStyle(.white)
            .frame(width: 44, height: 44)
            .contentShape(Circle())
            .glassEffect(.regular, in: Circle())
    }

    private var editBar: some View {
        HStack(spacing: 12) {
            Text(
                selectedPages.isEmpty
                    ? "点击页面选择要删除的页"
                    : "已选 \(selectedPages.count) 页"
            )
            .font(.caption)
            .foregroundStyle(.white.opacity(0.8))

            Spacer(minLength: 4)

            if !selectedPages.isEmpty {
                Button("取消选择") {
                    selectedPages.removeAll()
                }
                .font(.caption)
                .foregroundStyle(.white)
            }

            Button(role: .destructive) {
                showDeleteConfirmation = true
            } label: {
                Label("删除选中", systemImage: "trash")
            }
            .font(.subheadline)
            .disabled(selectedPages.isEmpty)
        }
        .padding(.horizontal, 16)
        .padding(.vertical, 10)
        .background(
            .ultraThinMaterial,
            in: RoundedRectangle(cornerRadius: 22, style: .continuous)
        )
        .overlay(
            RoundedRectangle(cornerRadius: 22, style: .continuous)
                .stroke(.white.opacity(0.12), lineWidth: 0.5)
        )
    }
}

/// Floating progress pill shown while scrolling the PDF, matching the online
/// reader's "8% · 共 32P" HUD.
private struct PDFProgressHUD: View {
    let progress: Double
    let pageCount: Int

    @State private var visible = false
    @State private var hideTask: Task<Void, Never>?

    private var percent: Int {
        Int((min(1, max(0, progress)) * 100).rounded())
    }

    var body: some View {
        Text("\(percent)% · 共 \(pageCount)P")
            .font(.caption.weight(.semibold))
            .monospacedDigit()
            .foregroundStyle(.white)
            .padding(.horizontal, 14)
            .padding(.vertical, 8)
            .glassEffect(.regular, in: Capsule())
            .opacity(visible ? 1 : 0)
            .animation(.easeInOut(duration: 0.2), value: visible)
            .allowsHitTesting(false)
            .accessibilityLabel("阅读进度 \(percent)%，共 \(pageCount) 页")
            .onChange(of: progress) { _, _ in
                flash()
            }
            .onAppear { flash() }
    }

    private func flash() {
        hideTask?.cancel()
        visible = true
        hideTask = Task { @MainActor in
            try? await Task.sleep(nanoseconds: 1_500_000_000)
            guard !Task.isCancelled else { return }
            visible = false
        }
    }
}

private struct PDFKitView: UIViewRepresentable {
    let document: PDFDocument
    @Binding var currentPageIndex: Int
    let isEditing: Bool
    @Binding var selectedPages: Set<Int>
    @Binding var scrollProgress: Double
    let onSwipeExit: () -> Void
    let onToggleChrome: () -> Void

    func makeCoordinator() -> Coordinator {
        Coordinator(self)
    }

    func makeUIView(context: Context) -> PDFView {
        let view = PDFView()
        view.autoScales = true
        view.displayMode = .singlePageContinuous
        view.displayDirection = .vertical
        view.backgroundColor = .black
        // Remove the dark page-break gap between PDF pages. The generated
        // PDFs have edge-to-edge pages, so the gap was PDFKit's page-break
        // background, not part of the file.
        view.displaysPageBreaks = false
        view.pageBreakMargins = .zero
        view.pageShadowsEnabled = false
        view.document = document
        context.coordinator.observe(view)
        context.coordinator.pdfView = view
        context.coordinator.observeScroll(in: view)

        let tap = UITapGestureRecognizer(
            target: context.coordinator,
            action: #selector(Coordinator.handleTap(_:))
        )
        tap.cancelsTouchesInView = false
        view.addGestureRecognizer(tap)

        let swipeLeft = UISwipeGestureRecognizer(
            target: context.coordinator,
            action: #selector(Coordinator.handleSwipeExit(_:))
        )
        swipeLeft.direction = .left
        swipeLeft.cancelsTouchesInView = false
        swipeLeft.delegate = context.coordinator
        view.addGestureRecognizer(swipeLeft)

        let edgePan = UIScreenEdgePanGestureRecognizer(
            target: context.coordinator,
            action: #selector(Coordinator.handleEdgePanExit(_:))
        )
        edgePan.edges = .left
        edgePan.cancelsTouchesInView = false
        edgePan.delegate = context.coordinator
        view.addGestureRecognizer(edgePan)

        showCurrentPage(in: view)
        context.coordinator.syncSelection()
        return view
    }

    func updateUIView(_ view: PDFView, context: Context) {
        context.coordinator.parent = self
        context.coordinator.pdfView = view
        if view.document !== document {
            view.document = document
        }
        showCurrentPage(in: view)
        context.coordinator.syncSelection()
    }

    static func dismantleUIView(_ uiView: PDFView, coordinator: Coordinator) {
        coordinator.stopObserving()
        coordinator.clearSelectionAnnotations()
    }

    private func showCurrentPage(in view: PDFView) {
        guard document.pageCount > 0 else { return }
        let index = min(max(0, currentPageIndex), document.pageCount - 1)
        guard let page = document.page(at: index),
              view.currentPage !== page else { return }
        view.go(to: page)
    }

    final class Coordinator: NSObject, UIGestureRecognizerDelegate {
        var parent: PDFKitView
        weak var pdfView: PDFView?
        private var annotations: [Int: PDFAnnotation] = [:]
        private var scrollView: UIScrollView?
        private var scrollObservations: [NSKeyValueObservation] = []
        private var scrollRetries = 0

        init(_ parent: PDFKitView) {
            self.parent = parent
        }

        func gestureRecognizer(
            _ gestureRecognizer: UIGestureRecognizer,
            shouldRecognizeSimultaneouslyWith otherGestureRecognizer: UIGestureRecognizer
        ) -> Bool {
            true
        }

        func observe(_ view: PDFView) {
            NotificationCenter.default.addObserver(
                self,
                selector: #selector(pageChanged(_:)),
                name: .PDFViewPageChanged,
                object: view
            )
        }

        func stopObserving() {
            NotificationCenter.default.removeObserver(self)
            scrollObservations.forEach { $0.invalidate() }
            scrollObservations.removeAll()
            scrollView = nil
        }

        /// The PDF page count stays fixed in the top pill; the moving progress
        /// lives in the bottom HUD, so observe PDFKit's inner scroll view.
        func observeScroll(in view: PDFView) {
            guard scrollView == nil, !parent.isEditing else { return }
            guard let scroll = Self.findScrollView(in: view) else {
                guard scrollRetries < 8 else { return }
                scrollRetries += 1
                DispatchQueue.main.asyncAfter(deadline: .now() + 0.1) { [weak self, weak view] in
                    guard let self, let view else { return }
                    self.observeScroll(in: view)
                }
                return
            }
            scrollView = scroll
            scrollObservations = [
                scroll.observe(\.contentOffset, options: [.new]) { [weak self] _, _ in
                    self?.updateProgress()
                },
                scroll.observe(\.contentSize, options: [.new]) { [weak self] _, _ in
                    self?.updateProgress()
                }
            ]
            updateProgress()
        }

        private static func findScrollView(in view: UIView) -> UIScrollView? {
            if let scroll = view as? UIScrollView { return scroll }
            for sub in view.subviews {
                if let found = findScrollView(in: sub) { return found }
            }
            return nil
        }

        private func updateProgress() {
            guard let scroll = scrollView else { return }
            let top = scroll.adjustedContentInset.top
            let bottom = scroll.adjustedContentInset.bottom
            let scrollable = scroll.contentSize.height + top + bottom - scroll.bounds.height
            let value: Double
            if scrollable > 1 {
                value = min(1, max(0, Double((scroll.contentOffset.y + top) / scrollable)))
            } else {
                value = 0
            }
            DispatchQueue.main.async { [weak self] in
                guard let self, self.parent.scrollProgress != value else { return }
                self.parent.scrollProgress = value
            }
        }

        @objc private func pageChanged(_ notification: Notification) {
            guard let view = notification.object as? PDFView,
                  let page = view.currentPage,
                  let document = view.document else {
                return
            }
            let index = document.index(for: page)
            guard index != parent.currentPageIndex else { return }
            DispatchQueue.main.async { [weak self] in
                self?.parent.currentPageIndex = index
            }
        }

        @objc func handleTap(_ gesture: UITapGestureRecognizer) {
            guard parent.isEditing else {
                parent.onToggleChrome()
                return
            }
            guard let view = pdfView,
                  let document = view.document else {
                return
            }
            let point = gesture.location(in: view)
            guard let page = view.page(for: point, nearest: true) else {
                return
            }
            let index = document.index(for: page)
            guard index >= 0, index < document.pageCount else { return }

            var selection = parent.selectedPages
            if selection.contains(index) {
                selection.remove(index)
                removeAnnotation(for: index)
            } else {
                selection.insert(index)
                addAnnotation(for: index, page: page)
            }
            parent.selectedPages = selection
        }

        @objc func handleSwipeExit(_ gesture: UISwipeGestureRecognizer) {
            guard !parent.isEditing else { return }
            parent.onSwipeExit()
        }

        @objc func handleEdgePanExit(_ gesture: UIScreenEdgePanGestureRecognizer) {
            guard !parent.isEditing else { return }
            guard gesture.state == .ended else { return }
            guard gesture.translation(in: pdfView).x > 70 else { return }
            parent.onSwipeExit()
        }

        func syncSelection() {
            guard let document = pdfView?.document else {
                clearSelectionAnnotations()
                return
            }
            let desired = parent.isEditing ? parent.selectedPages : []

            for index in Array(annotations.keys) where !desired.contains(index) {
                removeAnnotation(for: index)
            }
            for index in desired where annotations[index] == nil {
                guard let page = document.page(at: index) else { continue }
                addAnnotation(for: index, page: page)
            }
        }

        func clearSelectionAnnotations() {
            for index in Array(annotations.keys) {
                removeAnnotation(for: index)
            }
        }

        private func addAnnotation(for index: Int, page: PDFPage) {
            guard annotations[index] == nil else { return }
            let bounds = page.bounds(for: .mediaBox)
            guard !bounds.isEmpty else { return }

            let annotation = PDFAnnotation(
                bounds: bounds,
                forType: .square,
                withProperties: nil
            )
            annotation.color = UIColor.systemMint.withAlphaComponent(0.8)
            annotation.interiorColor = UIColor.systemMint.withAlphaComponent(0.18)
            let border = PDFBorder()
            border.lineWidth = 2
            annotation.border = border
            annotation.contents = selectionAnnotationMarker
            page.addAnnotation(annotation)
            annotations[index] = annotation
        }

        private func removeAnnotation(for index: Int) {
            guard let annotation = annotations.removeValue(forKey: index),
                  let document = pdfView?.document,
                  let page = document.page(at: index) else {
                return
            }
            page.removeAnnotation(annotation)
        }
    }
}
