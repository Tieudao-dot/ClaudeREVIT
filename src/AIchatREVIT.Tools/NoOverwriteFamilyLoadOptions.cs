using Autodesk.Revit.DB;

namespace AIchatREVIT.Tools
{
    /// <summary>
    /// Đợt nâng cấp 2, bước M5: cách nạp family không bao giờ ghi đè. Family cùng tên đã có trong dự án thì Revit không nạp lại
    /// (lớp lệnh đã chặn trước; đây là lớp chặn thứ hai). Family lồng dùng chung (shared) đã có thì giữ bản trong dự án, không ghi
    /// đè giá trị tham số.
    /// </summary>
    internal sealed class NoOverwriteFamilyLoadOptions : IFamilyLoadOptions
    {
        public bool OnFamilyFound(bool familyInUse, out bool overwriteParameterValues)
        {
            overwriteParameterValues = false;
            return false;
        }

        public bool OnSharedFamilyFound(Family sharedFamily, bool familyInUse, out FamilySource source, out bool overwriteParameterValues)
        {
            source = FamilySource.Project;
            overwriteParameterValues = false;
            return true;
        }
    }
}
