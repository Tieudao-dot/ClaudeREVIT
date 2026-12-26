using System;
using System.IO;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;

namespace AIchatREVIT.Device
{
    /// <summary>
    /// Thông tin máy chủ quản lý của chủ dự án. Ba ô dưới đây LUÔN ĐỂ TRỐNG trong mã (repo công khai): bản build từ nhánh rvt/…
    /// là "chưa nối máy chủ" (không hỏi máy chủ, không khoá ai, chỉ báo rõ trong khung chat). Bản chính thức chỉ build từ main:
    /// CI lấy link web app và khoá công khai từ GitHub Actions Secrets mà chủ dự án tự đặt, build.ps1 -Official nhúng chúng vào
    /// DLL này (tài nguyên <see cref="BuildResourceName"/>). Cách đặt: huong-dan-chu-du-an.md mục 8.
    /// Cố ý không dùng file cấu hình cạnh add-in: khách sửa được file đó thì tự thay khoá công khai và tự ký trạng thái "Active".
    /// </summary>
    public static class DeviceServerSettings
    {
        /// <summary>
        /// Tên tài nguyên nhúng trong DLL của bản chính thức: hai dòng UTF-8, link web app rồi dòng khoá công khai. Trùng
        /// LogicalName trong AIchatREVIT.Device.csproj; build.ps1 cũng tìm tên này trong DLL.
        /// </summary>
        public const string BuildResourceName = "AIchatREVIT.Device.server-config";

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

        /// <summary>Cấu hình của bản đang chạy: giá trị nhúng lúc build (bản chính thức), không có thì ba ô trống trong mã.</summary>
        public static DeviceServerConfig Default { get; } = FromAssembly(typeof(DeviceServerConfig).Assembly);

        private static DeviceServerConfig FromAssembly(Assembly assembly)
        {
            using (Stream? stream = assembly.GetManifestResourceStream(DeviceServerSettings.BuildResourceName))
            {
                if (stream == null)
                {
                    return new DeviceServerConfig(DeviceServerSettings.WebAppUrl, DeviceServerSettings.PublicKeyJson, DeviceServerSettings.ReleaseRepository);
                }

                using (var reader = new StreamReader(stream, Encoding.UTF8))
                {
                    return FromBuildText(reader.ReadToEnd());
                }
            }
        }

        /// <summary>Đọc nội dung tài nguyên nhúng: dòng 1 link web app, dòng 2 khoá công khai.</summary>
        internal static DeviceServerConfig FromBuildText(string text)
        {
            string[] lines = text.Replace("\r", string.Empty).Split('\n');
            return new DeviceServerConfig(lines[0], lines.Length > 1 ? lines[1] : string.Empty, DeviceServerSettings.ReleaseRepository);
        }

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
