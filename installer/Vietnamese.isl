; Chữ tiếng Việt của bộ cài AIchatREVIT (Inno Setup 6). Tự viết cho dự án này, không chép bản dịch của bên thứ ba.
; Đọc sau compiler:Default.isl nên câu nào ở đây sẽ đè câu tiếng Anh. build.ps1 so danh sách câu với Default.isl của
; Inno Setup đang cài và báo lỗi nếu thiếu câu nào (để không còn chữ tiếng Anh trên màn hình).
; Giữ nguyên %1, %2, %n, [name], [name/ver], [mb], [gb] và dấu & (phím tắt). Câu nào bản gốc không có dấu chấm cuối thì
; ở đây cũng không thêm (Inno Setup tự thêm).
; File lưu UTF-8 có BOM.

[LangOptions]
LanguageName=Tiếng Việt
LanguageID=$042A
LanguageCodePage=1258

[Messages]

; *** Tiêu đề
SetupAppTitle=Cài đặt
SetupWindowTitle=Cài đặt %1
UninstallAppTitle=Gỡ cài đặt
UninstallAppFullTitle=Gỡ cài đặt %1

; *** Chung
InformationTitle=Thông tin
ConfirmTitle=Xác nhận
ErrorTitle=Lỗi

; *** Khởi động
SetupLdrStartupMessage=Bộ cài sẽ cài %1. Bạn có muốn tiếp tục không?
LdrCannotCreateTemp=Không tạo được file tạm. Đã dừng cài đặt
LdrCannotExecTemp=Không chạy được file trong thư mục tạm. Đã dừng cài đặt
HelpTextNote=

; *** Lỗi lúc khởi động
LastErrorMessage=%1.%n%nLỗi %2: %3
SetupFileMissing=Thiếu file %1 trong thư mục cài đặt. Hãy sửa lỗi này hoặc tải lại bộ cài.
SetupFileCorrupt=File của bộ cài bị hỏng. Hãy tải lại bộ cài.
SetupFileCorruptOrWrongVer=File của bộ cài bị hỏng hoặc không hợp với phiên bản bộ cài này. Hãy tải lại bộ cài.
InvalidParameter=Dòng lệnh có tham số không hợp lệ:%n%n%1
SetupAlreadyRunning=Bộ cài đang chạy rồi.
WindowsVersionNotSupported=Chương trình này không chạy được trên phiên bản Windows của máy bạn.
WindowsServicePackRequired=Chương trình này cần %1 Service Pack %2 trở lên.
NotOnThisPlatform=Chương trình này không chạy trên %1.
OnlyOnThisPlatform=Chương trình này chỉ chạy trên %1.
OnlyOnTheseArchitectures=Chương trình này chỉ cài được trên Windows dành cho các loại bộ xử lý sau:%n%n%1
WinVersionTooLowError=Chương trình này cần %1 phiên bản %2 trở lên.
WinVersionTooHighError=Chương trình này không cài được trên %1 phiên bản %2 trở lên.
AdminPrivilegesRequired=Bạn phải đăng nhập bằng tài khoản quản trị (administrator) để cài chương trình này.
PowerUserPrivilegesRequired=Bạn phải đăng nhập bằng tài khoản quản trị hoặc thuộc nhóm Power Users để cài chương trình này.
SetupAppRunningError=Bộ cài thấy %1 đang chạy.%n%nHãy đóng hết các cửa sổ của nó, rồi bấm OK để tiếp tục, hoặc Hủy để thoát.
UninstallAppRunningError=Trình gỡ cài đặt thấy %1 đang chạy.%n%nHãy đóng hết các cửa sổ của nó, rồi bấm OK để tiếp tục, hoặc Hủy để thoát.

; *** Câu hỏi lúc khởi động
PrivilegesRequiredOverrideTitle=Chọn cách cài
PrivilegesRequiredOverrideInstruction=Chọn cách cài
PrivilegesRequiredOverrideText1=%1 có thể cài cho mọi người dùng máy này (cần quyền quản trị) hoặc chỉ cho bạn.
PrivilegesRequiredOverrideText2=%1 có thể cài chỉ cho bạn hoặc cho mọi người dùng máy này (cần quyền quản trị).
PrivilegesRequiredOverrideAllUsers=Cài cho &mọi người dùng
PrivilegesRequiredOverrideAllUsersRecommended=Cài cho &mọi người dùng (nên chọn)
PrivilegesRequiredOverrideCurrentUser=Chỉ cài cho &tôi
PrivilegesRequiredOverrideCurrentUserRecommended=Chỉ cài cho &tôi (nên chọn)

; *** Lỗi khác
ErrorCreatingDir=Bộ cài không tạo được thư mục "%1"
ErrorTooManyFilesInDir=Không tạo được file trong thư mục "%1" vì thư mục có quá nhiều file

; *** Chung của bộ cài
ExitSetupTitle=Thoát bộ cài
ExitSetupMessage=Chưa cài xong. Nếu thoát bây giờ, chương trình sẽ không được cài.%n%nBạn có thể chạy lại bộ cài lúc khác để cài nốt.%n%nThoát bộ cài?
AboutSetupMenuItem=&Giới thiệu bộ cài...
AboutSetupTitle=Giới thiệu bộ cài
AboutSetupMessage=%1 phiên bản %2%n%3%n%nTrang chủ của %1:%n%4
AboutSetupNote=
TranslatorNote=

; *** Nút
ButtonBack=< &Quay lại
ButtonNext=&Tiếp >
ButtonInstall=&Cài đặt
ButtonOK=OK
ButtonCancel=Hủy
ButtonYes=&Có
ButtonYesToAll=Có với &tất cả
ButtonNo=&Không
ButtonNoToAll=K&hông với tất cả
ButtonFinish=&Xong
ButtonBrowse=&Chọn...
ButtonWizardBrowse=C&họn...
ButtonNewFolder=&Tạo thư mục mới

; *** Hộp chọn ngôn ngữ
SelectLanguageTitle=Chọn ngôn ngữ của bộ cài
SelectLanguageLabel=Chọn ngôn ngữ dùng trong lúc cài.

; *** Chữ chung của các trang
ClickNext=Bấm Tiếp để tiếp tục, hoặc Hủy để thoát bộ cài.
BeveledLabel=
BrowseDialogTitle=Chọn thư mục
BrowseDialogLabel=Chọn một thư mục trong danh sách dưới đây, rồi bấm OK.
NewFolderName=Thư mục mới

; *** Trang "Chào mừng"
WelcomeLabel1=Chào mừng bạn đến với bộ cài [name]
WelcomeLabel2=Bộ cài sẽ cài [name/ver] lên máy của bạn.%n%nNên đóng Revit và các chương trình khác trước khi tiếp tục.

; *** Trang "Mật khẩu"
WizardPassword=Mật khẩu
PasswordLabel1=Bộ cài này có mật khẩu.
PasswordLabel3=Hãy nhập mật khẩu rồi bấm Tiếp. Mật khẩu phân biệt chữ hoa và chữ thường.
PasswordEditLabel=&Mật khẩu:
IncorrectPassword=Mật khẩu không đúng. Hãy thử lại.

; *** Trang "Thỏa thuận"
WizardLicense=Thỏa thuận sử dụng
LicenseLabel=Hãy đọc thông tin quan trọng dưới đây trước khi tiếp tục.
LicenseLabel3=Hãy đọc thỏa thuận sử dụng dưới đây. Bạn phải đồng ý với thỏa thuận này mới cài tiếp được.
LicenseAccepted=Tôi &đồng ý
LicenseNotAccepted=Tôi &không đồng ý

; *** Trang "Thông tin"
WizardInfoBefore=Thông tin
InfoBeforeLabel=Hãy đọc thông tin quan trọng dưới đây trước khi tiếp tục.
InfoBeforeClickLabel=Khi sẵn sàng cài tiếp, bấm Tiếp.
WizardInfoAfter=Hướng dẫn dùng
InfoAfterLabel=Đã cài xong. Đọc hướng dẫn ngắn dưới đây để bắt đầu dùng.
InfoAfterClickLabel=Đọc xong, bấm Tiếp.

; *** Trang "Thông tin người dùng"
WizardUserInfo=Thông tin người dùng
UserInfoDesc=Hãy nhập thông tin của bạn.
UserInfoName=&Tên người dùng:
UserInfoOrg=&Tổ chức:
UserInfoSerial=&Số sê-ri:
UserInfoNameRequired=Bạn phải nhập tên.

; *** Trang "Chọn thư mục cài"
WizardSelectDir=Chọn thư mục cài
SelectDirDesc=Cài [name] vào đâu?
SelectDirLabel3=Bộ cài sẽ cài [name] vào thư mục sau.
SelectDirBrowseLabel=Bấm Tiếp để tiếp tục. Muốn chọn thư mục khác thì bấm Chọn.
DiskSpaceGBLabel=Cần ít nhất [gb] GB dung lượng trống.
DiskSpaceMBLabel=Cần ít nhất [mb] MB dung lượng trống.
CannotInstallToNetworkDrive=Bộ cài không cài được vào ổ mạng.
CannotInstallToUNCPath=Bộ cài không cài được vào đường dẫn UNC.
InvalidPath=Bạn phải nhập đường dẫn đầy đủ có ký tự ổ đĩa, ví dụ:%n%nC:\APP%n%nhoặc đường dẫn UNC dạng:%n%n\\máy-chủ\thư-mục-chia-sẻ
InvalidDrive=Ổ đĩa hoặc thư mục chia sẻ UNC bạn chọn không có hoặc không vào được. Hãy chọn chỗ khác.
DiskSpaceWarningTitle=Không đủ dung lượng
DiskSpaceWarning=Bộ cài cần ít nhất %1 KB dung lượng trống, nhưng ổ đã chọn chỉ còn %2 KB.%n%nBạn vẫn muốn tiếp tục?
DirNameTooLong=Tên thư mục hoặc đường dẫn quá dài.
InvalidDirName=Tên thư mục không hợp lệ.
BadDirName32=Tên thư mục không được có các ký tự sau:%n%n%1
DirExistsTitle=Thư mục đã có
DirExists=Thư mục:%n%n%1%n%nđã có. Bạn vẫn muốn cài vào thư mục này?
DirDoesntExistTitle=Thư mục chưa có
DirDoesntExist=Thư mục:%n%n%1%n%nchưa có. Bạn có muốn tạo thư mục này không?

; *** Trang "Chọn thành phần"
WizardSelectComponents=Chọn thành phần
SelectComponentsDesc=Cài những thành phần nào?
SelectComponentsLabel2=Tích các thành phần muốn cài, bỏ tích các thành phần không muốn cài. Chọn xong bấm Tiếp.
FullInstallation=Cài đầy đủ
CompactInstallation=Cài gọn
CustomInstallation=Tự chọn
NoUninstallWarningTitle=Thành phần đã có
NoUninstallWarning=Bộ cài thấy các thành phần sau đã cài trên máy:%n%n%1%n%nBỏ tích các thành phần này không gỡ chúng đi.%n%nBạn vẫn muốn tiếp tục?
ComponentSize1=%1 KB
ComponentSize2=%1 MB
ComponentsDiskSpaceGBLabel=Lựa chọn hiện tại cần ít nhất [gb] GB dung lượng.
ComponentsDiskSpaceMBLabel=Lựa chọn hiện tại cần ít nhất [mb] MB dung lượng.

; *** Trang "Chọn việc thêm"
WizardSelectTasks=Chọn việc thêm
SelectTasksDesc=Bộ cài làm thêm những việc nào?
SelectTasksLabel2=Chọn các việc thêm bạn muốn bộ cài làm khi cài [name], rồi bấm Tiếp.

; *** Trang "Thư mục trong menu Start"
WizardSelectProgramGroup=Chọn thư mục trong menu Start
SelectStartMenuFolderDesc=Đặt lối tắt của chương trình ở đâu?
SelectStartMenuFolderLabel3=Bộ cài sẽ tạo lối tắt của chương trình trong thư mục sau của menu Start.
SelectStartMenuFolderBrowseLabel=Bấm Tiếp để tiếp tục. Muốn chọn thư mục khác thì bấm Chọn.
MustEnterGroupName=Bạn phải nhập tên thư mục.
GroupNameTooLong=Tên thư mục hoặc đường dẫn quá dài.
InvalidGroupName=Tên thư mục không hợp lệ.
BadGroupName=Tên thư mục không được có các ký tự sau:%n%n%1
NoProgramGroupCheck2=&Không tạo thư mục trong menu Start

; *** Trang "Sẵn sàng cài"
WizardReady=Sẵn sàng cài
ReadyLabel1=Bộ cài đã sẵn sàng cài [name] lên máy của bạn.
ReadyLabel2a=Bấm Cài đặt để bắt đầu, hoặc Quay lại nếu muốn xem lại hay đổi lựa chọn.
ReadyLabel2b=Bấm Cài đặt để bắt đầu.
ReadyMemoUserInfo=Thông tin người dùng:
ReadyMemoDir=Thư mục cài:
ReadyMemoType=Kiểu cài:
ReadyMemoComponents=Thành phần đã chọn:
ReadyMemoGroup=Thư mục trong menu Start:
ReadyMemoTasks=Việc thêm:

; *** Tải file
DownloadingLabel2=Đang tải file...
ButtonStopDownload=&Dừng tải
StopDownload=Bạn có chắc muốn dừng tải?
ErrorDownloadAborted=Đã dừng tải
ErrorDownloadFailed=Tải không được: %1 %2
ErrorDownloadSizeFailed=Không lấy được dung lượng file: %1 %2
ErrorProgress=Tiến độ không hợp lệ: %1 trên %2
ErrorFileSize=Dung lượng file không đúng: cần %1, thấy %2

; *** Giải nén
ExtractingLabel=Đang giải nén file...
ButtonStopExtraction=&Dừng giải nén
StopExtraction=Bạn có chắc muốn dừng giải nén?
ErrorExtractionAborted=Đã dừng giải nén
ErrorExtractionFailed=Giải nén không được: %1

; *** Lỗi file nén
ArchiveIncorrectPassword=Mật khẩu không đúng
ArchiveIsCorrupted=File nén bị hỏng
ArchiveUnsupportedFormat=Không hỗ trợ kiểu file nén này

; *** Trang "Chuẩn bị cài"
WizardPreparing=Chuẩn bị cài
PreparingDesc=Bộ cài đang chuẩn bị cài [name] lên máy của bạn.
PreviousInstallNotCompleted=Lần cài hoặc gỡ một chương trình trước đó chưa xong. Bạn cần khởi động lại máy để hoàn tất việc đó.%n%nKhởi động lại xong, chạy lại bộ cài để cài [name].
CannotContinue=Bộ cài không tiếp tục được. Bấm Hủy để thoát.
ApplicationsFound=Các chương trình sau đang dùng file mà bộ cài cần cập nhật. Nên để bộ cài tự đóng các chương trình này.
ApplicationsFound2=Các chương trình sau đang dùng file mà bộ cài cần cập nhật. Nên để bộ cài tự đóng các chương trình này. Cài xong, bộ cài sẽ thử mở lại chúng.
CloseApplications=&Tự đóng các chương trình
DontCloseApplications=&Không đóng các chương trình
ErrorCloseApplications=Bộ cài không tự đóng được hết các chương trình. Trước khi tiếp tục, nên đóng mọi chương trình đang dùng file mà bộ cài cần cập nhật.
PrepareToInstallNeedsRestart=Bộ cài cần khởi động lại máy. Khởi động lại xong, chạy lại bộ cài để cài nốt [name].%n%nKhởi động lại ngay bây giờ?

; *** Trang "Đang cài"
WizardInstalling=Đang cài
InstallingLabel=Hãy chờ bộ cài cài [name] lên máy của bạn.

; *** Trang "Cài xong"
FinishedHeadingLabel=Đã cài [name/ver]
FinishedLabelNoIcons=Bộ cài đã cài xong [name] lên máy của bạn.
FinishedLabel=Bộ cài đã cài xong [name] lên máy của bạn. Bạn có thể mở chương trình bằng các lối tắt vừa tạo.
ClickFinish=Bấm Xong để đóng bộ cài.
FinishedRestartLabel=Để cài xong [name], bộ cài cần khởi động lại máy. Khởi động lại ngay bây giờ?
FinishedRestartMessage=Để cài xong [name], bộ cài cần khởi động lại máy.%n%nKhởi động lại ngay bây giờ?
ShowReadmeCheck=Có, tôi muốn xem file hướng dẫn
YesRadio=&Có, khởi động lại máy ngay
NoRadio=&Không, tôi sẽ tự khởi động lại sau
RunEntryExec=Chạy %1
RunEntryShellExec=Xem %1

; *** Cần đĩa tiếp theo
ChangeDiskTitle=Bộ cài cần đĩa tiếp theo
SelectDiskLabel2=Hãy đưa đĩa %1 vào rồi bấm OK.%n%nNếu file trên đĩa này nằm ở thư mục khác với thư mục dưới đây, hãy nhập đường dẫn đúng hoặc bấm Chọn.
PathLabel=Đường &dẫn:
FileNotInDir2=Không tìm thấy file "%1" trong "%2". Hãy đưa đúng đĩa vào hoặc chọn thư mục khác.
SelectDirectoryLabel=Hãy chỉ chỗ của đĩa tiếp theo.

; *** Trong lúc cài
SetupAborted=Chưa cài xong.%n%nHãy sửa lỗi rồi chạy lại bộ cài.
AbortRetryIgnoreSelectAction=Chọn cách xử lý
AbortRetryIgnoreRetry=&Thử lại
AbortRetryIgnoreIgnore=&Bỏ qua lỗi và tiếp tục
AbortRetryIgnoreCancel=Hủy cài đặt
RetryCancelSelectAction=Chọn cách xử lý
RetryCancelRetry=&Thử lại
RetryCancelCancel=Hủy

; *** Trạng thái
StatusClosingApplications=Đang đóng các chương trình...
StatusCreateDirs=Đang tạo thư mục...
StatusExtractFiles=Đang chép file...
StatusDownloadFiles=Đang tải file...
StatusCreateIcons=Đang tạo lối tắt...
StatusCreateIniEntries=Đang ghi file INI...
StatusCreateRegistryEntries=Đang ghi registry...
StatusRegisterFiles=Đang đăng ký file...
StatusSavingUninstall=Đang lưu thông tin gỡ cài đặt...
StatusRunProgram=Đang hoàn tất...
StatusRestartingApplications=Đang mở lại các chương trình...
StatusRollback=Đang hoàn lại các thay đổi...

; *** Lỗi khác
ErrorInternal2=Lỗi bên trong bộ cài: %1
ErrorFunctionFailedNoCode=%1 không thành công
ErrorFunctionFailed=%1 không thành công; mã %2
ErrorFunctionFailedWithMessage=%1 không thành công; mã %2.%n%3
ErrorExecutingProgram=Không chạy được file:%n%1

; *** Lỗi registry
ErrorRegOpenKey=Lỗi khi mở khóa registry:%n%1\%2
ErrorRegCreateKey=Lỗi khi tạo khóa registry:%n%1\%2
ErrorRegWriteKey=Lỗi khi ghi khóa registry:%n%1\%2

; *** Lỗi INI
ErrorIniEntry=Lỗi khi ghi vào file INI "%1".

; *** Lỗi chép file
FileAbortRetryIgnoreSkipNotRecommended=&Bỏ qua file này (không nên)
FileAbortRetryIgnoreIgnoreNotRecommended=&Bỏ qua lỗi và tiếp tục (không nên)
SourceIsCorrupted=File nguồn bị hỏng
SourceDoesntExist=Không có file nguồn "%1"
SourceVerificationFailed=Kiểm file nguồn không đạt: %1
VerificationSignatureDoesntExist=Không có file chữ ký "%1"
VerificationSignatureInvalid=File chữ ký "%1" không hợp lệ
VerificationKeyNotFound=File chữ ký "%1" dùng một khóa không rõ
VerificationFileNameIncorrect=Tên file không đúng
VerificationFileTagIncorrect=Nhãn của file không đúng
VerificationFileSizeIncorrect=Dung lượng file không đúng
VerificationFileHashIncorrect=Mã kiểm của file không đúng
ExistingFileReadOnly2=Không thay được file đang có vì file đó đặt chế độ chỉ đọc.
ExistingFileReadOnlyRetry=&Bỏ chế độ chỉ đọc rồi thử lại
ExistingFileReadOnlyKeepExisting=&Giữ file đang có
ErrorReadingExistingDest=Có lỗi khi đọc file đang có:
FileExistsSelectAction=Chọn cách xử lý
FileExists2=File đã có.
FileExistsOverwriteExisting=&Ghi đè file đang có
FileExistsKeepExisting=&Giữ file đang có
FileExistsOverwriteOrKeepAll=&Làm như vậy với các file trùng tiếp theo
ExistingFileNewerSelectAction=Chọn cách xử lý
ExistingFileNewer2=File đang có mới hơn file bộ cài định chép.
ExistingFileNewerOverwriteExisting=&Ghi đè file đang có
ExistingFileNewerKeepExisting=&Giữ file đang có (nên chọn)
ExistingFileNewerOverwriteOrKeepAll=&Làm như vậy với các file trùng tiếp theo
ErrorChangingAttr=Có lỗi khi đổi thuộc tính của file đang có:
ErrorCreatingTemp=Có lỗi khi tạo file trong thư mục đích:
ErrorReadingSource=Có lỗi khi đọc file nguồn:
ErrorCopying=Có lỗi khi chép file:
ErrorDownloading=Có lỗi khi tải file:
ErrorExtracting=Có lỗi khi giải nén:
ErrorReplacingExistingFile=Có lỗi khi thay file đang có:
ErrorRestartReplace=Thay file khi khởi động lại không được:
ErrorRenamingTemp=Có lỗi khi đổi tên file trong thư mục đích:
ErrorRegisterServer=Không đăng ký được DLL/OCX: %1
ErrorRegSvr32Failed=RegSvr32 không thành công, mã thoát %1
ErrorRegisterTypeLib=Không đăng ký được thư viện kiểu: %1

; *** Tên trong danh sách gỡ cài đặt
UninstallDisplayNameMark=%1 (%2)
UninstallDisplayNameMarks=%1 (%2, %3)
UninstallDisplayNameMark32Bit=32-bit
UninstallDisplayNameMark64Bit=64-bit
UninstallDisplayNameMarkAllUsers=Mọi người dùng
UninstallDisplayNameMarkCurrentUser=Người dùng hiện tại

; *** Lỗi sau khi cài
ErrorOpeningReadme=Có lỗi khi mở file hướng dẫn.
ErrorRestartingComputer=Bộ cài không khởi động lại máy được. Hãy tự khởi động lại.

; *** Gỡ cài đặt
UninstallNotFound=Không có file "%1". Không gỡ cài đặt được.
UninstallOpenError=Không mở được file "%1". Không gỡ cài đặt được
UninstallUnsupportedVer=File nhật ký gỡ cài đặt "%1" có định dạng trình gỡ này không đọc được. Không gỡ cài đặt được
UninstallUnknownEntry=Gặp mục lạ (%1) trong nhật ký gỡ cài đặt
ConfirmUninstall=Bạn có chắc muốn gỡ %1 không? Chỉ các file của add-in bị xóa; Claude Code và skill vẽ bạn tự thêm vẫn giữ nguyên.
UninstallOnlyOnWin64=Chỉ gỡ được bản cài này trên Windows 64-bit.
OnlyAdminCanUninstall=Chỉ người dùng có quyền quản trị mới gỡ được bản cài này.
UninstallStatusLabel=Hãy chờ trong lúc gỡ %1 khỏi máy.
UninstalledAll=Đã gỡ xong %1 khỏi máy.
UninstalledMost=Đã gỡ xong %1.%n%nMột vài thứ không xóa được, bạn có thể tự xóa.
UninstalledAndNeedsRestart=Để gỡ xong %1, cần khởi động lại máy.%n%nKhởi động lại ngay bây giờ?
UninstallDataCorrupted=File "%1" bị hỏng. Không gỡ cài đặt được

; *** Trong lúc gỡ
ConfirmDeleteSharedFileTitle=Xóa file dùng chung?
ConfirmDeleteSharedFile2=Hệ thống cho biết file dùng chung sau không còn chương trình nào dùng. Bạn có muốn xóa file này không?%n%nNếu vẫn còn chương trình dùng file này mà bạn xóa, chương trình đó có thể chạy sai. Nếu không chắc, chọn Không: để file lại trên máy không gây hại gì.
SharedFileNameLabel=Tên file:
SharedFileLocationLabel=Vị trí:
WizardUninstalling=Đang gỡ cài đặt
StatusUninstalling=Đang gỡ %1...

; *** Lý do chặn tắt máy
ShutdownBlockReasonInstallingApp=Đang cài %1.
ShutdownBlockReasonUninstallingApp=Đang gỡ %1.

[CustomMessages]

; *** Báo số phiên bản (CLAUDE.md, điểm "số phiên bản và bộ cài báo phiên bản", 15/12/2026)
SetupTitleVersioned=Cài đặt %1 %2
WelcomeVersionLine=Phiên bản %1, build ngày %2
WelcomeUpgradeLine=Đang cài: %1, sẽ nâng lên %2

; Câu chuẩn của Inno Setup (bộ cài này không dùng, dịch cho đủ).
NameAndVersion=%1 phiên bản %2
AdditionalIcons=Lối tắt thêm:
CreateDesktopIcon=Tạo lối tắt trên &màn hình nền
CreateQuickLaunchIcon=Tạo lối tắt &Quick Launch
ProgramOnTheWeb=%1 trên mạng
UninstallProgram=Gỡ %1
LaunchProgram=Mở %1
AssocFileExtension=&Gắn %1 với đuôi file %2
AssocingFileExtension=Đang gắn %1 với đuôi file %2...
AutoStartProgramGroupDescription=Khởi động cùng Windows:
AutoStartProgram=Tự mở %1
AddonHostProgramNotFound=Không tìm thấy %1 trong thư mục bạn chọn.%n%nBạn vẫn muốn tiếp tục?

; ---- Chữ riêng của bộ cài AIchatREVIT ----

; Trang chọn đời Revit.
RevitPageCaption=Chọn đời Revit
RevitPageDescription=Cài AIchatREVIT vào những đời Revit nào?
RevitPageSubCaption=Bộ cài đã dò các đời Revit trên máy và tích sẵn các đời tìm thấy. Mỗi đời nhận đúng bản add-in của nó. Bỏ tích đời bạn không muốn cài; tích thêm nếu Revit cài ở chỗ lạ mà bộ cài không thấy. Đời đã có AIchatREVIT luôn được cập nhật cùng.
RevitPageNoneFound=Bộ cài không tìm thấy Revit 2024, 2025, 2026 hay 2027 trên máy này. AIchatREVIT chỉ chạy trên các đời đó (không hỗ trợ Revit 2023 trở về trước). Nếu Revit cài ở chỗ lạ, hãy tự tích đời Revit của bạn; nếu chưa cài Revit, bấm Hủy và cài Revit trước.
RevitFound=đã tìm thấy
RevitPreviouslyInstalled=đã có AIchatREVIT, sẽ cập nhật
RevitNotFound=không thấy trên máy
RevitNoneSelected=Hãy tích ít nhất một đời Revit để cài AIchatREVIT.
RevitNoneFoundSilent=Không tìm thấy Revit 2024, 2025, 2026 hay 2027 trên máy này, nên không cài gì. Cài Revit trước, hoặc chạy lại bộ cài và tự tích đời Revit của bạn.
RevitParamInvalid=Tham số /REVIT có đời không hỗ trợ: "%1". Chỉ nhận 2024, 2025, 2026, 2027 (ví dụ /REVIT=2024,2025).
RevitRunning=Revit đang mở. Hãy lưu công việc và đóng mọi cửa sổ Revit, rồi bấm Thử lại.%n%nBấm Hủy để dừng cài đặt (chưa có gì bị thay đổi).
RevitRunningStop=Revit đang mở nên chưa cài được (file của add-in đang bị Revit giữ). Hãy lưu công việc, đóng Revit rồi chạy lại bộ cài.
RevitRunningUninstall=Revit đang mở nên chưa gỡ được AIchatREVIT (file của add-in đang bị Revit giữ). Hãy lưu công việc và đóng mọi cửa sổ Revit, rồi bấm Thử lại.%n%nBấm Hủy để dừng gỡ cài đặt.
ReadyMemoRevit=Chép add-in AIchatREVIT vào:
ReadyMemoKeep=Không đụng tới Claude Code, skill vẽ bạn tự thêm và dữ liệu của bạn.

; Trang Claude Code (chỉ hiện khi chưa tìm thấy Claude Code trên máy).
ClaudePageCaption=Cài Claude Code
ClaudePageDescription=Chưa thấy Claude Code trên máy này
ClaudePageText=Để dùng AIchatREVIT, máy cần cài Claude Code và đăng nhập tài khoản Claude trả phí. Claude Code là phần mềm của Anthropic, cài riêng; bộ cài này không chứa và không tự tải Claude Code. Bạn tự đăng nhập Claude Code bằng tài khoản Claude trả phí của mình (Pro, Max…).%n%nCách cài bằng trình cài chính thức của Anthropic: mở PowerShell (bấm Start, gõ PowerShell, Enter), dán lệnh dưới đây rồi Enter. Không cần quyền quản trị.%n%nBạn có thể bấm Tiếp để cài AIchatREVIT trước và cài Claude Code sau; khi đó trong Revit, khung chat sẽ nhắc lại cách cài.
ClaudeInstallCommand=irm https://claude.ai/install.ps1 | iex
ClaudeGuideUrl=https://code.claude.com/docs/en/setup
ClaudeOpenGuideButton=Mở trang hướng dẫn cài Claude Code
ClaudeRecheckButton=Kiểm lại
ClaudeStatusFound=Đã thấy Claude Code trên máy. Bấm Tiếp.
ClaudeStatusMissing=Vẫn chưa thấy Claude Code. Cài xong thì bấm Kiểm lại, hoặc bấm Tiếp để bỏ qua.

; Trang dữ liệu gửi cho chủ plugin (quản lý thiết bị, docs/quan-ly-thiet-bi/spec.md mục 12). %1 là tên máy, %2 là tên tài khoản Windows.
DataPageCaption=Dữ liệu add-in gửi cho chủ plugin
DataPageDescription=Đọc rồi tích "Tôi đồng ý" để cài tiếp
DataPageSubCaption=AIchatREVIT cần được chủ plugin kích hoạt cho từng máy. Khi đó add-in gửi một ít thông tin máy lên Google Sheet riêng của chủ plugin:
DataPageText=Thông tin được gửi:%n- mã máy (chuỗi băm từ mã Windows, không đọc ngược ra được);%n- tên máy: %1;%n- tên tài khoản Windows, ghi nguyên văn: %2;%n- các đời Revit có add-in, phiên bản add-in, số phiên bản Claude Code.%nTên máy và tên tài khoản Windows thường có họ tên của bạn.%n%nKhông gửi: nội dung chat, tài khoản, email hay gói Claude, tên file hay đường dẫn dự án Revit, dữ liệu mô hình. Nội dung chat chỉ đi tới Anthropic qua Claude Code.%n%nGửi lúc nào: khi mở Revit, mỗi giờ khi Revit đang mở, khi bạn bấm các nút kích hoạt trong khung chat, và một lần khi gỡ cài đặt (báo "đã gỡ"). Để làm gì: kích hoạt máy, thời hạn sử dụng, báo có phiên bản mới. Ai xem: chỉ chủ plugin. Muốn xoá dữ liệu này, hãy nhắn chủ plugin kèm mã máy (xem trong khung chat hoặc mục Giới thiệu trong Cài đặt).%n%nBản add-in chưa nối máy chủ quản lý thì không gửi gì.
; Cùng trang cho bản có bước key cài đặt (docs/key-cai-dat/cho-duyet.md, bảng b): thêm việc gửi lúc cài.
DataPageTextKey=Thông tin được gửi:%n- mã máy (chuỗi băm từ mã Windows, không đọc ngược ra được);%n- tên máy: %1;%n- tên tài khoản Windows, ghi nguyên văn: %2;%n- các đời Revit có add-in, phiên bản add-in, số phiên bản Claude Code.%nTên máy và tên tài khoản Windows thường có họ tên của bạn.%n%nKhông gửi: nội dung chat, tài khoản, email hay gói Claude, tên file hay đường dẫn dự án Revit, dữ liệu mô hình. Nội dung chat chỉ đi tới Anthropic qua Claude Code.%n%nGửi lúc nào: khi cài đặt lần đầu (để chủ plugin cấp key cài đặt, qua email), khi mở Revit, mỗi giờ khi Revit đang mở, khi bạn bấm các nút kích hoạt trong khung chat, và một lần khi gỡ cài đặt. Để làm gì: cấp key cài đặt, kích hoạt máy, thời hạn sử dụng, báo có phiên bản mới. Ai xem: chỉ chủ plugin. Muốn xoá dữ liệu này, hãy nhắn chủ plugin kèm mã máy (xem trong khung chat hoặc mục Giới thiệu trong Cài đặt).%n%nBản add-in chưa nối máy chủ quản lý thì không gửi gì.
DataAgree=Tôi đồng ý
DataAgreeRequired=Hãy đọc trang này và tích "Tôi đồng ý" để cài tiếp. Không đồng ý thì bấm Hủy.

; Trang nhập key cài đặt (chỉ bản chính thức). Câu chữ đúng bảng (b) của docs/key-cai-dat/cho-duyet.md; lỗi mã ngoại tuyến, máy chủ
; bận, không đọc được mã máy và chưa nối máy chủ dùng lại câu của khung chat (DeviceTexts). Tên và số liên hệ không viết ở đây.
KeyContactBoth=%1 qua Zalo / số điện thoại: %2
KeyContactPhone=Zalo / số điện thoại: %1
KeyPageCaption=Nhập key cài đặt
KeyPageDescription=Lần cài đầu trên máy này cần key do chủ plugin gửi
KeyGuide=Bộ cài đã gửi yêu cầu cho chủ plugin. Hãy liên hệ %1, đọc mã máy bên dưới để nhận key. Bạn có thể đóng bộ cài và mở lại sau, key không đổi.
KeyMachineLabel=Mã máy:
KeyLabel=Key cài đặt:
KeyCopyButton=Chép mã máy
KeyResendButton=Gửi lại yêu cầu
KeyRetryButton=Thử lại
KeySending=Đang gửi yêu cầu…
KeySentBefore=Yêu cầu đã được gửi trước đó.
KeyNotSent=Chưa gửi được thông báo cho chủ plugin. Hãy liên hệ %1 và đọc mã máy.
KeyBadFormat=Key không đúng dạng CD-XXXX-XXXX-XXXX-XXXX.
KeyWrong=Key không đúng.
KeyTooMany=Bạn đã thử quá nhiều lần. Đợi một giờ rồi thử lại.
KeyNoNetwork=Không kết nối được máy chủ quản lý. Kiểm tra mạng rồi bấm Thử lại, hoặc liên hệ %1 để nhận mã cài không cần mạng.
KeyServerNotReady=Máy chủ quản lý chưa sẵn sàng. Liên hệ %1.
KeyMachineDisabled=Máy này đang bị tạm khoá. Liên hệ %1.
KeyHelperFailed=Không kiểm tra được key trên máy này (có thể phần mềm diệt virus đã chặn). Liên hệ %1.
KeySilentMissing=Lần cài đầu cần /KEYCAI. Chưa cài gì.
KeyServerBusy=Máy chủ quản lý đang bận hoặc đã nhận quá nhiều yêu cầu. Thử lại sau ít phút.
KeyOfflineInvalid=Mã ngoại tuyến không hợp lệ. Dán đủ cả mã (bắt đầu bằng AICR1.).
KeyOfflineExpired=Mã ngoại tuyến đã hết hiệu lực. Xin chủ plugin mã mới.
KeyOfflineOld=Mã ngoại tuyến này cũ hơn trạng thái máy đang có nên không dùng.
KeyWrongMachine=Mã này là của máy khác.
KeyNoMachineCode=Không đọc được mã máy.
KeyNotConnected=Bản này chưa nối máy chủ quản lý thiết bị.
