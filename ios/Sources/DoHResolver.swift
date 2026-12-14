import Foundation
import Network
import Security

final class DoHResolver: @unchecked Sendable {
    static let shared = DoHResolver()

    // Mirrors the Windows client: query several DoH providers in parallel and
    // use the first IP that passes a real TLS handshake for the original host.
    // The IP-based AliDNS endpoints do not require DNS for the DoH hostname,
    // so they still work when the carrier DNS is blocked or poisoned.
    private static let endpointTemplates: [String] = [
        "https://doh.pub/dns-query?name={host}&type=A",
        "https://223.5.5.5/resolve?name={host}&type=1",
        "https://120.53.53.53/dns-query?name={host}&type=A",
        "https://dns.alidns.com/resolve?name={host}&type=1",
        "https://cloudflare-dns.com/dns-query?name={host}&type=A",
    ]

    // Previously measured IPs are kept as an extra candidate source; every
    // static IP still has to pass the same TLS validation before being used.
    private static let staticIPs: [String: [String]] = [
        "www.wnacg.com": ["104.20.44.182", "172.66.175.138"],
        "wnacg.com": ["104.20.44.182", "172.66.175.138"],
        "t4.qy0.ru": ["104.20.44.182", "172.66.175.138"],
        "img5.qy0.ru": ["172.66.175.138", "104.20.44.182"],
        "img4.qy0.ru": ["172.66.175.138", "104.20.44.182"],
        "dl1.wn01.download": ["185.243.218.90", "51.159.194.108"],
        "img4.wnacg.com": ["172.67.74.237", "104.26.12.109"],
        "d1.wcdn.date": ["172.67.158.148", "104.21.33.39"],
    ]

    private struct CacheEntry {
        let expires: Date
        let ips: [String]
    }

    private var cache: [String: CacheEntry] = [:]
    private let lock = NSLock()
    private let session: URLSession

    private let endpointTimeout: TimeInterval = 8
    private let probeTimeout: TimeInterval = 5

    private init() {
        let configuration = URLSessionConfiguration.ephemeral
        configuration.timeoutIntervalForRequest = 8
        configuration.timeoutIntervalForResource = 12
        configuration.requestCachePolicy = .reloadIgnoringLocalAndRemoteCacheData
        session = URLSession(configuration: configuration)
    }

    func resolve(host: String) async throws -> [String] {
        let normalized = host.lowercased()
            .trimmingCharacters(in: CharacterSet(charactersIn: "[]"))
        if isIPv4(normalized) {
            return [normalized]
        }

        if let cached = cachedIPs(for: normalized) {
            return cached
        }

        // Run every DoH endpoint and the static-IP source in the same race.
        // Group tasks observe cancellation, so the first TLS-valid answer
        // returns without waiting for the other providers' timeouts.
        let valid = await withTaskGroup(of: [String].self) { group -> [String] in
            for template in Self.endpointTemplates {
                group.addTask {
                    await self.resolveViaEndpoint(template: template, host: normalized)
                }
            }
            group.addTask {
                await self.resolveStatic(host: normalized)
            }

            for await ips in group {
                if !ips.isEmpty {
                    group.cancelAll()
                    return ips
                }
            }
            return []
        }

        guard !valid.isEmpty else {
            throw WnacgError.message(
                "DoH 解析失败：\(normalized)（没有可用的 IP，或返回的 IP 无法建立 TLS 连接）"
            )
        }
        store(valid, for: normalized)
        return valid
    }

    private func resolveViaEndpoint(
        template: String,
        host: String
    ) async -> [String] {
        do {
            return try await withTimeout(endpointTimeout) {
                let candidates = try await self.query(template: template, host: host)
                guard !candidates.isEmpty else { return [] }
                return await self.validate(host: host, ips: candidates)
            }
        } catch {
            return []
        }
    }

    private func resolveStatic(host: String) async -> [String] {
        var ips = Self.staticIPs[host] ?? []
        if host.range(of: "^img\\d+\\.qy0\\.ru$", options: .regularExpression) != nil {
            ips.append(contentsOf: ["172.66.175.138", "104.20.44.182"])
        }
        guard !ips.isEmpty else { return [] }
        return (try? await withTimeout(endpointTimeout) {
            await self.validate(host: host, ips: ips)
        }) ?? []
    }

    private func query(
        template: String,
        host: String,
        depth: Int = 0,
        visited: Set<String> = []
    ) async throws -> [String] {
        guard depth < 5, !visited.contains(host) else { return [] }
        var visited = visited
        visited.insert(host)

        let escaped = host.addingPercentEncoding(
            withAllowedCharacters: .urlQueryAllowed
        ) ?? host
        let rawURL = template.contains("{host}")
            ? template.replacingOccurrences(of: "{host}", with: escaped)
            : template + (template.contains("?") ? "&" : "?")
                + "name=\(escaped)&type=A"
        guard let url = URL(string: rawURL) else {
            throw WnacgError.message("DoH URL 无效")
        }

        var request = URLRequest(url: url)
        request.timeoutInterval = 8
        request.setValue("application/dns-json", forHTTPHeaderField: "Accept")
        request.setValue("Mozilla/5.0", forHTTPHeaderField: "User-Agent")

        let (data, response) = try await session.data(for: request)
        guard let http = response as? HTTPURLResponse,
              (200..<300).contains(http.statusCode) else {
            throw WnacgError.message("DoH 请求失败")
        }
        guard let object = try JSONSerialization.jsonObject(with: data) as? [String: Any],
              let answers = object["Answer"] as? [[String: Any]] else {
            return []
        }

        var ips: [String] = []
        var cnames: [String] = []
        for answer in answers {
            guard let value = (answer["data"] as? String)?.trimmingCharacters(
                in: .whitespacesAndNewlines
            ), !value.isEmpty else { continue }
            let typeValue: String
            if let intType = answer["type"] as? Int {
                typeValue = String(intType)
            } else if let stringType = answer["type"] as? String {
                typeValue = stringType
            } else {
                continue
            }
            if typeValue == "1", isIPv4(value) {
                if !ips.contains(value) {
                    ips.append(value)
                }
            } else if typeValue == "5" {
                cnames.append(
                    value.trimmingCharacters(in: CharacterSet(charactersIn: "."))
                )
            }
        }

        if ips.isEmpty {
            for cname in cnames {
                if let nested = try? await query(
                    template: template,
                    host: cname,
                    depth: depth + 1,
                    visited: visited
                ), !nested.isEmpty {
                    return nested
                }
            }
        }
        return ips
    }

    private func validate(host: String, ips: [String]) async -> [String] {
        var seen = Set<String>()
        var candidates: [String] = []
        for ip in ips where seen.insert(ip).inserted {
            candidates.append(ip)
            if candidates.count >= 6 { break }
        }
        guard !candidates.isEmpty else { return [] }

        return await withTaskGroup(of: String?.self) { group -> [String] in
            for ip in candidates {
                group.addTask {
                    await self.probeTLS(host: host, ip: ip)
                }
            }
            for await result in group {
                if let result {
                    group.cancelAll()
                    return [result]
                }
            }
            return []
        }
    }

    private func probeTLS(host: String, ip: String) async -> String? {
        guard let port = NWEndpoint.Port(rawValue: 443) else { return nil }
        let tls = NWProtocolTLS.Options()
        host.withCString { name in
            sec_protocol_options_set_tls_server_name(
                tls.securityProtocolOptions,
                name
            )
        }
        let parameters = NWParameters(
            tls: tls,
            tcp: NWProtocolTCP.Options()
        )
        parameters.allowLocalEndpointReuse = true
        let connection = NWConnection(
            host: NWEndpoint.Host(ip),
            port: port,
            using: parameters
        )
        let queue = DispatchQueue(label: "wnacg.tls-probe.\(UUID().uuidString)")
        let timeout = probeTimeout

        return await withTaskGroup(of: String?.self) { group -> String? in
            group.addTask {
                await withTaskCancellationHandler {
                    await withCheckedContinuation {
                        (continuation: CheckedContinuation<String?, Never>) in
                        let state = ProbeContinuation(continuation)
                        connection.stateUpdateHandler = { newState in
                            switch newState {
                            case .ready:
                                state.finish(ip)
                                connection.cancel()
                            case .failed, .cancelled:
                                state.finish(nil)
                            default:
                                break
                            }
                        }
                        connection.start(queue: queue)
                        queue.asyncAfter(deadline: .now() + timeout) {
                            state.finish(nil)
                            connection.cancel()
                        }
                    }
                } onCancel: {
                    connection.cancel()
                }
            }
            group.addTask {
                try? await Task.sleep(
                    nanoseconds: UInt64((timeout + 0.2) * 1_000_000_000)
                )
                connection.cancel()
                return nil
            }
            let first = await group.next() ?? nil
            group.cancelAll()
            return first
        }
    }

    private func withTimeout<T: Sendable>(
        _ seconds: TimeInterval,
        _ operation: @escaping @Sendable () async throws -> T
    ) async throws -> T {
        try await withThrowingTaskGroup(of: T.self) { group in
            group.addTask {
                try await operation()
            }
            group.addTask {
                try await Task.sleep(
                    nanoseconds: UInt64(seconds * 1_000_000_000)
                )
                throw WnacgError.message("DoH 超时")
            }
            guard let value = try await group.next() else {
                throw WnacgError.message("DoH 超时")
            }
            group.cancelAll()
            return value
        }
    }

    private final class ProbeContinuation: @unchecked Sendable {
        private let lock = NSLock()
        private var continuation: CheckedContinuation<String?, Never>?
        private var finished = false

        init(_ continuation: CheckedContinuation<String?, Never>) {
            self.continuation = continuation
        }

        func finish(_ value: String?) {
            lock.lock()
            if finished {
                lock.unlock()
                return
            }
            finished = true
            let continuation = continuation
            self.continuation = nil
            lock.unlock()
            continuation?.resume(returning: value)
        }
    }

    private func isIPv4(_ value: String) -> Bool {
        value.range(
            of: "^\\d{1,3}(\\.\\d{1,3}){3}$", options: .regularExpression
        ) != nil
    }

    private func cachedIPs(for host: String) -> [String]? {
        lock.lock()
        defer { lock.unlock() }
        guard let entry = cache[host], entry.expires > Date() else { return nil }
        return entry.ips
    }

    private func store(_ ips: [String], for host: String) {
        lock.lock()
        cache[host] = CacheEntry(expires: Date().addingTimeInterval(600), ips: ips)
        lock.unlock()
    }
}
