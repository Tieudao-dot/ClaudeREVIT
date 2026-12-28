'use strict';
// Cầu nối cho bài thử chéo của .NET (tests/AIchatREVIT.Tests/Device/SetupKeyServerTests.cs): chạy đúng mã máy chủ trên bộ giả Google.
// Dòng đầu in khóa công khai THỬ và nhận mỗi dòng vào là thân một yêu cầu POST; trả lời là một dòng. Không phải file test (*.test.js).
const readline = require('node:readline');
const { napMaMayChu, khoaThu, thuocTinhDu, goiPost } = require('./nap-ma');

const may = napMaMayChu({ thuocTinh: thuocTinhDu() });
may.goi('kiemTraMayChu');
process.stdout.write(JSON.stringify(khoaThu().khoaCongKhai) + '\n');
readline.createInterface({ input: process.stdin }).on('line', (dong) => {
  process.stdout.write(goiPost(may, dong).tho.getContent() + '\n');
});
