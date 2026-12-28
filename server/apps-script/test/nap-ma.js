'use strict';
/**
 * Nạp các file mã máy chủ (server/apps-script/src/*.js) vào một ngữ cảnh vm chung, giống Apps Script: mọi file dùng
 * chung một phạm vi toàn cục, không có require / module. Không sửa file nào.
 */
const fs = require('node:fs');
const path = require('node:path');
const vm = require('node:vm');
const crypto = require('node:crypto');
const { taoGiaLap } = require('./gia-lap');

const THU_MUC_MA = path.join(__dirname, '..', 'src');

/** Các file mã (thứ tự chữ cái). appsscript.json không phải mã. */
function cacFileMa() {
  return fs.readdirSync(THU_MUC_MA).filter((f) => f.endsWith('.js')).sort();
}

/**
 * Tạo bộ giả và nạp mã. tuyChon: như taoGiaLap, thêm thuTu (mảng tên file) để thử thứ tự nạp khác, hoặc maGop (chữ
 * của bản gộp một file) để nạp bản gộp thay cho các file src/.
 * Trả { ctx, tt, goi(tenHam, ...thamSo), lay(bieuThuc), json(x) }.
 */
function napMaMayChu(tuyChon) {
  const tc = tuyChon || {};
  const { sandbox, trangThai } = taoGiaLap(tc);
  const ctx = vm.createContext(sandbox);
  vm.runInContext('Date.now = function () { return __gioGia(); };', ctx);
  if (typeof tc.maGop === 'string') {
    // Bản gộp một file (mot-file/MayChu.js): nạp đúng chữ chủ dự án dán.
    vm.runInContext(tc.maGop, ctx, { filename: 'MayChu.js' });
  } else {
    (tc.thuTu || cacFileMa()).forEach((ten) => {
      vm.runInContext(fs.readFileSync(path.join(THU_MUC_MA, ten), 'utf8'), ctx, { filename: ten });
    });
  }
  return {
    ctx,
    tt: trangThai,
    goi: (ten, ...thamSo) => {
      if (typeof ctx[ten] !== 'function') {
        throw new Error('Không có hàm ' + ten);
      }
      return ctx[ten](...thamSo);
    },
    lay: (bieuThuc) => vm.runInContext(bieuThuc, ctx),
    // Đối tượng tạo trong vm có prototype khác: đổi qua JSON trước khi so sánh sâu.
    json: (x) => JSON.parse(JSON.stringify(x)),
  };
}

// ---------- Khóa thử (sinh lúc chạy, chỉ trong bộ nhớ, không ghi đĩa) ----------

let khoaThuDaTao = null;

/** Cặp khóa RSA 2048 thử. khoaRiengPem chỉ nằm trong bộ nhớ của tiến trình test. */
function khoaThu() {
  if (!khoaThuDaTao) {
    const { privateKey, publicKey } = crypto.generateKeyPairSync('rsa', { modulusLength: 2048, publicExponent: 65537 });
    const jwk = publicKey.export({ format: 'jwk' });
    khoaThuDaTao = {
      khoaRiengPem: privateKey.export({ type: 'pkcs8', format: 'pem' }),
      khoaRiengPkcs1Pem: privateKey.export({ type: 'pkcs1', format: 'pem' }),
      khoaCongKhai: {
        Modulus: Buffer.from(jwk.n, 'base64url').toString('base64'),
        Exponent: Buffer.from(jwk.e, 'base64url').toString('base64'),
      },
    };
  }
  return khoaThuDaTao;
}

/** Chuỗi bí mật thử (KHÔNG phải chuỗi thật). */
const BI_MAT_THU = 'chuoi-bi-mat-THU-khong-dung-that-0123456789';

/** Thuộc tính Script Properties đủ cho máy chủ chạy, với khóa thử. */
function thuocTinhDu() {
  const k = khoaThu();
  return {
    KHOA_RIENG_RSA: k.khoaRiengPem,
    BI_MAT_KEY: BI_MAT_THU,
    KHOA_CONG_KHAI: JSON.stringify(k.khoaCongKhai),
  };
}

// ---------- Phía "add-in" viết bằng node:crypto, làm đúng như giao-thuc.md mô tả cho C# ----------

/** Kiểm chữ ký phong bì bằng khóa công khai {Modulus, Exponent} (như RSA.ImportParameters + VerifyData của .NET). */
function kiemChuKyNhuAddin(noiDung, chuKy, khoaCongKhai) {
  const khoa = crypto.createPublicKey({
    key: {
      kty: 'RSA',
      n: Buffer.from(khoaCongKhai.Modulus, 'base64').toString('base64url'),
      e: Buffer.from(khoaCongKhai.Exponent, 'base64').toString('base64url'),
    },
    format: 'jwk',
  });
  return crypto.verify('sha256', Buffer.from(noiDung, 'ascii'), { key: khoa, padding: crypto.constants.RSA_PKCS1_PADDING },
    Buffer.from(chuKy, 'base64'));
}

/** Mở phong bì như add-in: kiểm chữ ký rồi giải nội dung. Sai chữ ký thì null. */
function moPhongBi(phongBi, khoaCongKhai) {
  if (!phongBi || phongBi.v !== 1 || typeof phongBi.noiDung !== 'string' || typeof phongBi.chuKy !== 'string') {
    return null;
  }
  if (!/^[A-Za-z0-9+/]*={0,2}$/.test(phongBi.noiDung) || !kiemChuKyNhuAddin(phongBi.noiDung, phongBi.chuKy, khoaCongKhai)) {
    return null;
  }
  return JSON.parse(Buffer.from(phongBi.noiDung, 'base64').toString('utf8'));
}

/** Mã máy từ MachineGuid (như add-in tính, giao-thuc.md mục "Mã máy"). */
function maMayTuMachineGuid(guid) {
  let g = guid.trim();
  if (g.startsWith('{')) { g = g.substring(1); }
  if (g.endsWith('}')) { g = g.substring(0, g.length - 1); }
  g = g.toLowerCase();
  const hex = crypto.createHash('sha256').update('AIchatREVIT/ma-may/v1|' + g, 'utf8').digest('hex').toUpperCase();
  return 'RVT-' + hex.substring(0, 4) + '-' + hex.substring(4, 8) + '-' + hex.substring(8, 12);
}

/** Key tính độc lập bằng node:crypto (để đối chiếu với mã máy chủ). */
function keyNhuMayChu(maMay, biMat) {
  const mac = crypto.createHmac('sha256', Buffer.from(biMat, 'utf8')).update(Buffer.from(maMay, 'utf8')).digest();
  const bang = '23456789ABCDEFGHJKLMNPQRSTUVWXYZ';
  let bit = '';
  for (let i = 0; i < 10; i++) { bit += mac[i].toString(2).padStart(8, '0'); }
  let chu = '';
  for (let i = 0; i < 80; i += 5) { chu += bang[parseInt(bit.substring(i, i + 5), 2)]; }
  return chu.match(/.{4}/g).join('-');
}

/** Gọi doPost như Google: e.postData.contents là thân yêu cầu. Trả { thô, json }. */
function goiPost(may, than) {
  const noiDung = typeof than === 'string' ? than : JSON.stringify(than);
  const ra = may.goi('doPost', { postData: { contents: noiDung, type: 'application/json', length: noiDung.length }, parameter: {} });
  return { tho: ra, json: JSON.parse(ra.getContent()) };
}

function goiGet(may, thamSo) {
  const ra = may.goi('doGet', { parameter: thamSo, queryString: '' });
  return { tho: ra, json: JSON.parse(ra.getContent()) };
}

module.exports = {
  napMaMayChu, cacFileMa, khoaThu, thuocTinhDu, BI_MAT_THU, kiemChuKyNhuAddin, moPhongBi, maMayTuMachineGuid,
  keyNhuMayChu, goiPost, goiGet, THU_MUC_MA,
};
