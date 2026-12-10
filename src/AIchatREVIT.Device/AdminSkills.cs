using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using AIchatREVIT.Json;

namespace AIchatREVIT.Device
{
    /// <summary>
    /// Một mục của danh sách skill <c>Admin</c> chủ dự án gán cho máy (<c>may.skill</c>, giao-thuc.md mục 5.5). Chỉ là tên và dấu
    /// vân tay của nội dung; nội dung tải riêng bằng việc <c>goiSkill</c> (mục 2.4).
    /// </summary>
    public sealed class AdminSkillInfo
    {
        public AdminSkillInfo(string name, string sha256, int bytes, bool hidden)
        {
            Name = name;
            Sha256 = sha256;
            Bytes = bytes;
            Hidden = hidden;
        }

        /// <summary>Tên skill = tên thư mục trong <c>skills-admin\</c> (đã kiểm luật tên).</summary>
        public string Name { get; }

        /// <summary>SHA-256 (64 hex chữ thường) của các byte UTF-8 của <c>SKILL.md</c>.</summary>
        public string Sha256 { get; }

        public int Bytes { get; }

        /// <summary>Chủ dự án chọn Ẩn: giữ file, không nạp, không tải.</summary>
        public bool Hidden { get; }
    }

    /// <summary>Một skill trong trả lời <c>goiSkill</c> (đã qua kiểm chữ ký phong bì; nội dung chưa đối chiếu danh sách).</summary>
    public sealed class AdminSkillContent
    {
        public AdminSkillContent(string name, string sha256, string text)
        {
            Name = name;
            Sha256 = sha256;
            Text = text;
        }

        public string Name { get; }

        public string Sha256 { get; }

        public string Text { get; }
    }

    /// <summary>
    /// Chỗ lưu skill <c>Admin</c> trên máy (phần D). Bản chạy thật ghi vào <c>%AppData%\AIchatREVIT\skills-admin\</c>
    /// (AIchatREVIT.Skills.AdminSkillFolder qua lớp nối trong Chat.Core); test thay bằng bản trong bộ nhớ. Không hàm nào được ném lỗi
    /// ra ngoài vì lỗi đĩa: trả false / 0.
    /// </summary>
    public interface IAdminSkillStore
    {
        /// <summary>File của skill đã có trên máy và đúng SHA-256 này (khỏi tải lại).</summary>
        bool IsCurrent(string name, string sha256);

        /// <summary>Ghi nguyên các byte (đã kiểm SHA-256 ở <see cref="DeviceService"/>; nơi lưu kiểm lại). Ghi được thì true.</summary>
        bool Write(string name, string sha256, byte[] content);

        /// <summary>Xoá thư mục skill <c>Admin</c> có tên đúng luật mà không còn trong <paramref name="keep"/>. Trả các tên đã xoá.</summary>
        IReadOnlyList<string> RemoveExcept(IReadOnlyCollection<string> keep);

        /// <summary>Một lần đồng bộ vừa xong (danh sách đã lưu có thể đã đổi): nạp lại kho skill nếu cần.</summary>
        void SyncFinished(IReadOnlyList<string> written, IReadOnlyList<string> removed);
    }

    /// <summary>Luật tên skill (khớp <c>SkillNames.Check</c> của AIchatREVIT.Skills và <c>kiemTenSkill</c> của máy chủ).</summary>
    public static class AdminSkillNames
    {
        // \z chứ không phải $: trong .NET, $ khớp cả trước một dấu xuống dòng cuối chuỗi ("nha-pho\n" lọt).
        private static readonly Regex Pattern = new Regex(@"^[a-z0-9]+(-[a-z0-9]+)*\z", RegexOptions.CultureInvariant);

        private static readonly string[] WindowsReserved =
        {
            "con", "prn", "aux", "nul",
            "com0", "com1", "com2", "com3", "com4", "com5", "com6", "com7", "com8", "com9",
            "lpt0", "lpt1", "lpt2", "lpt3", "lpt4", "lpt5", "lpt6", "lpt7", "lpt8", "lpt9",
            "conin", "conout", "clock",
        };

        public static bool IsValid(string? name) =>
            name != null && name.Length > 0 && name.Length <= DeviceLimits.AdminSkillNameMaxLength && Pattern.IsMatch(name)
            && !WindowsReserved.Contains(name, StringComparer.Ordinal);
    }

    /// <summary>Đọc <c>may.skill</c>, <c>goiSkill</c>, <c>conLai</c> và băm nội dung (giao-thuc.md mục 2.4, 5.5).</summary>
    internal static class AdminSkillFormat
    {
        private static readonly Regex Sha = new Regex(@"^[0-9a-f]{64}\z", RegexOptions.CultureInvariant);

        /// <summary>
        /// <c>may.skill</c>: không phải mảng (thường là <c>null</c>) thì null. Mục sai dạng bị bỏ; tên trùng giữ mục đầu; dừng khi đủ
        /// <see cref="DeviceLimits.MaxAdminSkills"/> mục hoặc tổng byte sắp vượt <see cref="DeviceLimits.MaxAdminSkillTotalBytes"/>.
        /// </summary>
        public static IReadOnlyList<AdminSkillInfo>? ParseManifest(JsonValue value)
        {
            if (value.Kind != JsonKind.Array)
            {
                return null;
            }

            var result = new List<AdminSkillInfo>();
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            long total = 0;
            foreach (JsonValue item in value.Items)
            {
                if (result.Count >= DeviceLimits.MaxAdminSkills)
                {
                    break;
                }

                string? name = item["ten"].AsString;
                string? sha = item["sha256"].AsString?.ToLowerInvariant();
                long? bytes = item["byte"].AsInt64;
                if (item.Kind != JsonKind.Object || !AdminSkillNames.IsValid(name) || sha == null || !Sha.IsMatch(sha)
                    || !bytes.HasValue || bytes.Value <= 0 || bytes.Value > DeviceLimits.MaxAdminSkillBytes || !names.Add(name!))
                {
                    continue;
                }

                if (total + bytes.Value > DeviceLimits.MaxAdminSkillTotalBytes)
                {
                    break;
                }

                total += bytes.Value;
                result.Add(new AdminSkillInfo(name!, sha, (int)bytes.Value, item["an"].AsBoolean ?? false));
            }

            return result;
        }

        /// <summary><c>goiSkill</c> của trả lời: mục sai dạng bị bỏ.</summary>
        public static IReadOnlyList<AdminSkillContent> ParsePackage(JsonValue value)
        {
            var result = new List<AdminSkillContent>();
            foreach (JsonValue item in value.Items.Take(DeviceLimits.MaxAdminSkills))
            {
                string? name = item["ten"].AsString;
                string? sha = item["sha256"].AsString?.ToLowerInvariant();
                string? text = item["noiDung"].AsString;
                if (AdminSkillNames.IsValid(name) && sha != null && Sha.IsMatch(sha) && text != null && text.Length <= DeviceLimits.MaxAdminSkillChars)
                {
                    result.Add(new AdminSkillContent(name!, sha, text));
                }
            }

            return result;
        }

        public static IReadOnlyList<string> ParseNames(JsonValue value) =>
            value.Items.Select(i => i.AsString).Where(AdminSkillNames.IsValid).Select(n => n!).Distinct(StringComparer.Ordinal)
                .Take(DeviceLimits.MaxAdminSkills).ToArray();

        /// <summary>Byte UTF-8 (không BOM) của nội dung; chuỗi có nửa cặp lẻ thì null (máy chủ đã chặn, kiểm lại cho chắc).</summary>
        public static byte[]? Utf8(string text)
        {
            try
            {
                return new UTF8Encoding(false, true).GetBytes(text);
            }
            catch (ArgumentException)
            {
                return null;
            }
        }

        public static string Sha256Hex(byte[] content)
        {
            byte[] hash;
            using (SHA256 sha = SHA256.Create())
            {
                hash = sha.ComputeHash(content);
            }

            return BitConverter.ToString(hash).Replace("-", string.Empty).ToLowerInvariant();
        }
    }

    /// <summary>
    /// Một lần đồng bộ skill <c>Admin</c> sau lần hỏi trạng thái thành công (giao-thuc.md mục 5.5, các bước add-in): xoá skill
    /// không còn trong danh sách, tải skill thiếu / đã đổi bằng <c>goiSkill</c>, chỉ ghi nội dung khớp danh sách có chữ ký.
    /// </summary>
    internal sealed class AdminSkillSync
    {
        private readonly DeviceServiceOptions _options;
        private readonly IAdminSkillStore _store;

        public AdminSkillSync(DeviceServiceOptions options, IAdminSkillStore store)
        {
            _options = options;
            _store = store;
        }

        /// <summary>Trục trặc gần nhất (để ghi vào cửa sổ Giới thiệu); null khi êm.</summary>
        public string? Problem { get; private set; }

        public async Task RunAsync(IReadOnlyList<AdminSkillInfo>? manifest, CancellationToken cancellationToken)
        {
            var written = new List<string>();
            IReadOnlyList<string> removed = Array.Empty<string>();
            try
            {
                if (manifest == null)
                {
                    return; // Không có thông tin (máy không Active): không xoá gì; kho skill không nạp skill Admin nào.
                }

                removed = _store.RemoveExcept(manifest.Select(m => m.Name).ToArray());
                var pending = manifest.Where(m => !m.Hidden && !_store.IsCurrent(m.Name, m.Sha256)).Select(m => m.Name).ToList();
                for (int round = 0; round < DeviceLimits.MaxSkillFetchRounds && pending.Count > 0; round++)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    IReadOnlyList<string>? remaining = await FetchAsync(manifest, pending, written, cancellationToken).ConfigureAwait(false);
                    if (remaining == null)
                    {
                        break;
                    }

                    pending = pending.Where(n => remaining.Contains(n, StringComparer.Ordinal) && !written.Contains(n, StringComparer.Ordinal)).ToList();
                }
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                Problem = "goiSkill " + ex.GetType().Name;
            }
            finally
            {
                try
                {
                    _store.SyncFinished(written, removed);
                }
                catch (Exception ex)
                {
                    Problem = "goiSkill " + ex.GetType().Name;
                }
            }
        }

        /// <summary>Mã ngoại tuyến (không có mạng): chỉ xoá skill không còn trong danh sách, không tải gì.</summary>
        public void ApplyOffline(IReadOnlyList<AdminSkillInfo>? manifest)
        {
            IReadOnlyList<string> removed = Array.Empty<string>();
            try
            {
                if (manifest != null)
                {
                    removed = _store.RemoveExcept(manifest.Select(m => m.Name).ToArray());
                }

                _store.SyncFinished(Array.Empty<string>(), removed);
            }
            catch (Exception ex)
            {
                Problem = "goiSkill " + ex.GetType().Name;
            }
        }

        /// <summary>Một lời gọi <c>goiSkill</c>. Trả các tên máy chủ hẹn gửi sau; null khi phải dừng (lỗi, không nhận được gì).</summary>
        private async Task<IReadOnlyList<string>?> FetchAsync(IReadOnlyList<AdminSkillInfo> manifest, IReadOnlyList<string> names,
            List<string> written, CancellationToken cancellationToken)
        {
            DeviceServerConfig config = _options.Config;
            string machine = _options.Machine.MachineCode!;
            string nonce = DeviceRequest.NewNonce();
            string body = DeviceRequest.BuildSkillPackage(machine, nonce, names).ToJson();
            TransportResult answer = await _options.Transport.PostAsync(config.WebApp!, body, DeviceLimits.ServerTimeout, cancellationToken).ConfigureAwait(false);
            if (answer.Outcome != TransportOutcome.Answered)
            {
                Problem = "goiSkill " + answer.Outcome;
                return null;
            }

            EnvelopeCheck check = EnvelopeReader.ReadResponse(answer.Body, config.PublicKey!, machine, nonce, DeviceRequest.SkillPackage);
            if (!check.Ok || !check.Reply!.Ok)
            {
                Problem = "goiSkill " + (check.Ok ? "loi" : check.Problem.ToString());
                return null;
            }

            int before = written.Count;
            foreach (AdminSkillContent item in check.Reply.SkillPackage)
            {
                AdminSkillInfo? entry = manifest.FirstOrDefault(m => m.Name == item.Name);
                if (entry == null || entry.Hidden || entry.Sha256 != item.Sha256 || !names.Contains(item.Name, StringComparer.Ordinal)
                    || written.Contains(item.Name, StringComparer.Ordinal))
                {
                    continue; // Không có trong danh sách có chữ ký của máy này, đang Ẩn, hay nội dung khác bản trong danh sách.
                }

                byte[]? bytes = AdminSkillFormat.Utf8(item.Text);
                if (bytes == null || bytes.Length != entry.Bytes || AdminSkillFormat.Sha256Hex(bytes) != entry.Sha256)
                {
                    Problem = "goiSkill sha256";
                    continue;
                }

                if (_store.Write(entry.Name, entry.Sha256, bytes))
                {
                    written.Add(entry.Name);
                }
            }

            return written.Count > before ? check.Reply.RemainingSkills : null;
        }
    }
}
