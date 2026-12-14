## Yomio iOS v1.27.0

### 免代理直连（DoH）
- `DoHResolver` 与 Windows 端同步：并行请求 doh.pub、AliDNS 的 IP 接口（223.5.5.5 / 120.53.53.53）、AliDNS 域名接口和 Cloudflare DoH
- 对候选 IP 并发做真实 TLS 校验（SNI + 证书），使用第一个通过校验的 IP
- 内置实测备用 IP 也走同一套校验；解析结果缓存 10 分钟
- 不再依赖已被污染的运营商 DNS，避免解析阶段长时间卡住

### PDF 转换
- 明确支持 JPEG、PNG、WebP 页面：`UIImage` 解码失败时用 ImageIO 兜底
- 保持统一页面宽度 595pt，横向/竖向图片不再出现页面宽度不一致
- ZIP 中混入 WebP 页面也能正常生成 PDF

### 版本
- `1.27.0`（build 277）
- 产物：`WnacgDownloader-unsigned.ipa`
