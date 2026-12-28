using System;
using System.IO;
using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using AIchatREVIT.Agent.Processes;
using AIchatREVIT.Tools.Core;

namespace AIchatREVIT.Addin.Commands
{
    /// <summary>
    /// Đợt nâng cấp 2, bước M2: nút "Thư mục xuất" trên tab AIchatREVIT. Mở thư mục gốc của mọi lần xuất
    /// (<c>Documents\AIchatREVIT\Xuat</c>, tạo nếu chưa có) bằng Explorer của Windows, qua chỗ gọi tiến trình đã được phép
    /// (<see cref="SystemProcessLauncher"/>). Kiểm đường dẫn bằng <see cref="SafePaths"/> như lệnh xuất; không bao giờ tự mở file
    /// vừa xuất. Không đọc, không ghi mô hình.
    /// </summary>
    [Transaction(TransactionMode.ReadOnly)]
    public sealed class OpenExportFolderCommand : IExternalCommand
    {
        private const string Heading = "Thư mục xuất";

        /// <summary>Chữ khách thấy khi thư mục xuất không dùng được (cùng các trường hợp lệnh xuất từ chối).</summary>
        private const string UnsafeFolder = "Không mở được thư mục xuất: không tìm thấy thư mục Documents, Documents nằm trên ổ mạng, "
            + "hoặc trong thư mục AIchatREVIT có lối tắt. Mình chỉ xuất file vào Documents\\AIchatREVIT\\Xuat trên máy này.";

        public Result Execute(ExternalCommandData commandData, ref string message, ElementSet elements)
        {
            try
            {
                // Cùng gốc với RevitBackend.ExportBaseFolder (Documents của người dùng Windows); add-in chỉ tạo RevitBackend ở McpHost.
                var locations = new ExportLocations(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments));
                if (string.IsNullOrWhiteSpace(locations.BaseFolder)
                    || SafePaths.Problem(locations.BaseFolder, locations.Root, out string _, checkRootForLink: false) != null)
                {
                    ChatNotice.Show(commandData.Application, Heading, UnsafeFolder); // thẻ trong khung chat (đợt LV1-TB)
                    return Result.Succeeded;
                }

                Directory.CreateDirectory(locations.Root);

                // Giữ thư mục trong lúc mở (Files/PathPin.cs): thư mục bị tráo đúng lúc thì không mở.
                using (IDisposable? hold = locations.HoldRoot())
                {
                    if (hold == null)
                    {
                        ChatNotice.Show(commandData.Application, Heading, UnsafeFolder);
                        return Result.Succeeded;
                    }

                    string explorer = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe");
                    using (IChildProcess process = new SystemProcessLauncher().Start(new ProcessStartSpec(explorer, new[] { locations.Root }) { Interactive = true }))
                    {
                        // Không chờ Explorer: chỉ mở cửa sổ thư mục rồi trả quyền cho Revit.
                    }
                }
            }
            catch (Exception ex)
            {
                ChatNotice.Show(commandData.Application, Heading, "Không mở được thư mục xuất: " + ex.GetType().Name + ": " + ex.Message);
            }

            return Result.Succeeded;
        }
    }
}
