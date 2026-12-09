using System;
using System.IO;
using System.Text;

namespace AIchatREVIT.Device
{
    /// <summary>
    /// Mã máy của máy này: từ <c>MachineGuid</c> của Windows (giao-thuc.md mục 6); không đọc được thì dùng mã ngẫu nhiên lưu
    /// trong thư mục người dùng (ke-hoach.md mục 5, dự phòng: mất khi xoá hồ sơ người dùng, khi đó máy thành dòng mới).
    /// </summary>
    public static class MachineIdentity
    {
        public const string FallbackFileName = "ma-du-phong.txt";

        /// <param name="machineGuid">Giá trị đọc ở registry (null khi không đọc được).</param>
        /// <param name="fallbackFolder">Thư mục <c>thiet-bi</c> của add-in.</param>
        /// <returns>Mã máy, hoặc null khi cả hai cách đều hỏng.</returns>
        public static string? Resolve(string? machineGuid, string? fallbackFolder)
        {
            string? code = MachineCode.FromMachineGuid(machineGuid);
            if (code != null || string.IsNullOrEmpty(fallbackFolder))
            {
                return code;
            }

            try
            {
                string path = Path.Combine(fallbackFolder, FallbackFileName);
                if (File.Exists(path))
                {
                    var info = new FileInfo(path);
                    if (info.Length <= 200)
                    {
                        string saved = File.ReadAllText(path, Encoding.ASCII).Trim();
                        if (Guid.TryParse(saved, out _))
                        {
                            return MachineCode.FromMachineGuid(saved);
                        }
                    }
                }

                Directory.CreateDirectory(fallbackFolder);
                string fresh = Guid.NewGuid().ToString("D");
                File.WriteAllText(path, fresh, Encoding.ASCII);
                return MachineCode.FromMachineGuid(fresh);
            }
            catch (Exception)
            {
                return null;
            }
        }
    }
}
