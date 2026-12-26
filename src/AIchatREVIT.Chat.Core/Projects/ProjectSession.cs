using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;
using AIchatREVIT.Agent;
using AIchatREVIT.Chat.History;
using AIchatREVIT.Tools.Core;

namespace AIchatREVIT.Chat.Projects
{
    /// <summary>
    /// Trạng thái dự án của khung chat trong một phiên Revit: file Revit đang mở (do khung chat báo, không đụng Revit API ở đây), lượt
    /// chat đang chạy, và những gì trợ lý đã được đọc. An toàn đa luồng.
    /// <list type="bullet">
    /// <item>Đổi file, đổi dự án, cuộc trò chuyện mới: quên danh sách file, sự đồng ý, quy tắc đã đọc.</item>
    /// <item>Sự đồng ý đọc chỉ sống trong một lượt chat.</item>
    /// </list>
    /// </summary>
    public sealed class ProjectSession
    {
        private readonly object _sync = new object();
        private readonly Action<string>? _notice;
        private readonly HashSet<string> _noticed = new HashSet<string>(StringComparer.Ordinal);
        private readonly HashSet<string> _rulePartsRead = new HashSet<string>(StringComparer.Ordinal);
        private ProjectIdentity _file = ProjectIdentity.None;
        private string? _projectId;
        private long _epoch;
        private CancellationTokenSource _scope = new CancellationTokenSource();
        private ProjectTurn? _turn;
        private readonly Func<bool>? _allowed;

        /// <param name="allowed">Máy có được dùng tính năng không (quyền theo máy); null = luôn được. Gọi được từ mọi luồng.</param>
        public ProjectSession(ProjectStore store, ProjectDocumentReader reader, IProjectReadConsent consent, Action<string>? notice = null,
            bool requireRulesBeforeDrawing = true, Func<bool>? allowed = null)
        {
            _allowed = allowed;
            Store = store ?? throw new ArgumentNullException(nameof(store));
            Rules = new ProjectRuleStore(store);
            Reader = reader ?? throw new ArgumentNullException(nameof(reader));
            Consent = consent ?? throw new ArgumentNullException(nameof(consent));
            _notice = notice;
            RequireRulesBeforeDrawing = requireRulesBeforeDrawing && ProjectLimits.RequireRulesBeforeDrawing;
        }

        /// <summary>Lời dặn (tiếng Anh, trợ lý đọc) kèm mỗi lời gửi khi máy không được dùng tính năng dự án.</summary>
        public const string UnavailableNote =
            "[Added by the add-in, not typed by the user] Project folder features and shop-drawing commands are not available on this computer. "
            + "Do not tell the user to press the \"Dự án\" button and do not invent a way to turn them on.";

        /// <summary>
        /// Máy được dùng tính năng dự án (và vẽ shop). Trong một lượt chat giữ nguyên như lúc lượt bắt đầu (cả chiều bật lẫn tắt), ngoài lượt
        /// theo tình trạng mới nhất. Không được thì <see cref="ActiveProject"/> trả null: không đọc, không ghi, không báo gì.
        /// </summary>
        public bool Allowed
        {
            get
            {
                ProjectTurn? turn = CurrentTurn;
                return turn != null ? turn.Allowed : AllowedNow();
            }
        }

        /// <summary>Quyền có thể vừa đổi (phong bì mới, lượt bắt đầu / xong). Có thể đến từ luồng nền.</summary>
        public event EventHandler? AccessChanged;

        public void NotifyAccessChanged() => AccessChanged?.Invoke(this, EventArgs.Empty);

        private bool AllowedNow()
        {
            try
            {
                return _allowed == null || _allowed();
            }
            catch (Exception)
            {
                return false;
            }
        }

        public ProjectStore Store { get; }

        public ProjectRuleStore Rules { get; }

        public ProjectDocumentReader Reader { get; }

        internal IProjectReadConsent Consent { get; }

        public bool RequireRulesBeforeDrawing { get; }

        /// <summary>Nơi hiện thẻ tick ý (TM4 gắn). Chưa gắn thì lệnh đề xuất ý báo "chưa hiện được".</summary>
        public IProjectIdeaSink? IdeaSink { get; set; }

        /// <summary>Số của cuộc trò chuyện + file + dự án đang xét; đổi là mọi thứ đã nhớ hết giá trị.</summary>
        internal long Epoch
        {
            get
            {
                lock (_sync)
                {
                    return _epoch;
                }
            }
        }

        /// <summary>Khung chat báo file Revit đang hiện (null / <see cref="ProjectIdentity.None"/>: không có). Gọi được từ luồng giao diện: không chạm đĩa.</summary>
        public void SetActiveFile(ProjectIdentity? identity)
        {
            ProjectIdentity next = identity ?? ProjectIdentity.None;
            lock (_sync)
            {
                bool same = string.Equals(_file.RuntimeKey, next.RuntimeKey, StringComparison.Ordinal)
                    && string.Equals(_file.HistoryCode, next.HistoryCode, StringComparison.Ordinal);
                _file = next;
                if (same)
                {
                    return;
                }

                _projectId = null;
                Forget();
            }
        }

        public void ConversationChanged()
        {
            lock (_sync)
            {
                Forget();
                _noticed.Clear();
            }
        }

        private ProjectTurn? _lastTurn;

        /// <summary>Lượt chat bắt đầu. Huỷ <paramref name="stop"/> (khách bấm Dừng) thì mọi việc đọc của lượt dừng.</summary>
        /// <param name="continues">Lượt tự làm tiếp của cùng tin: giữ những gì đã đếm (file đã đọc, file Revit, số chữ).</param>
        internal ProjectTurn StartReadingTurn(CancellationToken stop, bool continues = false)
        {
            var turn = new ProjectTurn(CancellationTokenSource.CreateLinkedTokenSource(stop));
            bool allowedNow = AllowedNow(); // hỏi ngoài khoá
            ProjectTurn? previous;
            lock (_sync)
            {
                turn.Allowed = continues && _lastTurn != null ? _lastTurn.Allowed : allowedNow; // lượt tự làm tiếp giữ theo lượt đầu
                previous = _turn;
                _turn = turn;
                if (continues && _lastTurn != null)
                {
                    turn.Approved.UnionWith(_lastTurn.Approved);
                    turn.ApprovedRevit.UnionWith(_lastTurn.ApprovedRevit);
                    turn.OpenedRevit.UnionWith(_lastTurn.OpenedRevit);
                    turn.CharsSinceConsent = _lastTurn.CharsSinceConsent;
                }

                _lastTurn = turn;
            }

            previous?.Cancel();
            NotifyAccessChanged();
            return turn;
        }

        internal void FinishReadingTurn(ProjectTurn turn)
        {
            lock (_sync)
            {
                if (ReferenceEquals(_turn, turn))
                {
                    _turn = null;
                }
            }

            turn.Cancel();
            NotifyAccessChanged();
        }

        internal ProjectTurn? CurrentTurn
        {
            get
            {
                lock (_sync)
                {
                    return _turn;
                }
            }
        }

        /// <summary>Huỷ khi đổi file, dự án hay cuộc trò chuyện.</summary>
        internal CancellationToken ScopeToken
        {
            get
            {
                lock (_sync)
                {
                    return _scope.Token;
                }
            }
        }

        /// <summary>Dấu của file đang hiện (chỉ đọc bộ nhớ, gọi được trên luồng chính): khác nhau thì là file khác.</summary>
        public string FileStamp
        {
            get
            {
                lock (_sync)
                {
                    return _file.RuntimeKey + "|" + _file.HistoryCode;
                }
            }
        }

        /// <summary>File đang mở thuộc một dự án (điều kiện bật của gói lệnh). Đọc đĩa: chỉ gọi trên luồng nền.</summary>
        public bool FileBelongsToProject => ActiveProject() != null;

        /// <summary>
        /// Dự án của file đang mở; null nếu file chưa gắn hay dữ liệu dự án không mở được (báo một dòng). Đọc đĩa: chỉ gọi trên luồng nền.
        /// </summary>
        internal ProjectInfo? ActiveProject()
        {
            if (!Allowed)
            {
                return null;
            }

            ProjectIdentity file;
            long epoch;
            lock (_sync)
            {
                file = _file;
                epoch = _epoch;
            }

            ProjectInfo? project;
            try
            {
                project = Store.FindByFile(file);
            }
            catch (Exception)
            {
                Notice(ChatTexts.ProjectRulesUnavailable);
                return null;
            }

            lock (_sync)
            {
                if (epoch != _epoch)
                {
                    return null; // file vừa đổi trong lúc đọc: lần sau xét lại
                }

                if (project != null && _projectId != null && project.Id != _projectId)
                {
                    Forget();
                }

                _projectId = project?.Id ?? _projectId;
            }

            return project;
        }

        /// <summary>Quy tắc đang áp dụng cho file đang mở; quy tắc hỏng bị bỏ ra và báo tên một dòng.</summary>
        internal IReadOnlyList<(string Name, string Text)> ActiveRules()
        {
            ProjectIdentity file;
            lock (_sync)
            {
                file = _file;
            }

            try
            {
                EffectiveRuleSet rules = Rules.EffectiveRules(file);
                if (rules.Damaged.Count > 0)
                {
                    Notice(ChatTexts.ProjectDamagedRules(string.Join(", ", rules.Damaged.Select(n => "«" + ProjectIdeas.OneLine(n) + "»"))));
                }

                return rules;
            }
            catch (Exception)
            {
                Notice(ChatTexts.ProjectRulesUnavailable);
                return new (string, string)[0];
            }
        }

        /// <summary>Mỗi phần nội dung quy tắc trợ lý đã được trả. Khoá gồm nội dung, nên quy tắc đổi là phải đọc lại.</summary>
        internal void MarkRulePart(string name, string text, int part)
        {
            lock (_sync)
            {
                _rulePartsRead.Add(RuleKey(name, text, part));
            }
        }

        internal bool HasReadAll((string Name, string Text) rule)
        {
            int parts = DocumentContent.Split(rule.Text, ProjectLimits.PartChars).Count;
            lock (_sync)
            {
                return Enumerable.Range(0, parts).All(p => _rulePartsRead.Contains(RuleKey(rule.Name, rule.Text, p)));
            }
        }

        /// <summary>True: lệnh vẽ phải chờ, trợ lý chưa đọc bản mới nhất của quy tắc đang bật. Không bao giờ ném lỗi.</summary>
        internal bool MustReadRulesFirst()
        {
            if (!RequireRulesBeforeDrawing)
            {
                return false;
            }

            ProjectInfo? project = ActiveProject();
            return project != null && project.ApplyRules && ActiveRules().Any(r => !HasReadAll(r));
        }

        /// <summary>Dòng mục lục quy tắc kèm vào lời gửi (tiếng Anh, cho trợ lý đọc); null khi không có gì để áp dụng.</summary>
        public string? Outline()
        {
            ProjectInfo? project = ActiveProject();
            if (project == null || !project.ApplyRules)
            {
                return null;
            }

            IReadOnlyList<(string Name, string Text)> rules = ActiveRules();
            if (rules.Count == 0)
            {
                return null;
            }

            var line = new StringBuilder("[Added by the add-in, not typed by the user] This Revit file belongs to project \"")
                .Append(ProjectIdeas.OneLine(project.Name))
                .Append("\". Project rules that apply: ");
            line.Append(string.Join("; ", rules.Select(r => "\"" + ProjectIdeas.OneLine(r.Name) + "\" (" + r.Text.Length + " characters)")));
            line.Append(". Read them all with read_project_rules before drawing.");

            // Cùng bộ chặn @đường-dẫn với cả lời gửi.
            return FileMentionGuard.Neutralize(line.ToString());
        }

        private void Notice(string text)
        {
            lock (_sync)
            {
                if (!_noticed.Add(text))
                {
                    return;
                }
            }

            _notice?.Invoke(text);
        }

        private static string RuleKey(string name, string text, int part) =>
            part.ToString(System.Globalization.CultureInfo.InvariantCulture) + "|" + ProjectRuleStore.Hash(name + "\n" + text);

        // Gọi trong _sync.
        private void Forget()
        {
            _epoch++;
            _rulePartsRead.Clear();
            CancellationTokenSource old = _scope;
            _scope = new CancellationTokenSource();
            try
            {
                old.Cancel();
            }
            catch (AggregateException)
            {
                // Lỗi trong hàm đăng ký huỷ: bỏ qua.
            }
        }
    }

    /// <summary>Một lượt chat: sự đồng ý đọc và số chữ đã đọc chỉ tính trong lượt này.</summary>
    internal sealed class ProjectTurn
    {
        private readonly CancellationTokenSource _cancel;

        public ProjectTurn(CancellationTokenSource cancel)
        {
            _cancel = cancel;
            Token = cancel.Token;
        }

        public CancellationToken Token { get; }

        /// <summary>Quyền dùng tính năng, chốt lúc lượt bắt đầu.</summary>
        public bool Allowed { get; set; }

        /// <summary>"mã danh sách/số" khách đã đồng ý trong lượt này.</summary>
        public HashSet<string> Approved { get; } = new HashSet<string>(StringComparer.Ordinal);

        /// <summary>Số file Revit đã được đồng ý trong tin này (trần riêng, mở file Revit lâu).</summary>
        public HashSet<string> ApprovedRevit { get; } = new HashSet<string>(StringComparer.Ordinal);

        /// <summary>File Revit đã mở ngầm trong tin này: mở lại (Revit lại đứng) thì hỏi lại.</summary>
        public HashSet<string> OpenedRevit { get; } = new HashSet<string>(StringComparer.Ordinal);

        /// <summary>Số chữ đã trả từ lần khách đồng ý gần nhất.</summary>
        public int CharsSinceConsent { get; set; }

        public bool Declined { get; set; }

        /// <summary>Thẻ hỏi đọc đã một lần không hiện được trong tin này (đã cho trợ lý thử lại một lần).</summary>
        public bool CardMissed { get; set; }

        public void Cancel()
        {
            try
            {
                _cancel.Cancel();
            }
            catch (AggregateException)
            {
                // Lỗi trong hàm đăng ký huỷ: bỏ qua.
            }
        }
    }

    /// <summary>
    /// Bọc bên trả lời: báo lượt bắt đầu / kết thúc cho <see cref="ProjectSession"/> và thêm dòng mục lục quy tắc vào đầu lời gửi. Chữ
    /// trong tài liệu dự án không bao giờ đi qua đây.
    /// </summary>
    public sealed class ProjectChatBackend : IChatBackend
    {
        private readonly IChatBackend _inner;
        private readonly ProjectSession _session;

        public ProjectChatBackend(IChatBackend inner, ProjectSession session)
        {
            _inner = inner ?? throw new ArgumentNullException(nameof(inner));
            _session = session ?? throw new ArgumentNullException(nameof(session));
        }

        public string ModeDescription => _inner.ModeDescription;

        public async System.Threading.Tasks.Task RunTurnAsync(ChatTurnRequest request, IChatTurnSink sink, CancellationToken cancellationToken)
        {
            if (request == null)
            {
                throw new ArgumentNullException(nameof(request));
            }

            ProjectTurn turn = _session.StartReadingTurn(cancellationToken, request.ContinuesTurn);
            try
            {
                string? outline = null;
                try
                {
                    outline = turn.Allowed ? _session.Outline() : ProjectSession.UnavailableNote;
                }
                catch (Exception)
                {
                    // Dự án không được làm hỏng tin nhắn.
                }

                if (outline != null)
                {
                    request = request.WithText(outline + "\n\n" + request.Text);
                }

                await _inner.RunTurnAsync(request, sink, cancellationToken).ConfigureAwait(false);
            }
            finally
            {
                _session.FinishReadingTurn(turn);
            }
        }

        public void ResetConversation()
        {
            _session.ConversationChanged();
            _inner.ResetConversation();
        }
    }
}
