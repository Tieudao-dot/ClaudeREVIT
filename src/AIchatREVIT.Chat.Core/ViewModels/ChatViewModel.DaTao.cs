using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using AIchatREVIT.Chat.Undo;

namespace AIchatREVIT.Chat.ViewModels
{
    /// <summary>
    /// Đợt UX 2, đợt B (U4): thẻ "Đã tạo" sau lượt chat có ghi vào mô hình. Mã phần tử lấy từ sổ bước hoàn tác (<see cref="UndoLedger"/>: phần tử
    /// mà các Transaction của add-in trong lượt này vừa thêm), nên không phụ thuộc chữ Claude kể và không thêm lệnh MCP nào. Thẻ biến mất khi
    /// khách gửi tin mới, bắt đầu cuộc trò chuyện mới, hay bấm Đóng.
    /// </summary>
    public sealed partial class ChatViewModel
    {
        private CreatedCardViewModel? _created;

        /// <summary>Thẻ "Đã tạo"; null khi add-in chưa gắn nơi chọn phần tử.</summary>
        public CreatedCardViewModel? Created => _created;

        public bool HasCreatedCard => _created != null;

        /// <summary>Việc dựng thẻ gần nhất (test chờ cho xong).</summary>
        internal Task CurrentCreatedTask { get; private set; } = Task.CompletedTask;

        /// <summary>Gắn phần Revit của thẻ "Đã tạo". Gắn sau <see cref="AttachUndo"/> (số liệu lấy từ sổ bước của nút Hoàn tác).</summary>
        public void AttachCreatedElements(ICreatedElementsHost host)
        {
            _createdHost = host ?? throw new ArgumentNullException(nameof(host));
            _created = new CreatedCardViewModel(host, _dispatcher);
            OnPropertyChanged(nameof(Created));
            OnPropertyChanged(nameof(HasCreatedCard));
        }

        private void CloseCreatedCard() => _created?.Close();

        /// <summary>Lượt vừa xong (kể cả lỗi): nếu các bước của lượt đã tạo phần tử thì hỏi Revit đếm theo loại rồi hiện thẻ.</summary>
        private void ShowCreatedCardAfterTurn()
        {
            CreatedCardViewModel? card = _created;
            UndoController? undo = _undo;
            if (card == null || undo == null || _disposed)
            {
                return;
            }

            UndoPlan? plan;
            try
            {
                plan = undo.Ledger.Plan(includeManual: true);
            }
            catch (Exception)
            {
                return;
            }

            if (plan == null || plan.AddedIds.Count == 0)
            {
                return;
            }

            List<long> ids = plan.AddedIds.Distinct().Take(Ux2BLimits.CreatedMaxIds).ToList();
            string key = plan.DocumentKey;
            int version = card.Version;
            ICreatedElementsHost host = _createdHost!;
            CurrentCreatedTask = Task.Run(async () =>
            {
                CreatedSummary? summary = null;
                try
                {
                    summary = await host.DescribeAsync(key, ids).ConfigureAwait(false);
                }
                catch (Exception)
                {
                    // Revit không đọc được: không có thẻ, không phải lỗi của khách.
                }

                if (summary == null)
                {
                    return;
                }

                _dispatcher.Post(() =>
                {
                    // Khách đã gửi tin mới / mở cuộc trò chuyện mới trong lúc chờ: bỏ.
                    if (!_disposed && card.Version == version && !IsRunning)
                    {
                        card.Present(key, summary);
                    }
                });
            });
        }

        private ICreatedElementsHost? _createdHost;
    }
}
