using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using AIchatREVIT.Chat.Mvvm;
using AIchatREVIT.Skills;

namespace AIchatREVIT.Chat.ViewModels
{
    /// <summary>
    /// Mục "Skill vẽ" trong khung chat (giai đoạn 5): danh sách skill ba nhãn (Default / You / Admin) kèm bật / tắt, các nút Thêm,
    /// Tạo mới, Lưu cách vẽ vừa rồi, Sửa, Xem, Mở bằng (Markdown / Word / PDF), Lấy lại từ Word, Xoá, Bản trước, Xuất; thẻ "Admin
    /// vừa thêm skill"; gợi ý khi gõ /. Không dính WPF: hộp thoại qua <see cref="ISkillDialogs"/>, mở file qua
    /// <see cref="ISkillFileOpener"/>. Mọi lời gọi từ giao diện trên luồng giao diện; sự kiện từ luồng nền chuyển về qua
    /// <see cref="IUiDispatcher"/>. Lỗi hiện thành hộp báo, không ném ra ngoài.
    /// </summary>
    public sealed class SkillsPanelViewModel : ObservableObject, IDisposable
    {
        private readonly SkillLibrary _library;
        private readonly IUiDispatcher _dispatcher;
        private readonly ISkillDialogs _dialogs;
        private readonly ISkillFileOpener _opener;
        private readonly ISkillPdfRenderer? _pdf;
        private readonly TimeSpan _quietTime;
        private readonly Dictionary<ExternalEditSession, SkillId> _sessions = new Dictionary<ExternalEditSession, SkillId>();
        private readonly HashSet<ExternalEditSession> _reviewing = new HashSet<ExternalEditSession>();
        private ISkillChatHost? _chat;
        private SkillOpenWithOption _openWith;
        private bool _disposed;
        private string _summary = string.Empty;
        private string _adminCardText = string.Empty;
        private string _loadProblemsText = string.Empty;
        private SkillLabelFilter _filter;
        private int _total;
        private readonly TimeSpan _pdfTimeout;
        private CancellationTokenSource? _pdfCancel;
        private string _pdfProgressText = string.Empty;

        /// <param name="pdfTimeout">Hạn chờ tạo PDF (mặc định <see cref="SkillLimits.PdfRenderTimeout"/>; test truyền số nhỏ).</param>
        public SkillsPanelViewModel(SkillLibrary library, IUiDispatcher dispatcher, ISkillDialogs dialogs, ISkillFileOpener opener, ISkillPdfRenderer? pdf, TimeSpan? quietTime = null, TimeSpan? pdfTimeout = null)
        {
            _library = library ?? throw new ArgumentNullException(nameof(library));
            _dispatcher = dispatcher ?? throw new ArgumentNullException(nameof(dispatcher));
            _dialogs = dialogs ?? throw new ArgumentNullException(nameof(dialogs));
            _opener = opener ?? throw new ArgumentNullException(nameof(opener));
            _pdf = pdf;
            _quietTime = quietTime ?? SkillLimits.WordSaveQuietTime;
            _pdfTimeout = pdfTimeout ?? SkillLimits.PdfRenderTimeout;
            CancelPdfCommand = new RelayCommand(CancelPdf, () => IsMakingPdf);

            AddCommand = new RelayCommand(Add);
            CreateCommand = new RelayCommand(Create);
            SaveConversationCommand = new RelayCommand(SaveConversation);
            AdminViewCommand = new RelayCommand(() => ReviewFirstAdmin(false));
            AdminEnableCommand = new RelayCommand(() => ReviewFirstAdmin(true));

            LabelFilters = new[]
            {
                new SkillLabelFilter(null, SkillTexts.FilterAll, SelectFilter),
                new SkillLabelFilter(SkillLabel.Default, SkillLabels.Text(SkillLabel.Default), SelectFilter),
                new SkillLabelFilter(SkillLabel.You, SkillLabels.Text(SkillLabel.You), SelectFilter),
                new SkillLabelFilter(SkillLabel.Admin, SkillLabels.Text(SkillLabel.Admin), SelectFilter),
            };
            _filter = LabelFilters[0];
            _filter.SetSelected(true);

            OpenWithOptions = BuildOpenWithOptions();
            _openWith = OpenWithOptions.FirstOrDefault(o => o.Kind == _library.OpenWith) ?? OpenWithOptions[0];
            foreach (SkillOpenWithOption option in OpenWithOptions)
            {
                option.Select = chosen => SelectedOpenWith = chosen;
            }

            MarkOpenWith();
            _library.Changed += OnLibraryChanged;
            Rebuild();
        }

        public ObservableCollection<SkillItemViewModel> Items { get; } = new ObservableCollection<SkillItemViewModel>();

        public ObservableCollection<SkillSuggestion> Suggestions { get; } = new ObservableCollection<SkillSuggestion>();

        public bool HasSuggestions => Suggestions.Count > 0;

        public IReadOnlyList<SkillOpenWithOption> OpenWithOptions { get; }

        /// <summary>Lọc danh sách theo nhãn (Tất cả / Default / You / Admin).</summary>
        public IReadOnlyList<SkillLabelFilter> LabelFilters { get; }

        public SkillLabelFilter SelectedLabelFilter
        {
            get => _filter;
            set
            {
                if (value != null)
                {
                    SelectFilter(value);
                }
            }
        }

        /// <summary>Có skill nhưng không skill nào mang nhãn đang lọc.</summary>
        public bool IsFilteredEmpty => _total > 0 && Items.Count == 0;

        /// <summary>"Mở bằng" đang chọn (lưu vào file cài đặt). Chọn lựa chọn chưa dùng được thì giữ lựa chọn cũ và báo lý do.</summary>
        public SkillOpenWithOption SelectedOpenWith
        {
            get => _openWith;
            set
            {
                if (value == null || ReferenceEquals(value, _openWith))
                {
                    return;
                }

                if (!value.IsAvailable)
                {
                    _dialogs.ShowMessage(SkillTexts.ErrorTitle, value.ToolTip);
                    MarkOpenWith();
                    OnPropertyChanged();
                    return;
                }

                _openWith = value;
                Safe(() => _library.OpenWith = value.Kind);
                MarkOpenWith();
                OnPropertyChanged();
            }
        }

        private void MarkOpenWith()
        {
            foreach (SkillOpenWithOption option in OpenWithOptions)
            {
                option.SetSelected(ReferenceEquals(option, _openWith));
            }
        }

        public bool CanMakePdf => OpenWithOptions.Any(o => o.Kind == SkillOpenWith.Pdf && o.IsAvailable);

        /// <summary>Đang tạo một file PDF (ngoài luồng giao diện): mục Skill vẽ hiện dòng báo và nút Huỷ.</summary>
        public bool IsMakingPdf => _pdfCancel != null;

        /// <summary>Dòng báo "Đang tạo PDF…" (rỗng khi không tạo).</summary>
        public string PdfProgressText
        {
            get => _pdfProgressText;
            private set => SetProperty(ref _pdfProgressText, value);
        }

        /// <summary>Huỷ việc tạo PDF đang chạy: lệnh in bị huỷ, không mở hay ghi file nào.</summary>
        public RelayCommand CancelPdfCommand { get; }

        public string Intro => SkillTexts.PanelIntro;

        public string Summary
        {
            get => _summary;
            private set => SetProperty(ref _summary, value);
        }

        public bool IsEmpty => _total == 0;

        public bool HasAdminCard => AdminCardText.Length > 0;

        /// <summary>Tên các skill Admin chờ xem (cho thẻ một dòng ở đầu khung chat).</summary>
        public IReadOnlyList<string> AdminWaitingNames { get; private set; } = Array.Empty<string>();

        /// <summary>Khoá "tên|bản nội dung" của các skill Admin chờ xem: skill mới hay vừa đổi nội dung là khoá mới.</summary>
        public IReadOnlyList<string> AdminWaitingKeys { get; private set; } = Array.Empty<string>();

        public string AdminCardText
        {
            get => _adminCardText;
            private set
            {
                if (SetProperty(ref _adminCardText, value))
                {
                    OnPropertyChanged(nameof(HasAdminCard));
                }
            }
        }

        public bool HasLoadProblems => LoadProblemsText.Length > 0;

        /// <summary>Skill trên đĩa không đọc được (hỏng, tên sai…): liệt kê để người dùng biết, không chặn skill khác.</summary>
        public string LoadProblemsText
        {
            get => _loadProblemsText;
            private set
            {
                if (SetProperty(ref _loadProblemsText, value))
                {
                    OnPropertyChanged(nameof(HasLoadProblems));
                }
            }
        }

        public RelayCommand AddCommand { get; }

        public RelayCommand CreateCommand { get; }

        public RelayCommand SaveConversationCommand { get; }

        public RelayCommand AdminViewCommand { get; }

        public RelayCommand AdminEnableCommand { get; }

        /// <summary>Gắn vào khung chat (để nhờ Claude viết nháp skill và hiện "đang dùng skill").</summary>
        public void Attach(ISkillChatHost chat)
        {
            _chat = chat;
        }

        /// <summary>Lệnh MCP read_skill vừa trả một skill cho Claude. Gọi từ luồng nền.</summary>
        public void OnSkillUsed(SkillId id)
        {
            string text = id.ToString();
            _dispatcher.Post(() =>
            {
                if (!_disposed)
                {
                    _chat?.ReportSkillUsed(text);
                }
            });
        }

        /// <summary>
        /// Đợt UX 2 (U15): tên và nhãn của skill có mã <paramref name="idText"/> ("Nhà phố 3 tầng (You)") để hiện "Đã dùng skill: …" dưới câu
        /// trả lời. Không tìm thấy (skill đã bị xoá hay kho lỗi) thì null; không bao giờ ném lỗi.
        /// </summary>
        public string? DescribeSkill(string idText)
        {
            SkillEntry? entry = FindEntry(idText);
            return entry == null ? null : entry.Name + " (" + SkillTexts.LabelText(entry.Label) + ")";
        }

        /// <summary>Đợt UX 2 (U15): mở skill có mã <paramref name="idText"/> để xem (như nút Xem của mục Skill vẽ). Không còn skill đó thì không làm gì.</summary>
        public void ShowSkill(string idText)
        {
            SkillEntry? entry = FindEntry(idText);
            if (entry != null && !_disposed)
            {
                View(new SkillItemViewModel(this, entry, false, false));
            }
        }

        private SkillEntry? FindEntry(string idText)
        {
            foreach (SkillEntry entry in SafeSkills())
            {
                if (string.Equals(entry.Id.ToString(), idText, StringComparison.OrdinalIgnoreCase))
                {
                    return entry;
                }
            }

            return null;
        }

        /// <summary>Chữ trong ô nhập đổi: gõ "/" ở đầu thì gợi ý skill đang bật.</summary>
        public void UpdateSuggestions(string? input)
        {
            var next = new List<SkillSuggestion>();
            string text = input ?? string.Empty;
            if (text.StartsWith("/", StringComparison.Ordinal) && text.IndexOfAny(new[] { ' ', '\n', '\r', '\t' }) < 0)
            {
                string typed = text.Substring(1);
                foreach (SkillEntry entry in SafeEnabled())
                {
                    string id = entry.Id.ToString();
                    if (typed.Length == 0
                        || id.IndexOf(typed, StringComparison.OrdinalIgnoreCase) >= 0
                        || entry.Description.IndexOf(typed, StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        next.Add(new SkillSuggestion(id, entry.Description));
                        if (next.Count >= SkillLimits.MaxSlashSuggestions)
                        {
                            break;
                        }
                    }
                }
            }

            if (next.Select(s => s.Id).SequenceEqual(Suggestions.Select(s => s.Id)))
            {
                return;
            }

            Suggestions.Clear();
            foreach (SkillSuggestion suggestion in next)
            {
                Suggestions.Add(suggestion);
            }

            OnPropertyChanged(nameof(HasSuggestions));
        }

        /// <summary>
        /// Câu sắp gửi: bắt đầu bằng "/mã-skill" (skill đang bật) thì thêm lời dặn Claude đọc skill đó trước. Khung chat vẫn hiện
        /// đúng câu người dùng gõ. Mã không khớp skill nào thì gửi nguyên văn.
        /// </summary>
        public string PrepareMessage(string text)
        {
            if (string.IsNullOrEmpty(text) || !text.StartsWith("/", StringComparison.Ordinal))
            {
                return text;
            }

            int end = text.IndexOfAny(new[] { ' ', '\n', '\r', '\t' });
            string token = end < 0 ? text : text.Substring(0, end);
            string rest = end < 0 ? string.Empty : text.Substring(end).Trim();
            SkillEntry? entry;
            try
            {
                entry = _library.FindEnabled(token);
            }
            catch (Exception)
            {
                return text;
            }

            if (entry == null)
            {
                return text;
            }

            string id = entry.Id.ToString();
            return "Use the drawing skill \"" + id + "\" for this request: call read_skill with name \"" + id + "\" first, then follow it.\n\n"
                + (rest.Length > 0 ? rest : "Follow the skill.");
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _library.Changed -= OnLibraryChanged;
            CancelPdf();
            foreach (ExternalEditSession session in _sessions.Keys.ToList())
            {
                session.Saved -= OnExternalSaved;
                session.Dispose();
            }

            _sessions.Clear();
        }

        // ---------------- việc của từng nút ----------------

        internal bool SetEnabled(SkillItemViewModel item, bool enabled)
        {
            if (enabled && item.NeedsReview)
            {
                return ReviewAdmin(item.Entry, true);
            }

            return Safe(() => _library.SetEnabled(item.Id, enabled));
        }

        internal void View(SkillItemViewModel item)
        {
            if (item.NeedsReview)
            {
                ReviewAdmin(item.Entry, false);
                return;
            }

            _dialogs.ShowEditor(new SkillEditorRequest(SkillEditorMode.View, SkillTexts.TitleView, item.Entry.Document)
            {
                Intro = SkillTexts.LabelToolTip(item.Entry.Label),
                NameEditable = false,
            });
        }

        internal void Edit(SkillItemViewModel item)
        {
            SkillEntry entry = item.Entry;
            SkillEditorResult? result = _dialogs.ShowEditor(new SkillEditorRequest(SkillEditorMode.Edit, SkillTexts.TitleEdit, entry.Document)
            {
                Intro = entry.IsUserOwned ? string.Empty : string.Format(SkillTexts.IntroCopy, SkillTexts.LabelText(entry.Label)),
                AcceptText = SkillTexts.EditorSave,
                Validate = NameCheck(entry.IsUserOwned ? entry.Id : (SkillId?)null),
            });
            if (result != null)
            {
                Safe(() => _library.Save(entry.Id, result.Document));
            }
        }

        internal void Open(SkillItemViewModel item)
        {
            SkillOpenWithOption option = _openWith;
            if (!option.IsAvailable)
            {
                _dialogs.ShowMessage(SkillTexts.ErrorTitle, option.ToolTip);
                return;
            }

            Safe(() =>
            {
                if (option.Kind == SkillOpenWith.Pdf)
                {
                    if (IsMakingPdf)
                    {
                        _dialogs.ShowMessage(SkillTexts.ErrorTitle, SkillTexts.PdfBusy);
                        return;
                    }

                    // Dựng PDF ngoài luồng giao diện; xong mới mở. Huỷ, lỗi hay quá hạn thì xoá thư mục tạm của lần này.
                    string folder = _library.Store.NewTempFolder(item.Name);
                    string pdf = _library.Store.WriteTemp(folder, item.Name + ".pdf", Array.Empty<byte>());
                    SkillDocument document = item.Entry.Document;
                    ISkillPdfRenderer renderer = _pdf!;
                    StartPdf(
                        item.Name,
                        token => renderer.RenderAsync(document, pdf, token),
                        () => Safe(() => _opener.Open(pdf)),
                        succeeded =>
                        {
                            if (!succeeded)
                            {
                                _library.Store.DiscardTempFolder(folder);
                            }
                        });
                    return;
                }

                // Mở lại skill đang mở: bỏ theo dõi bản cũ, tạo bản mới từ nội dung hiện tại.
                foreach (KeyValuePair<ExternalEditSession, SkillId> old in _sessions.Where(p => p.Value == item.Id).ToList())
                {
                    CloseSession(old.Key);
                }

                var session = new ExternalEditSession(_library.Store, _opener, item.Entry, option.Kind, _quietTime);
                _sessions[session] = item.Id;
                session.Saved += OnExternalSaved;
                try
                {
                    session.Start();
                }
                catch
                {
                    CloseSession(session);
                    throw;
                }

                item.HasExternalSession = true;
            });
        }

        internal void ReadBack(SkillItemViewModel item)
        {
            ExternalEditSession? session = _sessions.Where(p => p.Value == item.Id).Select(p => p.Key).LastOrDefault();
            if (session == null)
            {
                _dialogs.ShowMessage(SkillTexts.ErrorTitle, SkillTexts.ReadBackNoSession);
                return;
            }

            Safe(() =>
            {
                ImportPreview? preview = session.ReadNow();
                if (preview == null)
                {
                    _dialogs.ShowMessage(SkillTexts.ErrorTitle, SkillTexts.ReadBackNothing);
                    return;
                }

                ReviewExternal(session, preview);
            });
        }

        internal void Delete(SkillItemViewModel item)
        {
            if (!item.CanDelete
                || !_dialogs.Confirm(SkillTexts.DeleteTitle, SkillTexts.DeleteMessage(item.Name), SkillTexts.DeleteConfirm, SkillTexts.Cancel))
            {
                return;
            }

            foreach (KeyValuePair<ExternalEditSession, SkillId> open in _sessions.Where(p => p.Value == item.Id).ToList())
            {
                CloseSession(open.Key);
            }

            Safe(() => _library.Delete(item.Id));
        }

        internal void Restore(SkillItemViewModel item)
        {
            if (_library.PreviousVersion(item.Id) == null)
            {
                _dialogs.ShowMessage(SkillTexts.ErrorTitle, SkillTexts.NoPreviousVersion);
                return;
            }

            if (_dialogs.Confirm(SkillTexts.RestoreTitle, SkillTexts.RestoreMessage(item.Name), SkillTexts.RestoreConfirm, SkillTexts.Cancel))
            {
                Safe(() => _library.RestorePrevious(item.Id));
            }
        }

        internal void ViewOrigin(SkillItemViewModel item)
        {
            SkillOrigin? origin = item.Entry.Origin;
            SkillEntry? source = origin == null ? null : _library.Find(origin.Source);
            if (source == null)
            {
                _dialogs.ShowMessage(SkillTexts.ErrorTitle, SkillErrors.SkillNotFound);
                return;
            }

            _dialogs.ShowEditor(new SkillEditorRequest(SkillEditorMode.View, SkillTexts.TitleOriginNewer, source.Document)
            {
                Intro = SkillTexts.OriginNewerToolTip,
                NameEditable = false,
            });
        }

        internal void Export(SkillItemViewModel item, SkillExportFormat format)
        {
            string? path = _dialogs.PickExportPath(item.Name + SkillExporter.ExtensionOf(format), format);
            if (string.IsNullOrEmpty(path))
            {
                return;
            }

            // Xuất dạng thư mục ghi vào <nơi chọn>\<tên>\SKILL.md: hộp Lưu không hỏi ghi đè chỗ này, nên tự hỏi (không ghi đè im lặng).
            string target = format == SkillExportFormat.Folder ? (Path.GetDirectoryName(path) ?? path!) : path!;
            if (format == SkillExportFormat.Folder)
            {
                string existing = Path.Combine(target, item.Name, SkillLocations.SkillFileName);
                if (File.Exists(existing)
                    && !_dialogs.Confirm(SkillTexts.ExportOverwriteTitle, SkillTexts.ExportOverwriteMessage(existing), SkillTexts.ExportOverwriteConfirm, SkillTexts.Cancel))
                {
                    return;
                }
            }

            if (format == SkillExportFormat.Pdf)
            {
                if (IsMakingPdf)
                {
                    _dialogs.ShowMessage(SkillTexts.ErrorTitle, SkillTexts.PdfBusy);
                    return;
                }

                // Xuất PDF ngoài luồng giao diện; huỷ / lỗi / quá hạn thì không ghi gì ra nơi đã chọn.
                SkillDocument document = item.Entry.Document;
                ISkillPdfRenderer? renderer = _pdf;
                SkillFileStore store = _library.Store;
                StartPdf(
                    item.Name,
                    token => SkillExporter.ExportPdfAsync(document, target, store, renderer, token),
                    () => _dialogs.ShowMessage(SkillTexts.ErrorTitle, SkillTexts.ExportDone + target),
                    null);
                return;
            }

            Safe(() =>
            {
                string written = SkillExporter.Export(item.Entry.Document, format, target, _library.Store, _pdf);
                _dialogs.ShowMessage(SkillTexts.ErrorTitle, SkillTexts.ExportDone + written);
            });
        }

        /// <summary>
        /// Chạy một việc tạo PDF mà không giữ luồng giao diện (lỗi 16 của bước test giai đoạn 5: trước đây Revit đứng tới 60 giây
        /// khi máy in treo). Trong lúc chạy: dòng "Đang tạo PDF…" và nút Huỷ. Xong thì <paramref name="onSuccess"/> chạy trên luồng
        /// giao diện; lỗi thì hiện hộp báo; huỷ thì im lặng; quá <see cref="_pdfTimeout"/> thì huỷ việc, báo, và bỏ kết quả về muộn.
        /// <paramref name="cleanup"/> luôn chạy (đúng một lần, khi việc thật sự kết thúc) với cờ thành công.
        /// </summary>
        private void StartPdf(string name, Func<CancellationToken, Task> work, Action onSuccess, Action<bool>? cleanup)
        {
            var cts = new CancellationTokenSource();
            _pdfCancel = cts;
            PdfProgressText = SkillTexts.PdfInProgress(name);
            OnPropertyChanged(nameof(IsMakingPdf));
            CancelPdfCommand.RaiseCanExecuteChanged();

            Task task;
            try
            {
                task = work(cts.Token) ?? Task.FromException(new InvalidOperationException("PDF"));
            }
            catch (Exception ex)
            {
                task = Task.FromException(ex);
            }

            // Việc kết thúc (kể cả về muộn sau khi đã quá hạn hay bị huỷ): dọn rồi mới báo, trên luồng giao diện.
            task.ContinueWith(
                finished => _dispatcher.Post(() =>
                {
                    bool current = ReferenceEquals(_pdfCancel, cts);
                    bool succeeded = finished.Status == TaskStatus.RanToCompletion && current && !cts.IsCancellationRequested && !_disposed;
                    try
                    {
                        cleanup?.Invoke(succeeded);
                    }
                    catch (Exception)
                    {
                        // Dọn file tạm lỗi: Revit đóng hay lần khởi động sau dọn.
                    }

                    if (!current)
                    {
                        return; // đã huỷ, quá hạn hay khung chat đã đóng: bỏ kết quả
                    }

                    EndPdf(cts);
                    if (succeeded)
                    {
                        onSuccess();
                    }
                    else if (finished.IsFaulted)
                    {
                        Exception error = finished.Exception?.GetBaseException() ?? new InvalidOperationException("PDF");
                        _dialogs.ShowMessage(SkillTexts.ErrorTitle, error is SkillException
                            ? error.Message
                            : SkillTexts.UnexpectedError + error.GetType().Name + ": " + error.Message);
                    }
                }),
                CancellationToken.None,
                TaskContinuationOptions.ExecuteSynchronously,
                TaskScheduler.Default);

            // Hạn chờ: bên tạo PDF tự huỷ khi quá hạn, đây là lưới cuối để khung chat không bao giờ kẹt ở "Đang tạo PDF…".
            Task.Delay(_pdfTimeout, cts.Token).ContinueWith(
                delay =>
                {
                    if (delay.Status != TaskStatus.RanToCompletion)
                    {
                        return;
                    }

                    _dispatcher.Post(() =>
                    {
                        if (!ReferenceEquals(_pdfCancel, cts))
                        {
                            return;
                        }

                        EndPdf(cts);
                        _dialogs.ShowMessage(SkillTexts.ErrorTitle, SkillTexts.PdfTimedOut);
                    });
                },
                CancellationToken.None,
                TaskContinuationOptions.ExecuteSynchronously,
                TaskScheduler.Default);
        }

        /// <summary>Người dùng bấm Huỷ (hay khung chat đóng): huỷ việc tạo PDF, khung chat trở lại ngay.</summary>
        private void CancelPdf()
        {
            CancellationTokenSource? cts = _pdfCancel;
            if (cts != null)
            {
                EndPdf(cts);
            }
        }

        private void EndPdf(CancellationTokenSource cts)
        {
            if (ReferenceEquals(_pdfCancel, cts))
            {
                _pdfCancel = null;
                PdfProgressText = string.Empty;
                OnPropertyChanged(nameof(IsMakingPdf));
                CancelPdfCommand.RaiseCanExecuteChanged();
            }

            try
            {
                cts.Cancel();
            }
            catch (ObjectDisposedException)
            {
            }
        }

        private void Add()
        {
            string? path = _dialogs.PickImportFile();
            if (string.IsNullOrEmpty(path))
            {
                return;
            }

            Safe(() =>
            {
                ImportPreview preview = SkillImporter.Preview(path!, _library.IsUserNameTaken);
                SkillEditorResult? result = _dialogs.ShowEditor(new SkillEditorRequest(SkillEditorMode.Review, SkillTexts.TitleImport, preview.Document)
                {
                    Intro = SkillTexts.IntroImport,
                    Warnings = preview.Warnings,
                    AcceptText = SkillTexts.EditorAdd,
                    ShowEnableOption = true,
                    EnableByDefault = false,
                    Validate = NameCheck(null),
                });
                if (result != null)
                {
                    _library.CreateUserSkill(result.Document, result.Enable);
                }
            });
        }

        private void Create()
        {
            var blank = new SkillDocument(string.Empty, string.Empty, SkillTexts.CreateTemplate);
            SkillEditorResult? result = _dialogs.ShowEditor(new SkillEditorRequest(SkillEditorMode.Edit, SkillTexts.TitleCreate, blank)
            {
                AcceptText = SkillTexts.EditorSave,
                ShowEnableOption = true,
                EnableByDefault = true,
                Validate = NameCheck(null),
            });
            if (result != null)
            {
                Safe(() => _library.CreateUserSkill(result.Document, result.Enable));
            }
        }

        private void SaveConversation()
        {
            ISkillChatHost? chat = _chat;
            if (chat == null || !chat.SendSkillDraftRequest(SkillTexts.DraftShown, SkillTexts.DraftPrompt, ReviewDraft))
            {
                _dialogs.ShowMessage(SkillTexts.ErrorTitle, SkillTexts.DraftBusy);
            }
        }

        /// <summary>Claude trả lời xong lời nhờ viết nháp: lấy SKILL.md trong câu trả lời, cho người dùng xem và sửa. Nháp là dữ liệu.</summary>
        internal void ReviewDraft(string answer)
        {
            if (_disposed)
            {
                return;
            }

            string markdown = ExtractDraft(answer);
            if (markdown.Trim().Length == 0)
            {
                _dialogs.ShowMessage(SkillTexts.ErrorTitle, SkillTexts.DraftEmpty);
                return;
            }

            Safe(() =>
            {
                ImportPreview preview = SkillImporter.FromMarkdown(markdown, SkillTexts.DraftNameHint, new List<string>(), _library.IsUserNameTaken);
                SkillEditorResult? result = _dialogs.ShowEditor(new SkillEditorRequest(SkillEditorMode.Review, SkillTexts.TitleDraft, preview.Document)
                {
                    Intro = SkillTexts.IntroDraft,
                    Warnings = preview.Warnings,
                    AcceptText = SkillTexts.EditorSave,
                    ShowEnableOption = true,
                    EnableByDefault = true,
                    Validate = NameCheck(null),
                });
                if (result != null)
                {
                    _library.CreateUserSkill(result.Document, result.Enable);
                }
            });
        }

        /// <summary>Lấy SKILL.md trong câu trả lời: khối ```markdown (tới dấu ``` cuối cùng, để khối mã lồng bên trong không cắt ngang), hoặc từ "---" đầu tiên.</summary>
        internal static string ExtractDraft(string answer)
        {
            string text = SkillDocument.NormalizeNewlines(answer ?? string.Empty);
            string[] lines = text.Split('\n');
            int open = Array.FindIndex(lines, l => l.TrimStart().StartsWith("```markdown", StringComparison.OrdinalIgnoreCase) || l.Trim() == "```md");
            if (open >= 0)
            {
                int close = Array.FindLastIndex(lines, l => l.Trim() == "```");
                if (close > open)
                {
                    return string.Join("\n", lines.Skip(open + 1).Take(close - open - 1));
                }
            }

            int front = Array.FindIndex(lines, l => l.Trim() == "---");
            return front >= 0 ? string.Join("\n", lines.Skip(front)) : text;
        }

        private bool ReviewAdmin(SkillEntry entry, bool enableAfter)
        {
            SkillEditorResult? result = _dialogs.ShowEditor(new SkillEditorRequest(SkillEditorMode.View, SkillTexts.TitleAdminReview, entry.Document)
            {
                Intro = SkillTexts.LabelToolTip(SkillLabel.Admin) + " " + SkillTexts.EditorTextOnly,
                AcceptText = enableAfter ? SkillTexts.EditorReviewedAndEnable : SkillTexts.EditorReviewed,
                NameEditable = false,
            });
            if (result == null)
            {
                return false;
            }

            return Safe(() =>
            {
                _library.MarkReviewed(entry.Id);
                if (enableAfter)
                {
                    _library.SetEnabled(entry.Id, true);
                }
            });
        }

        private void ReviewFirstAdmin(bool enableAfter)
        {
            SkillEntry? first = SafeSkills().FirstOrDefault(s => s.NeedsReview);
            if (first != null)
            {
                ReviewAdmin(first, enableAfter);
            }
        }

        private void OnExternalSaved(object? sender, ExternalEditEventArgs e)
        {
            _dispatcher.Post(() =>
            {
                if (!_disposed && _sessions.ContainsKey(e.Session) && !_reviewing.Contains(e.Session))
                {
                    Safe(() => ReviewExternal(e.Session, e.Preview));
                }
            });
        }

        private void ReviewExternal(ExternalEditSession session, ImportPreview preview)
        {
            if (!_sessions.TryGetValue(session, out SkillId target))
            {
                return;
            }

            SkillEntry? entry = _library.Find(target);
            if (entry == null)
            {
                _dialogs.ShowMessage(SkillTexts.ErrorTitle, SkillErrors.SkillNotFound);
                return;
            }

            _reviewing.Add(session);
            try
            {
                SkillEditorResult? result = _dialogs.ShowEditor(new SkillEditorRequest(SkillEditorMode.Review, SkillTexts.TitleExternal, preview.Document)
                {
                    Intro = entry.IsUserOwned
                        ? SkillTexts.IntroExternal
                        : SkillTexts.IntroExternal + " " + string.Format(SkillTexts.IntroCopy, SkillTexts.LabelText(entry.Label)),
                    Warnings = preview.Warnings,
                    AcceptText = SkillTexts.EditorSave,
                    Validate = NameCheck(entry.IsUserOwned ? entry.Id : (SkillId?)null),
                });
                if (result != null)
                {
                    // Lần lưu sau từ cùng file Word cập nhật skill You vừa tạo / vừa lưu, không tạo thêm bản sao.
                    SkillEntry saved = _library.Save(entry.Id, result.Document);
                    if (_sessions.ContainsKey(session))
                    {
                        _sessions[session] = saved.Id;
                    }

                    Rebuild();
                }
            }
            finally
            {
                _reviewing.Remove(session);
            }
        }

        private void CloseSession(ExternalEditSession session)
        {
            session.Saved -= OnExternalSaved;
            _sessions.Remove(session);
            session.Dispose();
        }

        private Func<SkillDocument, IReadOnlyList<string>> NameCheck(SkillId? editing) => document =>
        {
            bool taken = SafeSkills().Any(s => s.Label == SkillLabel.You
                && string.Equals(s.Name, document.Name, StringComparison.OrdinalIgnoreCase)
                && (editing == null || s.Id != editing.Value));
            return taken ? new[] { SkillErrors.NameTaken(document.Name) } : Array.Empty<string>();
        };

        private IReadOnlyList<SkillOpenWithOption> BuildOpenWithOptions()
        {
            var options = new List<SkillOpenWithOption>
            {
                Option(SkillOpenWith.Markdown, SkillTexts.OpenWithMarkdown, _opener.CanOpen(".md", out string mdReason), mdReason),
                Option(SkillOpenWith.Word, SkillTexts.OpenWithWord, _opener.CanOpen(".docx", out string wordReason), wordReason),
            };

            string pdfReason = SkillTexts.PdfUnavailable;
            bool pdfOk = _pdf != null && SafeCheck(() => _pdf.IsAvailable(out pdfReason)) && _opener.CanOpen(".pdf", out pdfReason);
            options.Add(Option(SkillOpenWith.Pdf, SkillTexts.OpenWithPdf, pdfOk, pdfReason));
            return options;
        }

        private static SkillOpenWithOption Option(SkillOpenWith kind, string text, bool available, string reason) =>
            new SkillOpenWithOption(kind, text, available, available ? SkillTexts.OpenWithToolTip : SkillTexts.OptionUnavailable(text, reason));

        private static bool SafeCheck(Func<bool> check)
        {
            try
            {
                return check();
            }
            catch (Exception)
            {
                return false;
            }
        }

        private void OnLibraryChanged(object? sender, EventArgs e)
        {
            _dispatcher.Post(() =>
            {
                if (!_disposed)
                {
                    Rebuild();
                }
            });
        }

        private void Rebuild()
        {
            IReadOnlyList<SkillEntry> skills = SafeSkills();
            HashSet<SkillId> open = new HashSet<SkillId>(_sessions.Values);
            Items.Clear();
            _total = skills.Count;
            foreach (SkillEntry entry in skills.Where(s => _filter.Matches(s.Label)))
            {
                bool hasPrevious = entry.IsUserOwned && SafeCheck(() => _library.PreviousVersion(entry.Id) != null);
                Items.Add(new SkillItemViewModel(this, entry, hasPrevious, open.Contains(entry.Id)));
            }

            Summary = SkillTexts.Summary(skills.Count, skills.Count(s => s.Enabled));
            List<string> waiting = skills.Where(s => s.NeedsReview).Select(s => s.Name).ToList();
            AdminWaitingNames = waiting;
            List<string> keys = skills.Where(s => s.NeedsReview).Select(s => s.Name + "|" + s.Version).ToList();
            bool keysChanged = !keys.SequenceEqual(AdminWaitingKeys);
            AdminWaitingKeys = keys;
            AdminCardText = waiting.Count == 0 ? string.Empty : SkillTexts.AdminCardText(waiting);
            if (keysChanged)
            {
                OnPropertyChanged(nameof(AdminCardText)); // bản nội dung đổi mà câu chữ giữ nguyên: thẻ ở đầu khung chat vẫn phải tính lại
            }
            IReadOnlyList<string> problems;
            try
            {
                problems = _library.LoadProblems;
            }
            catch (Exception)
            {
                problems = Array.Empty<string>();
            }

            LoadProblemsText = problems.Count == 0 ? string.Empty : SkillTexts.LoadProblemsTitle + ":\n" + string.Join("\n", problems.Select(p => "• " + p));
            OnPropertyChanged(nameof(IsEmpty));
            OnPropertyChanged(nameof(IsFilteredEmpty));
        }

        private void SelectFilter(SkillLabelFilter filter)
        {
            if (!LabelFilters.Contains(filter))
            {
                return;
            }

            foreach (SkillLabelFilter option in LabelFilters)
            {
                option.SetSelected(ReferenceEquals(option, filter));
            }

            if (ReferenceEquals(filter, _filter))
            {
                return;
            }

            _filter = filter;
            OnPropertyChanged(nameof(SelectedLabelFilter));
            Rebuild();
        }

        private IReadOnlyList<SkillEntry> SafeSkills()
        {
            try
            {
                return _library.Skills;
            }
            catch (Exception)
            {
                return Array.Empty<SkillEntry>();
            }
        }

        private IReadOnlyList<SkillEntry> SafeEnabled()
        {
            try
            {
                return _library.EnabledSkills();
            }
            catch (Exception)
            {
                return Array.Empty<SkillEntry>();
            }
        }

        /// <summary>Chạy một việc; lỗi thì hiện hộp báo (chữ tiếng Việt của SkillException, hoặc tên lỗi). Trả true nếu xong.</summary>
        private bool Safe(Action action)
        {
            try
            {
                action();
                return true;
            }
            catch (SkillException ex)
            {
                _dialogs.ShowMessage(SkillTexts.ErrorTitle, ex.Message);
            }
            catch (Exception ex)
            {
                _dialogs.ShowMessage(SkillTexts.ErrorTitle, SkillTexts.UnexpectedError + ex.GetType().Name + ": " + ex.Message);
            }

            return false;
        }
    }
}
