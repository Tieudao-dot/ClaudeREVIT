'use strict';
// Bảng quyết định spec.md mục 4.3: mỗi dòng của bảng là một ca test.
const test = require('node:test');
const assert = require('node:assert/strict');
const { napMaMayChu } = require('./nap-ma');

const may = napMaMayChu();
const chon = (vao) => may.json(may.goi('chonThongBaoPhienBan', Object.assign({
  banDangChay: '0.1.0', capNhatLenBan: '', kieuThongBao: '', banMoiNhat: '0.2.0', banToiThieu: '',
}, vao)));

const CA = [
  // [mô tả, đầu vào, kết quả]
  ['trống / trống → thẻ "Có phiên bản X" có nút', {}, { ban: '0.2.0', loai: 'banMoi', nutTaiVe: true }],
  ['trống / Báo + nút Tải về → có nút', { kieuThongBao: 'Báo + nút Tải về' }, { ban: '0.2.0', loai: 'banMoi', nutTaiVe: true }],
  ['trống / Chỉ báo → thẻ không nút', { kieuThongBao: 'Chỉ báo' }, { ban: '0.2.0', loai: 'banMoi', nutTaiVe: false }],
  ['trống / Không báo → không hiện gì', { kieuThongBao: 'Không báo' }, null],
  ['trống, không có bản mới hơn → không hiện gì', { banMoiNhat: '0.1.0' }, null],
  ['trống, Bản mới nhất cũ hơn bản đang chạy → không hiện gì', { banMoiNhat: '0.0.9' }, null],
  ['trống, chưa có Bản mới nhất → không hiện gì', { banMoiNhat: '' }, null],
  ['X khác bản đang chạy / trống → "Có phiên bản X cho máy này" có nút', { capNhatLenBan: '0.3.0-thu1' },
    { ban: '0.3.0-thu1', loai: 'banChoMay', nutTaiVe: true }],
  ['X khác / Báo + nút Tải về → có nút', { capNhatLenBan: '0.3.0', kieuThongBao: 'Báo + nút Tải về' },
    { ban: '0.3.0', loai: 'banChoMay', nutTaiVe: true }],
  ['X / Chỉ báo → thẻ không nút', { capNhatLenBan: '0.3.0', kieuThongBao: 'Chỉ báo' },
    { ban: '0.3.0', loai: 'banChoMay', nutTaiVe: false }],
  ['X / Không báo → không hiện gì', { capNhatLenBan: '0.3.0', kieuThongBao: 'Không báo' }, null],
  ['X thấp hơn bản đang chạy (chủ dự án cho về bản cũ) → vẫn báo', { banDangChay: '0.2.0', capNhatLenBan: '0.1.0' },
    { ban: '0.1.0', loai: 'banChoMay', nutTaiVe: true }],
  ['X = bản đang chạy / bất kỳ → không hiện gì, không nhắc bản mới nhất chung', { capNhatLenBan: '0.1.0' }, null],
  ['X = bản đang chạy (viết "v0.1") / Chỉ báo → không hiện gì', { capNhatLenBan: 'v0.1', kieuThongBao: 'Chỉ báo' }, null],
  ['dưới Phiên bản tối thiểu / trống → "Cần cập nhật" có nút', { banToiThieu: '0.1.5' },
    { ban: '0.2.0', loai: 'canCapNhat', nutTaiVe: true }],
  ['dưới tối thiểu / Chỉ báo → không nút', { banToiThieu: '0.1.5', kieuThongBao: 'Chỉ báo' },
    { ban: '0.2.0', loai: 'canCapNhat', nutTaiVe: false }],
  ['dưới tối thiểu / Không báo → vẫn báo, không nút', { banToiThieu: '0.1.5', kieuThongBao: 'Không báo' },
    { ban: '0.2.0', loai: 'canCapNhat', nutTaiVe: false }],
  ['dưới tối thiểu, có X ≥ tối thiểu → cập nhật lên X', { banToiThieu: '0.1.5', capNhatLenBan: '0.1.7' },
    { ban: '0.1.7', loai: 'canCapNhat', nutTaiVe: true }],
  ['dưới tối thiểu, X = bản đang chạy (thấp hơn tối thiểu) → lên bản mới nhất', { banToiThieu: '0.1.5', capNhatLenBan: '0.1.0' },
    { ban: '0.2.0', loai: 'canCapNhat', nutTaiVe: true }],
  ['dưới tối thiểu, Bản mới nhất trống → lên đúng bản tối thiểu', { banToiThieu: '0.1.5', banMoiNhat: '' },
    { ban: '0.1.5', loai: 'canCapNhat', nutTaiVe: true }],
  ['đúng bằng tối thiểu → không tính là dưới tối thiểu', { banToiThieu: '0.1.0', banMoiNhat: '0.1.0' }, null],
  ['Kiểu thông báo gõ sai → coi như Chỉ báo (an toàn)', { kieuThongBao: 'Bao tai ve' }, { ban: '0.2.0', loai: 'banMoi', nutTaiVe: false }],
  ['bản đang chạy không đọc được, có X → vẫn báo X', { banDangChay: '', capNhatLenBan: '0.3.0' },
    { ban: '0.3.0', loai: 'banChoMay', nutTaiVe: true }],
  ['X viết sai dạng → không hiện gì', { capNhatLenBan: 'bản mới' }, null],
  // Bước test: so sánh với bản sai dạng trả null, và null >= 0 là true trong JavaScript.
  ['dưới tối thiểu, X viết sai dạng → bỏ X, lên bản mới nhất', { banToiThieu: '0.1.5', capNhatLenBan: 'bản mới' },
    { ban: '0.2.0', loai: 'canCapNhat', nutTaiVe: true }],
  ['dưới tối thiểu, X sai dạng, Bản mới nhất sai dạng → lên đúng bản tối thiểu', { banToiThieu: '0.1.5', capNhatLenBan: 'mới',
    banMoiNhat: 'sắp có' }, { ban: '0.1.5', loai: 'canCapNhat', nutTaiVe: true }],
];

for (const [moTa, vao, mongDoi] of CA) {
  test(moTa, () => {
    assert.deepEqual(chon(vao), mongDoi);
  });
}
