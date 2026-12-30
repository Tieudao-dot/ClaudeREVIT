/**
 * AIchatREVIT — máy chủ quản lý thiết bị. Tên file trong trình sửa Apps Script: Ky
 *
 * Ký phong bì, tính key, mã ngoại tuyến, tự kiểm khóa riêng khớp khóa công khai. Dùng Utilities của Apps Script (test
 * Node thay bằng bản giả dựng trên node:crypto). Định dạng chính xác ở docs/quan-ly-thiet-bi/giao-thuc.md.
 */

/**
 * Đưa khóa riêng đọc từ Script Properties về đúng dạng PEM: ô nhập của trang Cài đặt dự án có thể nuốt xuống dòng, hoặc
 * chủ dự án dán bản có "\n" viết bằng chữ. Nhận cả "BEGIN PRIVATE KEY" (PKCS#8) lẫn "BEGIN RSA PRIVATE KEY" (PKCS#1).
 * Trả chuỗi PEM xuống dòng chuẩn (64 ký tự một dòng) hoặc null nếu không nhận ra.
 */
function chuanHoaPem(giaTri) {
  if (typeof giaTri !== 'string') {
    return null;
  }
  const chuoi = giaTri.replace(/\\n/g, '\n').replace(/\r/g, '');
  const khop = /-----BEGIN (RSA PRIVATE KEY|PRIVATE KEY)-----([\s\S]*?)-----END \1-----/.exec(chuoi);
  if (!khop) {
    return null;
  }
  const than = khop[2].replace(/\s+/g, '');
  if (than.length < 100 || !/^[A-Za-z0-9+/]+={0,2}$/.test(than)) {
    return null;
  }
  const dong = [];
  for (let i = 0; i < than.length; i += 64) {
    dong.push(than.substring(i, i + 64));
  }
  return '-----BEGIN ' + khop[1] + '-----\n' + dong.join('\n') + '\n-----END ' + khop[1] + '-----\n';
}

/** Đọc một thuộc tính trong Script Properties (null nếu không có hay rỗng). */
function docThuocTinh_(ten) {
  const giaTri = PropertiesService.getScriptProperties().getProperty(ten);
  return giaTri === null || giaTri === undefined || String(giaTri).trim() === '' ? null : String(giaTri);
}

/** Khóa riêng đã chuẩn hóa, hoặc null. Không bao giờ ghi khóa ra nhật ký hay trả về máy. */
function docKhoaRieng_() {
  return chuanHoaPem(docThuocTinh_(CAU_HINH.thuocTinh.khoaRieng));
}

/** Chuỗi bí mật của key (đã cắt khoảng trắng hai đầu), hoặc null. */
function docBiMatKey_() {
  const giaTri = docThuocTinh_(CAU_HINH.thuocTinh.biMatKey);
  return giaTri === null ? null : giaTri.trim();
}

/**
 * Khóa công khai cất ở Script Properties (không bí mật), dạng JSON {"Modulus":"<base64>","Exponent":"<base64>"} giống
 * hệt chỗ add-in nhúng. Trả đối tượng hoặc null.
 */
function docKhoaCongKhai_() {
  const giaTri = docThuocTinh_(CAU_HINH.thuocTinh.khoaCongKhai);
  if (giaTri === null) {
    return null;
  }
  try {
    const doiTuong = JSON.parse(giaTri);
    if (typeof doiTuong.Modulus === 'string' && typeof doiTuong.Exponent === 'string') {
      return { Modulus: doiTuong.Modulus.replace(/\s+/g, ''), Exponent: doiTuong.Exponent.replace(/\s+/g, '') };
    }
  } catch (loi) {
    // Không phải JSON: coi như không có.
  }
  return null;
}

/** Byte (số -128..127 hoặc 0..255) → chuỗi hex chữ thường. */
function byteSangHex(cacByte) {
  let hex = '';
  for (let i = 0; i < cacByte.length; i++) {
    const b = cacByte[i] & 0xff;
    hex += (b < 16 ? '0' : '') + b.toString(16);
  }
  return hex;
}

/** SHA-256 của chuỗi (UTF-8), hex chữ thường. */
function sha256Hex(chuoi) {
  return byteSangHex(Utilities.computeDigest(Utilities.DigestAlgorithm.SHA_256, chuoi, Utilities.Charset.UTF_8));
}

/**
 * Ký một chuỗi chỉ gồm ký tự ASCII (ở đây luôn là chuỗi base64 noiDung): RSASSA-PKCS1-v1_5 với SHA-256
 * (Utilities.computeRsaSha256Signature). Trả chữ ký base64 chuẩn (có dấu =).
 */
function kyChuoiAscii(chuoi, khoaRiengPem) {
  if (!/^[\x20-\x7e]*$/.test(chuoi)) {
    throw new Error('Chỉ ký chuỗi ASCII');
  }
  return Utilities.base64Encode(Utilities.computeRsaSha256Signature(chuoi, khoaRiengPem));
}

/**
 * Đóng phong bì: noiDung = base64 chuẩn của JSON nội dung (UTF-8); chuKy = chữ ký của đúng chuỗi noiDung đó.
 * Trả đối tượng { v, noiDung, chuKy }.
 */
function dongPhongBi(noiDungDoiTuong, khoaRiengPem) {
  const noiDung = Utilities.base64Encode(JSON.stringify(noiDungDoiTuong), Utilities.Charset.UTF_8);
  return { v: CAU_HINH.dinhDang, noiDung: noiDung, chuKy: kyChuoiAscii(noiDung, khoaRiengPem) };
}

/** Key của một máy: HMAC-SHA256(khóa = chuỗi bí mật, dữ liệu = mã máy RVT-…), UTF-8, viết bằng vietKeyTuByte. */
function tinhKey(maMay, biMat) {
  return vietKeyTuByte(Utilities.computeHmacSha256Signature(maMay, biMat, Utilities.Charset.UTF_8));
}

/**
 * Key cài đặt của một máy: "CD-" + key tính như tinhKey nhưng dữ liệu là "cai-dat|" + mã máy. Chỉ cho cài, không kích hoạt.
 */
function tinhKeyCaiDat(maMay, biMat) {
  return CAU_HINH.tienToKeyCaiDat + '-' + tinhKey(CAU_HINH.duLieuKeyCaiDat + maMay, biMat);
}

/** Mã ngoại tuyến: "AICR1." + noiDung + "." + chuKy (cùng cách ký như phong bì). */
function vietMaNgoaiTuyen(noiDungDoiTuong, khoaRiengPem) {
  const phongBi = dongPhongBi(noiDungDoiTuong, khoaRiengPem);
  return CAU_HINH.tienToMaNgoaiTuyen + '.' + phongBi.noiDung + '.' + phongBi.chuKy;
}

// ---------- Tự kiểm chữ ký bằng khóa công khai (Apps Script không có hàm kiểm RSA) ----------

/** Byte → BigInt (số không âm, byte đầu là byte cao nhất). Không dùng số BigInt viết liền để file nạp được ở mọi nơi. */
function byteSangBigInt_(cacByte) {
  let so = BigInt(0);
  const tam = BigInt(256);
  for (let i = 0; i < cacByte.length; i++) {
    so = so * tam + BigInt(cacByte[i] & 0xff);
  }
  return so;
}

function luyThuaMod_(coSo, mu, mod) {
  let ketQua = BigInt(1);
  let b = coSo % mod;
  let e = mu;
  const khong = BigInt(0);
  const hai = BigInt(2);
  while (e > khong) {
    if (e % hai === BigInt(1)) {
      ketQua = (ketQua * b) % mod;
    }
    e = e / hai;
    b = (b * b) % mod;
  }
  return ketQua;
}

/** Tiền tố DigestInfo của SHA-256 trong RSASSA-PKCS1-v1_5 (RFC 8017 mục 9.2). */
const DIGEST_INFO_SHA256 = [0x30, 0x31, 0x30, 0x0d, 0x06, 0x09, 0x60, 0x86, 0x48, 0x01, 0x65, 0x03, 0x04, 0x02, 0x01,
  0x05, 0x00, 0x04, 0x20];

/**
 * Kiểm chữ ký RSASSA-PKCS1-v1_5 SHA-256 của một chuỗi ASCII bằng khóa công khai {Modulus, Exponent} (base64), dùng
 * BigInt. Trả true / false; trả null nếu môi trường không có BigInt (khi đó kiemTraMayChu báo "chưa tự kiểm được").
 */
function kiemChuKy(chuoi, chuKyBase64, khoaCongKhai) {
  if (typeof BigInt !== 'function') {
    return null;
  }
  const modulusByte = Utilities.base64Decode(khoaCongKhai.Modulus);
  let k = modulusByte.length;
  let dau = 0;
  while (dau < modulusByte.length && (modulusByte[dau] & 0xff) === 0) {
    dau++;
    k--;
  }
  const n = byteSangBigInt_(modulusByte);
  const e = byteSangBigInt_(Utilities.base64Decode(khoaCongKhai.Exponent));
  const chuKyByte = Utilities.base64Decode(chuKyBase64);
  if (chuKyByte.length !== k) {
    return false;
  }
  const s = byteSangBigInt_(chuKyByte);
  if (s >= n) {
    return false;
  }
  const bam = Utilities.computeDigest(Utilities.DigestAlgorithm.SHA_256, chuoi, Utilities.Charset.US_ASCII);
  const em = [0x00, 0x01];
  const soFF = k - 3 - DIGEST_INFO_SHA256.length - bam.length;
  if (soFF < 8) {
    return false;
  }
  for (let i = 0; i < soFF; i++) {
    em.push(0xff);
  }
  em.push(0x00);
  for (let i = 0; i < DIGEST_INFO_SHA256.length; i++) {
    em.push(DIGEST_INFO_SHA256[i]);
  }
  for (let i = 0; i < bam.length; i++) {
    em.push(bam[i] & 0xff);
  }
  return luyThuaMod_(s, e, n) === byteSangBigInt_(em);
}

/** Dấu vân tay khóa công khai: 16 ký tự hex chữ hoa đầu của SHA-256 các byte modulus, nhóm 4 (để so với add-in). */
function dauVanTayKhoa(khoaCongKhai) {
  const bam = Utilities.computeDigest(Utilities.DigestAlgorithm.SHA_256, Utilities.base64Decode(khoaCongKhai.Modulus));
  const hex = byteSangHex(bam).substring(0, 16).toUpperCase();
  return hex.substring(0, 4) + '-' + hex.substring(4, 8) + '-' + hex.substring(8, 12) + '-' + hex.substring(12, 16);
}
