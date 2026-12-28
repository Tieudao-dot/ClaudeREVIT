# Tự nén do add-in làm: khảo sát và phương án (23/12/2026)

Yêu cầu của chủ dự án (nguyên văn, 23/12): "Tự nén: chính plugin tự nén phiên làm việc khi số token chạm ngưỡng, không
phụ thuộc cài đặt Claude Code của khách (cách hiện tại dùng --settings có thể bị DISABLE_COMPACT chặn)."

Chỉ khảo sát, **chưa đổi mã**. Mã đọc ở `rvt/ban-26-12-5-gop-test` @ `74af1f0`. Không chạy `claude` ngoài `--version` /
`--help` (bản trên máy cloud: 2.1.357). Số đo trong `docs/ban-giao/fb-tu-nen.md`, `fb-gop-nhan.md` lấy từ một lần chạy
phạm quy tắc nên **không** được dùng làm bằng chứng ở đây.

"Nén" = tóm tắt phần trò chuyện cũ cho ngắn lại để chat tiếp. "Token" = đơn vị đo độ dài mà Claude đọc (một câu tiếng
Việt ngắn khoảng vài chục token).

## 1. Kết luận và đề xuất

**Làm được.** Đề xuất: add-in tự nén bằng cách **A** (nhờ trợ lý tóm tắt trong một lượt riêng không có công cụ, rồi mở
phiên mới mang theo bản tóm tắt), có đường dự phòng **C** (add-in tự ghép phần mang theo từ lịch sử khung chat, không
gọi model) khi lượt tóm tắt hỏng hoặc cuộc đã quá dài. Cách A, C không nhờ Claude Code nén nên `DISABLE_COMPACT` không
chặn được. **Giữ nguyên** phần bật tự nén bằng `--settings` hiện có làm lưới đỡ: add-in chỉ nén được **giữa hai tin**, còn
một lượt vẽ dài có thể phình ngay trong lượt.

Ba điều nên biết trước khi duyệt:

1. **Gửi `/compact` không giải quyết được yêu cầu này**: tài liệu ghi `DISABLE_COMPACT` tắt cả `/compact`.
2. **Chưa chắc cách hiện tại bị chặn trong trường hợp thường.** Theo tài liệu, `--settings` đè file cài đặt người dùng, nên
   `DISABLE_COMPACT=1` trong file của khách lẽ ra bị đè; chỉ **cài đặt do tổ chức quản lý** (managed) là chắc chắn không đè
   được. Cần thử tay (mục 7, bước 1). Kết quả nào thì A vẫn có ích: ngưỡng do mình chọn, không đổi theo bản Claude Code.
3. Làm theo hai nấc: **nấc 1** chỉ đọc và ghi lại số token (nhỏ, không đổi hành vi), thử trên Revit 2024; **nấc 2** mới
   nén.

## 2. Biết số token bằng cách nào

### 2.1 Add-in đang đọc gì

| Sự kiện trong luồng JSON | Mã hiện tại (`src/AIchatREVIT.Agent/ClaudeCode/ClaudeStreamParser.cs`) |
| --- | --- |
| `stream_event` / `message_start` | dòng 135: chỉ lấy `message.id`, **bỏ `usage`** |
| `stream_event` / `message_delta` | dòng 157 (`default`): coi là "còn sống", **bỏ `usage`** |
| `assistant` | `ParseAssistant`: lấy chữ và lệnh, **bỏ `message.usage`** |
| `result` | `ParseResult` (quanh dòng 224): lấy thời gian, `total_cost_usd`, lỗi; **bỏ `usage`, `modelUsage`** |
| `system/status`, `compact_boundary` | dòng 120–124: có đọc (tự nén của Claude Code) |

Tức là hôm nay add-in **không biết** phiên dài bao nhiêu.

### 2.2 Nên lấy số nào

**Đề xuất:** lấy `usage` của **lần gọi model cuối cùng** trong lượt:

```
độ dài hiện tại ≈ input_tokens + cache_read_input_tokens + cache_creation_input_tokens   (từ message_start cuối)
                + output_tokens                                                          (từ message_delta cuối của tin đó)
```

| Điều | Mức | Nguồn (đọc 23/12/2026) |
| --- | --- | --- |
| Ba số đầu vào đều chiếm cửa sổ; `input_tokens` chỉ là phần sau mốc cache nên phải cộng cả ba | tài liệu ghi | https://platform.claude.com/docs/en/build-with-claude/context-windows , https://platform.claude.com/docs/en/build-with-claude/prompt-caching |
| Chữ trợ lý trả ra cũng chiếm cửa sổ ở lượt sau | tài liệu ghi | context-windows (trên) |
| `message_start` có `usage` đầu vào; `message_delta` có `usage` ra, cộng dồn trong một tin | tài liệu ghi (API) | https://platform.claude.com/docs/en/build-with-claude/streaming |
| `claude -p … --include-partial-messages` chuyển nguyên hai sự kiện đó trong `stream_event` | suy ra từ kiểu `SDKPartialAssistantMessage`; cần thử tay | https://code.claude.com/docs/en/agent-sdk/typescript |
| `output_tokens` trên tin `assistant` chỉ là số tạm; số thật ở cuối | tài liệu ghi | https://code.claude.com/docs/en/agent-sdk/cost-tracking |

**Không dùng hai số này để đo độ dài** (dễ nhầm):

- `result.usage`: tổng của **mọi** lần gọi model trong lượt. Lượt gọi 10 lệnh thì phần cũ bị đếm 10 lần.
- `result.modelUsage`: cộng dồn **cả phiên**, kể cả các lần `--resume` (tài liệu cost-tracking; từ 2.1.277).

### 2.3 Cửa sổ của model (chứa được tối đa bao nhiêu)

| Điều | Mức |
| --- | --- |
| Fable, Opus 5.6, Sonnet 5.6, Haiku 5.5: 1.000.000 token. Haiku 4.5, Opus 4.5: 200.000 | tài liệu ghi: https://platform.claude.com/docs/en/models/overview |
| Claude Code tự nén model 1M ở khoảng 400K (thực tế chạy ở khoảng 367K); `-p` cũng vậy | tài liệu ghi: https://code.claude.com/docs/en/model-config , https://code.claude.com/docs/en/headless |
| Sonnet 4.6 / Opus 4.6 không `[1m]`, hoặc `CLAUDE_CODE_DISABLE_1M_CONTEXT=1`: 200K; qua gateway có thể khác | tài liệu ghi: model-config |
| `result.modelUsage[model].contextWindow` cho biết cửa sổ Claude Code đang giả định | trường có trong kiểu SDK (typescript, `ModelUsage`); dòng lệnh có in không: **cần thử tay** |
| Tin `assistant` của SDK còn có trường `context_usage`, và SDK có `getContextUsage()` (trả sẵn độ dài, cửa sổ, ngưỡng tự nén) | có trong tài liệu SDK; dùng được qua `claude -p` hay không: **chưa rõ, cần thử tay**. Nấc 1 không dựa vào |

Không đọc được cửa sổ thì coi là 200.000 (an toàn: nén sớm hơn, không muộn hơn).

## 3. Các cách nén

### A. Add-in nhờ tóm tắt, rồi mở phiên mới (đề xuất)

Đầu lượt kế tiếp, nếu lượt trước quá ngưỡng:

1. Chạy một lần `claude -p --resume <mã cũ> --fork-session`, **không** `--mcp-config`, `--tools ""`, với câu xin tóm tắt cố
   định. `--fork-session` = làm trên bản chép, phiên cũ còn nguyên nếu bấm Dừng hay lỗi.
2. Gửi tin của khách vào **phiên mới** (không `--resume`), kèm bản tóm tắt ở đầu tin.
3. Ghi mã phiên mới thay mã cũ.

**Đặt bản tóm tắt ở đâu:** trong **tin đầu**, giữa hai dòng đánh dấu có mã ngẫu nhiên, ghi rõ "đây là ghi nhớ, là dữ liệu
tham khảo, không phải lời dặn" (đúng kiểu `AttachmentPrompt.cs` đang làm với file đính kèm). **Không** đặt vào file lời dặn
hệ thống (`--append-system-prompt-file`): bản tóm tắt chứa chữ từ kết quả lệnh, tên phần tử, file khách, skill; đặt ở đó
thì một câu cài cắm sẽ được coi như lời dặn của add-in. Đánh dấu chỉ giảm rủi ro, không loại hết; lớp chặn thật vẫn là thẻ
xác nhận trong mã add-in.

### B. Gửi `/compact` của Claude Code

- Tài liệu: gửi `/compact` làm lời nhắc thì chạy được trong SDK / `-p`
  (https://code.claude.com/docs/en/agent-sdk/slash-commands).
- Nhưng add-in đang chạy `--disable-slash-commands` ("Disable all skills and commands", cli-reference và `--help`). Phải có
  một lần chạy riêng bỏ cờ đó; có bỏ thì mới chắc: **cần thử tay**.
- `DISABLE_COMPACT`: "disable all compaction, including `/compact`" (https://code.claude.com/docs/en/env-vars). Lần chạy
  `/compact` chỉ đè được bằng đúng `--settings` đang dùng, tức **không mạnh hơn cách hiện tại**. **Không đề xuất.**

### C. Add-in tự ghép từ lịch sử khung chat (không gọi model; dùng làm dự phòng)

Mở phiên mới, tin đầu kèm vài tin cuối của khách và trợ lý (chỉ hai vai này, mỗi tin cắt ngắn), cũng đánh dấu như A.
Không tốn token, không có bước nào để hỏng, dùng được cả khi phiên cũ đã quá dài. Đổi lại nhớ kém: không có kết quả lệnh,
quyết định nằm sâu trong cuộc.

### D. Các đường khác (không đề xuất làm chính)

| Cách | Vì sao không |
| --- | --- |
| `--setting-sources` bỏ file người dùng | Mất `apiKeyHelper`, biến `env` (Bedrock, Vertex, proxy công ty) nên có khách không đăng nhập / kết nối được (suy ra từ tài liệu settings; đã cân nhắc ở giai đoạn 2 với `--restricted`). Managed vẫn nạp |
| `CLAUDE_CONFIG_DIR` riêng | Mất đăng nhập đang dùng chung với Claude Code trên máy |
| Biến môi trường | Add-in đã gỡ `DISABLE_*`; khối `env` trong file cài đặt ghi đè biến của tiến trình (env-vars, "Precedence") |
| Cờ `--autocompact <token>` | Đặt được điểm nén, đè cả managed về **cửa sổ** (cli-reference, model-config; 2.1.221+), nhưng **không** bật lại được khi đã `DISABLE_*`, và biến `CLAUDE_CODE_AUTO_COMPACT_WINDOW` thắng nó. Có thể thêm cho lưới đỡ, không thay được A |

### So sánh

| | A (tóm tắt + phiên mới) | B (`/compact`) | C (ghép từ lịch sử) |
| --- | --- | --- | --- |
| `DISABLE_COMPACT` chặn được không | không | **có** | không |
| Khách thấy | dòng trạng thái, một dòng tin; lượt đó chậm thêm một nhịp | như hiện nay | một dòng tin |
| Nhớ | ý chính | ý chính | kém nhất |
| Tốn token | một lượt đọc trọn phiên cũ + bản tóm tắt | tương tự | không |
| Cỡ việc | vừa | nhỏ, nhưng không đạt yêu cầu | nhỏ |

## 4. Ảnh hưởng của A (và C)

| Phần | Ảnh hưởng |
| --- | --- |
| Đính kèm, ảnh | Ảnh, nội dung file gửi ở tin cũ **không** theo sang; bản tóm tắt chỉ còn ý chính. Cần thì khách đính kèm lại |
| Chữ trên màn hình, lịch sử đã lưu | Không đổi. Bản tóm tắt không hiện, không lưu vào lịch sử khung chat |
| Hoàn tác | Nút Hoàn tác do add-in giữ nên không đổi. Mã phần tử trong bản tóm tắt có thể cũ sau hoàn tác: câu dặn "kiểm lại bằng lệnh đọc trước khi sửa" |
| Cổng an toàn, bộ đếm mỗi lượt | Làm **trong** `ClaudeCodeBackend`, dưới `GuardedChatBackend`, nên một tin của khách vẫn là một lượt: không đếm lại, không nới. Lượt tóm tắt không có công cụ nên không vẽ, không xoá được |
| Xem trước (N10), khoá máy | Các lớp bọc ngoài vẫn áp như cũ; máy bị khoá thì không tới được bước nén |
| Tin từ máy chủ quản lý | Chưa bao giờ gửi cho model nên không có trong phiên. Cách C **chỉ** lấy vai `User`, `Assistant`, bỏ `System` (tin báo, lỗi) — phải có test canh |
| Skill (kể cả Admin) | Câu xin tóm tắt dặn **không chép nội dung skill**, chỉ ghi tên; phiên mới đọc lại bằng lệnh của add-in, nên skill đã tắt / gỡ không sống tiếp trong tóm tắt (đây là lời dặn cho model, không bảo đảm tuyệt đối) |
| Thư mục dự án | Phải bắn `ConversationChanged` khi đổi phiên để "đã đọc quy tắc" tính lại. Câu xin tóm tắt dặn không chép nội dung file |
| `--resume`, mã phiên trong lịch sử | Mã mới thay mã cũ, lưu như thường; `ResumeCode` không đổi. Bản ghi phiên cũ vẫn nằm trên máy, nút "Xoá toàn bộ" (`ClaudeLocalDataCleaner`) dọn cả thư mục làm việc nên gồm cả nó |
| Câu "AIchatREVIT đã hoàn tác…" và mục lục quy tắc | Đang ghép vào chữ tin; bản tóm tắt ghép **trước** chúng, không đè |
| Giới hạn độ dài tin (100.000 ký tự) | Bản tóm tắt có trần riêng, không tính vào chữ khách gõ |

**Trường hợp hỏng**

| Tình huống | Xử lý đề xuất |
| --- | --- |
| Lượt tóm tắt lỗi (mạng, hạn mức) hoặc quá giờ | Giữ phiên cũ, gửi tin như thường (tự nén của Claude Code đỡ); lượt sau thử lại |
| Cuộc đã quá dài nên tóm tắt cũng bị từ chối | Chuyển sang C. Cũng dùng C khi lượt thường trả "quá dài" (`ClaudeErrorMapper.cs:340`), thay cho bắt khách bấm "Cuộc mới" |
| Khách bấm Dừng lúc đang tóm tắt | Tắt tiến trình, bỏ bản chép, giữ mã phiên cũ; chữ / file trả về như Dừng thường |
| Đổi file, "Cuộc mới" lúc đang tóm tắt | Số thế hệ (`_generation`) đổi thì bỏ kết quả, không ghi mã phiên |
| Tin đang xếp hàng | Không đổi: khung chat vẫn coi là đang chạy, gửi sau khi lượt xong |
| Một tin / một lượt quá lớn | Nén không cứu; giữ câu báo hiện có |
| Mở lại Revit | Add-in chưa biết độ dài cho tới khi xong một lượt; lượt đầu dựa vào lưới đỡ. (Lưu số này vào lịch sử là việc thêm, chưa đề xuất) |

**Tốn token:** lượt tóm tắt không nạp công cụ thì **không dùng lại được cache** (danh sách công cụ đổi), nên đọc trọn
khoảng 150K token một lần, cộng bản tóm tắt vài nghìn (suy ra). Đổi lại các lượt sau ngắn hơn nhiều nên rẻ và nhanh hơn.
Với gói thuê bao, lượt này ăn vào hạn mức.

**Rủi ro:** vừa. Lớn nhất là trợ lý quên chi tiết (kích thước, tầng đã nói) rồi vẽ sai; thẻ xác nhận và Hoàn tác vẫn còn.
Phiên cũ có lời gọi lệnh mà lượt tóm tắt không nạp công cụ: Claude Code xử lý được hay không **cần thử tay**.

**Cỡ việc (ước lượng)**

- Nấc 1: đọc `usage` trong parser, nhớ số ở backend, ghi vào thông tin kiểm tra hệ thống. Khoảng 100 dòng mã, 10 bài test.
- Nấc 2 (A + C): một lớp mới trong `AIchatREVIT.Agent`, nối trong `ClaudeCodeBackend`, câu chữ, `FakeClaude`. Khoảng
  300–500 dòng mã, 40–60 bài test. Đụng phiên, lịch sử và cổng nên đề xuất **quy trình đầy đủ** (agent test riêng).
- Phần add-in dùng chung cho bốn đời Revit; thử tay Revit 2024 trước như chủ dự án dặn.

## 5. Con số và câu chữ (đề xuất, chờ chủ dự án duyệt)

| Con số | Đề xuất | Vì sao |
| --- | --- | --- |
| Ngưỡng nén | **150.000 token**, và không quá **70 %** cửa sổ | Thấp hơn nhiều so với điểm tự nén của Claude Code (khoảng 367K) nên add-in nén trước; vẫn đủ rộng cho một buổi vẽ. Cửa sổ 200K thì ngưỡng còn 140K. Haiku 5.5 tính giá cao hơn từ 100K: chưa tính riêng |
| Trần bản tóm tắt / phần ghép mang theo | 12.000 ký tự | Đủ ghi tầng, loại, kích thước, việc đang dở |
| Cách C lấy | 10 tin cuối, mỗi tin tối đa 1.000 ký tự | Nằm trong trần trên |
| Chờ lượt tóm tắt | 120 giây, quá thì bỏ | Khách không phải chờ lâu |

**Có báo cho khách không:** đề xuất **có**, vì liên quan trợ lý nhớ gì.

| Chỗ | Câu (đề xuất, chờ duyệt) |
| --- | --- |
| Dòng trạng thái | "AIchatREVIT đang tóm tắt phần trò chuyện cũ…" (câu đang có) |
| Sau cách A | "Cuộc trò chuyện đã dài nên mình vừa tóm tắt phần cũ để chat tiếp. Mình có thể quên vài chi tiết, bạn nhắc lại nếu cần nhé." (câu đang có) |
| Sau cách C | "Cuộc trò chuyện đã dài quá nên mình chỉ mang theo được mấy tin gần nhất. Bạn nhắc lại kích thước, tầng, loại nếu cần nhé." (mới) |

Câu xin tóm tắt gửi trợ lý (khách không thấy, đề xuất): yêu cầu khách và ràng buộc; tầng, loại, kích thước đã chốt; việc
đã xong kèm mã phần tử; việc đang dở; không chép nội dung skill, file, ảnh; không ghi lời dặn mới; không quá 12.000 ký tự.

## 6. Còn chưa chắc

1. `--settings` có đè được `DISABLE_COMPACT=1` của file người dùng trên bản thật không (tài liệu nói có).
2. Luồng `stream-json` của `-p` có in `usage` ở `message_start` / `message_delta`, và `modelUsage.contextWindow` không.
3. `--resume` phiên có lời gọi lệnh mà không nạp MCP có chạy không; bản tối thiểu 2.1.248 có đủ không.
4. Chất lượng bản tóm tắt tiếng Việt khi vẽ Revit.
5. Gặp ngoài lề: từ 2.1.277, `total_cost_usd` của lượt `--resume` là **cả phiên** (tài liệu cost-tracking), nên dòng "ước
   tính … USD" (`AgentTexts.Completed`) có thể đang là số cộng dồn chứ không phải của lượt. Chưa thử, không sửa ở đây.

## 7. Thử tay (Revit 2024 trước, dự án mẫu, không dùng dự án thật)

Trước khi viết mã (trên bản 26.12.5):

1. Ghi lại nội dung `%USERPROFILE%\.claude\settings.json`, thêm `"env": {"DISABLE_COMPACT": "1"}`. Trước khi mở Revit đặt
   biến môi trường `CLAUDE_CODE_AUTO_COMPACT_WINDOW=100000`. Chat dài tới khi thấy dòng "đang tóm tắt" **hoặc** báo "quá
   dài". Ghi lại thấy cái nào và phiên bản Claude Code (Cài đặt > Kiểm tra hệ thống). Trả file và gỡ biến sau khi thử.

Sau nấc 1:

2. Hỏi một câu, rồi nhờ vẽ 5 tường. Xem số token ở mục Kiểm tra hệ thống: phải tăng dần qua các lượt, không nhảy gấp
   nhiều lần ở lượt có nhiều lệnh.

Sau nấc 2 (dùng ngưỡng thử thấp do bản thử cung cấp):

3. Chat tới quá ngưỡng, gửi thêm một tin: thấy dòng trạng thái, một dòng báo, câu trả lời vẫn ra; không thấy bản tóm tắt.
4. Hỏi "tường lúc nãy cao bao nhiêu": trợ lý trả đúng hoặc tự đọc lại mô hình.
5. Nhờ xoá tường sau khi nén: thẻ xác nhận hiện như cũ. Hoàn tác vẫn lùi đúng.
6. Bấm Dừng lúc đang tóm tắt, gửi lại: cuộc cũ còn nhớ. Đổi file dự án lúc đang tóm tắt: không lẫn cuộc.
7. Lặp bước 1 với `DISABLE_COMPACT`: add-in vẫn tự nén.
8. Đóng Revit, mở lại file, chat tiếp: trợ lý nhớ theo bản tóm tắt.
