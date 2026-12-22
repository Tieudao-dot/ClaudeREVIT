using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using AIchatREVIT.Agent;
using AIchatREVIT.Chat.Attachments;
using AIchatREVIT.Chat.Mvvm;

namespace AIchatREVIT.Chat.ViewModels
{
    /// <summary>Một file đang chờ gửi (nhãn cạnh ô nhập, bỏ được).</summary>
    public sealed class PendingAttachmentViewModel
    {
        internal PendingAttachmentViewModel(TurnAttachment attachment, Action<PendingAttachmentViewModel> remove)
        {
            Attachment = attachment;
            RemoveCommand = new RelayCommand(() => remove(this));
        }

        public TurnAttachment Attachment { get; }

        public string Text => Attachment.IsImage
            ? ChatTexts.AttachChipImage(Attachment.FileName)
            : ChatTexts.AttachChipDocument(Attachment.FileName, Attachment.Truncated);

        public string RemoveName => ChatTexts.AttachRemoveName(Attachment.FileName);

        public RelayCommand RemoveCommand { get; }
    }

    /// <summary>
    /// Feedback F2: file đính kèm theo từng tin. File đang chờ gửi thuộc về file dự án đang mở lúc đính kèm: đổi sang file khác
    /// hay "Cuộc trò chuyện mới" thì bỏ, không bao giờ lặng lẽ gửi sang việc khác. Gửi bị chặn (thẻ xác nhận, hoàn tác) thì giữ
    /// nguyên; lượt lỗi thì trả lại. Lịch sử chỉ thấy tên file (nằm trong chữ của tin).
    /// </summary>
    public sealed partial class ChatViewModel
    {
        private readonly ObservableCollection<PendingAttachmentViewModel> _attachments = new ObservableCollection<PendingAttachmentViewModel>();
        private IAttachmentPicker? _attachmentPicker;
        private IImagePreparer? _imagePreparer;
        private RelayCommand? _attachFilesCommand;
        private int _attachmentsLoading;
        private int _attachmentEpoch;
        private int _pastedImages;
        private string _attachmentDocument = string.Empty;
        private string? _droppedFromDocument;

        public ObservableCollection<PendingAttachmentViewModel> Attachments => _attachments;

        public bool HasAttachments => _attachments.Count > 0;

        /// <summary>Có nút đính kèm (add-in đã gắn hộp chọn file và bộ xử lý ảnh).</summary>
        public bool CanUseAttachments => _attachmentPicker != null && !_disposed;

        public bool IsReadingAttachments => _attachmentsLoading > 0;

        /// <summary>Dòng dưới các nhãn file: đang đọc, hoặc câu báo file được gửi đi (kèm nhắc gõ lời nhắn).</summary>
        public string AttachmentNote => IsReadingAttachments
            ? ChatTexts.AttachReading
            : !HasAttachments ? string.Empty
            : string.IsNullOrWhiteSpace(InputText) ? ChatTexts.AttachNote + " " + ChatTexts.AttachNeedsText : ChatTexts.AttachNote;

        public bool HasAttachmentNote => AttachmentNote.Length > 0;

        public RelayCommand AttachFilesCommand => _attachFilesCommand ?? (_attachFilesCommand = new RelayCommand(PickAttachments, () => CanAttachFiles));

        public bool CanAttachFiles => CanUseAttachments && !IsInputLocked;

        /// <summary>Việc đọc file đang chạy (để test chờ cho xong).</summary>
        internal Task CurrentAttachmentRead { get; private set; } = Task.CompletedTask;

        public void AttachFileTools(IAttachmentPicker picker, IImagePreparer preparer)
        {
            _attachmentPicker = picker ?? throw new ArgumentNullException(nameof(picker));
            _imagePreparer = preparer ?? throw new ArgumentNullException(nameof(preparer));
            OnPropertyChanged(nameof(CanUseAttachments));
            RaiseAttachmentState();
        }

        private void PickAttachments()
        {
            if (_attachmentPicker == null || !CanAttachFiles)
            {
                return;
            }

            AddAttachmentFiles(_attachmentPicker.PickAttachmentFiles());
        }

        /// <summary>Thêm file từ hộp chọn, kéo thả hoặc dán file.</summary>
        public void AddAttachmentFiles(IReadOnlyList<string>? paths)
        {
            if (paths == null || paths.Count == 0 || !CanAttachFiles)
            {
                return;
            }

            IImagePreparer? preparer = _imagePreparer;
            ReadAttachments(paths.Select(p => (Func<AttachmentLoadResult>)(() => AttachmentLoader.LoadFile(p, preparer))).ToList());
        }

        /// <summary>Ảnh dán từ bộ nhớ tạm (đã là PNG).</summary>
        public void AddPastedImage(byte[] png)
        {
            if (png == null || !CanAttachFiles)
            {
                return;
            }

            IImagePreparer? preparer = _imagePreparer;
            string name = ChatTexts.PastedImageName(++_pastedImages);
            ReadAttachments(new List<Func<AttachmentLoadResult>> { () => AttachmentLoader.Load(name, png, preparer) });
        }

        private void ReadAttachments(List<Func<AttachmentLoadResult>> loads)
        {
            SyncAttachmentDocument();
            int room = AttachmentLimits.MaxFiles - _attachments.Count - _attachmentsLoading;
            string? tooMany = null;
            if (loads.Count > room)
            {
                tooMany = ChatTexts.AttachTooMany;
                loads = loads.Take(Math.Max(0, room)).ToList();
            }

            SetPromptNotice(tooMany ?? string.Empty, tooMany != null);
            if (loads.Count == 0)
            {
                return;
            }

            _attachmentDocument = CurrentDocumentKey;
            _attachmentsLoading += loads.Count;
            int epoch = _attachmentEpoch;
            RaiseAttachmentState();

            // Đọc ngoài luồng giao diện: Revit không bị đơ.
            CurrentAttachmentRead = Task.Run(() =>
            {
                List<AttachmentLoadResult> results = loads.Select(load => load()).ToList();
                _dispatcher.Post(() => FinishAttachmentRead(results, epoch, tooMany));
            });
        }

        private void FinishAttachmentRead(List<AttachmentLoadResult> results, int epoch, string? tooMany)
        {
            SyncAttachmentDocument();
            if (_disposed || epoch != _attachmentEpoch)
            {
                return; // đã bỏ (đổi file, cuộc trò chuyện mới, đóng khung chat)
            }

            _attachmentsLoading = Math.Max(0, _attachmentsLoading - results.Count);
            var notices = new List<string>();
            if (tooMany != null)
            {
                notices.Add(tooMany);
            }

            foreach (AttachmentLoadResult result in results)
            {
                TurnAttachment? attachment = result.Attachment;
                if (attachment == null)
                {
                    notices.Add(result.Error!);
                    continue;
                }

                if (!attachment.IsImage)
                {
                    int left = AttachmentLimits.MaxTotalDocumentChars - _attachments.Sum(a => a.Attachment.Text?.Length ?? 0);
                    if (left <= 0)
                    {
                        notices.Add(ChatTexts.AttachDocumentFull(attachment.FileName));
                        continue;
                    }

                    if (attachment.Text!.Length > left)
                    {
                        attachment = TurnAttachment.Document(attachment.FileName, AttachmentLoader.Cut(attachment.Text, left), true);
                    }

                    if (attachment.Truncated)
                    {
                        notices.Add(ChatTexts.AttachTruncated(attachment.FileName));
                    }
                }

                _attachments.Add(new PendingAttachmentViewModel(attachment, RemoveAttachment));
            }

            if (notices.Count > 0)
            {
                SetPromptNotice(string.Join("\n", notices), true);
            }

            RaiseAttachmentState();
        }

        private void RemoveAttachment(PendingAttachmentViewModel item)
        {
            _attachments.Remove(item);
            RaiseAttachmentState();
        }

        /// <summary>Lấy các file đang chờ ra khỏi ô nhập để gửi theo tin.</summary>
        private IReadOnlyList<TurnAttachment> TakeAttachments()
        {
            SyncAttachmentDocument();
            if (_attachments.Count == 0)
            {
                return Array.Empty<TurnAttachment>();
            }

            TurnAttachment[] taken = _attachments.Select(a => a.Attachment).ToArray();
            _attachments.Clear();
            RaiseAttachmentState();
            return taken;
        }

        /// <summary>Trả file của một tin chưa gửi được về ô nhập. Không còn chỗ, hay đã sang file khác, thì báo đính kèm lại.</summary>
        private void RestoreAttachments(IReadOnlyList<TurnAttachment> attachments, string documentKey)
        {
            if (_disposed || attachments.Count == 0)
            {
                return;
            }

            SyncAttachmentDocument();
            if (!string.Equals(documentKey, CurrentDocumentKey, StringComparison.Ordinal)
                || _attachments.Count + _attachmentsLoading + attachments.Count > AttachmentLimits.MaxFiles
                || _attachments.Sum(a => a.Attachment.Text?.Length ?? 0) + attachments.Sum(a => a.Text?.Length ?? 0) > AttachmentLimits.MaxTotalDocumentChars)
            {
                SetPromptNotice(ChatTexts.AttachNotKept, true);
                return;
            }

            _attachmentDocument = documentKey;
            for (int i = 0; i < attachments.Count; i++)
            {
                _attachments.Insert(i, new PendingAttachmentViewModel(attachments[i], RemoveAttachment));
            }

            SetPromptNotice(ChatTexts.AttachKeptAfterError, false);
            RaiseAttachmentState();
        }

        /// <summary>Bỏ mọi file chưa gửi (cả file đang đọc dở).</summary>
        private void ClearAttachments()
        {
            _attachmentEpoch++;
            _attachmentsLoading = 0;
            _attachments.Clear();
            RaiseAttachmentState();
        }

        /// <summary>
        /// Màn hình vừa chuyển sang cuộc trò chuyện khác (mở lại từ danh sách, đổi file): file chưa gửi thuộc cuộc cũ, bỏ. Đổi file
        /// thì <see cref="SyncAttachmentDocument"/> chạy ngay sau đó và nói cho khách.
        /// </summary>
        private void DropAttachmentsOfPreviousConversation()
        {
            if (_attachments.Count > 0 || _attachmentsLoading > 0)
            {
                _droppedFromDocument = _attachmentDocument;
                ClearAttachments();
            }
        }

        /// <summary>File dự án đang mở đã đổi so với lúc đính kèm: bỏ file chưa gửi và nói cho khách.</summary>
        private void SyncAttachmentDocument()
        {
            string current = CurrentDocumentKey;
            bool dropped = false;
            if ((_attachments.Count > 0 || _attachmentsLoading > 0) && !string.Equals(_attachmentDocument, current, StringComparison.Ordinal))
            {
                ClearAttachments();
                dropped = true;
            }

            if (_queuedAttachments.Count > 0 && !string.Equals(_queuedDocument, current, StringComparison.Ordinal))
            {
                // Tin chờ có file: không tự gửi nữa, trả chữ về ô nhập.
                _queuedAttachments = Array.Empty<TurnAttachment>();
                ReturnQueuedToInput(null);
                dropped = true;
            }

            if (_droppedFromDocument != null)
            {
                dropped |= !string.Equals(_droppedFromDocument, current, StringComparison.Ordinal);
                _droppedFromDocument = null;
            }

            if (dropped)
            {
                SetPromptNotice(ChatTexts.AttachDroppedDocumentChanged, true);
            }
        }

        private void RaiseAttachmentState()
        {
            OnPropertyChanged(nameof(HasAttachments));
            OnPropertyChanged(nameof(IsReadingAttachments));
            OnPropertyChanged(nameof(AttachmentNote));
            OnPropertyChanged(nameof(HasAttachmentNote));
            OnPropertyChanged(nameof(CanSend));
            OnPropertyChanged(nameof(CanQueue));
            _attachFilesCommand?.RaiseCanExecuteChanged();
            _queueCommand?.RaiseCanExecuteChanged();
            RefreshCommands();
        }

        private static string WithAttachmentNames(string text, IReadOnlyList<TurnAttachment> attachments) =>
            attachments.Count == 0 ? text : text + "\n\n" + ChatTexts.AttachedLine(string.Join(", ", attachments.Select(a => a.FileName)));
    }
}
