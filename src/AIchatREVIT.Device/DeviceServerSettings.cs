using System;
using System.Text.RegularExpressions;

namespace AIchatREVIT.Device
{
    /// <summary>
    /// CHỖ DUY NHẤT điền thông tin máy chủ quản lý của chủ dự án (huong-dan-chu-du-an.md mục 8). Ba giá trị đều không bí mật
    /// (khoá công khai, link web app, tên repo phát hành) nên viết thẳng vào mã: add-in nhận chúng lúc build, khách không sửa
    /// được bằng file trên máy (một file cấu hình cạnh add-in thì khách tự thay khoá công khai và tự ký trạng thái "Active").
    /// Để trống là "chưa nối máy chủ": add-in không hỏi máy chủ, không khoá ai, chỉ báo rõ trong khung chat.
    /// Đổi giá trị thì build lại (CI build và đóng gói bộ cài khi đẩy nhánh).
    /// </summary>
    public static class DeviceServerSettings
    {
        // ===== ĐIỀN Ở ĐÂY (huong-dan-chu-du-an.md mục 8). Chỉ sửa chữ giữa các dấu nháy; không sửa gì khác. =====
        //
        // Ví dụ đã điền (link và khoá dưới đây là giả):
        //   public const string WebAppUrl = "https://script.google.com/macros/s/AKfy...xyz/exec";
        //   public const string PublicKeyJson = """{"Modulus":"oXk...Q==","Exponent":"AQAB"}""";
        //
        // Dòng khoá công khai dán NGUYÊN VĂN vào giữa hai cụm ba dấu nháy """ … """ (thay dấu cách đang có), không thêm
        // dấu \ nào. Điền xong, đẩy nhánh: CI build lại add-in và bộ cài. Cửa sổ Giới thiệu của add-in hiện dấu vân tay
        // khoá; phải trùng số in ở mục 4.2.

        /// <summary>Link web app của chủ dự án, dạng <c>https://script.google.com/macros/s/&lt;mã&gt;/exec</c>. Trống = chưa nối.</summary>
        public const string WebAppUrl = "";

        /// <summary>
        /// Dòng khoá công khai lệnh ở huong-dan-chu-du-an.md mục 4.2 in ra, nguyên văn:
        /// <c>{"Modulus":"&lt;base64&gt;","Exponent":"AQAB"}</c>. Chỉ có dấu cách = chưa nối.
        /// </summary>
        public const string PublicKeyJson = """ """;

        /// <summary>Repo phát hành công khai <c>chủ/tên-repo</c> (Đ2, Đ15). Trống = không hiện nút Tải về, thẻ chỉ báo có bản mới.</summary>
        public const string ReleaseRepository = "";

        /// <summary>Dấu vân tay khoá THỬ của server/apps-script/test/mau/phong-bi-mau.json: add-in không bao giờ nhận khoá này.</summary>
        public const string TestKeyFingerprint = "7AC2-C0E6-1137-8311";
    }

    /// <summary>Thông tin máy chủ đã kiểm dạng. Thiếu hoặc sai một phần thì coi như chưa nối (không khoá oan khách).</summary>
    public sealed class DeviceServerConfig
    {
        private static readonly Regex WebAppPattern = new Regex(
            @"^https://script\.google\.com/macros/s/[A-Za-z0-9_-]{10,200}/exec$", RegexOptions.CultureInvariant);

        private static readonly Regex RepositoryPattern = new Regex(
            @"^[A-Za-z0-9](?:[A-Za-z0-9-]{0,38})/[A-Za-z0-9._-]{1,100}$", RegexOptions.CultureInvariant);

        public DeviceServerConfig(string? webAppUrl, string? publicKeyJson, string? releaseRepository)
        {
            string url = (webAppUrl ?? string.Empty).Trim();
            string keyText = (publicKeyJson ?? string.Empty).Trim();
            if (url.Length == 0 && keyText.Length == 0)
            {
                Problem = DeviceConfigProblem.Empty;
            }
            else if (!WebAppPattern.IsMatch(url))
            {
                Problem = DeviceConfigProblem.BadWebAppUrl;
            }
            else if (!DevicePublicKey.TryParse(keyText, out DevicePublicKey? key) || key == null)
            {
                Problem = DeviceConfigProblem.BadPublicKey;
            }
            else if (string.Equals(key.Fingerprint, DeviceServerSettings.TestKeyFingerprint, StringComparison.Ordinal))
            {
                Problem = DeviceConfigProblem.TestKey;
            }
            else
            {
                WebApp = new Uri(url);
                PublicKey = key;
            }

            string repository = (releaseRepository ?? string.Empty).Trim();
            if (RepositoryPattern.IsMatch(repository) && !repository.Contains(".."))
            {
                ReleaseRepository = repository;
            }
        }

        /// <summary>Bản dựng từ <see cref="DeviceServerSettings"/> (giá trị build vào add-in).</summary>
        public static DeviceServerConfig Default { get; } =
            new DeviceServerConfig(DeviceServerSettings.WebAppUrl, DeviceServerSettings.PublicKeyJson, DeviceServerSettings.ReleaseRepository);

        /// <summary>Link web app; null khi chưa nối.</summary>
        public Uri? WebApp { get; }

        /// <summary>Khoá công khai; null khi chưa nối.</summary>
        public DevicePublicKey? PublicKey { get; }

        /// <summary>Repo phát hành (chủ/tên-repo) đã kiểm dạng; null khi chưa có.</summary>
        public string? ReleaseRepository { get; }

        /// <summary>Có đủ link và khoá công khai: add-in hỏi máy chủ và áp khoá máy.</summary>
        public bool IsConnected => WebApp != null && PublicKey != null;

        /// <summary>Vì sao chưa nối (ghi nhật ký, cửa sổ Giới thiệu); <see cref="DeviceConfigProblem.None"/> khi đã nối.</summary>
        public DeviceConfigProblem Problem { get; }
    }

    public enum DeviceConfigProblem
    {
        None,

        /// <summary>Chưa điền gì (bình thường cho tới khi chủ dự án dựng máy chủ).</summary>
        Empty,

        BadWebAppUrl,

        BadPublicKey,

        /// <summary>Điền nhầm khoá thử của file mẫu.</summary>
        TestKey,
    }
}
