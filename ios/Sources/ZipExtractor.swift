import Foundation
import ZIPFoundation

enum ZipExtractor {
    private static let imageExtensions: Set<String> = [
        "jpg", "jpeg", "jpe", "jfif", "png", "webp",
        "gif", "bmp", "tif", "tiff",
    ]

    static func validate(_ zipURL: URL) throws {
        _ = try Archive(url: zipURL, accessMode: .read)
    }

    /// 漫画库封面/页数用：只读取条目，不落盘。
    static func imageCount(in zipURL: URL) -> Int? {
        let archive: Archive
        do {
            archive = try Archive(url: zipURL, accessMode: .read)
        } catch {
            return nil
        }
        return imageEntries(in: archive).count
    }

    static func firstImageData(from zipURL: URL) -> Data? {
        let archive: Archive
        do {
            archive = try Archive(url: zipURL, accessMode: .read)
        } catch {
            return nil
        }
        guard let entry = imageEntries(in: archive).first else {
            return nil
        }
        var data = Data()
        do {
            _ = try archive.extract(entry, consumer: { data.append($0) })
            return data
        } catch {
            return nil
        }
    }

    private static func imageEntries(in archive: Archive) -> [Entry] {
        var entries: [Entry] = []
        for entry in archive {
            guard entry.type == .file else { continue }
            let path = entry.path.replacingOccurrences(of: "\\", with: "/")
            if path.contains("__MACOSX") || path.hasPrefix(".") { continue }
            let ext = URL(fileURLWithPath: path).pathExtension.lowercased()
            guard imageExtensions.contains(ext) else { continue }
            entries.append(entry)
        }
        return entries.sorted { naturalLess($0.path, $1.path) }
    }

    static func extractImages(from zipURL: URL) throws -> [URL] {
        let fileManager = FileManager.default
        let root = fileManager.temporaryDirectory
            .appendingPathComponent("wnacg-\(UUID().uuidString)", isDirectory: true)
        try fileManager.createDirectory(at: root, withIntermediateDirectories: true)
        var succeeded = false
        defer {
            if !succeeded {
                try? fileManager.removeItem(at: root)
            }
        }

        let archive = try Archive(url: zipURL, accessMode: .read)
        var entries: [Entry] = []
        var totalBytes: UInt64 = 0
        for entry in archive {
            guard entry.type == .file else { continue }
            let path = entry.path.replacingOccurrences(of: "\\", with: "/")
            if path.contains("__MACOSX") || path.hasPrefix(".") { continue }
            let ext = URL(fileURLWithPath: path).pathExtension.lowercased()
            guard imageExtensions.contains(ext) else { continue }
            totalBytes += UInt64(entry.uncompressedSize)
            guard entries.count < 3000, totalBytes < 1_500_000_000 else {
                throw WnacgError.message("压缩包内容过大，已停止解压")
            }
            entries.append(entry)
        }

        entries.sort { naturalLess($0.path, $1.path) }
        guard !entries.isEmpty else {
            throw WnacgError.message("压缩包里没有找到图片")
        }

        var images: [URL] = []
        for (index, entry) in entries.enumerated() {
            let ext = URL(fileURLWithPath: entry.path).pathExtension.lowercased()
            let name = String(format: "%05d.%@", index, ext)
            let destination = root.appendingPathComponent(name)
            _ = try archive.extract(entry, to: destination)
            if fileManager.fileExists(atPath: destination.path) {
                images.append(destination)
            }
        }
        succeeded = true
        return images
    }

    private enum Token: Equatable {
        case number(Int)
        case text(String)
    }

    private static func tokens(_ value: String) -> [Token] {
        var result: [Token] = []
        var current = ""
        var currentIsNumber = false

        for character in value.lowercased() {
            let isNumber = character.isNumber
            if current.isEmpty {
                current = String(character)
                currentIsNumber = isNumber
            } else if isNumber == currentIsNumber {
                current.append(character)
            } else {
                result.append(currentIsNumber ? .number(Int(current) ?? 0) : .text(current))
                current = String(character)
                currentIsNumber = isNumber
            }
        }
        if !current.isEmpty {
            result.append(currentIsNumber ? .number(Int(current) ?? 0) : .text(current))
        }
        return result
    }

    private static func naturalLess(_ lhs: String, _ rhs: String) -> Bool {
        let left = tokens(lhs)
        let right = tokens(rhs)
        for (a, b) in zip(left, right) {
            switch (a, b) {
            case let (.number(x), .number(y)):
                if x != y { return x < y }
            case let (.text(x), .text(y)):
                if x != y { return x < y }
            case (.number, .text):
                return true
            case (.text, .number):
                return false
            }
        }
        return left.count < right.count
    }
}
