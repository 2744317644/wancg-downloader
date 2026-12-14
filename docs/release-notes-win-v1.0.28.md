## Yomio Windows v1.0.28

### PDF 生成
- 支持 ZIP 中混入的 WebP 页面：使用托管 ImageSharp 解码后转嵌为 PNG，PDF 不再跳过 WebP 页。
- 修复横竖图混排时 PDF 页面宽度不一致的问题：所有页面统一固定宽度 595pt，横向图片按比例缩放，不再比竖向页面更宽。
- 已用 `[花札さくらの] ぎゅってして` 验证：202 页全部生成（含 7 张 WebP），全部页面宽度 595pt；旧 PDF 已备份为 `.pdf.backup-20261214`。

### 兼容
- 仍支持 JPEG（原样 DCTDecode）、PNG（无损 FlateDecode）、WebP（解码后转 PNG）。
- 其他修复包含 1.0.27 的“已存在自动跳过”。

### 安装
- 版本：`1.0.28.0`
- 安装程序：`Yomio-Setup-1.0.28.exe`
- 便携包：`Yomio-win-x64.zip`
