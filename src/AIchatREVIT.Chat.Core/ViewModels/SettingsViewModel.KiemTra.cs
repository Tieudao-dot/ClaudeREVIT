using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using AIchatREVIT.Agent;
using AIchatREVIT.Chat.Diagnostics;
using AIchatREVIT.Chat.Mvvm;

namespace AIchatREVIT.Chat.ViewModels
{
    /// <summary>Phần add-in nối cho "Kiểm tra hệ thống" và "Xuất gói báo lỗi" (đợt cải thiện UX, nhóm B).</summary>
    public interface ISupportBundleHost
    {
        ISystemCheckSource CheckSource { get; }

        /// <summary>
        /// Thông tin phiên bản và máy (số phiên bản add-in, đời Revit build / đang chạy, .NET, hệ điều hành, thư mục add-in, quản lý thiết bị, cảnh
        /// báo lệch đời): nội dung của cửa sổ "Giới thiệu" cũ, nay nằm trong bảng Kiểm tra hệ thống. Chỉ ĐỌC; không ném lỗi.
        /// </summary>
        string DescribeInstallation();

        /// <summary>Nơi đọc nhật ký lệnh; null nếu không có.</summary>
        ISupportBundleLogSource? Logs { get; }

        /// <summary>Số phiên bản và cấu hình máy ghi vào gói (hỏi Claude Code có thể mất vài giây: gọi trên luồng nền).</summary>
        Task<SupportBundleInfo> GetInfoAsync(CancellationToken cancellationToken);

        SupportBundlePrivacy Privacy { get; }

        /// <summary>Thư mục Desktop của người dùng (nơi lưu mặc định); null nếu không xác định được.</summary>
        string? DesktopFolder { get; }

        /// <summary>
        /// Hộp chọn nơi lưu (luồng giao diện). Trả đường dẫn khách chọn, hoặc null nếu khách bấm Huỷ. Không có hộp chọn thì trả
        /// <c>Path.Combine(DesktopFolder, suggestedFileName)</c>.
        /// </summary>
        string? ChooseSavePath(string suggestedFileName);
    }

    public sealed partial class SettingsViewModel
    {
        private ISupportBundleHost? _supportHost;
        private SystemCheckReport? _lastReport;
        private bool _isChecking;
        private bool _isExporting;
        private string _checkSummary = ChatTexts.CheckNotRunYet;
        private string? _bundleFeedback;
        private bool _bundleFeedbackIsError;
        private RelayCommand _runCheckCommand = null!;
        private RelayCommand _exportBundleCommand = null!;

        private string _aboutText = string.Empty;
        private string? _aboutFeedback;
        private RelayCommand _copyAboutCommand = null!;

        /// <summary>Thông tin phiên bản và máy (bôi đen được), thay cửa sổ Giới thiệu cũ.</summary>
        public string AboutText
        {
            get => _aboutText;
            private set => SetProperty(ref _aboutText, value);
        }

        public RelayCommand CopyAboutCommand => _copyAboutCommand;

        /// <summary>"Đã chép thông tin." sau khi bấm Chép; null nếu chưa chép.</summary>
        public string? AboutFeedback
        {
            get => _aboutFeedback;
            private set
            {
                if (SetProperty(ref _aboutFeedback, value))
                {
                    OnPropertyChanged(nameof(HasAboutFeedback));
                }
            }
        }

        public bool HasAboutFeedback => !string.IsNullOrEmpty(_aboutFeedback);

        private Func<IReadOnlyList<string>> _introSource = () => AddinInfo.IntroLines(null);
        private IReadOnlyList<string> _introLines = AddinInfo.IntroLines(null);

        /// <summary>Các dòng mục "Giới thiệu" (câu giới thiệu, liên hệ, phiên bản đang cài); chỉ để hiện, không vào lời gửi Claude.</summary>
        public IReadOnlyList<string> IntroLines
        {
            get => _introLines;
            private set => SetProperty(ref _introLines, value);
        }

        public string IntroHeader => ChatTexts.IntroHeader;

        /// <summary>Add-in nối nguồn chữ giới thiệu (liên hệ từ Sheet, phiên bản đang cài).</summary>
        internal void AttachIntro(Func<IReadOnlyList<string>> source)
        {
            _introSource = source ?? throw new ArgumentNullException(nameof(source));
            RefreshAbout();
        }

        /// <summary>Đọc lại thông tin phiên bản từ add-in (mở bảng, bấm Kiểm tra).</summary>
        public void RefreshAbout()
        {
            try
            {
                IntroLines = _introSource();
            }
            catch (Exception)
            {
                IntroLines = AddinInfo.IntroLines(null);
            }

            ISupportBundleHost? host = _supportHost;
            if (host == null)
            {
                return;
            }

            string about;
            try
            {
                about = host.DescribeInstallation() ?? string.Empty;
            }
            catch (Exception)
            {
                about = ChatTexts.AboutUnavailable;
            }

            string? context = ContextLine();
            AboutText = context == null ? about : (about.Length == 0 ? context : about + "\n" + context);
        }

        private Func<ContextUsage?>? _contextSource;

        /// <summary>Add-in nối nguồn số đo độ dài cuộc trò chuyện (chưa nối thì không có dòng này).</summary>
        internal void AttachContextUsage(Func<ContextUsage?> source)
        {
            _contextSource = source ?? throw new ArgumentNullException(nameof(source));
            RefreshAbout();
        }

        private string? ContextLine()
        {
            if (_contextSource == null)
            {
                return null;
            }

            ContextUsage? usage = _contextSource();
            return usage == null ? ChatTexts.ContextNotMeasured : ChatTexts.ContextMeasured(usage.Tokens, usage.Window, usage.MeasuredAt);
        }

        private void CopyAbout()
        {
            RefreshAbout(); // số đo độ dài cuộc trò chuyện có thể đã đổi từ lúc mở bảng
            Action<string>? writer = _owner.ClipboardWriter;
            if (writer == null || _aboutText.Length == 0)
            {
                return;
            }

            try
            {
                writer(_aboutText);
                AboutFeedback = ChatTexts.AboutCopied;
            }
            catch (Exception)
            {
                AboutFeedback = null; // Bộ nhớ tạm đang bị chương trình khác giữ: bấm lại được.
            }
        }

        public ObservableCollection<SystemCheckItem> CheckItems { get; } = new ObservableCollection<SystemCheckItem>();

        /// <summary>Phần "Kiểm tra hệ thống" hiện được khi add-in đã nối nguồn kiểm tra.</summary>
        public bool HasDiagnostics => _supportHost != null;

        public RelayCommand RunCheckCommand => _runCheckCommand;

        public RelayCommand ExportBundleCommand => _exportBundleCommand;

        public bool IsChecking
        {
            get => _isChecking;
            private set
            {
                if (SetProperty(ref _isChecking, value))
                {
                    RefreshDiagnosticsCommands();
                }
            }
        }

        public bool IsExporting
        {
            get => _isExporting;
            private set
            {
                if (SetProperty(ref _isExporting, value))
                {
                    RefreshDiagnosticsCommands();
                }
            }
        }

        /// <summary>Dòng tóm tắt: "Chưa kiểm tra…", "Đang kiểm tra…", "Mọi mục đều Đạt." hoặc "2 mục Lỗi…".</summary>
        public string CheckSummary
        {
            get => _checkSummary;
            private set => SetProperty(ref _checkSummary, value);
        }

        public bool HasCheckItems => CheckItems.Count > 0;

        /// <summary>Báo kết quả xuất gói ("Đã lưu gói báo lỗi: … ") hoặc lỗi.</summary>
        public string? BundleFeedback
        {
            get => _bundleFeedback;
            private set
            {
                if (SetProperty(ref _bundleFeedback, value))
                {
                    OnPropertyChanged(nameof(HasBundleFeedback));
                }
            }
        }

        public bool HasBundleFeedback => !string.IsNullOrEmpty(_bundleFeedback);

        public bool BundleFeedbackIsError
        {
            get => _bundleFeedbackIsError;
            private set => SetProperty(ref _bundleFeedbackIsError, value);
        }

        public string BundleIntroText => ChatTexts.BundleIntro;

        public SystemCheckReport? LastReport => _lastReport;

        /// <summary>Việc kiểm / xuất gói đang chạy (để test chờ).</summary>
        internal Task DiagnosticsTask { get; private set; } = Task.CompletedTask;

        private void InitDiagnostics()
        {
            _runCheckCommand = new RelayCommand(RunCheck, () => _supportHost != null && !_isChecking && !_isExporting);
            _exportBundleCommand = new RelayCommand(ExportBundle, () => _supportHost != null && !_isChecking && !_isExporting);
            _copyAboutCommand = new RelayCommand(CopyAbout, () => _aboutText.Length > 0);
        }

        internal void AttachDiagnostics(ISupportBundleHost host)
        {
            _supportHost = host ?? throw new ArgumentNullException(nameof(host));
            RefreshAbout();
            OnPropertyChanged(nameof(HasDiagnostics));
            RefreshDiagnosticsCommands();
        }

        private void RefreshDiagnosticsCommands()
        {
            _runCheckCommand.RaiseCanExecuteChanged();
            _exportBundleCommand.RaiseCanExecuteChanged();
            _copyAboutCommand.RaiseCanExecuteChanged();
        }

        private void RunCheck()
        {
            ISupportBundleHost? host = _supportHost;
            if (host == null || _isChecking || _isExporting)
            {
                return;
            }

            BundleFeedback = null;
            RefreshAbout();
            IsChecking = true;
            CheckSummary = ChatTexts.CheckRunning;
            DiagnosticsTask = Task.Run(async () =>
            {
                SystemCheckReport? report = null;
                try
                {
                    report = await SystemCheckRunner.RunAsync(host.CheckSource, _owner.AccountCancellationToken).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    // Khung chat đóng giữa chừng.
                }

                _owner.PostToUi(() => ShowReport(report));
            });
        }

        private void ShowReport(SystemCheckReport? report)
        {
            IsChecking = false;
            if (report == null)
            {
                CheckSummary = ChatTexts.CheckNotRunYet;
                return;
            }

            _lastReport = report;
            CheckItems.Clear();
            foreach (SystemCheckItem item in report.Items)
            {
                CheckItems.Add(item);
            }

            OnPropertyChanged(nameof(HasCheckItems));
            OnPropertyChanged(nameof(LastReport));
            CheckSummary = report.AllPassed ? ChatTexts.CheckAllGood : ChatTexts.CheckSomeFailed(report.FailedCount);
        }

        /// <summary>
        /// Xuất gói báo lỗi: chưa kiểm lần nào thì kiểm trước, rồi mở hộp chọn nơi lưu (mặc định Desktop), ghi file nén. Không gửi
        /// gói đi đâu: chỉ báo nơi đã lưu để khách tự gửi cho người hỗ trợ.
        /// </summary>
        private void ExportBundle()
        {
            ISupportBundleHost? host = _supportHost;
            if (host == null || _isChecking || _isExporting)
            {
                return;
            }

            BundleFeedback = null;
            IsExporting = true;
            CheckSummary = ChatTexts.BundleWorking;
            DiagnosticsTask = Task.Run(async () =>
            {
                SystemCheckReport? report = _lastReport;
                try
                {
                    if (report == null)
                    {
                        report = await SystemCheckRunner.RunAsync(host.CheckSource, _owner.AccountCancellationToken).ConfigureAwait(false);
                    }
                }
                catch (OperationCanceledException)
                {
                    _owner.PostToUi(() => FinishExport(null, null, null));
                    return;
                }

                // Hộp chọn nơi lưu phải hiện trên luồng giao diện.
                var chosen = new TaskCompletionSource<string?>(TaskCreationOptions.RunContinuationsAsynchronously);
                SystemCheckReport finalReport = report;
                _owner.PostToUi(() =>
                {
                    try
                    {
                        ShowReport(finalReport);
                        IsExporting = true;
                        CheckSummary = ChatTexts.BundleWorking;
                        chosen.TrySetResult(host.ChooseSavePath(SupportBundleBuilder.SuggestedFileName(DateTime.Now)));
                    }
                    catch (Exception ex)
                    {
                        chosen.TrySetException(ex);
                    }
                });

                string? path;
                try
                {
                    path = await chosen.Task.ConfigureAwait(false);
                }
                catch (Exception ex)
                {
                    _owner.PostToUi(() => FinishExport(null, null, ex));
                    return;
                }

                if (string.IsNullOrEmpty(path))
                {
                    _owner.PostToUi(() => FinishExport(null, null, null));
                    return;
                }

                try
                {
                    SupportBundleInfo info = await host.GetInfoAsync(_owner.AccountCancellationToken).ConfigureAwait(false);
                    SupportBundleBuilder.WriteFile(path!, finalReport, host.Logs, info, host.Privacy);
                    _owner.PostToUi(() => FinishExport(path, host.DesktopFolder, null));
                }
                catch (Exception ex)
                {
                    _owner.PostToUi(() => FinishExport(null, null, ex));
                }
            });
        }

        private void FinishExport(string? path, string? desktopFolder, Exception? error)
        {
            IsExporting = false;
            CheckSummary = _lastReport == null
                ? ChatTexts.CheckNotRunYet
                : (_lastReport.AllPassed ? ChatTexts.CheckAllGood : ChatTexts.CheckSomeFailed(_lastReport.FailedCount));
            if (error != null)
            {
                BundleFeedbackIsError = true;
                BundleFeedback = ChatTexts.BundleFailed(error.GetType().Name);
                return;
            }

            if (path == null)
            {
                return; // Khách bấm Huỷ ở hộp chọn nơi lưu.
            }

            string? folder = Path.GetDirectoryName(path);
            bool onDesktop = desktopFolder != null && folder != null
                && string.Equals(folder.TrimEnd('\\', '/'), desktopFolder.TrimEnd('\\', '/'), StringComparison.OrdinalIgnoreCase);
            BundleFeedbackIsError = false;
            BundleFeedback = ChatTexts.BundleSaved(Path.GetFileName(path), onDesktop ? ChatTexts.BundleFolderDesktop : ChatTexts.BundleFolderOther);
        }
    }
}
