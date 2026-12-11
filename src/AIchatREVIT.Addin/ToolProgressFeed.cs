using System;
using AIchatREVIT.Chat.Progress;
using AIchatREVIT.Tools.Core;

namespace AIchatREVIT.Addin
{
    /// <summary>
    /// Nối <see cref="ToolProgressHub"/> (bên lệnh Revit) với khung chat (đợt cải thiện UX, nhóm D). Chỉ chuyển tiến độ của lệnh đủ lớn
    /// (<see cref="ToolProgressInfo.IsLong"/>); lệnh nhỏ không hiện gì. Khung chat chỉ biết <see cref="IToolProgressFeed"/>.
    /// </summary>
    internal sealed class ToolProgressFeed : IToolProgressFeed
    {
        private readonly ToolProgressHub _hub;

        public ToolProgressFeed(ToolProgressHub hub)
        {
            _hub = hub ?? throw new ArgumentNullException(nameof(hub));
            _hub.Changed += OnChanged;
        }

        public event Action<ToolProgressSnapshot?>? Changed;

        public bool RequestCancel() => _hub.RequestCancel();

        private void OnChanged(ToolProgressInfo? info)
        {
            Action<ToolProgressSnapshot?>? handler = Changed;
            if (handler == null)
            {
                return;
            }

            handler(info != null && info.IsLong ? new ToolProgressSnapshot(info.Done, info.Total, info.Label, info.CountsSteps) : null);
        }
    }
}
