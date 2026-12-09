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
    /// là một Transaction như trên; <see cref="WriteScope.StairsEdit"/> đi vào <see cref="RunStairsScope{T}"/>, chỗ giữ sẵn cho
    /// đợt N2 (cầu thang cần <c>StairsEditScope</c>, mở khi không có Transaction nào đang mở). File này không chia
    /// <c>partial</c>: chỉ đợt N2 sửa, và test tĩnh đòi mọi chỗ mở bước hoàn tác nằm ở đây.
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
                default:
                    throw new ToolException(ToolErrors.Unexpected(toolName, new ArgumentOutOfRangeException(nameof(scope))));
            }
        }

        private static WriteOutcome<T> RunTransaction<T>(Document document, string toolName, Func<T> work)
        {
            var failures = new FailureCollector();
            using (var transaction = new Transaction(document, ToolNames.TransactionName(toolName)))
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

        /// <summary>
        /// CHỖ GIỮ CHO ĐỢT N2 (cầu thang): mở <c>StairsEditScope</c> tên <see cref="ToolNames.TransactionName"/>(toolName), chạy
        /// <paramref name="work"/> trong Transaction bên trong, gắn <see cref="FailureCollector"/> khi commit, lỗi thì huỷ scope
        /// (mục N2 của <c>docs/nang-cap/ke-hoach.md</c>). Tới lúc đó báo "chưa hỗ trợ" và không chạy <paramref name="work"/>:
        /// mô hình không đổi.
        /// </summary>
        private static WriteOutcome<T> RunStairsScope<T>(Document document, string toolName, Func<T> work)
        {
            throw new ToolException(ToolErrors.StairsScopeNotSupported);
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
