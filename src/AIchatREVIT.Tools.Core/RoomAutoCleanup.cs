using System.Collections.Generic;
using System.Linq;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>
    /// Lỗi dùng thử S9 (chủ dự án chốt 24/12/2026): <c>create_rooms auto</c> giữ phòng hợp lệ, bỏ riêng phòng diện tích 0. Phần quyết
    /// định thuần: bỏ phòng nào, phòng giữ lại mang số nào.
    /// </summary>
    public sealed class RoomAutoCleanup
    {
        private RoomAutoCleanup(IReadOnlyList<long> remove, IReadOnlyList<KeyValuePair<long, string>> renumber)
        {
            Remove = remove;
            Renumber = renumber;
        }

        /// <summary>Id phòng cần bỏ: CHỈ phòng vừa do lệnh sinh ra và có diện tích 0.</summary>
        public IReadOnlyList<long> Remove { get; }

        /// <summary>Phòng giữ lại phải đổi số (để dãy số không thủng), theo đúng thứ tự phải đặt.</summary>
        public IReadOnlyList<KeyValuePair<long, string>> Renumber { get; }

        /// <param name="made">Phòng Revit vừa trả về.</param>
        /// <param name="existedBefore">Id phòng đã có TRƯỚC khi tạo: không bao giờ bị bỏ hay đổi số.</param>
        public static RoomAutoCleanup Plan(IReadOnlyList<Nc1CreatedRoom> made, ICollection<long> existedBefore)
        {
            List<Nc1CreatedRoom> fresh = made.Where(r => !existedBefore.Contains(r.Id)).OrderBy(r => r.Id).ToList();
            List<long> remove = fresh.Where(r => r.Area <= 0).Select(r => r.Id).ToList();
            var renumber = new List<KeyValuePair<long, string>>();
            if (remove.Count > 0)
            {
                List<Nc1CreatedRoom> kept = fresh.Where(r => r.Area > 0).ToList();
                for (int i = 0; i < kept.Count; i++)
                {
                    // fresh[i].Number: số Revit cấp thứ i trong lần này; phòng giữ thứ i lấy số đó.
                    if (kept[i].Number != fresh[i].Number)
                    {
                        renumber.Add(new KeyValuePair<long, string>(kept[i].Id, fresh[i].Number));
                    }
                }
            }

            return new RoomAutoCleanup(remove, renumber);
        }
    }

    /// <summary>Kết quả tạo phòng tự động: phòng còn lại và số vùng bị bỏ.</summary>
    public sealed class AutoRooms
    {
        public AutoRooms(IReadOnlyList<Nc1CreatedRoom> rooms, int skipped)
        {
            Rooms = rooms;
            Skipped = skipped;
        }

        public IReadOnlyList<Nc1CreatedRoom> Rooms { get; }

        public int Skipped { get; }
    }
}
