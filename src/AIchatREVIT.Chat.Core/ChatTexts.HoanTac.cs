namespace AIchatREVIT.Chat
{
    /// <summary>
    /// Chữ của nút Hoàn tác trong khung chat (đợt LV1-HT, 11/12/2026). Lời văn mới, chờ chủ dự án duyệt (bảng "Lời văn chờ duyệt" trong
    /// <c>docs/ban-giao/lv1-ht.md</c>). Câu <see cref="UndoNoteForClaude"/> là câu CỐ ĐỊNH do add-in viết; không có chữ nào từ máy chủ hay khách.
    /// </summary>
    public static partial class ChatTexts
    {
        public const string UndoButton = "Hoàn tác";

        public const string UndoButtonToolTip = "Đưa mô hình về như trước việc AIchatREVIT vừa làm xong (lùi hết các bước của việc đó). Sau đó bạn chọn giữ hoặc trả lại kết quả.";

        public const string UndoBarName = "Hoàn tác việc vừa rồi";

        /// <summary>Ô tích: lùi cả phần khách tự sửa sau việc của Claude.</summary>
        public const string UndoIncludeManual = "Lùi cả phần tôi tự sửa sau đó";

        public const string UndoIncludeManualToolTip = "Mặc định hoàn tác KHÔNG lùi phần bạn tự sửa trong Revit sau việc này. Tích ô này nếu bạn muốn lùi cả phần đó.";

        /// <summary>Nút sau khi bạn bấm Đồng ý.</summary>
        public const string UndoButtonDone = "Đã hoàn tác";

        public static string UndoProgress(int done, int total) => "Đang hoàn tác " + done + "/" + total + "…";

        public static string RedoProgress(int done, int total) => "Đang trả lại kết quả " + done + "/" + total + "…";

        public const string UndoWorking = "Đang hoàn tác, chờ một chút…";

        // ----- Lý do nút tắt -----
        public const string UndoOtherDocument = "Bạn đang xem file khác với file của việc vừa rồi. Mở lại file đó để hoàn tác.";

        public static string UndoManualEdits(int manual) =>
            "Sau việc này bạn đã tự sửa mô hình (" + manual + " bước). Hoàn tác mặc định không lùi phần bạn sửa: tích ô bên cạnh để lùi cả phần đó, hoặc dùng Ctrl+Z trong Revit.";

        public static string UndoTooManySteps(int total, int max) =>
            "Việc này có " + total + " bước, nhiều hơn mức hoàn tác tự động (" + max + "). Dùng Ctrl+Z trong Revit " + total + " lần.";

        public static string UndoDone => "Đã hoàn tác việc vừa rồi.";

        // ----- Nút khi tính năng tắt (chỉ hướng dẫn) -----
        public static string UndoGuide(int addIn, int manual)
        {
            int total = addIn + manual;
            string manualPart = manual > 0 ? " (gồm " + manual + " bước bạn tự sửa sau đó, bấm Ctrl+Z sẽ lùi phần của bạn trước)" : string.Empty;
            return "Hoàn tác tự động đang tắt (bật ở Cài đặt, mục Thử nghiệm). Để lùi việc vừa rồi, bấm Ctrl+Z trong Revit " + total + " lần" + manualPart + ".";
        }

        // ----- Thẻ xác nhận sau khi hoàn tác -----
        public const string UndoCardTitle = "Đã hoàn tác";

        public static string UndoCardInstruction(int steps) => "Đã đưa mô hình về trước việc vừa rồi (" + steps + " bước). Giữ trạng thái này?";

        public const string UndoCardContent = "Mô hình đang như trước khi làm việc đó. Chọn Đồng ý để giữ (nút Hoàn tác sẽ tắt), hoặc Hủy hoàn tác để trả lại kết quả của việc đó.";

        public const string UndoCardAgree = "Đồng ý";

        public const string UndoCardCancel = "Hủy hoàn tác";

        public const string UndoCardHint = "Đóng thẻ mà không chọn cũng là Hủy hoàn tác (kết quả của việc đó được trả lại). Hãy chọn một nút trước khi gửi tin mới.";

        public static string UndoCardPartialInstruction(int done, int total) => "Chỉ hoàn tác được " + done + "/" + total + " bước. Giữ trạng thái hiện tại?";

        public const string UndoCardPartialContent = "Mô hình đang ở giữa chừng. Đồng ý để giữ như hiện tại (phần còn lại bạn bấm Ctrl+Z trong Revit), hoặc Hủy hoàn tác để trả lại các bước đã lùi.";

        public const string UndoCardWarnStillThere = " Lưu ý: kiểm tra chéo thấy một số phần tử việc đó tạo vẫn còn trong mô hình; xem lại bằng mắt hoặc dùng Ctrl+Z.";

        // ----- Thẻ khi không còn trả lại được -----
        public const string RedoWarnMissing = " Lưu ý: kiểm tra chéo chưa thấy đủ phần tử trở lại; xem lại mô hình hoặc bấm Ctrl+Y trong Revit.";

        public const string UndoLostRedoInstruction = "Bạn vừa sửa mô hình nên không trả lại kết quả cũ được.";

        public const string UndoLostRedoContent = "Revit bỏ kết quả cũ khi có thay đổi mới. Mô hình giữ như hiện tại. Bấm Đồng ý.";

        // ----- Tin hệ thống trong khung chat -----
        public const string UndoDoneMessage = "Đã hoàn tác việc vừa rồi: mô hình về như trước việc đó.";

        public const string UndoRedoneMessage = "Đã hủy hoàn tác: kết quả của việc đó được trả lại.";

        public const string UndoAbandonedMessage = "Việc hoàn tác dừng ở trạng thái đã lùi vì bạn đổi hoặc đóng file. Dùng Ctrl+Z / Ctrl+Y trong Revit nếu cần.";

        public const string UndoBusyMessage = "Revit đang bận (đang mở hộp thoại, đang ở chế độ sửa hoặc đang chạy lệnh khác): chưa hoàn tác được. Thoát chế độ đó rồi bấm lại, hoặc dùng Ctrl+Z trong Revit.";

        public const string UndoNotStartedMessage = "Không hoàn tác được: Revit không nhận lệnh. Dùng Ctrl+Z trong Revit.";

        public static string UndoStoppedMessage(int done, int total, string reason) =>
            "Hoàn tác dừng sau " + done + "/" + total + " bước: " + reason + " Mô hình có thể đang ở giữa chừng; dùng Ctrl+Z / Ctrl+Y trong Revit để chỉnh.";

        public const string UndoReasonTimeout = "Revit không phản hồi trong thời gian chờ (Revit đang bận).";

        public const string UndoReasonFence = "bước kế tiếp không phải việc của add-in (không hoàn tác nhầm việc của bạn; bước đó đã được trả lại).";

        public const string UndoReasonFenceStuck = "bước kế tiếp không phải việc của add-in và chưa trả lại được: bấm Ctrl+Y trong Revit ngay để trả bước đó lại.";

        public const string UndoReasonInterfered = "có thay đổi khác xen vào mô hình.";

        public const string UndoReasonWrongDocument = "bạn đã đổi sang file khác.";

        public const string UndoReasonFailed = "Revit từ chối lệnh.";

        public static string RedoStoppedMessage(int done, int total, string reason) =>
            "Chỉ trả lại được " + done + "/" + total + " bước: " + reason + " Bấm Ctrl+Y trong Revit để trả nốt.";

        /// <summary>
        /// Câu CỐ ĐỊNH báo cho Claude ở lượt kế tiếp sau khi khách bấm Đồng ý (do add-in viết; không có chữ nào từ máy chủ hay khách).
        /// Claude có thể còn nhớ mã phần tử của việc vừa hoàn tác.
        /// </summary>
        public const string UndoNoteForClaude =
            "[Thông báo từ add-in] Người dùng vừa hoàn tác việc trước trong Revit: các phần tử việc đó đã tạo hoặc sửa đã bị lùi lại, nên các mã phần tử cũ không còn đúng. Hãy đọc lại mô hình bằng lệnh đọc trước khi dùng mã cũ.";

        // ----- Cài đặt (Thử nghiệm) -----
        public const string SettingsAutoUndoToggle = "Nút Hoàn tác tự động (thử nghiệm)";

        public const string SettingsAutoUndoToggleToolTip = "Bật thì nút Hoàn tác trong khung chat tự bấm Undo / Redo của Revit để lùi cả việc vừa làm. Tắt thì nút chỉ hướng dẫn bấm Ctrl+Z mấy lần. Chưa thử trên Revit thật: nếu thấy lạ, tắt đi.";

        public const string SettingsAutoUndoHint = "Chỉ bật để thử; tắt thì nút chỉ hướng dẫn Ctrl+Z.";
    }
}
