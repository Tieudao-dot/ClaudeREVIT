using System;
using System.Collections.Generic;
using System.Linq;
using AIchatREVIT.Tools.Core;
using Autodesk.Revit.DB;

namespace AIchatREVIT.Tools
{
    /// <summary>
    /// CHỖ DUY NHẤT mở Transaction của add-in (test kiểm tĩnh). Mỗi lệnh ghi là đúng một Transaction tên
    /// "AIchatREVIT: &lt;tên lệnh&gt;" (một bước Ctrl+Z). Lỗi giữa chừng thì rollback toàn bộ. Cảnh báo của Revit được gom bằng
    /// <see cref="IFailuresPreprocessor"/> (không hiện hộp thoại chặn luồng) và trả về cho Claude.
    /// <para>
    /// Đợt nâng cấp N0: lệnh ghi chọn cách mở bước hoàn tác qua <see cref="WriteIntent.Scope"/>. <see cref="WriteScope.Normal"/>
    /// là một Transaction như trên; <see cref="WriteScope.StairsEdit"/> đi vào <see cref="RunStairsScope{T}"/> (đợt N2 điền:
    /// cầu thang cần <c>StairsEditScope</c>, mở khi không có Transaction nào đang mở, Transaction bên trong vẫn mở bằng
    /// <see cref="RunTransaction{T}"/>). File này không chia <c>partial</c>: chỉ đợt N2 sửa, và test tĩnh đòi mọi chỗ mở bước
    /// hoàn tác nằm ở đây.
    /// </para>
    /// <para>
    /// Đợt nâng cấp 2 (M0): hai cách mở của lệnh xuất, không tạo bước Ctrl+Z nào. <see cref="WriteScope.Export"/> đi vào
    /// <see cref="RunExport{T}"/> (chạy NGOÀI Transaction); <see cref="WriteScope.ExportTemporaryTransaction"/> đi vào
    /// <see cref="RunTransaction{T}"/> với <c>temporary: true</c> (mở đúng Transaction của lệnh thường, chạy việc, rồi LUÔN huỷ).
    /// </para>
    /// </summary>
    internal static class RevitTransactions
    {
        /// <summary>Số cảnh báo tối đa gửi Claude mỗi lệnh (số kỹ thuật).</summary>
        private const int MaxWarnings = 20;

        public static WriteOutcome<T> Run<T>(Document document, string toolName, WriteScope scope, Func<T> work)
        {
            switch (scope)
            {
                case WriteScope.Normal:
                    return RunTransaction(document, toolName, work);
                case WriteScope.StairsEdit:
                    return RunStairsScope(document, toolName, work);
                case WriteScope.Export:
                    return RunExport(document, toolName, work);
                case WriteScope.ExportTemporaryTransaction:
                    return RunTransaction(document, toolName, work, temporary: true);
                default:
                    throw new ToolException(ToolErrors.Unexpected(toolName, new ArgumentOutOfRangeException(nameof(scope))));
            }
        }

        /// <summary>
        /// Mở Transaction tên <paramref name="transactionName"/>: lệnh thường dùng <see cref="ToolNames.TransactionName"/> (bước Ctrl+Z
        /// khách thấy); Transaction bên trong chế độ sửa cầu thang dùng <see cref="ToolNames.InnerTransactionName"/> (bước gộp N10:
        /// không mang tiền tố "AIchatREVIT: " nên câu nhắc Ctrl+Z của khung chat chỉ đếm bước của scope, một bước cho một lệnh).
        /// </summary>
        /// <param name="temporary">
        /// Đợt nâng cấp 2 (M0), lệnh xuất cần Transaction đang mở (IFC: <c>Document.Export(…, IFCExportOptions)</c> "requires that
        /// document is modifiable, therefore there must be a transaction already open"): chạy việc xong thì LUÔN rollback, kể cả
        /// khi thành công. Mô hình không đổi, không có bước Ctrl+Z; cảnh báo Revit gom được (nếu có) vẫn trả về.
        /// </param>
        private static WriteOutcome<T> RunTransaction<T>(Document document, string toolName, string transactionName, Func<T> work, bool temporary = false)
        {
            var failures = new FailureCollector();
            using (var transaction = new Transaction(document, transactionName))
            {
                FailureHandlingOptions options = transaction.GetFailureHandlingOptions();
                options.SetFailuresPreprocessor(failures);
                options.SetClearAfterRollback(true);
                transaction.SetFailureHandlingOptions(options);

                // Revit đang ở chế độ sửa (sketch, sửa nhóm, sửa tại chỗ…) hoặc đang xử lý lỗi thì Start() NÉM lỗi chứ không trả
                // Failed (lỗi 15 của bước test giai đoạn 3): báo rõ cho Claude, mô hình không đổi.
                TransactionStatus started;
                try
                {
                    started = transaction.Start();
                }
                catch (Exception ex) when (!(ex is ToolException))
                {
                    throw new ToolException(ToolErrors.EditModeActive, ex);
                }

                if (started != TransactionStatus.Started)
                {
                    throw new ToolException(ToolErrors.NotModifiable);
                }

                T value;
                TransactionStatus status;
                try
                {
                    value = work();
                    if (temporary)
                    {
                        RollBack(transaction);
                        if (!transaction.HasEnded())
                        {
                            throw new ToolException("Internal error: the temporary transaction of " + toolName + " could not be cancelled. Undo the last step in Revit (Ctrl+Z) if the model changed.");
                        }

                        return new WriteOutcome<T>(value, failures.Warnings.Distinct(StringComparer.Ordinal).Take(MaxWarnings).ToList());
                    }

                    status = transaction.Commit();
                }
                catch (ToolException)
                {
                    RollBack(transaction);
                    throw;
                }
                catch (Exception ex)
                {
                    RollBack(transaction);
                    throw new ToolException(ToolErrors.Unexpected(toolName, ex), ex);
                }

                if (status != TransactionStatus.Committed)
                {
                    RollBack(transaction);
                    string reasons = failures.Errors.Count > 0 ? " Revit said: " + string.Join(" | ", failures.Errors.Take(MaxWarnings)) + "." : string.Empty;
                    throw new ToolException("Revit rejected the change (" + status + ")." + reasons + " The whole command was rolled back; nothing was changed.");
                }

                return new WriteOutcome<T>(value, failures.Warnings.Distinct(StringComparer.Ordinal).Take(MaxWarnings).ToList());
            }
        }

        /// <summary>Lệnh thường: một Transaction mang tên bước Ctrl+Z của lệnh (<see cref="ToolNames.TransactionName"/>).</summary>
        private static WriteOutcome<T> RunTransaction<T>(Document document, string toolName, Func<T> work)
            => RunTransaction(document, toolName, ToolNames.TransactionName(toolName), work);

        /// <summary>
        /// Bước gộp GA (đợt nâng cấp 2): Transaction tạm của lệnh xuất (M0) mang cùng tên với lệnh thường; tên Transaction vẫn chỉ
        /// lấy từ <see cref="ToolNames"/> (N10).
        /// </summary>
        private static WriteOutcome<T> RunTransaction<T>(Document document, string toolName, Func<T> work, bool temporary)
            => RunTransaction(document, toolName, ToolNames.TransactionName(toolName), work, temporary);

        /// <summary>
        /// Đợt nâng cấp 2 (M0), lệnh xuất không cần Transaction (PDF, DWG, Excel): chạy <paramref name="work"/> NGOÀI Transaction.
        /// Không mở gì nên không có bước Ctrl+Z; mô hình không đổi vì Revit không cho sửa mô hình ngoài Transaction
        /// (<c>ModificationOutsideTransactionException</c>). Đang có Transaction mở (tài liệu đang "modifiable") thì từ chối trước
        /// khi chạy. Lỗi thì <see cref="ToolException"/>; file đã ghi dở (nếu có) nằm trong thư mục xuất riêng của lần này.
        /// </summary>
        private static WriteOutcome<T> RunExport<T>(Document document, string toolName, Func<T> work)
        {
            if (document.IsModifiable)
            {
                throw new ToolException(ToolErrors.NotModifiable);
            }

            try
            {
                return new WriteOutcome<T>(work(), new string[0]);
            }
            catch (ToolException)
            {
                throw;
            }
            catch (Exception ex)
            {
                throw new ToolException(ToolErrors.Unexpected(toolName, ex), ex);
            }
        }

        /// <summary>
        /// Đợt N2 (cầu thang): bước hoàn tác là một <c>StairsEditScope</c> tên <see cref="ToolNames.TransactionName"/>(toolName)
        /// thay cho Transaction thường. Tài liệu Revit API: scope chỉ bắt đầu được khi KHÔNG có Transaction nào đang mở; mọi
        /// Transaction commit bên trong được gộp thành MỘT bước hoàn tác mang tên của scope. Cách chạy:
        /// <list type="number">
        /// <item>Tạo scope (chưa bắt đầu) và ghi nó vào phiên cầu thang của luồng này (<see cref="_stairs"/>).</item>
        /// <item>Chạy <paramref name="work"/> (cổng an toàn đã hỏi xong, không có Transaction nào mở): thao tác ghi cầu thang
        /// (<c>RevitWriter.CreateStraightStairs</c>) gọi <see cref="StartNewStairs"/> (bắt đầu scope, Revit tạo cầu thang rỗng giữa
        /// hai tầng) rồi <see cref="EditStairs{T}"/> (Transaction bên trong, mở bằng đúng <see cref="RunTransaction{T}"/> của lệnh
        /// thường: cùng tên, cùng bộ gom cảnh báo, lỗi thì rollback).</item>
        /// <item>Commit scope với <see cref="FailureCollector"/> (cảnh báo gom lại, lỗi thì Revit rollback). Lỗi ở bất kỳ bước nào
        /// thì huỷ scope (<c>Cancel</c>): mọi thay đổi bên trong bị bỏ, mô hình không đổi.</item>
        /// </list>
        /// Không mở TransactionGroup: mỗi lệnh đúng một cầu thang, một scope, một bước Ctrl+Z.
        /// </summary>
        private static WriteOutcome<T> RunStairsScope<T>(Document document, string toolName, Func<T> work)
        {
            if (_stairs != null)
            {
                throw new ToolException(ToolErrors.NotModifiable);
            }

            var failures = new FailureCollector();
            using (var scope = new StairsEditScope(document, ToolNames.TransactionName(toolName)))
            {
                if (!scope.IsPermitted)
                {
                    // Tài liệu chỉ đọc, đang có Transaction mở, hay đang ở một chế độ sửa khác (sketch, nhóm…).
                    throw new ToolException(ToolErrors.EditModeActive);
                }

                var session = new StairsSession(document, toolName, scope);
                _stairs = session;
                T value;
                try
                {
                    value = work();
                    if (!scope.IsActive)
                    {
                        // Lệnh khai StairsEdit nhưng không tạo cầu thang nào: không có gì để commit (ghi ngoài scope thì Revit đã
                        // ném lỗi vì không có Transaction).
                        throw new ToolException("Internal error: " + toolName + " did not start a staircase. Nothing was changed.");
                    }

                    // EditScope.Commit không trả trạng thái: lỗi Revit báo khi commit thì FailureCollector đã chọn rollback, nên xét
                    // lỗi đã gom và cầu thang còn trong mô hình không.
                    scope.Commit(failures);
                    Element? created = session.StairsId == null ? null : document.GetElement(session.StairsId);
                    if (failures.Errors.Count > 0 || created == null || !created.IsValidObject)
                    {
                        string reasons = failures.Errors.Count > 0 ? " Revit said: " + string.Join(" | ", failures.Errors.Take(MaxWarnings)) + "." : string.Empty;
                        throw new ToolException("Revit rejected the stairs." + reasons + " The whole command was rolled back; nothing was changed.");
                    }

                    // Đợt LV1 (L1): việc sau cầu thang (nối nhiều tầng, lan can, khoét sàn) cần Transaction thường, chạy sau khi scope đã commit;
                    // nằm trong TransactionGroup (nếu mở được) để cả lệnh vẫn là MỘT bước hoàn tác.
                    RunStairsFollowUp(document, toolName, session);
                    FinishStairsGroup(session);
                }
                catch (ToolException)
                {
                    CancelScope(scope);
                    RollBackStairsGroup(session);
                    throw;
                }
                catch (Exception ex)
                {
                    CancelScope(scope);
                    RollBackStairsGroup(session);
                    throw new ToolException(ToolErrors.Unexpected(toolName, ex), ex);
                }
                finally
                {
                    _stairs = null;
                }

                IEnumerable<string> warnings = session.Warnings.Concat(failures.Warnings);
                return new WriteOutcome<T>(value, warnings.Distinct(StringComparer.Ordinal).Take(MaxWarnings).ToList());
            }
        }

        /// <summary>
        /// Đợt N2: bắt đầu chế độ sửa cầu thang của lệnh đang chạy; Revit tạo một cầu thang rỗng (loại mặc định) giữa hai tầng và
        /// trả id. Chỉ gọi được bên trong <see cref="RunStairsScope{T}"/>, một lần mỗi lệnh (một cầu thang, một bước hoàn tác).
        /// </summary>
        internal static ElementId StartNewStairs(Document document, ElementId baseLevelId, ElementId topLevelId)
        {
            StairsSession session = Session(document);
            if (session.Scope.IsActive)
            {
                throw new ToolException("Internal error: one command can create only one staircase. Nothing was changed.");
            }

            try
            {
                session.StairsId = session.Scope.Start(baseLevelId, topLevelId);
                return session.StairsId;
            }
            catch (Exception ex) when (!(ex is ToolException))
            {
                throw new ToolException("Revit could not start a new staircase between these levels: " + ex.Message
                    + " Check that top_level is above base_level and that the user is not in another edit mode. Nothing was changed.", ex);
            }
        }

        /// <summary>
        /// Đợt N2: chạy <paramref name="edit"/> trong một Transaction bên trong chế độ sửa cầu thang đã bắt đầu (Revit gộp vào bước
        /// hoàn tác của scope). Transaction mở bằng <see cref="RunTransaction{T}"/>: lỗi thì rollback rồi ném lỗi, và
        /// <see cref="RunStairsScope{T}"/> huỷ cả scope.
        /// </summary>
        internal static T EditStairs<T>(Document document, Func<T> edit)
        {
            StairsSession session = Session(document);
            if (!session.Scope.IsActive)
            {
                throw new ToolException("Internal error: the staircase edit mode was not started. Nothing was changed.");
            }

            WriteOutcome<T> outcome = RunTransaction(document, session.ToolName, ToolNames.InnerTransactionName(session.ToolName), edit);
            session.Warnings.AddRange(outcome.Warnings);
            return outcome.Value;
        }

        /// <summary>
        /// Đợt LV1 (L1): lệnh cầu thang có việc làm SAU scope (nối nhiều tầng, lan can, khoét sàn) gọi hàm này TRƯỚC
        /// <see cref="StartNewStairs"/>: mở một <c>TransactionGroup</c> bao ngoài scope để các việc đó vào cùng một bước hoàn tác. Không mở
        /// được (Revit không cho scope chạy trong group) thì bỏ group, các việc sau scope thành bước hoàn tác riêng.
        /// </summary>
        internal static void BeginStairsGroup(Document document)
        {
            StairsSession session = Session(document);
            if (session.Group != null || session.Scope.IsActive)
            {
                return;
            }

            TransactionGroup? group = null;
            try
            {
                group = new TransactionGroup(document, ToolNames.TransactionName(session.ToolName));
                if (group.Start() == TransactionStatus.Started && session.Scope.IsPermitted)
                {
                    session.Group = group;
                    return;
                }
            }
            catch (Exception)
            {
                // Không mở được group: làm tiếp không có group.
            }

            if (group != null)
            {
                try
                {
                    if (group.HasStarted() && !group.HasEnded())
                    {
                        group.RollBack();
                    }
                }
                catch (Exception)
                {
                    // Dispose của group cũng huỷ.
                }
            }
        }

        /// <summary>
        /// Đợt LV1 (L1): xếp một việc chạy sau khi scope cầu thang commit, trong Transaction riêng của nó (lỗi thì chỉ việc đó bị huỷ,
        /// cầu thang giữ nguyên, lỗi thành cảnh báo cho Claude). <paramref name="label"/> là tên việc trong câu cảnh báo.
        /// </summary>
        /// <param name="essential">
        /// Việc khách đã xin rõ (nối thêm tầng, khoét sàn): lỗi mà đã có <c>TransactionGroup</c> thì huỷ cả lệnh (cầu thang cũng không còn), để mô
        /// hình không dở dang (CLAUDE.md: lỗi giữa chừng thì rollback hết). Không có group (Revit không cho scope chạy trong group) thì không huỷ
        /// được, lỗi vẫn chỉ là cảnh báo. Việc phụ (lan can bù) luôn chỉ là cảnh báo.
        /// </param>
        internal static void AfterStairsScope(Document document, string label, Action action, bool essential = false)
        {
            StairsSession session = Session(document);
            session.PostActions.Add(new KeyValuePair<string, Action>(label, action));
            if (essential)
            {
                session.EssentialSteps.Add(label);
            }
        }

        private static void RunStairsFollowUp(Document document, string toolName, StairsSession session)
        {
            // Có group thì tên Transaction bên trong không mang tiền tố (nhóm đã mang tên bước Ctrl+Z); không có thì mang tên lệnh, để
            // khung chat đếm đúng số bước Ctrl+Z thật.
            string name = session.Group != null ? ToolNames.InnerTransactionName(toolName) : ToolNames.TransactionName(toolName);
            foreach (KeyValuePair<string, Action> post in session.PostActions)
            {
                try
                {
                    WriteOutcome<bool> outcome = RunTransaction(document, toolName, name, () =>
                    {
                        post.Value();
                        return true;
                    });
                    session.Warnings.AddRange(outcome.Warnings);
                }
                catch (ToolException ex)
                {
                    if (session.Group != null && session.EssentialSteps.Contains(post.Key))
                    {
                        // RunStairsScope bắt lỗi này và huỷ cả nhóm: cầu thang vừa tạo cũng không còn.
                        throw new ToolException("Could not " + post.Key + ": " + ex.Message + " The whole command was rolled back; nothing was changed.", ex);
                    }

                    session.Warnings.Add("Could not " + post.Key + ": " + ex.Message);
                }
            }

            session.PostActions.Clear();
        }

        private static void FinishStairsGroup(StairsSession session)
        {
            TransactionGroup? group = session.Group;
            if (group == null)
            {
                return;
            }

            TransactionStatus status = group.Assimilate();
            session.Group = null;
            if (status != TransactionStatus.Committed)
            {
                throw new ToolException("Revit could not finish the stairs command (" + status + "). The whole command was rolled back; nothing was changed.");
            }
        }

        private static void RollBackStairsGroup(StairsSession session)
        {
            TransactionGroup? group = session.Group;
            session.Group = null;
            if (group == null)
            {
                return;
            }

            try
            {
                if (group.HasStarted() && !group.HasEnded())
                {
                    group.RollBack();
                }
            }
            catch (Exception)
            {
                // Dispose của group cũng huỷ.
            }
        }

        private static StairsSession Session(Document document)
        {
            StairsSession? session = _stairs;
            if (session == null || !ReferenceEquals(session.Document, document))
            {
                // Thao tác cầu thang gọi từ lệnh không khai WriteScope.StairsEdit (hay từ tài liệu khác): không làm gì.
                throw new ToolException("Internal error: stairs can only be created by a command that runs in the staircase edit mode. Nothing was changed.");
            }

            return session;
        }

        private static void CancelScope(StairsEditScope scope)
        {
            try
            {
                if (scope.IsActive)
                {
                    scope.Cancel();
                }
            }
            catch (Exception)
            {
                // Dispose của scope cũng huỷ nếu còn mở.
            }
        }

        /// <summary>Phiên cầu thang của lệnh đang chạy (một luồng: luồng chính của Revit). Chỉ có trong lúc RunStairsScope chạy.</summary>
        [ThreadStatic]
        private static StairsSession? _stairs;

        private sealed class StairsSession
        {
            public StairsSession(Document document, string toolName, StairsEditScope scope)
            {
                Document = document;
                ToolName = toolName;
                Scope = scope;
            }

            public Document Document { get; }

            public string ToolName { get; }

            public StairsEditScope Scope { get; }

            /// <summary>Cầu thang Revit tạo khi bắt đầu scope (để kiểm sau khi commit).</summary>
            public ElementId? StairsId { get; set; }

            /// <summary>Cảnh báo của các Transaction bên trong.</summary>
            public List<string> Warnings { get; } = new List<string>();

            /// <summary>Đợt LV1 (L1): group bao ngoài scope (nếu mở được), để các việc sau scope gộp chung bước hoàn tác.</summary>
            public TransactionGroup? Group { get; set; }

            /// <summary>Đợt LV1 (L1): việc chạy sau khi scope commit (tên việc, việc).</summary>
            public List<KeyValuePair<string, Action>> PostActions { get; } = new List<KeyValuePair<string, Action>>();

            /// <summary>Tên các việc sau scope mà lỗi thì huỷ cả lệnh khi đã có group (xem <see cref="AfterStairsScope"/>).</summary>
            public HashSet<string> EssentialSteps { get; } = new HashSet<string>(StringComparer.Ordinal);
        }

        private static void RollBack(Transaction transaction)
        {
            try
            {
                if (transaction.HasStarted() && !transaction.HasEnded())
                {
                    transaction.RollBack();
                }
            }
            catch (Exception)
            {
                // Dispose của Transaction cũng rollback nếu còn mở.
            }
        }

        /// <summary>Gom cảnh báo (xoá để không hiện hộp thoại) và lỗi (cho rollback, không hỏi người dùng).</summary>
        private sealed class FailureCollector : IFailuresPreprocessor
        {
            public List<string> Warnings { get; } = new List<string>();

            public List<string> Errors { get; } = new List<string>();

            public FailureProcessingResult PreprocessFailures(FailuresAccessor failuresAccessor)
            {
                bool hasErrors = false;
                foreach (FailureMessageAccessor message in failuresAccessor.GetFailureMessages())
                {
                    string text = message.GetDescriptionText() ?? string.Empty;
                    if (message.GetSeverity() == FailureSeverity.Warning)
                    {
                        Warnings.Add(text);
                        failuresAccessor.DeleteWarning(message);
                    }
                    else
                    {
                        Errors.Add(text);
                        hasErrors = true;
                    }
                }

                return hasErrors ? FailureProcessingResult.ProceedWithRollBack : FailureProcessingResult.Continue;
            }
        }
    }
}
