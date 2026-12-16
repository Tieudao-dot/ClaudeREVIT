'use strict';
// Logic của bước "đăng bản dùng thử" (Pre-release) cho repo build truongbk/AIchatREVIT-build.
// Không gọi mạng, không gọi GitHub: chỉ đọc số phiên bản, quyết định đăng hay bỏ qua, soạn tên / thẻ / mô tả.
// Việc đăng thật do job "dang-ban-thu" của .github/workflows/ci.yml làm (gh, token của lần chạy); script này chỉ lập kế hoạch.
// Chỉ chấp nhận đúng file AIchatREVIT-Setup-<số>-thu.exe khớp số phiên bản (bản thử, không quản lý thiết bị); tên khác thì lỗi.
// Chạy tay: node build/dang-ban-thu.js --props Directory.Build.props --file out/installer-thu/AIchatREVIT-Setup-26.12.3-thu.exe
//           [--existing "v26.12.2,v26.12.3"] [--existing-file danh-sach.txt] [--notes-out mo-ta.md] [--github-output $GITHUB_OUTPUT]
// Mã thoát: 0 = xong (đăng hoặc bỏ qua, đều là bình thường); 2 = đầu vào sai (không đọc được số phiên bản, thiếu file...).

const fs = require('fs');
const crypto = require('crypto');

const REPO = 'truongbk/AIchatREVIT-build';
const PRODUCT = 'AIchatREVIT';
// Năm 2 chữ số . tháng 1-12 (không thêm số 0) . số thứ tự trong tháng từ 1 (chủ dự án chốt 15/12/2026).
const VERSION_PATTERN = /^[0-9]{2}\.(?:[1-9]|1[0-2])\.[1-9][0-9]*$/;

function readVersion(propsText) {
  const matches = [...String(propsText).matchAll(/<Version>\s*([^<\s]*)\s*<\/Version>/g)];
  if (matches.length !== 1) {
    throw new Error(`Directory.Build.props phải có đúng một thẻ <Version> (tìm thấy ${matches.length}).`);
  }
  const version = matches[0][1];
  if (!VERSION_PATTERN.test(version)) {
    throw new Error(`Số phiên bản "${version}" sai dạng. Cần: 2 số cuối năm . tháng . số thứ tự (ví dụ 26.12.3).`);
  }
  return version;
}

// Câu báo trước (chủ dự án chốt 16/12/2026): bộ cài chưa ký số nên Windows cảnh báo; cũng nằm trong docs/huong-dan-dang-ban-thu.md.
const UNSIGNED_WARNING = 'Lưu ý: bộ cài này chưa ký số, nên khi chạy Windows sẽ cảnh báo "nhà phát hành không xác định" ' +
  '(Windows protected your PC / Unknown publisher). Đây là điều bình thường với bản thử. ' +
  'Nếu tin nguồn tải, chọn "Thông tin thêm" (More info) rồi "Vẫn chạy" (Run anyway).';

function tagFor(version) { return `v${version}`; }
function assetNameFor(version) { return `${PRODUCT}-Setup-${version}-thu.exe`; }
function titleFor(version) { return `${PRODUCT} ${version} (bản thử)`; }
function downloadUrlFor(version) {
  return `https://github.com/${REPO}/releases/download/${tagFor(version)}/${assetNameFor(version)}`;
}

// 1 MB = 1024 * 1024 byte; một chữ số thập phân, dấu phẩy (đọc kiểu Việt).
function formatSize(bytes) {
  if (!Number.isSafeInteger(bytes) || bytes < 0) throw new Error('Dung lượng file không hợp lệ.');
  if (bytes < 1024) return `${bytes} B`;
  if (bytes < 1024 * 1024) return `${(bytes / 1024).toFixed(1).replace('.', ',')} KB`;
  if (bytes < 1024 * 1024 * 1024) return `${(bytes / (1024 * 1024)).toFixed(1).replace('.', ',')} MB`;
  return `${(bytes / (1024 * 1024 * 1024)).toFixed(2).replace('.', ',')} GB`;
}

function normalizeTag(text) {
  // Nhận cả "v26.12.3", "refs/tags/v26.12.3" (git ls-remote) và "v26.12.3^{}" (thẻ chú thích).
  return String(text).trim().replace(/^.*\trefs\/tags\//, '').replace(/^refs\/tags\//, '').replace(/\^\{\}$/, '');
}

function parseExisting(text) {
  return String(text || '').split(/[\r\n,]+/).map(normalizeTag).filter(Boolean);
}

function sha256Of(buffer) { return crypto.createHash('sha256').update(buffer).digest('hex'); }

function buildNotes(version, sizeBytes, sha256) {
  if (!/^[0-9a-f]{64}$/.test(sha256)) throw new Error('SHA-256 phải gồm 64 chữ số thập lục phân thường.');
  return [
    `Bản thử ${PRODUCT} ${version}, chưa phải bản chính thức. Bản thử không có phần quản lý thiết bị.`,
    '',
    `Tải về: ${downloadUrlFor(version)}`,
    '',
    `- Tên file: ${assetNameFor(version)}`,
    `- Dung lượng: ${formatSize(sizeBytes)} (${sizeBytes} byte)`,
    `- SHA-256: ${sha256}`,
    '',
    'Cách kiểm file tải về (Windows PowerShell): Get-FileHash -Algorithm SHA256 <đường dẫn file> rồi so với dòng SHA-256 ở trên.',
    '',
    UNSIGNED_WARNING,
    '',
  ].join('\n');
}

// Quyết định đăng hay bỏ qua. existing = danh sách thẻ hoặc tên Release đã có (chuỗi hoặc mảng).
function planRelease({ version, existing, sizeBytes, sha256 }) {
  if (!VERSION_PATTERN.test(String(version))) throw new Error(`Số phiên bản "${version}" sai dạng.`);
  const tag = tagFor(version);
  const known = Array.isArray(existing) ? existing.map(normalizeTag) : parseExisting(existing);
  const exists = known.includes(tag);
  const plan = {
    version, tag, title: titleFor(version), assetName: assetNameFor(version), url: downloadUrlFor(version),
    prerelease: true,
  };
  if (exists) {
    return { ...plan, action: 'skip', reason: `Thẻ ${tag} đã có: bỏ qua bước đăng, không ghi đè Release cũ. Muốn đăng bản mới thì nâng số phiên bản.` };
  }
  return { ...plan, action: 'publish', reason: `Thẻ ${tag} chưa có: sẽ đăng Pre-release.`, notes: buildNotes(version, sizeBytes, sha256) };
}

function parseArgs(argv) {
  const out = {};
  for (let i = 0; i < argv.length; i++) {
    const a = argv[i];
    if (!a.startsWith('--')) throw new Error(`Đối số lạ: ${a}`);
    const key = a.slice(2);
    const value = argv[++i];
    if (value === undefined) throw new Error(`Thiếu giá trị cho ${a}`);
    out[key] = value;
  }
  return out;
}

function main(argv) {
  const args = parseArgs(argv);
  if (!args.props || !args.file) throw new Error('Cần --props <Directory.Build.props> và --file <file cài>.');
  const version = readVersion(fs.readFileSync(args.props, 'utf8'));
  const expected = assetNameFor(version);
  const base = args.file.replace(/\\/g, '/').split('/').pop();
  if (base !== expected) throw new Error(`Tên file cài "${base}" không khớp số phiên bản; cần "${expected}".`);
  const data = fs.readFileSync(args.file);
  let existing = args.existing || '';
  if (args['existing-file']) existing += '\n' + fs.readFileSync(args['existing-file'], 'utf8');
  const plan = planRelease({ version, existing, sizeBytes: data.length, sha256: sha256Of(data) });
  if (plan.notes && args['notes-out']) fs.writeFileSync(args['notes-out'], plan.notes, 'utf8');
  const lines = {
    action: plan.action, version: plan.version, tag: plan.tag, title: plan.title, asset: plan.assetName, url: plan.url,
    size: data.length, sha256: sha256Of(data), reason: plan.reason,
  };
  const text = Object.entries(lines).map(([k, v]) => `${k}=${v}`).join('\n') + '\n';
  if (args['github-output']) fs.appendFileSync(args['github-output'], text, 'utf8');
  process.stdout.write(text);
  return 0;
}

module.exports = {
  REPO, VERSION_PATTERN, readVersion, tagFor, assetNameFor, titleFor, downloadUrlFor, formatSize,
  normalizeTag, parseExisting, sha256Of, buildNotes, planRelease, UNSIGNED_WARNING,
};

if (require.main === module) {
  try { process.exitCode = main(process.argv.slice(2)); }
  catch (e) { process.stderr.write(`LỖI: ${e.message}\n`); process.exitCode = 2; }
}
