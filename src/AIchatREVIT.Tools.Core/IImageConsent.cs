using System;
using System.IO;
using System.Text;
using AIchatREVIT.Json;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>Câu trả lời của người dùng ở hộp hỏi "Claude muốn xem ảnh chụp view" (đợt nâng cấp N6, điểm Đ4 của kế hoạch).</summary>
    public enum ImageConsentAnswer
    {
        /// <summary>Không cho xem (nút mặc định; đóng hộp, lỗi, không hỏi được cũng là Không).</summary>
        No,

        /// <summary>Cho xem lần này.</summary>
        ThisTime,

        /// <summary>Cho xem tới khi đóng Revit: không hỏi lại trong phiên Revit này.</summary>
        UntilRevitCloses,

        /// <summary>Không, và tắt hẳn: từ nay không cho Claude xem ảnh view, không hỏi lại (công tắc ghi trong file cài đặt).</summary>
        TurnOff,
    }

    /// <summary>Điều hộp hỏi cần nói cho người dùng.</summary>
    public sealed class ImageConsentRequest
    {
        public ImageConsentRequest(string viewName, int pixelSize, int imageCount = 1)
        {
            ViewName = viewName ?? string.Empty;
            PixelSize = pixelSize;
            ImageCount = imageCount < 1 ? 1 : imageCount;
        }

        /// <summary>Số ảnh lệnh này sẽ chụp và gửi (<c>get_view_image</c> nhiều góc: số góc; còn lại 1). Thẻ hỏi nêu số này (bước gộp LV1).</summary>
        public int ImageCount { get; }

        /// <summary>Tên view Claude muốn xem (như Project Browser).</summary>
        public string ViewName { get; }

        /// <summary>Cạnh dài của ảnh (điểm ảnh).</summary>
        public int PixelSize { get; }
    }

    /// <summary>
    /// Hỏi người dùng có cho trợ lý xem ảnh chụp view không (ảnh được gửi đi để phân tích). Add-in cài bằng hộp TaskDialog của
    /// Revit (<c>RevitImageConsent</c>). Gọi trên luồng chính, chặn tới khi người dùng chọn. Lỗi thì coi như <see cref="ImageConsentAnswer.No"/>.
    /// </summary>
    public interface IImageConsent
    {
        ImageConsentAnswer Ask(ImageConsentRequest request);
    }

    /// <summary>
    /// Chữ của hộp hỏi xem ảnh (tiếng Việt, khách thấy; lời văn chờ chủ dự án duyệt, bảng "Lời văn chờ duyệt" trong
    /// <c>docs/ban-giao/nc6.md</c>). Một chỗ để đổi; hộp Revit (<c>RevitImageConsent</c>) chỉ đọc từ đây.
    /// </summary>
    public static class ImageConsentTexts
    {
        public const string Title = SafetyTexts.DialogTitle;

        public const string AllowThisTime = "Cho xem lần này";

        public const string AllowUntilRevitCloses = "Cho xem tới khi đóng Revit";

        public const string Decline = "Không";

        public const string TurnOffCheckBox = "Tắt hẳn: từ nay không cho AIchatREVIT xem ảnh view và không hỏi lại";

        /// <remarks>Bước khép K2: tên view giữ đúng một dòng (<see cref="OneLineText"/>), như dòng chi tiết của hộp xác nhận ghi.
        /// Lời văn 15/12/2026 (chủ dự án): "AIchatREVIT muốn xem ảnh của view «…» để phân tích. Cho phép gửi ảnh này?"; nhiều góc nêu số ảnh.</remarks>
        public static string Instruction(string viewName, int imageCount = 1)
        {
            string name = OneLineText.Flatten(viewName);
            if (imageCount > 1)
            {
                string n = imageCount.ToString(System.Globalization.CultureInfo.InvariantCulture);
                return "AIchatREVIT muốn xem " + n + " ảnh của view \u00AB" + name + "\u00BB để phân tích. Cho phép gửi " + n + " ảnh này?";
            }

            return "AIchatREVIT muốn xem ảnh của view \u00AB" + name + "\u00BB để phân tích. Cho phép gửi ảnh này?";
        }
    }

    /// <summary>Kết quả xét một lần Claude xin ảnh.</summary>
    public enum ImageDecision
    {
        /// <summary>Được chụp và gửi.</summary>
        Allowed,

        /// <summary>Người dùng vừa bấm Không (hoặc hộp không hiện được).</summary>
        Declined,

        /// <summary>Người dùng vừa tắt hẳn việc xem ảnh.</summary>
        TurnedOffNow,

        /// <summary>Công tắc đã tắt từ trước: không hỏi.</summary>
        TurnedOff,

        /// <summary>Đã đủ <see cref="ToolLimits.MaxImagesPerTurn"/> ảnh trong lượt chat này: không hỏi.</summary>
        TurnLimit,

        /// <summary>Add-in không có cách hỏi người dùng: coi như Không.</summary>
        CannotAsk,

        /// <summary>Thẻ hỏi không hiện được: không gửi ảnh, trợ lý được thử lại một lần.</summary>
        NotAsked,

        /// <summary>Thẻ hỏi lại không hiện được: không gửi ảnh, không thử lại.</summary>
        NotAskedAgain,
    }

    /// <summary>
    /// Luật cho ảnh view của một phiên Revit (đợt nâng cấp N6): công tắc tắt hẳn (file
    /// <c>%LocalAppData%\AIchatREVIT\settings\view-images.json</c>), lời cho phép "tới khi đóng Revit" (chỉ nhớ trong bộ nhớ),
    /// số ảnh trong lượt chat (<see cref="ToolLimits.MaxImagesPerTurn"/>), thư mục file tạm (<c>…\tmp\</c>). Không có tham số
    /// lệnh nào đổi được các luật này; chỉ người dùng (hộp hỏi, file cài đặt) và khung chat (lượt mới) đổi.
    /// <para>
    /// Lượt chat mới do khung chat báo (<see cref="NewChatTurn"/>, add-in nối ở <c>SafetyServices.Guard</c>); chưa báo thì mọi ảnh
    /// từ lúc mở Revit tính chung một lượt (chặt hơn, không lỏng hơn).
    /// </para>
    /// </summary>
    public sealed class ViewImagePolicy
    {
        public const string SettingsFolderName = "settings";
        public const string SettingsFileName = "view-images.json";
        public const string TempFolderName = "tmp";

        /// <summary>Khoá trong file cài đặt: <c>false</c> = tắt hẳn.</summary>
        public const string AllowKey = "allow_view_images";

        /// <summary>Cỡ lớn nhất của file công tắc được đọc (số kỹ thuật; file thật dài khoảng 30 ký tự).</summary>
        private const int SettingsMaxBytes = 4096;

        private static readonly UTF8Encoding Utf8 = new UTF8Encoding(false);
        private readonly object _sync = new object();
        private readonly IImageConsent? _consent;
        private bool _grantedForSession;
        private bool _turnedOffInMemory;
        private int _imagesThisTurn;

        /// <param name="consent">Hộp hỏi; null = không hỏi được (mọi yêu cầu bị từ chối).</param>
        /// <param name="dataDirectory">Thư mục dữ liệu của add-in (<c>%LocalAppData%\AIchatREVIT</c>).</param>
        public ViewImagePolicy(IImageConsent? consent, string dataDirectory)
        {
            if (string.IsNullOrEmpty(dataDirectory))
            {
                throw new ArgumentException("Cần thư mục dữ liệu.", nameof(dataDirectory));
            }

            _consent = consent;
            _misses = (consent as ApprovalBroker)?.Misses ?? new CardMissMemory();
            DataDirectory = dataDirectory;
        }

        private const string MissKey = "view_image";
        private readonly CardMissMemory _misses;

        public string DataDirectory { get; }

        /// <summary>Thư mục file PNG tạm: mỗi lần chụp một thư mục con, xoá ngay sau khi đọc.</summary>
        public string TempDirectory => Path.Combine(DataDirectory, TempFolderName);

        public string SettingsFile => Path.Combine(DataDirectory, SettingsFolderName, SettingsFileName);

        /// <summary>Số ảnh đã gửi trong lượt chat hiện tại.</summary>
        public int ImagesThisTurn
        {
            get
            {
                lock (_sync)
                {
                    return _imagesThisTurn;
                }
            }
        }

        /// <summary>Công tắc tắt hẳn đang tắt (đọc file cài đặt mỗi lần, để người dùng sửa file là có hiệu lực ngay).</summary>
        public bool IsTurnedOff
        {
            get
            {
                lock (_sync)
                {
                    return _turnedOffInMemory || ReadTurnedOff();
                }
            }
        }

        /// <summary>Lượt chat mới (khách bấm Gửi): đếm số ảnh lại từ 0. Gọi được từ luồng bất kỳ.</summary>
        public void NewChatTurn()
        {
            lock (_sync)
            {
                _imagesThisTurn = 0;
            }

            _misses.Reset();
        }

        /// <summary>Bật lại việc xem ảnh (xoá công tắc). Dùng cho test và giao diện sau này; lệnh MCP không gọi được.</summary>
        public void TurnBackOn()
        {
            lock (_sync)
            {
                _turnedOffInMemory = false;
                try
                {
                    if (File.Exists(SettingsFile))
                    {
                        File.Delete(SettingsFile);
                    }
                }
                catch (Exception)
                {
                    // Không xoá được thì công tắc vẫn tắt: chặt hơn, không lỏng hơn.
                }
            }
        }

        /// <summary>
        /// Xét một lần Claude xin ảnh (trên luồng chính): công tắc, số ảnh trong lượt, lời cho phép của phiên, rồi mới hỏi.
        /// Chỉ trả <see cref="ImageDecision.Allowed"/> khi người dùng đã cho phép; mọi lỗi khi hỏi là Không.
        /// </summary>
        public ImageDecision Decide(ImageConsentRequest request)
        {
            if (request == null)
            {
                throw new ArgumentNullException(nameof(request));
            }

            lock (_sync)
            {
                if (_turnedOffInMemory || ReadTurnedOff())
                {
                    return ImageDecision.TurnedOff;
                }

                if (_imagesThisTurn >= ToolLimits.MaxImagesPerTurn)
                {
                    return ImageDecision.TurnLimit;
                }

                if (_grantedForSession)
                {
                    return ImageDecision.Allowed;
                }

                if (_consent == null)
                {
                    return ImageDecision.CannotAsk;
                }
            }

            // Hỏi ngoài khoá: hộp thoại chặn luồng chính tới khi người dùng chọn, khung chat vẫn báo được lượt mới.
            ImageConsentAnswer answer;
            var cards = new CardLog();
            try
            {
                using (CardTrace.Into(cards))
                {
                    answer = _consent.Ask(request);
                }
            }
            catch (Exception)
            {
                answer = ImageConsentAnswer.No;
                cards = new CardLog();
            }

            if (answer == ImageConsentAnswer.No && cards.CouldNotAsk)
            {
                return _misses.Miss(MissKey) == CardMissTexts.MayRetryOnce ? ImageDecision.NotAsked : ImageDecision.NotAskedAgain;
            }

            _misses.Clear(MissKey);

            lock (_sync)
            {
                switch (answer)
                {
                    case ImageConsentAnswer.ThisTime:
                        return ImageDecision.Allowed;
                    case ImageConsentAnswer.UntilRevitCloses:
                        _grantedForSession = true;
                        return ImageDecision.Allowed;
                    case ImageConsentAnswer.TurnOff:
                        _turnedOffInMemory = true;
                        WriteTurnedOff();
                        return ImageDecision.TurnedOffNow;
                    default:
                        return ImageDecision.Declined;
                }
            }
        }

        /// <summary>Một ảnh đã gửi Claude trong lượt này.</summary>
        public void CountImage()
        {
            lock (_sync)
            {
                _imagesThisTurn++;
            }
        }

        private bool ReadTurnedOff()
        {
            try
            {
                if (!File.Exists(SettingsFile) || new FileInfo(SettingsFile).Length > SettingsMaxBytes)
                {
                    // Không có, hoặc to bất thường (hỏng): coi như chưa tắt, không đọc cả file vào bộ nhớ (bước test N6).
                    return false;
                }

                JsonValue json = JsonParser.Parse(File.ReadAllText(SettingsFile, Utf8), SettingsMaxBytes);
                return json[AllowKey].AsBoolean == false;
            }
            catch (Exception)
            {
                // File hỏng: coi như chưa tắt. Vẫn an toàn vì mỗi lần vẫn phải hỏi người dùng.
                return false;
            }
        }

        private void WriteTurnedOff()
        {
            try
            {
                string folder = Path.GetDirectoryName(SettingsFile)!;
                Directory.CreateDirectory(folder);
                if (ViewImageTools.IsLink(folder) || ViewImageTools.IsLink(SettingsFile))
                {
                    // Thư mục settings\ hay chính file công tắc là lối tắt: không ghi xuyên qua nó (bước test N6). Vẫn tắt trong phiên này.
                    return;
                }

                // Bước khép K2: chỉ tạo file mới (CreateNew), không ghi đè file đã có. File đã có có thể là liên kết cứng (hard link)
                // tới một file khác của người dùng mà .NET không nhận ra; ghi đè tại chỗ sẽ sửa file đó. File đã có mà chưa "tắt"
                // (sửa tay, hỏng) thì chỉ tắt trong phiên này: lần sau vẫn hỏi, mặc định Không.
                if (File.Exists(SettingsFile))
                {
                    return;
                }

                byte[] text = Utf8.GetBytes(JsonValue.NewObject().Add(AllowKey, false).ToJson());
                using (var stream = new FileStream(SettingsFile, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    stream.Write(text, 0, text.Length);
                }
            }
            catch (Exception)
            {
                // Không ghi được: vẫn tắt trong phiên này (_turnedOffInMemory).
            }
        }
    }
}
