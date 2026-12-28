'use strict';
/**
 * Bản giả các dịch vụ Google dùng trong mã máy chủ (SpreadsheetApp, LockService, PropertiesService, CacheService,
 * Utilities, MailApp, ContentService, Session, ScriptApp, UrlFetchApp), đủ để chạy doPost / doGet / khiSuaO /
 * kiemTraMayChu từ đầu tới cuối trong Node. Không gọi mạng, không ghi đĩa.
 *
 * Utilities dựng trên node:crypto, trả byte kiểu Java (số -128..127) như Apps Script.
 */
const crypto = require('node:crypto');

// ---------- Utilities ----------

function sangByteJava(buf) {
  return Array.from(buf, (b) => (b > 127 ? b - 256 : b));
}

function sangBuffer(giaTri, charset) {
  if (typeof giaTri === 'string') {
    return Buffer.from(giaTri, charset === 'US-ASCII' ? 'latin1' : 'utf8');
  }
  return Buffer.from(Array.from(giaTri, (b) => b & 0xff));
}

function taoUtilities() {
  return {
    Charset: { UTF_8: 'UTF-8', US_ASCII: 'US-ASCII' },
    DigestAlgorithm: { SHA_256: 'SHA_256' },
    computeRsaSha256Signature(giaTri, khoa, charset) {
      if (typeof khoa !== 'string') {
        throw new Error('Khóa phải là chuỗi PEM');
      }
      // Apps Script ném lỗi khi khóa hỏng; node:crypto cũng vậy.
      const kyTen = crypto.sign('sha256', sangBuffer(giaTri, charset), { key: khoa, padding: crypto.constants.RSA_PKCS1_PADDING });
      return sangByteJava(kyTen);
    },
    computeHmacSha256Signature(giaTri, khoa, charset) {
      const mac = crypto.createHmac('sha256', sangBuffer(khoa, charset)).update(sangBuffer(giaTri, charset)).digest();
      return sangByteJava(mac);
    },
    computeDigest(thuatToan, giaTri, charset) {
      if (thuatToan !== 'SHA_256') {
        throw new Error('Bản giả chỉ có SHA_256');
      }
      return sangByteJava(crypto.createHash('sha256').update(sangBuffer(giaTri, charset)).digest());
    },
    base64Encode(giaTri, charset) {
      return sangBuffer(giaTri, charset).toString('base64');
    },
    base64EncodeWebSafe(giaTri, charset) {
      return sangBuffer(giaTri, charset).toString('base64').replace(/\+/g, '-').replace(/\//g, '_');
    },
    base64Decode(chuoi) {
      return sangByteJava(Buffer.from(chuoi, 'base64'));
    },
  };
}

// ---------- SpreadsheetApp ----------

class TrangGia {
  constructor(bangTinh, ten) {
    this.bangTinh = bangTinh;
    this.ten = ten;
    this.soDongToiDa = 1000;
    this.soCotToiDa = 26;
    this.o = []; // o[dong][cot] = { v, f, dd, kiem } (chỉ số từ 0)
    this.quyTacTo = [];
    this.dongCo = 0;
  }
  getName() { return this.ten; }
  setName(ten) { this.ten = ten; return this; }
  getParent() { return this.bangTinh; }
  getMaxRows() { return this.soDongToiDa; }
  getMaxColumns() { return this.soCotToiDa; }
  layO(d, c) {
    if (d < 0 || c < 0 || d >= this.soDongToiDa || c >= this.soCotToiDa) {
      throw new Error('Vùng ngoài trang: dòng ' + (d + 1) + ', cột ' + (c + 1) + ' (' + this.ten + ')');
    }
    while (this.o.length <= d) {
      this.o.push([]);
    }
    const dong = this.o[d];
    while (dong.length <= c) {
      dong.push({ v: '', f: '', dd: '', kiem: null });
    }
    return dong[c];
  }
  coNoiDung(o) { return o && (o.f !== '' || (o.v !== '' && o.v !== null)); }
  getLastRow() {
    for (let d = this.o.length - 1; d >= 0; d--) {
      if (this.o[d].some((o) => this.coNoiDung(o))) {
        return d + 1;
      }
    }
    return 0;
  }
  getLastColumn() {
    let max = 0;
    this.o.forEach((dong) => dong.forEach((o, c) => { if (this.coNoiDung(o) && c + 1 > max) { max = c + 1; } }));
    return max;
  }
  getRange(a, b, c, d) {
    if (typeof a === 'string') {
      const khop = /^([A-Z]+)(\d+)(?::([A-Z]+)(\d*))?$/.exec(a);
      const cotTu = (chu) => chu.split('').reduce((s, k) => s * 26 + k.charCodeAt(0) - 64, 0);
      const d1 = Number(khop[2]);
      const c1 = cotTu(khop[1]);
      const c2 = khop[3] ? cotTu(khop[3]) : c1;
      const d2 = khop[4] ? Number(khop[4]) : (khop[3] ? this.soDongToiDa : d1);
      return new VungGia(this, d1, c1, d2 - d1 + 1, c2 - c1 + 1);
    }
    return new VungGia(this, a, b, c === undefined ? 1 : c, d === undefined ? 1 : d);
  }
  getDataRange() {
    return new VungGia(this, 1, 1, Math.max(this.getLastRow(), 1), Math.max(this.getLastColumn(), 1));
  }
  insertRowsAfter(sau, soDong) {
    const chen = [];
    for (let i = 0; i < soDong; i++) { chen.push([]); }
    this.o.splice(sau, 0, ...chen);
    this.soDongToiDa += soDong;
    return this;
  }
  insertRowBefore(truoc) {
    while (this.o.length < truoc - 1) { this.o.push([]); }
    this.o.splice(truoc - 1, 0, []);
    this.soDongToiDa += 1;
    return this;
  }
  insertColumnsAfter(sau, soCot) {
    if (sau !== this.soCotToiDa) { throw new Error('Bản giả chỉ thêm cột ở cuối'); }
    this.soCotToiDa += soCot;
    return this;
  }
  deleteRows(tu, soDong) {
    this.o.splice(tu - 1, soDong);
    this.soDongToiDa -= soDong;
    return this;
  }
  deleteRow(dong) { return this.deleteRows(dong, 1); }
  appendRow(mang) {
    const d = this.getLastRow() + 1;
    if (d > this.soDongToiDa) { this.soDongToiDa = d; }
    this.getRange(d, 1, 1, mang.length).setValues([mang]);
    return this;
  }
  setFrozenRows(so) { this.dongCo = so; return this; }
  setConditionalFormatRules(quyTac) { this.quyTacTo = quyTac.slice(); return this; }
  getConditionalFormatRules() { return this.quyTacTo.slice(); }
  /** Tiện cho test: giá trị chữ của cả trang. */
  giaTri() {
    const soDong = this.getLastRow();
    const soCot = this.getLastColumn();
    const kq = [];
    for (let d = 0; d < soDong; d++) {
      const dong = [];
      for (let c = 0; c < soCot; c++) {
        const o = this.o[d] && this.o[d][c];
        dong.push(o ? o.v : '');
      }
      kq.push(dong);
    }
    return kq;
  }
}

/** Ô nhận chữ như Google Sheets (đơn giản hóa): dấu nháy đầu = chữ thuần; "=" khi ô không phải định dạng chữ = công thức. */
function ghiMotO(o, giaTri) {
  if (typeof giaTri === 'string') {
    if (giaTri.charAt(0) === "'") {
      o.v = giaTri.substring(1);
      o.f = '';
      return;
    }
    if (o.dd !== '@' && /^[=+]/.test(giaTri) && giaTri.length > 1) {
      o.f = giaTri;
      o.v = '#CÔNG THỨC';
      return;
    }
    if (o.dd !== '@' && /^\d{1,2}\/\d{1,2}\/\d{4}/.test(giaTri)) {
      o.v = new Date(Date.parse('2000-01-01T00:00:00Z')); // Sheet tự đổi thành ngày (sai ý)
      o.f = '';
      return;
    }
    if (o.dd !== '@' && /^-?\d+(\.\d+)?$/.test(giaTri)) {
      o.v = Number(giaTri);
      o.f = '';
      return;
    }
  }
  o.v = giaTri === null || giaTri === undefined ? '' : giaTri;
  o.f = '';
}

class VungGia {
  constructor(trang, dong, cot, soDong, soCot) {
    Object.assign(this, { trang, dong, cot, soDong, soCot });
  }
  getSheet() { return this.trang; }
  getRow() { return this.dong; }
  getColumn() { return this.cot; }
  getNumRows() { return this.soDong; }
  getNumColumns() { return this.soCot; }
  getA1Notation() {
    const chu = (n) => { let s = ''; while (n > 0) { const r = (n - 1) % 26; s = String.fromCharCode(65 + r) + s; n = Math.floor((n - 1) / 26); } return s; };
    const dau = chu(this.cot) + this.dong;
    return this.soDong === 1 && this.soCot === 1 ? dau : dau + ':' + chu(this.cot + this.soCot - 1) + (this.dong + this.soDong - 1);
  }
  moiO(ham) {
    for (let d = 0; d < this.soDong; d++) {
      for (let c = 0; c < this.soCot; c++) {
        ham(this.trang.layO(this.dong - 1 + d, this.cot - 1 + c), d, c);
      }
    }
    return this;
  }
  getValues() {
    const kq = [];
    for (let d = 0; d < this.soDong; d++) {
      const dong = [];
      for (let c = 0; c < this.soCot; c++) {
        const hang = this.trang.o[this.dong - 1 + d];
        const o = hang && hang[this.cot - 1 + c];
        dong.push(o ? o.v : '');
      }
      kq.push(dong);
    }
    return kq;
  }
  getValue() { return this.getValues()[0][0]; }
  setValues(mang) {
    if (mang.length !== this.soDong || mang.some((d) => d.length !== this.soCot)) {
      throw new Error('setValues: kích thước không khớp vùng ' + this.getA1Notation());
    }
    return this.moiO((o, d, c) => ghiMotO(o, mang[d][c]));
  }
  setValue(giaTri) { return this.moiO((o) => ghiMotO(o, giaTri)); }
  clearContent() { return this.moiO((o) => { o.v = ''; o.f = ''; }); }
  getDisplayValues() { return this.getValues().map((d) => d.map((v) => String(v))); }
  getFormulas() {
    const kq = [];
    for (let d = 0; d < this.soDong; d++) {
      const dong = [];
      for (let c = 0; c < this.soCot; c++) {
        const hang = this.trang.o[this.dong - 1 + d];
        const o = hang && hang[this.cot - 1 + c];
        dong.push(o ? o.f : '');
      }
      kq.push(dong);
    }
    return kq;
  }
  getFormula() { const h = this.trang.o[this.dong - 1]; const o = h && h[this.cot - 1]; return o ? o.f : ''; }
  setFormula(congThuc, giaTriTinh) { return this.moiO((o) => { o.f = congThuc; o.v = giaTriTinh === undefined ? '#CÔNG THỨC' : giaTriTinh; }); }
  getNumberFormat() { const h = this.trang.o[this.dong - 1]; const o = h && h[this.cot - 1]; return o ? o.dd : ''; }
  setNumberFormat(dd) { return this.moiO((o) => { o.dd = dd; }); }
  setDataValidation(kiem) { return this.moiO((o) => { o.kiem = kiem; }); }
  /** Như Range.insertCheckboxes: ô nhận kiểu ô tick; ô không phải true thành false (false là nội dung: tính vào getLastRow). */
  insertCheckboxes() {
    return this.moiO((o) => { o.kiem = { loiGoi: [['requireCheckbox', []]] }; o.v = o.v === true; o.f = ''; });
  }
  getDataValidation() { const h = this.trang.o[this.dong - 1]; const o = h && h[this.cot - 1]; return o ? o.kiem : null; }
  setFontWeight() { return this; }
  setBackground() { return this; }
  setFontColor() { return this; }
}

/** Builder ghi lại mọi lời gọi, build() trả danh sách lời gọi. */
function builderGhiLai() {
  const loiGoi = [];
  const proxy = new Proxy({}, {
    get(_, ten) {
      if (ten === 'build') {
        return () => ({ loiGoi: loiGoi.slice() });
      }
      return (...thamSo) => { loiGoi.push([ten, thamSo]); return proxy; };
    },
  });
  return proxy;
}

class BangTinhGia {
  constructor() {
    this.ten = 'Bảng tính không tiêu đề';
    this.cacTrang = [new TrangGia(this, 'Trang tính1')];
    this.muiGio = 'America/Los_Angeles';
  }
  getName() { return this.ten; }
  rename(ten) { this.ten = ten; }
  getId() { return 'id-bang-tinh-gia'; }
  getUrl() { return 'https://docs.google.com/spreadsheets/d/id-bang-tinh-gia/edit'; }
  setSpreadsheetTimeZone(mg) { this.muiGio = mg; }
  getSheetByName(ten) { return this.cacTrang.find((t) => t.ten === ten) || null; }
  getSheets() { return this.cacTrang.slice(); }
  insertSheet(ten) {
    if (this.getSheetByName(ten)) { throw new Error('Trang đã có: ' + ten); }
    const trang = new TrangGia(this, ten);
    this.cacTrang.push(trang);
    return trang;
  }
  deleteSheet(trang) { this.cacTrang = this.cacTrang.filter((t) => t !== trang); }
}

// ---------- Bộ giả đầy đủ ----------

/**
 * Tạo bộ giả. tuyChon: { gio (ms), thuocTinh: {…}, hanMucMail, khoaBan, latest: { ma, noiDung } }.
 * Trả { sandbox, trangThai } — trangThai cho test đọc / chỉnh (giờ, email đã gửi, khóa, bộ hẹn giờ…).
 */
function taoGiaLap(tuyChon) {
  const tc = tuyChon || {};
  const tt = {
    gio: tc.gio === undefined ? Date.parse('2026-12-09T03:00:00Z') : tc.gio,
    bangTinh: new BangTinhGia(),
    thuocTinh: Object.assign({}, tc.thuocTinh || {}),
    soLanDocThuocTinh: 0,
    soLanGhiThuocTinh: 0,
    boNho: new Map(),
    email: [],
    hanMucMail: tc.hanMucMail === undefined ? 100 : tc.hanMucMail,
    khoaBan: tc.khoaBan === true,
    dangGiuKhoa: 0,
    boKichHoat: [],
    latest: tc.latest || null,
    canhBao: [],
    hopThoai: [],
    coGiaoDien: tc.coGiaoDien === true,
  };

  const Utilities = taoUtilities();

  const SpreadsheetApp = {
    getActiveSpreadsheet: () => tt.bangTinh,
    openById: () => tt.bangTinh,
    newDataValidation: () => builderGhiLai(),
    newConditionalFormatRule: () => builderGhiLai(),
    getUi() {
      if (!tt.coGiaoDien) {
        throw new Error('Cannot call SpreadsheetApp.getUi() from this context.');
      }
      return {
        ButtonSet: { OK: 'OK' },
        alert: (tieuDe, noiDung) => { tt.hopThoai.push({ tieuDe, noiDung }); },
        createMenu: () => builderGhiLai(),
      };
    },
  };

  const LockService = {
    getScriptLock: () => ({
      tryLock: () => {
        if (tt.khoaBan) { return false; }
        tt.dangGiuKhoa++;
        return true;
      },
      waitLock: () => { if (tt.khoaBan) { throw new Error('Lock timeout'); } tt.dangGiuKhoa++; },
      releaseLock: () => { tt.dangGiuKhoa = Math.max(0, tt.dangGiuKhoa - 1); },
    }),
  };

  const PropertiesService = {
    getScriptProperties: () => ({
      getProperty: (k) => { tt.soLanDocThuocTinh++; return Object.prototype.hasOwnProperty.call(tt.thuocTinh, k) ? tt.thuocTinh[k] : null; },
      setProperty: (k, v) => { tt.soLanGhiThuocTinh++; tt.thuocTinh[k] = String(v); },
      deleteProperty: (k) => { delete tt.thuocTinh[k]; },
    }),
  };

  const CacheService = {
    getScriptCache: () => ({
      get: (k) => {
        const muc = tt.boNho.get(k);
        if (!muc || muc.het <= tt.gio) { tt.boNho.delete(k); return null; }
        return muc.v;
      },
      put: (k, v, giay) => {
        if (typeof v !== 'string') { throw new Error('CacheService chỉ nhận chuỗi'); }
        // Google: mỗi giá trị tối đa 100 KB (trang CacheService, đọc 09/12/2026).
        if (Buffer.byteLength(v, 'utf8') > 100 * 1024) { throw new Error('Argument too large: value'); }
        if (giay > 21600) { throw new Error('CacheService giữ tối đa 21600 giây'); }
        tt.boNho.set(k, { v, het: tt.gio + (giay === undefined ? 600 : giay) * 1000 });
      },
      remove: (k) => { tt.boNho.delete(k); },
    }),
  };

  const MailApp = {
    sendEmail: (thu) => {
      if (tt.hanMucMail <= 0) { throw new Error('Service invoked too many times for one day: email.'); }
      tt.hanMucMail--;
      tt.email.push(thu);
    },
    getRemainingDailyQuota: () => tt.hanMucMail,
  };

  const ContentService = {
    MimeType: { JSON: 'JSON', TEXT: 'TEXT' },
    createTextOutput: (noiDung) => {
      const ra = { noiDung, kieu: 'TEXT' };
      ra.setMimeType = (k) => { ra.kieu = k; return ra; };
      ra.getContent = () => ra.noiDung;
      ra.getMimeType = () => ra.kieu;
      return ra;
    },
  };

  const Session = { getEffectiveUser: () => ({ getEmail: () => 'chu-du-an@example.invalid' }) };

  const ScriptApp = {
    getProjectTriggers: () => tt.boKichHoat.slice(),
    deleteTrigger: (b) => { tt.boKichHoat = tt.boKichHoat.filter((x) => x !== b); },
    newTrigger: (ham) => {
      const moTa = { ham, loai: [] };
      const b = {
        forSpreadsheet: () => b,
        onEdit: () => { moTa.loai.push('onEdit'); return b; },
        timeBased: () => { moTa.loai.push('timeBased'); return b; },
        everyHours: (n) => { moTa.loai.push('everyHours:' + n); return b; },
        create: () => {
          const boKichHoat = { getHandlerFunction: () => ham, moTa };
          tt.boKichHoat.push(boKichHoat);
          return boKichHoat;
        },
      };
      return b;
    },
  };

  const UrlFetchApp = {
    fetch: (url) => {
      if (!tt.latest) { throw new Error('Bản giả: không có mạng'); }
      return { getResponseCode: () => tt.latest.ma, getContentText: () => tt.latest.noiDung, url };
    },
  };

  const consoleGia = {
    log: () => {},
    info: () => {},
    warn: (s) => { tt.canhBao.push(String(s)); },
    error: (s) => { tt.canhBao.push(String(s)); },
  };

  const sandbox = {
    Utilities, SpreadsheetApp, LockService, PropertiesService, CacheService, MailApp, ContentService, Session,
    ScriptApp, UrlFetchApp, console: consoleGia, Logger: { log: () => {} },
    __gioGia: () => tt.gio,
  };
  return { sandbox, trangThai: tt };
}

module.exports = { taoGiaLap, taoUtilities, sangByteJava };
