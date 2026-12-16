'use strict';
const test = require('node:test');
const assert = require('node:assert/strict');
const fs = require('fs');
const os = require('os');
const path = require('path');
const { spawnSync } = require('child_process');
const m = require('../dang-ban-thu.js');

const SCRIPT = path.join(__dirname, '..', 'dang-ban-thu.js');
const PROPS = path.join(__dirname, '..', '..', 'Directory.Build.props');
const SHA = 'a'.repeat(64);

test('đọc số phiên bản thật của repo', () => {
  const v = m.readVersion(fs.readFileSync(PROPS, 'utf8'));
  assert.match(v, m.VERSION_PATTERN);
});

test('đọc số phiên bản: dạng đúng và sai', () => {
  assert.equal(m.readVersion('<Version> 26.12.3 </Version>'), '26.12.3');
  assert.equal(m.readVersion('<Version>27.1.1</Version>'), '27.1.1');
  for (const bad of ['26.12.03', '26.13.1', '26.12.0', '2026.12.3', '26.12', '26.12.3-beta', '26.012.3', '']) {
    assert.throws(() => m.readVersion(`<Version>${bad}</Version>`), /sai dạng|đúng một/, bad);
  }
  assert.throws(() => m.readVersion('<x/>'), /đúng một thẻ/);
  assert.throws(() => m.readVersion('<Version>26.12.3</Version><Version>26.12.4</Version>'), /đúng một thẻ/);
});

test('tên, thẻ, link', () => {
  assert.equal(m.tagFor('26.12.3'), 'v26.12.3');
  assert.equal(m.assetNameFor('26.12.3'), 'AIchatREVIT-Setup-26.12.3-thu.exe');
  assert.equal(m.titleFor('26.12.3'), 'AIchatREVIT 26.12.3 (bản thử)');
  assert.equal(m.downloadUrlFor('26.12.3'),
    'https://github.com/truongbk/AIchatREVIT-build/releases/download/v26.12.3/AIchatREVIT-Setup-26.12.3-thu.exe');
});

test('dung lượng dễ đọc', () => {
  assert.equal(m.formatSize(0), '0 B');
  assert.equal(m.formatSize(1023), '1023 B');
  assert.equal(m.formatSize(1536), '1,5 KB');
  assert.equal(m.formatSize(1024 * 1024), '1,0 MB');
  assert.equal(m.formatSize(13 * 1024 * 1024 + 400000), '13,4 MB');
  assert.equal(m.formatSize(3 * 1024 ** 3), '3,00 GB');
  assert.throws(() => m.formatSize(-1));
  assert.throws(() => m.formatSize(1.5));
  assert.throws(() => m.formatSize(NaN));
});

test('danh sách thẻ đã có: nhiều kiểu viết', () => {
  assert.deepEqual(m.parseExisting('v1.1.1, v26.12.2\nrefs/tags/v26.12.3\r\nabc123\trefs/tags/v26.12.4^{}\n\n'),
    ['v1.1.1', 'v26.12.2', 'v26.12.3', 'v26.12.4']);
  assert.deepEqual(m.parseExisting(''), []);
  assert.deepEqual(m.parseExisting(undefined), []);
});

test('quyết định: thẻ chưa có thì đăng, có rồi thì bỏ qua', () => {
  const pub = m.planRelease({ version: '26.12.3', existing: 'v26.12.2', sizeBytes: 5 * 1024 * 1024, sha256: SHA });
  assert.equal(pub.action, 'publish');
  assert.equal(pub.prerelease, true);
  assert.equal(pub.tag, 'v26.12.3');
  assert.equal(pub.title, 'AIchatREVIT 26.12.3 (bản thử)');
  assert.ok(pub.notes.includes(m.downloadUrlFor('26.12.3')));
  assert.ok(pub.notes.includes('5,0 MB'));
  assert.ok(pub.notes.includes(`SHA-256: ${SHA}`));

  for (const existing of ['v26.12.3', ['v26.12.3'], 'refs/tags/v26.12.3', 'x\trefs/tags/v26.12.3^{}']) {
    const skip = m.planRelease({ version: '26.12.3', existing, sizeBytes: 1, sha256: SHA });
    assert.equal(skip.action, 'skip', JSON.stringify(existing));
    assert.match(skip.reason, /bỏ qua/);
    assert.equal(skip.notes, undefined);
  }
});

test('quyết định: thẻ gần giống không bị coi là đã có', () => {
  for (const existing of ['v26.12.30', 'v26.12', '26.12.3', 'v6.12.3', 'v26.12.3-thu']) {
    assert.equal(m.planRelease({ version: '26.12.3', existing, sizeBytes: 1, sha256: SHA }).action, 'publish', existing);
  }
});

test('quyết định: đầu vào sai thì lỗi', () => {
  assert.throws(() => m.planRelease({ version: '26.12', existing: '', sizeBytes: 1, sha256: SHA }));
  assert.throws(() => m.planRelease({ version: '26.12.3', existing: '', sizeBytes: 1, sha256: 'xyz' }), /SHA-256/);
  assert.throws(() => m.planRelease({ version: '26.12.3', existing: '', sizeBytes: -5, sha256: SHA }));
});

test('mô tả không chứa email hay thông tin riêng', () => {
  const n = m.buildNotes('26.12.3', 1000, SHA);
  assert.doesNotMatch(n, /@/);
});

function run(args) { return spawnSync(process.execPath, [SCRIPT, ...args], { encoding: 'utf8' }); }

test('chạy dòng lệnh: đăng, rồi bỏ qua khi thẻ có rồi, và ghi GITHUB_OUTPUT', () => {
  const dir = fs.mkdtempSync(path.join(os.tmpdir(), 'dbt-'));
  try {
    const version = m.readVersion(fs.readFileSync(PROPS, 'utf8'));
    const exe = path.join(dir, m.assetNameFor(version));
    fs.writeFileSync(exe, Buffer.from('noi dung gia'));
    const notes = path.join(dir, 'mo-ta.md');
    const out = path.join(dir, 'out.txt');
    const r1 = run(['--props', PROPS, '--file', exe, '--existing', 'v1.1.1', '--notes-out', notes, '--github-output', out]);
    assert.equal(r1.status, 0, r1.stderr);
    assert.match(r1.stdout, /action=publish/);
    assert.match(fs.readFileSync(out, 'utf8'), /tag=v/);
    const text = fs.readFileSync(notes, 'utf8');
    assert.ok(text.includes(m.sha256Of(Buffer.from('noi dung gia'))));
    assert.ok(text.includes('12 B'));

    fs.unlinkSync(notes);
    const list = path.join(dir, 'tags.txt');
    fs.writeFileSync(list, `abc\trefs/tags/v${version}\n`);
    const r2 = run(['--props', PROPS, '--file', exe, '--existing-file', list, '--notes-out', notes]);
    assert.equal(r2.status, 0, r2.stderr);
    assert.match(r2.stdout, /action=skip/);
    assert.equal(fs.existsSync(notes), false);
  } finally { fs.rmSync(dir, { recursive: true, force: true }); }
});

test('chạy dòng lệnh: tên file sai, thiếu đối số, file không tồn tại -> mã 2', () => {
  const dir = fs.mkdtempSync(path.join(os.tmpdir(), 'dbt-'));
  try {
    const bad = path.join(dir, 'AIchatREVIT-Setup-1.1.1-thu.exe');
    fs.writeFileSync(bad, 'x');
    assert.equal(run(['--props', PROPS, '--file', bad]).status, 2);
    assert.equal(run(['--props', PROPS]).status, 2);
    assert.equal(run(['--props', PROPS, '--file', path.join(dir, 'khong-co.exe')]).status, 2);
    assert.equal(run(['--props', path.join(dir, 'khong-co.props'), '--file', bad]).status, 2);
  } finally { fs.rmSync(dir, { recursive: true, force: true }); }
});

test('mô tả có câu báo trước bộ cài chưa ký số (Windows cảnh báo nhà phát hành không xác định)', () => {
  const n = m.buildNotes('26.12.3', 1000, SHA);
  assert.ok(n.includes(m.UNSIGNED_WARNING));
  assert.match(n, /chưa ký số/);
  assert.match(n, /nhà phát hành không xác định/);
});

test('chỉ nhận đúng AIchatREVIT-Setup-<số>-thu.exe: bộ cài đầy đủ hay tên lạ đều mã 2', () => {
  const dir = fs.mkdtempSync(path.join(os.tmpdir(), 'dbt-'));
  try {
    const version = m.readVersion(fs.readFileSync(PROPS, 'utf8'));
    for (const name of [`AIchatREVIT-Setup-${version}.exe`, `AIchatREVIT-Setup-${version}-thu.exe.zip`, `x-AIchatREVIT-Setup-${version}-thu.exe`,
      `AIchatREVIT-Setup-${version}-thu.EXE`, 'Setup.exe']) {
      const file = path.join(dir, name);
      fs.writeFileSync(file, 'x');
      const r = run(['--props', PROPS, '--file', file]);
      assert.equal(r.status, 2, name);
      assert.match(r.stderr, /không khớp số phiên bản/, name);
    }
  } finally { fs.rmSync(dir, { recursive: true, force: true }); }
});

test('GITHUB_OUTPUT có url, dung lượng, SHA-256 của đúng file; bỏ qua thì không ghi mô tả', () => {
  const dir = fs.mkdtempSync(path.join(os.tmpdir(), 'dbt-'));
  try {
    const version = m.readVersion(fs.readFileSync(PROPS, 'utf8'));
    const exe = path.join(dir, m.assetNameFor(version));
    const content = Buffer.from('noi dung gia 2');
    fs.writeFileSync(exe, content);
    const out = path.join(dir, 'out.txt');
    const r = run(['--props', PROPS, '--file', exe, '--existing', '', '--github-output', out]);
    assert.equal(r.status, 0, r.stderr);
    const text = fs.readFileSync(out, 'utf8');
    assert.match(text, new RegExp(`^url=${m.downloadUrlFor(version).replace(/[.]/g, '\\.')}$`, 'm'));
    assert.match(text, new RegExp(`^size=${content.length}$`, 'm'));
    assert.match(text, new RegExp(`^sha256=${m.sha256Of(content)}$`, 'm'));
    assert.match(text, /^asset=AIchatREVIT-Setup-.*-thu\.exe$/m);
  } finally { fs.rmSync(dir, { recursive: true, force: true }); }
});
