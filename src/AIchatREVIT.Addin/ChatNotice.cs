using System;
using Autodesk.Revit.UI;
using AIchatREVIT.Chat.Safety;

namespace AIchatREVIT.Addin
{
    /// <summary>
    /// Đợt LV1-TB (chủ dự án dặn 11/12/2026: mọi thông báo của add-in nằm trong khung chat): thông báo của các nút ribbon (Thư mục xuất,
    /// Giới thiệu khi lỗi, Chat khi lỗi lạ) hiện bằng THẺ một nút "Đóng" trong khung chat, cùng kiểu và hàng đợi với thẻ xác nhận. Mở lại
    /// khung chat nếu đang đóng. Chưa hiện được (khung chat chưa dựng được, chưa mở dự án nên Revit không hiện bảng, khung đã đóng) thì trả
    /// false và nơi gọi dùng hộp thoại của Revit: đó là các trường hợp "khung chat chưa mở được" mà thẻ không thể hiện.
    /// </summary>
    internal static class ChatNotice
    {
        private static volatile CardPrompts? _prompts;

        public static void Attach(CardPrompts prompts) => _prompts = prompts;

        public static void Detach(CardPrompts? prompts)
        {
            if (ReferenceEquals(_prompts, prompts))
            {
                _prompts = null;
            }
        }

        /// <summary>
        /// Báo tin: thẻ trong khung chat; chưa hiện được thì hộp thoại của Revit (nơi DUY NHẤT của nút ribbon còn gọi hộp đó, cho trường hợp
        /// khung chat chưa mở được). Không ném lỗi.
        /// </summary>
        public static void Show(UIApplication? app, string heading, string message)
        {
            if (TryShow(app, heading, message))
            {
                return;
            }

            try
            {
                TaskDialog.Show("AIchatREVIT", heading + "\n\n" + message);
            }
            catch (Exception)
            {
                // Không hiện được hộp thoại: bỏ qua.
            }
        }

        /// <summary>Hiện thẻ thông báo trong khung chat (gọi từ luồng chính của Revit). False nếu không hiện được.</summary>
        public static bool TryShow(UIApplication? app, string title, string message)
        {
            try
            {
                if (app != null)
                {
                    DockablePane pane = app.GetDockablePane(ChatPaneHost.PaneId);
                    if (!pane.IsShown())
                    {
                        pane.Show();
                    }

                    if (!pane.IsShown())
                    {
                        return false;
                    }
                }

                CardPrompts? prompts = _prompts;
                return prompts != null && prompts.Notify(title, message);
            }
            catch (Exception)
            {
                return false;
            }
        }
    }
}
