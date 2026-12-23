# Bàn giao: tắt MCP server phải đóng cổng thật

Nhánh `rvt/mcp-dong-cong`, cho bản phát hành sau (không phải 26.12.5). **Chưa chạy trên Revit thật.**

## Triệu chứng và nguyên nhân

Trên Revit 2024 (.NET Framework 4.8), đóng Revit (hay `McpHttpServer.Stop`) trong lúc một tiến trình do add-in chạy còn
sống (vd Notepad sửa skill) thì cổng MCP vẫn mở: nối vào được, mở lại đúng cổng thì `AddressAlreadyInUse`.

Nguyên nhân: .NET Framework tạo socket bằng `WSASocket` chỉ với `WSA_FLAG_OVERLAPPED`, nên handle socket **kế thừa được**.
Tiến trình con tạo với `bInheritHandles` (mọi `Process.Start` với `UseShellExecute = false`, gồm claude và Notepad gọi theo
đường dẫn) giữ một bản sao handle cổng nghe, nên `closesocket` phía add-in không đóng cổng.

## Bằng chứng

CI Windows lần chạy `51239148265` trên commit `c18181b` (chỉ thêm test, chưa sửa):

- net48: **đỏ** 2 / 5342: `Stop_WhileAChildProcessIsAlive_ClosesThePort`,
  `Stop_AfterTheListenerWasRebuilt_WhileAChildProcessIsAlive_ClosesThePort` ("nối vào cổng cũ = nối được; mở lại cổng =
  AddressAlreadyInUse");
- net8.0 (5342 / 5342), net10.0 (5343 / 5343): xanh;
- `Stop_WithAnOpenConnectionAndALiveChildProcess_ClosesTheConnection`: xanh cả ba nền.

## Cách sửa

- `src/AIchatREVIT.Mcp/HandleInheritance.cs` (mới): `SetHandleInformation(handle, HANDLE_FLAG_INHERIT, 0)` của kernel32,
  nạp từ System32. Chỉ chạy trên Windows (kiểm lúc chạy, không `#if`), không thêm thư viện.
- `McpHttpServer`: bỏ cờ trên socket nghe ngay sau khi tạo, **trước** `listener.Start()` (cả lúc `Start` lẫn lúc dựng lại),
  và trên mỗi kết nối ngay sau khi nhận. Đọc `listener.Server` trước `Start` vì đọc sau `Start` (đã đặt
  `ExclusiveAddressUse`) từng ném lỗi trên net10.
- `Start()` sau `Stop()` nay ném `InvalidOperationException`. Trước đây `Stop` → `Start` → `Stop` để cổng nghe mở mãi vì
  `Stop` lần hai thoát sớm. Chỗ gọi duy nhất (`McpHost.Start`) luôn dựng server mới, không chạy lại server đã tắt.
- **Không bỏ được cờ thì sao:** server vẫn chạy. Mã Bearer vẫn bắt buộc, chỗ hỏng chỉ là cổng có thể còn mở sau khi đóng
  Revit; từ chối chạy thì khách mất hẳn add-in. Lỗi không bị giấu: `McpHttpServer.InheritanceFailureReason` và sự kiện
  `InheritanceFailed` (một lần), add-in ghi một dòng `mcp_server` / `Error` kèm mã lỗi Windows vào
  `%LocalAppData%\AIchatREVIT\logs\commands.log`. Không dùng `Faulted` vì sự kiện đó báo khách là server đã ngừng nhận
  kết nối, sai với trường hợp này. Không hiện gì trong khung chat.

## Nguồn (đọc ngày 23/12/2026)

- .NET Framework (`microsoft/referencesource`, nhánh `main`): `System/net/System/Net/_SafeNetHandles.cs`,
  `InnerSafeCloseSocket.CreateWSASocket` chỉ truyền `WSA_FLAG_OVERLAPPED`; `System/net/System/Net/Sockets/Socket.cs`,
  `DoBeginAccept` tạo sẵn socket nhận bằng `new Socket(...)`; `NetworkStream.cs` và `TCPClient.cs` gọi
  `Shutdown(Both)` trước khi đóng.
- .NET 8 và 10 (`dotnet/runtime`, thẻ `v8.0.0`, `v10.0.0`):
  `src/libraries/System.Net.Sockets/src/System/Net/Sockets/SocketPal.Windows.cs`, `CreateSocket` truyền
  `WSA_FLAG_OVERLAPPED | WSA_FLAG_NO_HANDLE_INHERIT`. Nên hai nền này đã không kế thừa; lời gọi thêm không đổi gì.
  `SafeSocketHandle.Windows.cs` (v10.0.0): `SetExposed` không làm gì, nên đọc `Socket.Handle` không đổi cách đóng socket.

## Giới hạn

- **Khoảng hở giữa lúc tạo socket và lúc bỏ cờ** (vài lệnh máy): một luồng khác chạy tiến trình con đúng lúc đó thì tiến
  trình con vẫn kế thừa. Lúc Revit khởi động add-in chưa chạy tiến trình con nào; dựng lại cổng nghe rất hiếm. Đóng hẳn
  khoảng hở này phải tự tạo socket bằng `WSASocket`, không đáng so với rủi ro.
- **net48, socket nhận tạo sẵn:** `AcceptTcpClientAsync` tạo sẵn socket cho kết nối kế tiếp ngay khi bắt đầu chờ, nên tiến
  trình con chạy trong lúc chờ kế thừa được socket đó trước khi add-in kịp bỏ cờ. Kết nối vẫn đóng được vì .NET Framework
  gọi `shutdown` trước `closesocket` (test kết nối đang mở đã xanh trên net48 khi chưa sửa); còn lại là tiến trình con giữ
  một handle thừa tới khi nó thoát. Theo mã nguồn, socket này không gắn cổng khi đang chờ; hai test cổng trên CI Windows
  chạy tiến trình con đúng trong lúc chờ nên kiểm được điều đó.
- Tiến trình con đã kế thừa từ trước khi cập nhật add-in thì không tự nhả; đóng tiến trình đó.
- Lớp socket của phần mềm chen giữa (LSP kiểu cũ) có thể làm `SetHandleInformation` không tác dụng tới handle bên dưới;
  chưa thử.

## Test

- Mới, chạy mọi máy: `StartAfterStop_Throws_AndOpensNoPort`, `EveryListenerAndAcceptedSocket_HasInheritanceDisabled` (cổng
  nghe, kết nối nhận, cổng dựng lại đều được bỏ cờ), `FailingToDisableInheritance_IsReportedOnce_AndTheServerStillServes`.
- Mới, chỉ Windows: `ListenerBreaking_WhileAChildStartedBefore_IsStillAlive_IsRebuilt_AndStopCloses`.
- `SkillStaticRulesTests`: trong project Mcp chỉ được có một P/Invoke là `kernel32` `SetHandleInformation`.
- Trên Linux: net10.0 5347 / 5347; build add-in bốn đời (2024 đến 2027) 0 cảnh báo, 0 lỗi; `AllTestFrameworks=true` biên
  dịch được. Cấy lỗi: bỏ lời gọi ở cổng nghe, ở kết nối nhận, lúc dựng lại, bỏ chặn `Start` sau `Stop`, báo lỗi nhiều lần
  đều làm test đỏ.
- **Linux không chạy được lời gọi kernel32** (thoát sớm): P/Invoke có tác dụng thật hay không chỉ CI Windows trả lời được,
  bằng hai test cổng đang đỏ trên net48 phải thành xanh. Chờ CI.

## Thử tay trên Revit 2024 thật

1. Cần Notepad do add-in mở theo đường dẫn: dùng máy mà file `.md` **chưa gắn ứng dụng mặc định** (máy đã gắn thì Windows
   mở qua shell, đường này khác và không chắc tái hiện được lỗi cũ).
2. Mở Revit 2024, mở khung chat. Trong `%LocalAppData%\AIchatREVIT\mcp\` mở file `mcp-….json` mới nhất, ghi lại số cổng
   trong `http://127.0.0.1:<cổng>/mcp` (file bị xoá khi đóng Revit). Không gửi file này cho ai: trong đó có mã Bearer.
3. Gõ `netstat -ano | findstr :<cổng>`: thấy dòng `LISTENING` với PID của Revit.
4. Trong mục Skill vẽ, chọn "Mở bằng: Markdown" rồi bấm Mở một skill để Notepad hiện ra. Để nguyên Notepad.
5. Đóng Revit, chờ tiến trình `Revit.exe` biến mất trong Task Manager.
6. Chạy lại lệnh ở bước 3: **không còn dòng `LISTENING` nào** (dòng `TIME_WAIT` còn lại một lúc là bình thường).
7. `logs\commands.log` không có dòng `mcp_server`.

## Sửa bài test chập chờn `TheTurnNeverComes_TheWaiterGivesUpWithNo_AndThePermitIsNotLost`

File `tests/AIchatREVIT.Tests/Projects/ApprovalBrokerReviewTests.cs`, chỉ sửa test, không đổi mã add-in.

Trước:

```csharp
Assert.True(SpinWait.SpinUntil(() => surface.Count == 1, Long));
Assert.Equal(-1, broker.Ask(Card("đợi")).Choice);
```

Sau:

```csharp
Assert.True(waiter.Holding.Wait(Long));   // HoldingWaiter bật cờ ngay trước khi giữ
Assert.Equal(1, surface.Count);
Assert.Equal(-1, broker.Ask(Card("đợi")).Choice);
```

- **Cơ chế:** `HoldingWaiter` coi người gọi `Wait` đầu tiên là người giữ, còn thẻ được đếm trong `Present`, **trước** khi
  luồng "giữ" tới `Wait`. Luồng đó bị chen ngang thì luồng test gọi `Wait` trước và thành người giữ.
- **Dựng lại:** tạm thêm `Thread.Sleep(100)` trong `CountingSurface.Present` cho thẻ đầu (sau khi đếm): bài cũ đỏ
  (`Expected: 1, Actual: 2`), bài mới đạt.
- **Điều bài vẫn canh:** đúng 1 thẻ được hiện, người chờ nhận "Không", giấy phép không mất (còn đúng 1). Không nới assert
  nào. Cấy lỗi "không tới lượt vẫn hiện thẻ" vào `ApprovalBroker.WaitForTurn` (bản sao tạm): bài mới vẫn đỏ.
