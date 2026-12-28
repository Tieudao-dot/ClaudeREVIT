'use strict';
/**
 * Sinh file mẫu thử chéo cho phía add-in (C#, phần B): server/apps-script/test/mau/phong-bi-mau.json.
 * Chạy tay khi đổi định dạng: node server/apps-script/test/tao-mau.js
 *
 * Dùng một cặp khóa THỬ sinh lúc chạy: chỉ khóa công khai thử được ghi vào file mẫu; khóa riêng thử chỉ nằm trong bộ
 * nhớ của tiến trình này rồi mất. Không bao giờ dùng file mẫu với khóa thật. Add-in bản phát hành không được nhận khóa
 * thử này.
 */
const fs = require('node:fs');
const path = require('node:path');
const crypto = require('node:crypto');
const { napMaMayChu, khoaThu, thuocTinhDu, BI_MAT_THU, maMayTuMachineGuid, goiPost } = require('./nap-ma');

const FILE_MAU = path.join(__dirname, 'mau', 'phong-bi-mau.json');
const GUID_MAU = '3f2504e0-4f89-11d3-9a0c-0305e82c3301';
const NONCE = 'mau-nonce-0123456789abcdef';

function giai(phongBi) {
  return JSON.parse(Buffer.from(phongBi.noiDung, 'base64').toString('utf8'));
}

function taoMau() {
  const k = khoaThu();
  const may = napMaMayChu({ thuocTinh: thuocTinhDu(), gio: Date.parse('2026-12-09T03:00:00Z') });
  may.goi('kiemTraMayChu');
  const maMay = maMayTuMachineGuid(GUID_MAU);
  const yc = (viec, them) => Object.assign({ v: 1, viec, maMay, nonce: NONCE, tenMay: 'MAY-THU-01', userWindows: 'nguoidungthu',
    phienBan: '0.1.0', doiRevit: ['2024', '2026'], doiRevitDangChay: '2026', banClaudeCode: '2.1.340' }, them || {});
  const ds = [];
  const them = (moTa, phongBi) => ds.push({ moTa, phongBi, noiDungGiai: giai(phongBi) });

  them('Máy chưa có dòng hỏi trạng thái: Chờ duyệt', goiPost(may, yc('trangThai')).json);
  them('Gửi yêu cầu kích hoạt: đã thêm dòng Chờ duyệt, đã gửi email', goiPost(may, yc('xinKichHoat')).json);

  const trang = may.tt.bangTinh.getSheetByName('Thiết bị');
  const tieuDe = trang.giaTri()[0];
  const sua = (cot, giaTri) => {
    const vung = trang.getRange(2, tieuDe.indexOf(cot) + 1);
    vung.setValue(giaTri);
    may.goi('khiSuaO', { range: vung, value: giaTri });
  };
  sua('Trạng thái', 'Active');
  sua('Thời hạn', '30 ngày');
  sua('Thông báo', 'Chào cậu, bản 0.2.0 sửa lỗi vẽ tường.\nLiên hệ chủ plugin nếu cần.');
  const tq = may.tt.bangTinh.getSheetByName('Tổng quan');
  const dong = tq.giaTri().findIndex((d) => d[0] === 'Bản mới nhất') + 1;
  tq.getRange(dong, 2).setValue('0.2.0');
  may.goi('khiSuaO', { range: tq.getRange(dong, 2), value: '0.2.0' });
  may.tt.gio += 60000;
  them('Active, thời hạn 30 ngày, có tin nhắn, có bản mới (Báo + nút Tải về)', goiPost(may, yc('trangThai')).json);
  them('Nhập key sai: ketQua "loi", maLoi KEY_SAI, may null', goiPost(may, yc('nhapKey', { key: 'ABCD-EFGH-JKLM-NPQR' })).json);
  sua('Trạng thái', 'Disabled');
  them('Disabled', goiPost(may, yc('trangThai')).json);
  them('Yêu cầu hỏng (không đọc được JSON): lỗi có ký, loai / maMay / nonce null', goiPost(may, '{hỏng').json);

  sua('Trạng thái', 'Active');
  const tqMa = tq.giaTri().findIndex((d) => d[0] === 'Mã máy cần mã ngoại tuyến') + 1;
  tq.getRange(tqMa, 2).setValue(maMay);
  may.goi('khiSuaO', { range: tq.getRange(tqMa, 2), value: maMay });
  const maNgoaiTuyen = may.goi('taoMaNgoaiTuyen');

  // Phong bì phải bị từ chối.
  const goc = ds[2].phongBi;
  const byte = Buffer.from(goc.noiDung, 'base64');
  byte[20] ^= 0x01;
  const sai = [
    { moTa: 'Sửa một byte của nội dung (chữ ký không còn khớp)', phongBi: { v: 1, noiDung: byte.toString('base64'), chuKy: goc.chuKy } },
    { moTa: 'Ghép nội dung phong bì này với chữ ký của phong bì khác', phongBi: { v: 1, noiDung: goc.noiDung, chuKy: ds[0].phongBi.chuKy } },
    { moTa: 'Chữ ký đúng nhưng của khóa khác', phongBi: { v: 1, noiDung: goc.noiDung,
      chuKy: crypto.sign('sha256', Buffer.from(goc.noiDung, 'ascii'),
        crypto.generateKeyPairSync('rsa', { modulusLength: 2048 }).privateKey).toString('base64') } },
  ];

  const khongKy = napMaMayChu({ gio: Date.parse('2026-12-09T03:00:00Z') });
  khongKy.goi('dungSheet');

  const chuoiBam = 'AIchatREVIT/ma-may/v1|' + GUID_MAU;
  const mac = crypto.createHmac('sha256', Buffer.from(BI_MAT_THU, 'utf8')).update(Buffer.from(maMay, 'utf8')).digest();
  return {
    canhBao: 'KHÓA THỬ, KHÔNG PHẢI KHÓA THẬT. Cặp khóa sinh ngẫu nhiên lúc chạy tao-mau.js; khóa riêng không được lưu ở đâu. ' +
      'Chỉ dùng cho test. Add-in bản phát hành chỉ nhúng khóa công khai thật của chủ dự án và phải từ chối khóa này.',
    taoBoi: 'node server/apps-script/test/tao-mau.js',
    dinhDang: 'docs/quan-ly-thiet-bi/giao-thuc.md',
    khoaCongKhaiThu: k.khoaCongKhai,
    dauVanTayKhoaThu: may.goi('dauVanTayKhoa', k.khoaCongKhai),
    maMay: {
      machineGuid: GUID_MAU,
      chuoiBam,
      sha256Hex: crypto.createHash('sha256').update(chuoiBam, 'utf8').digest('hex'),
      maMay,
    },
    key: { biMatThu: BI_MAT_THU, maMay, hmacSha256Hex: mac.toString('hex'), key: may.goi('tinhKey', maMay, BI_MAT_THU) },
    nonceDaGui: NONCE,
    phongBi: ds,
    phongBiPhaiTuChoi: sai,
    loiKhongKy: { moTa: 'Máy chủ thiếu khóa riêng: lỗi không ký, không có noiDung / chuKy',
      traLoi: goiPost(khongKy, yc('trangThai')).json },
    maNgoaiTuyen: { ma: maNgoaiTuyen, noiDungGiai: JSON.parse(Buffer.from(maNgoaiTuyen.split('.')[1], 'base64').toString('utf8')) },
  };
}

if (require.main === module) {
  fs.mkdirSync(path.dirname(FILE_MAU), { recursive: true });
  fs.writeFileSync(FILE_MAU, JSON.stringify(taoMau(), null, 2) + '\n', 'utf8');
  console.log('Đã ghi ' + path.relative(process.cwd(), FILE_MAU));
}

module.exports = { FILE_MAU, GUID_MAU };
