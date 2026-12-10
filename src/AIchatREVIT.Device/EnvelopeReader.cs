using System;
using System.Text;
using System.Text.RegularExpressions;
using AIchatREVIT.Json;

namespace AIchatREVIT.Device
{
    public enum EnvelopeProblem
    {
        None,

        /// <summary>Không phải JSON đối tượng (vd trang HTML đăng nhập Google khi triển khai sai quyền).</summary>
        NotJson,

        /// <summary>Lỗi không ký <c>{"v":1,"loi":…}</c>: máy chủ chưa sẵn sàng (ai cũng giả được, không đổi gì theo nó).</summary>
        UnsignedError,

        /// <summary>Sai khung phong bì (thiếu trường, <c>v</c> sai, <c>noiDung</c> không phải base64).</summary>
        BadShape,

        /// <summary>Chữ ký không khớp khoá công khai.</summary>
        BadSignature,

        /// <summary>Chữ ký đúng nhưng nội dung không đọc được.</summary>
        BadContent,

        /// <summary>Phong bì của máy khác (hoặc lỗi không đọc được mã máy).</summary>
        WrongMachine,

        /// <summary>Nonce, loại việc không khớp lời gọi vừa gửi (phong bì cũ phát lại).</summary>
        Replayed,

        /// <summary>Mã ngoại tuyến sai dạng hoặc không phải mã ngoại tuyến.</summary>
        NotOfflineCode,

        /// <summary>Mã ngoại tuyến đã quá hạn hiệu lực.</summary>
        OfflineCodeExpired,

        /// <summary>Mã ngoại tuyến cũ hơn trạng thái đang có (không cho quay về trạng thái cũ).</summary>
        OfflineCodeOld,
    }

    /// <summary>Kết quả kiểm một phong bì.</summary>
    public sealed class EnvelopeCheck
    {
        internal EnvelopeCheck(EnvelopeProblem problem, DeviceReply? reply = null, string? content = null, string? signature = null, string? unsignedCode = null)
        {
            Problem = problem;
            Reply = reply;
            Content = content;
            Signature = signature;
            UnsignedErrorCode = unsignedCode;
        }

        public bool Ok => Problem == EnvelopeProblem.None;

        public EnvelopeProblem Problem { get; }

        /// <summary>Nội dung đã kiểm chữ ký (có cả khi vấp ở bước kiểm mã máy / nonce, để ghi mã lỗi vào nhật ký).</summary>
        public DeviceReply? Reply { get; }

        /// <summary>Chuỗi <c>noiDung</c> (base64) để lưu nguyên phong bì.</summary>
        public string? Content { get; }

        public string? Signature { get; }

        /// <summary>Mã lỗi của lỗi không ký: chỉ để ghi nhật ký, không tin.</summary>
        public string? UnsignedErrorCode { get; }
    }

    /// <summary>
    /// Kiểm phong bì theo đúng thứ tự của giao-thuc.md mục 4.1 (trả lời trực tuyến), 4.1a (đọc lại phong bì đã lưu) và mục 8
    /// (mã ngoại tuyến). Chỉ dữ liệu qua đủ các bước mới được dùng.
    /// </summary>
    public static class EnvelopeReader
    {
        public const string OfflinePrefix = "AICR1";

        private static readonly Regex Base64 = new Regex("^[A-Za-z0-9+/]*={0,2}\\z", RegexOptions.CultureInvariant);

        /// <summary>Trả lời của máy chủ cho lời gọi <paramref name="viec"/> với <paramref name="nonce"/> vừa gửi.</summary>
        public static EnvelopeCheck ReadResponse(string? body, DevicePublicKey key, string machineCode, string nonce, string viec)
        {
            // Nội dung skill Admin (goiSkill) được dài hơn phong bì trạng thái; mọi việc khác giữ giới hạn cũ.
            int maxChars = viec == DeviceRequest.SkillPackage ? DeviceLimits.MaxSkillResponseChars : DeviceLimits.MaxResponseChars;
            if (body == null || body.Length > maxChars || !JsonParser.TryParse(body, maxChars, out JsonValue root)
                || root.Kind != JsonKind.Object)
            {
                return new EnvelopeCheck(EnvelopeProblem.NotJson);
            }

            if (root.ContainsKey("loi") && !root.ContainsKey("noiDung"))
            {
                return new EnvelopeCheck(EnvelopeProblem.UnsignedError, unsignedCode: root["loi"]["maLoi"].AsString);
            }

            if (root["v"].AsInt64 != 1)
            {
                return new EnvelopeCheck(EnvelopeProblem.BadShape);
            }

            EnvelopeCheck verified = Verify(root["noiDung"].AsString, root["chuKy"].AsString, key, maxChars);
            if (!verified.Ok)
            {
                return verified;
            }

            DeviceReply reply = verified.Reply!;
            if (!string.Equals(reply.MachineCode, machineCode, StringComparison.Ordinal))
            {
                return new EnvelopeCheck(EnvelopeProblem.WrongMachine, reply);
            }

            if (!string.Equals(reply.Nonce, nonce, StringComparison.Ordinal) || !string.Equals(reply.Kind, viec, StringComparison.Ordinal))
            {
                return new EnvelopeCheck(EnvelopeProblem.Replayed, reply);
            }

            return verified;
        }

        /// <summary>Phong bì đã lưu trong file trạng thái: kiểm lại chữ ký và mã máy, không kiểm nonce (mục 4.1a).</summary>
        public static EnvelopeCheck ReadSaved(string? content, string? signature, DevicePublicKey key, string machineCode)
        {
            EnvelopeCheck verified = Verify(content, signature, key);
            if (!verified.Ok)
            {
                return verified;
            }

            DeviceReply reply = verified.Reply!;
            if (!string.Equals(reply.MachineCode, machineCode, StringComparison.Ordinal))
            {
                return new EnvelopeCheck(EnvelopeProblem.WrongMachine, reply);
            }

            bool offline = reply.Kind == "ngoaiTuyen";
            if (reply.Machine == null || (offline && (reply.Nonce != null || reply.ValidUntilUtc == null))
                || (!offline && reply.Kind != "trangThai" && reply.Kind != "xinKichHoat" && reply.Kind != "nhapKey"))
            {
                return new EnvelopeCheck(EnvelopeProblem.BadContent, reply);
            }

            return verified;
        }

        /// <summary>
        /// Mã ngoại tuyến khách dán vào (mục 8): bỏ mọi khoảng trắng; <c>AICR1.&lt;noiDung&gt;.&lt;chuKy&gt;</c>; đúng loại, đúng máy, không
        /// nonce; còn hiệu lực theo đồng hồ; mới hơn hẳn trạng thái đang có (<paramref name="savedServerTimeUtc"/>).
        /// </summary>
        public static EnvelopeCheck ReadOfflineCode(string? text, DevicePublicKey key, string machineCode, DateTime nowUtc, DateTime? savedServerTimeUtc)
        {
            if (string.IsNullOrWhiteSpace(text) || text!.Length > DeviceLimits.MaxOfflineCodeChars)
            {
                return new EnvelopeCheck(EnvelopeProblem.NotOfflineCode);
            }

            var compact = new StringBuilder(text.Length);
            foreach (char c in text)
            {
                if (!char.IsWhiteSpace(c))
                {
                    compact.Append(c);
                }
            }

            string[] parts = compact.ToString().Split('.');
            if (parts.Length != 3 || parts[0] != OfflinePrefix)
            {
                return new EnvelopeCheck(EnvelopeProblem.NotOfflineCode);
            }

            EnvelopeCheck verified = Verify(parts[1], parts[2], key);
            if (!verified.Ok)
            {
                return verified;
            }

            DeviceReply reply = verified.Reply!;
            if (!string.Equals(reply.MachineCode, machineCode, StringComparison.Ordinal))
            {
                return new EnvelopeCheck(EnvelopeProblem.WrongMachine, reply);
            }

            if (reply.Kind != "ngoaiTuyen" || reply.Nonce != null || reply.ValidUntilUtc == null || reply.Machine == null)
            {
                return new EnvelopeCheck(EnvelopeProblem.NotOfflineCode, reply);
            }

            if (nowUtc >= reply.ValidUntilUtc.Value)
            {
                return new EnvelopeCheck(EnvelopeProblem.OfflineCodeExpired, reply);
            }

            if (savedServerTimeUtc.HasValue && reply.ServerTimeUtc <= savedServerTimeUtc.Value)
            {
                return new EnvelopeCheck(EnvelopeProblem.OfflineCodeOld, reply);
            }

            return verified;
        }

        /// <summary>Bước 2–4 của mục 4.1: khung, chữ ký, giải nội dung.</summary>
        internal static EnvelopeCheck Verify(string? content, string? signature, DevicePublicKey key, int maxChars = DeviceLimits.MaxResponseChars)
        {
            if (key == null)
            {
                throw new ArgumentNullException(nameof(key));
            }

            if (content == null || signature == null || content.Length == 0 || content.Length > maxChars || !Base64.IsMatch(content))
            {
                return new EnvelopeCheck(EnvelopeProblem.BadShape);
            }

            if (!key.Verify(content, signature))
            {
                return new EnvelopeCheck(EnvelopeProblem.BadSignature);
            }

            DeviceReply? reply = null;
            try
            {
                string json = new UTF8Encoding(false, true).GetString(Convert.FromBase64String(content));
                if (JsonParser.TryParse(json, maxChars, out JsonValue root))
                {
                    reply = DeviceReply.Parse(root);
                }
            }
            catch (FormatException)
            {
                reply = null;
            }
            catch (ArgumentException)
            {
                reply = null; // UTF-8 hỏng (DecoderFallbackException là ArgumentException).
            }

            return reply == null
                ? new EnvelopeCheck(EnvelopeProblem.BadContent)
                : new EnvelopeCheck(EnvelopeProblem.None, reply, content, signature);
        }
    }
}
