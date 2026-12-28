using System.Windows;
using System.Windows.Media;

namespace AIchatREVIT.Chat.Views
{
    /// <summary>Tìm khung chat chứa một điều khiển con (để đưa con trỏ về ô nhập sau khi điền câu).</summary>
    internal static class PaneLocator
    {
        public static ChatPane? Find(DependencyObject? node)
        {
            while (node != null && !(node is ChatPane))
            {
                DependencyObject? visual = node is Visual ? VisualTreeHelper.GetParent(node) : null;
                node = visual ?? LogicalTreeHelper.GetParent(node);
            }

            return node as ChatPane;
        }
    }
}
