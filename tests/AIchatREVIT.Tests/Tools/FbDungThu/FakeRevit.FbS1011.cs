using System.Collections.Generic;
using System.Linq;
using AIchatREVIT.Tools.Core;

namespace AIchatREVIT.Tests.Tools
{
    /// <summary>Lỗi dùng thử S10: phần giả, theo <c>RevitWriter.QueueStairsFollowUp</c> / <c>RemoveOwnRailings</c> của bản Revit thật.</summary>
    internal sealed partial class FakeRevit
    {
        /// <summary>Revit không cho scope cầu thang chạy trong TransactionGroup: việc gỡ không chung được một bước Ctrl+Z.</summary>
        public bool FbStairsNoGroup { get; set; }

        /// <summary>Revit từ chối gỡ lan can.</summary>
        public bool FbRailingRemovalFails { get; set; }

        /// <summary>Lan can có từ trước mà <c>GetAssociatedRailings</c> vẫn kể vào cầu thang mới (thử hàng rào "chụp trước").</summary>
        public List<long> FbAlsoAssociated { get; } = new List<long>();

        private HashSet<long> FbS10RailingIds() => new HashSet<long>(ElementsOf("Railings").Select(e => e.Id));

        private void FbS10RemoveRailings(FakeElement stairs, StairsRequest request, CreatedStairs result, HashSet<long> before)
        {
            if (!request.RemoveRailings || FbRailingRemovalFails || (FbStairsNoGroup && !InGroup))
            {
                return;
            }

            List<long> associated = ElementsOf("Railings").Where(e => e.HostId == stairs.Id).Select(e => e.Id).Concat(FbAlsoAssociated).ToList();
            var own = new HashSet<long>(StairsRailingCleanup.Plan(associated, before));
            result.RailingsRemoved = _elements.RemoveAll(e => own.Contains(e.Id));
        }
    }
}
