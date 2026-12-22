using System.Globalization;
using AIchatREVIT.Chat.Projects;

namespace AIchatREVIT.Chat
{
    /// <summary>
    /// Chữ tiếng Việt của giao diện thư mục dự án (TM4): nút thư mục, bảng "Dự án", dòng "Dự án", các thẻ. Chờ chủ dự án duyệt: bảng
    /// trong <c>docs/ban-giao/tmda-4.md</c>.
    /// </summary>
    public static partial class ChatTexts
    {
        public const string ProjectButtonName = "Dự án";
        public const string ProjectButtonToolTip = "Thư mục dự án và quy tắc dự án";
        public const string ProjectPanelTitle = "Dự án";
        public const string ProjectClose = "Đóng";
        public const string ProjectListEmpty = "Chưa có dự án nào. Tạo dự án mới ở bên dưới.";
        public const string ProjectNewTitle = "Tạo dự án mới";
        public const string ProjectNameLabel = "Tên";
        public const string ProjectPickFolder = "Chọn thư mục";
        public const string ProjectNoFolderPicked = "Chưa chọn thư mục";
        public const string ProjectCreate = "Tạo";
        public const string ProjectChecking = "Đang kiểm tra thư mục… (có thể mất tới một phút)";
        public const string ProjectWorking = "Đang làm…";
        public const string ProjectFolderChecking = "Đang kiểm tra";
        public const string ProjectFolderOk = "Mở được";
        public const string ProjectBind = "Gắn file Revit đang mở vào dự án này";
        public const string ProjectUnbind = "Bỏ gắn file Revit đang mở";
        public const string ProjectBindNeedsSave = "Lưu file Revit trước rồi mới gắn được.";
        public const string ProjectNoFile = "Chưa có file Revit nào đang mở.";
        public const string ProjectRename = "Đổi tên";
        public const string ProjectRemove = "Gỡ khỏi danh sách";
        public const string ProjectConfirmYes = "Đồng ý";
        public const string ProjectConfirmNo = "Thôi";
        public const string ProjectRestore = "Lấy lại danh sách bản liền trước";
        public const string ProjectRestoreQuestion =
            "Lấy lại danh sách dự án của lần lưu liền trước? Bản hỏng được để riêng, mình không xoá.";

        public const string ProjectRulesTitle = "Quy tắc dự án";
        public const string ProjectRulesEmpty = "Dự án này chưa có quy tắc.";
        public const string ProjectRuleNew = "Tạo quy tắc";
        public const string ProjectRuleFind = "Tìm file quy tắc trong thư mục";
        public const string ProjectRuleEdit = "Xem, sửa";
        public const string ProjectRuleDelete = "Xoá";
        public const string ProjectRuleEnabled = "Bật";
        public const string ProjectRuleWriteBack = "Ghi lại vào thư mục";
        public const string ProjectRuleNameLabel = "Tên quy tắc";
        public const string ProjectRuleTextLabel = "Nội dung";
        public const string ProjectRuleSave = "Lưu";
        public const string ProjectRuleCancel = "Đóng, không lưu";
        public const string ProjectRuleReload = "Mở lại bản mới";
        public const string ProjectRuleStale =
            "Quy tắc vừa đổi từ lúc bạn mở. Bản bạn đang gõ chưa được lưu: chép chữ cần giữ, rồi mở lại bản mới.";

        public const string ProjectRuleFinishEditing = "Bạn lưu hoặc đóng quy tắc đang sửa trước rồi làm tiếp.";

        public const string ProjectFolderPickerFailed =
            "Mình không mở được hộp chọn thư mục của Windows. Bạn bấm lại; nếu vẫn không được thì đóng hộp thoại đang mở hoặc khởi động lại Revit.";

        public const string ProjectConfirmLosesText = "Chữ bạn đang sửa mà chưa lưu sẽ mất.";

        public static string ProjectRuleHidden(int count) =>
            "Quy tắc này có " + ProjectNumber(count) + " ký tự ẩn (không thấy trên màn hình, trợ lý vẫn đọc được). Mình không tự xoá; "
            + "bạn gõ lại đoạn nghi ngờ nếu không chắc.";

        public const string ProjectImportTitle = "Thư mục đã có file quy tắc. Bạn muốn nhập file nào?";
        public const string ProjectImportYes = "Nhập file đã chọn";
        public const string ProjectImportNo = "Không nhập";
        public const string ProjectImportView = "Xem trước";
        public const string ProjectImportNone = "Không thấy file quy tắc nào chưa nhập trong thư mục.";

        public const string ProjectSwitch = "Áp dụng quy tắc dự án";

        public const string ProjectIdeasHint = "Tick ý bạn muốn đưa vào quy tắc. Sửa được chữ trước khi thêm.";
        public const string ProjectIdeasTarget = "Thêm vào";
        public const string ProjectIdeasNewTarget = "Tạo quy tắc mới";
        public const string ProjectIdeasDefaultRuleName = "Quy tắc dự án";
        public const string ProjectIdeasNeedTick = "Tick ít nhất một ý để thêm.";
        public const string ProjectIdeasNeedName = "Đặt tên cho quy tắc mới để thêm.";
        public const string ProjectIdeasTargetGone = "Quy tắc bạn chọn không còn. Bạn chọn lại nơi thêm.";
        public const string ProjectIdeasAdd = "Thêm vào quy tắc";
        public const string ProjectIdeasDismiss = "Bỏ qua";

        public const string ProjectConflictTitle = "Quy tắc trong thư mục đã đổi";
        public const string ProjectConflictShow = "Xem hai bản";
        public const string ProjectConflictAddinLabel = "Bản trong AIchatREVIT (đang dùng)";
        public const string ProjectConflictFolderLabel = "Bản trong thư mục dự án";
        public const string ProjectConflictKeepAddin = "Giữ bản trong AIchatREVIT (ghi đè file trong thư mục)";
        public const string ProjectConflictTakeFolder = "Lấy bản trong thư mục";
        public const string ProjectConflictLater = "Để sau";
        public const string ProjectConflictAgain = "Quy tắc vừa đổi tiếp. Bạn xem lại bản mới rồi chọn.";
        public const string ProjectConflictAddinDamaged = "Bản trong AIchatREVIT bị mất hoặc hỏng.";
        public const string ProjectConflictFolderUnreadable =
            "(Mình không xem được bản trong thư mục: file quá lớn hoặc không phải chữ. Bạn mở file đó ra xem trước khi chọn.)";


        public const string ProjectSaveAsYes = "Gắn vào dự án";
        public const string ProjectSaveAsNo = "Không gắn";

        public static string ProjectBoundCount(int count) => ProjectNumber(count) + " file Revit đã gắn";

        public static string ProjectBoundElsewhere(string project) => "File đang mở thuộc dự án «" + project + "».";

        public static string ProjectLine(string project) => "Dự án: " + project;

        public static string ProjectCreated(string project) => "Đã tạo dự án «" + project + "».";

        public static string ProjectRemoveQuestion(string project) =>
            "Gỡ dự án «" + project + "» khỏi danh sách? Mình không xoá gì trong thư mục dự án.";

        public static string ProjectRuleDeleteQuestion(string rule) =>
            "Xoá quy tắc «" + rule + "»? Mình xoá bản trong AIchatREVIT, còn file trong thư mục dự án vẫn giữ nguyên.";

        public static string ProjectRuleLength(int length) =>
            ProjectNumber(length) + " / " + ProjectNumber(ProjectLimits.MaxRuleChars) + " ký tự";

        public static string ProjectRuleSaved(string rule) => "Đã lưu quy tắc «" + rule + "».";

        public static string ProjectRuleUpdatedInFolder(string rule) =>
            "Mình đã cập nhật bản trong thư mục dự án của quy tắc «" + rule + "».";

        public static string ProjectIdeasTitle(string project) => "Các ý rút ra (dự án «" + project + "»)";

        public static string ProjectIdeasAdded(int count, string rule) =>
            "Đã thêm " + ProjectNumber(count) + " ý vào quy tắc «" + rule + "».";

        public static string ProjectConflictName(string rule, string project) => "Quy tắc «" + rule + "», dự án «" + project + "».";

        public static string ProjectSaveAsQuestion(string file, string project) =>
            "Bạn vừa lưu thành file «" + file + "». Gắn file mới này vào dự án «" + project + "» luôn không?";

        public static string ProjectSaveAsDone(string file, string project) => "Đã gắn «" + file + "» vào dự án «" + project + "».";

        /// <summary>Lý do và cách làm tiếp cho mọi mã lỗi của lõi.</summary>
        public static string ProjectErrorText(ProjectError error)
        {
            switch (error)
            {
                case ProjectError.StoreDamaged:
                    return "Danh sách dự án bị hỏng, hoặc do bản AIchatREVIT mới hơn ghi. Mình không ghi đè. Lấy lại bản liền trước nếu có nút, hoặc cài bản mới nhất.";
                case ProjectError.StoreUnavailable:
                    return "Mình không đọc, ghi được dữ liệu dự án của AIchatREVIT. Bạn đóng chương trình đang giữ file, kiểm ổ đĩa rồi thử lại.";
                case ProjectError.StoreBusy:
                    return "Một phiên Revit khác đang ghi dữ liệu dự án. Bạn chờ một chút rồi thử lại.";
                case ProjectError.NameEmpty:
                    return "Chưa có tên. Bạn gõ tên rồi thử lại.";
                case ProjectError.NameInvalid:
                    return "Tên này không đặt làm tên file được. Bạn bỏ các ký tự < > : \" / \\ | ? * và dấu chấm ở cuối.";
                case ProjectError.NameTaken:
                    return "Đã có quy tắc trùng tên. Bạn chọn tên khác.";
                case ProjectError.FolderInvalid:
                    return "Đường dẫn thư mục này không dùng được. Bạn chọn lại bằng nút Chọn thư mục.";
                case ProjectError.FolderUnavailable:
                    return "Mình không mở được thư mục (đã bị chuyển, xoá, hoặc ổ mạng không trả lời). Bạn kiểm kết nối rồi thử lại, hoặc chọn thư mục khác.";
                case ProjectError.FolderIsLink:
                    return "Thư mục này là lối tắt. Bạn chọn thẳng thư mục thật.";
                case ProjectError.FolderIsCloudSynced:
                    return "Thư mục nằm trong OneDrive hoặc ổ đồng bộ đám mây, mình chưa hỗ trợ. Bạn chép hồ sơ ra một thư mục thường rồi chọn thư mục đó.";
                case ProjectError.FolderIsDriveRoot:
                    return "Không chọn cả ổ đĩa hay cả ổ chung được. Bạn chọn một thư mục cụ thể bên trong.";
                case ProjectError.FolderUnresolved:
                    return "Windows không cho biết vị trí thật của thư mục này, nên mình không nhận. Bạn chọn thư mục ở ổ khác.";
                case ProjectError.FolderInUse:
                    return "Thư mục này đã thuộc một dự án khác. Mình đã mở dự án đó trong danh sách.";
                case ProjectError.NothingToRestore:
                    return "Không có bản liền trước để lấy lại.";
                case ProjectError.TooManyProjects:
                    return "Đã đủ " + ProjectNumber(ProjectLimits.MaxProjects) + " dự án. Bạn gỡ bớt dự án cũ rồi tạo lại.";
                case ProjectError.ProjectNotFound:
                    return "Dự án này không còn trong danh sách.";
                case ProjectError.FileNotSaved:
                    return ProjectBindNeedsSave;
                case ProjectError.FileAlreadyBound:
                    return "File này đã thuộc dự án khác. Bạn mở dự án đó và bỏ gắn trước.";
                case ProjectError.TooManyRules:
                    return "Mỗi dự án tối đa " + ProjectNumber(ProjectLimits.MaxRuleFiles) + " file quy tắc. Bạn gộp bớt rồi thử lại.";
                case ProjectError.RuleNotFound:
                    return "Quy tắc này không còn.";
                case ProjectError.RuleTooLong:
                    return "Quy tắc dài quá " + ProjectNumber(ProjectLimits.MaxRuleChars) + " ký tự. Bạn rút gọn hoặc tách thành file khác.";
                case ProjectError.RuleDamaged:
                    return "Bản quy tắc bị mất hoặc hỏng. Bạn lấy lại từ thư mục dự án hoặc tạo lại.";
                case ProjectError.RuleChanged:
                    return "Quy tắc vừa đổi từ lúc bạn xem. Bạn xem lại bản mới rồi làm lại.";
                default:
                    return "Mình chưa làm được việc này (mã " + ((int)error).ToString(CultureInfo.InvariantCulture) + "). Bạn thử lại.";
            }
        }

        /// <summary>Tình trạng bản quy tắc trong thư mục dự án; rỗng khi khớp.</summary>
        public static string ProjectRuleState(RuleFolderState state)
        {
            switch (state)
            {
                case RuleFolderState.InSync:
                    return string.Empty;
                case RuleFolderState.Missing:
                    return "Trong thư mục không còn file này.";
                case RuleFolderState.Stale:
                    return "Bản trong thư mục đang cũ.";
                case RuleFolderState.Changed:
                    return "Bản trong thư mục đã đổi.";
                case RuleFolderState.Unavailable:
                    return "Chưa vào được thư mục dự án; mình vẫn dùng bản trong AIchatREVIT.";
                case RuleFolderState.Unsafe:
                    return "Thư mục con AIchatREVIT có lối tắt, mình không ghi vào đó.";
                case RuleFolderState.CloudSynced:
                    return "Thư mục con nằm trong ổ đồng bộ đám mây, mình không ghi vào đó.";
                case RuleFolderState.AddinDamaged:
                    return ProjectConflictAddinDamaged;
                default:
                    return "Chưa rõ tình trạng file trong thư mục.";
            }
        }
    }
}
