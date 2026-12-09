'use strict';
/**
 * Gộp các file mã máy chủ (server/apps-script/src/*.js) thành một file để chủ dự án dán một lần vào trình sửa Apps
 * Script: server/apps-script/mot-file/MayChu.js. Apps Script dùng chung một phạm vi cho mọi file, nên một file gộp chạy
 * y như chín file riêng.
 *
 * Sinh lại sau mỗi lần sửa src/: node server/apps-script/test/tao-mot-file.js
 * (test mot-file.test.js báo lỗi nếu bản gộp cũ hơn src/).
 */
const fs = require('node:fs');
const path = require('node:path');
const { cacFileMa, THU_MUC_MA } = require('./nap-ma');

const FILE_GOP = path.join(__dirname, '..', 'mot-file', 'MayChu.js');

/** Chữ của bản gộp: đầu file ghi cách dùng, rồi từng file src/ theo thứ tự chữ cái, giữ nguyên từng byte. */
function gopMotFile() {
  const phan = [
    '/**',
    ' * AIchatREVIT — máy chủ quản lý thiết bị (Google Apps Script), BẢN GỘP MỘT FILE.',
    ' * Tên file trong trình sửa Apps Script: MayChu',
    ' *',
    ' * Dán TOÀN BỘ file này vào một file duy nhất tên MayChu trong trình sửa (hướng dẫn: docs/quan-ly-thiet-bi/',
    ' * huong-dan-chu-du-an.md, mục 3). Không dán thêm các file trong src/ nữa: trùng tên hàm sẽ lỗi.',
    ' * File này sinh tự động từ server/apps-script/src/ bằng test/tao-mot-file.js; đừng sửa tay.',
    ' * Không có bí mật trong file này: khóa riêng và chuỗi bí mật chỉ nằm trong Thuộc tính tập lệnh.',
    ' */',
    '',
  ];
  for (const ten of cacFileMa()) {
    const ma = fs.readFileSync(path.join(THU_MUC_MA, ten), 'utf8').replace(/\r\n/g, '\n');
    phan.push('// ===== Từ src/' + ten + ' =====');
    phan.push(ma.endsWith('\n') ? ma : ma + '\n');
  }
  return phan.join('\n');
}

if (require.main === module) {
  fs.mkdirSync(path.dirname(FILE_GOP), { recursive: true });
  fs.writeFileSync(FILE_GOP, gopMotFile(), 'utf8');
  process.stdout.write('Đã ghi ' + path.relative(process.cwd(), FILE_GOP) + '\n');
}

module.exports = { gopMotFile, FILE_GOP };
