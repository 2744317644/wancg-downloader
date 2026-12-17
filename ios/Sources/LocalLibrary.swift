import CryptoKit
import Foundation
import ImageIO
import UIKit

/// 一部本地漫画；同一个作品名的 ZIP 和 PDF 合并为一张卡片。
struct LocalManga: Identifiable, Hashable {
    let id: String
    let title: String
    let zipURL: URL?
    let pdfURL: URL?
    let date: Date
    let size: Int64
}

struct LocalMangaInfo {
    let pages: Int?
    let cover: UIImage?
}

enum LocalLibrary {
    static func scan() -> [LocalManga] {
        let files = DownloadFolders.allFiles()
        struct Group {
            var title: String
            var zip: URL?
            var pdf: URL?
            var date: Date
            var size: Int64
        }

        var groups: [String: Group] = [:]
        for url in files {
            let ext = url.pathExtension.lowercased()
            guard ext == "zip" || ext == "pdf" else { continue }
            let title = url.deletingPathExtension().lastPathComponent
            guard !title.isEmpty else { continue }
            let key = title.lowercased()
            let values = try? url.resourceValues(
                forKeys: [.contentModificationDateKey, .fileSizeKey]
            )
            let date = values?.contentModificationDate ?? .distantPast
            let size = Int64(values?.fileSize ?? 0)

            var group = groups[key] ?? Group(
                title: title, zip: nil, pdf: nil, date: .distantPast, size: 0
            )
            if ext == "zip" {
                group.zip = url
            } else {
                group.pdf = url
            }
            if date > group.date {
                group.date = date
            }
            group.size += size
            groups[key] = group
        }

        return groups.values.map { group in
            LocalManga(
                id: group.title.lowercased(),
                title: group.title,
                zipURL: group.zip,
                pdfURL: group.pdf,
                date: group.date,
                size: group.size
            )
        }
        .sorted { $0.date > $1.date }
    }
}

/// 封面与页数生成放在后台，并缓存到 Caches；PDF 优先用第一页，ZIP 用第一张图片。
actor LocalLibraryCache {
    static let shared = LocalLibraryCache()

    private var memory: [String: LocalMangaInfo] = [:]
    private var inFlight: [String: Task<LocalMangaInfo, Never>] = [:]
    private let directory: URL

    private init() {
        let caches = FileManager.default.urls(
            for: .cachesDirectory, in: .userDomainMask
        )[0]
        directory = caches.appendingPathComponent(
            "LocalLibraryCovers", isDirectory: true
        )
        try? FileManager.default.createDirectory(
            at: directory, withIntermediateDirectories: true
        )
    }

    func info(for manga: LocalManga) async -> LocalMangaInfo {
        if let cached = memory[manga.id] {
            return cached
        }
        if let running = inFlight[manga.id] {
            return await running.value
        }
        let directory = self.directory
        let task = Task.detached(priority: .utility) { () -> LocalMangaInfo in
            await Self.buildInfo(for: manga, directory: directory)
        }
        inFlight[manga.id] = task
        let info = await task.value
        inFlight[manga.id] = nil
        memory[manga.id] = info
        return info
    }

    private static func buildInfo(
        for manga: LocalManga, directory: URL
    ) async -> LocalMangaInfo {
        let stamp = Int(manga.date.timeIntervalSince1970)
        let digest = SHA256.hash(data: Data("\(manga.id)|\(stamp)".utf8))
            .map { String(format: "%02x", $0) }
            .joined()
        let cacheURL = directory.appendingPathComponent(digest + ".jpg")
        var cover: UIImage?
        if let data = try? Data(contentsOf: cacheURL) {
            cover = UIImage(data: data)
        }

        var pages: Int?
        if let pdfURL = manga.pdfURL {
            let pdf = pdfInfo(for: pdfURL)
            if let count = pdf.pages, count > 0 {
                pages = count
            }
            if cover == nil {
                cover = pdf.cover
            }
        }
        if let zipURL = manga.zipURL {
            if pages == nil {
                pages = ZipExtractor.imageCount(in: zipURL)
            }
            if cover == nil, let data = ZipExtractor.firstImageData(from: zipURL) {
                cover = downscaledImage(from: data)
            }
        }

        if let cover, let jpeg = cover.jpegData(compressionQuality: 0.85) {
            try? jpeg.write(to: cacheURL, options: .atomic)
        }
        return LocalMangaInfo(pages: pages, cover: cover)
    }

    /// 用 CoreGraphics 渲染 PDF 第一页，可安全放到后台线程执行。
    private static func pdfInfo(for url: URL) -> (pages: Int?, cover: UIImage?) {
        guard let document = CGPDFDocument(url as CFURL) else {
            return (nil, nil)
        }
        let count = document.numberOfPages
        guard count > 0, let page = document.page(at: 1) else {
            return (count, nil)
        }
        let box = page.getBoxRect(.mediaBox)
        guard box.width > 1, box.height > 1 else { return (count, nil) }

        let targetWidth: CGFloat = 600
        let targetHeight = max(1, targetWidth * box.height / box.width)
        let size = CGSize(width: targetWidth, height: targetHeight)
        let image = UIGraphicsImageRenderer(size: size).image { context in
            let cg = context.cgContext
            cg.setFillColor(UIColor.black.cgColor)
            cg.fill(CGRect(origin: .zero, size: size))
            cg.saveGState()
            cg.translateBy(x: 0, y: size.height)
            cg.scaleBy(
                x: size.width / box.width,
                y: -size.height / box.height
            )
            cg.translateBy(x: -box.origin.x, y: -box.origin.y)
            cg.drawPDFPage(page)
            cg.restoreGState()
        }
        return (count, image)
    }

    private static func downscaledImage(
        from data: Data, maxPixel: CGFloat = 900
    ) -> UIImage? {
        guard let source = CGImageSourceCreateWithData(
            data as CFData, nil
        ) else {
            return UIImage(data: data)
        }
        let options: [CFString: Any] = [
            kCGImageSourceCreateThumbnailFromImageAlways: true,
            kCGImageSourceThumbnailMaxPixelSize: maxPixel,
            kCGImageSourceCreateThumbnailWithTransform: true,
            kCGImageSourceShouldCacheImmediately: true,
        ]
        if let cgImage = CGImageSourceCreateThumbnailAtIndex(
            source, 0, options as CFDictionary
        ) {
            return UIImage(cgImage: cgImage)
        }
        return UIImage(data: data)
    }
}
