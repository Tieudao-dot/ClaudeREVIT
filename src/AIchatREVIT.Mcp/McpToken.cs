using System;
using System.Security.Cryptography;
using System.Text;

namespace AIchatREVIT.Mcp
{
    /// <summary>
    /// Mã Bearer của một phiên Revit: 32 byte ngẫu nhiên mật mã (<see cref="RandomNumberGenerator"/>), viết dạng base64url.
    /// Sinh mới mỗi lần Revit khởi động, chỉ nằm trong bộ nhớ và file cấu hình MCP (xoá khi Revit đóng). Không ghi ra
    /// nhật ký hay giao diện.
    /// </summary>
    public sealed class McpToken
    {
        private readonly byte[] _bytes;

        private McpToken(string value)
        {
            Value = value;
            _bytes = Encoding.ASCII.GetBytes(value);
        }

        /// <summary>Giá trị mã (chỉ dùng để ghi file cấu hình cho Claude Code).</summary>
        public string Value { get; }

        public static McpToken Generate()
        {
            var bytes = new byte[32];
            using (RandomNumberGenerator rng = RandomNumberGenerator.Create())
            {
                rng.GetBytes(bytes);
            }

            string text = Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
            return new McpToken(text);
        }

        /// <summary>Dùng mã có sẵn (test).</summary>
        public static McpToken FromValue(string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                throw new ArgumentException("Mã rỗng.", nameof(value));
            }

            foreach (char c in value)
            {
                if (c <= ' ' || c > '~')
                {
                    throw new ArgumentException("Mã chỉ gồm ký tự ASCII nhìn thấy.", nameof(value));
                }
            }

            return new McpToken(value);
        }

        /// <summary>
        /// So mã nhận được với mã của phiên. Thời gian so không phụ thuộc vị trí ký tự sai đầu tiên (không lộ mã qua thời
        /// gian phản hồi); chỉ độ dài có thể lộ, mà độ dài thì cố định.
        /// </summary>
        public bool Matches(string? candidate)
        {
            if (candidate == null)
            {
                return false;
            }

            byte[] other = Encoding.UTF8.GetBytes(candidate);
            int difference = other.Length ^ _bytes.Length;
            for (int i = 0; i < _bytes.Length; i++)
            {
                byte b = i < other.Length ? other[i] : (byte)0;
                difference |= b ^ _bytes[i];
            }

            return difference == 0;
        }

        /// <summary>Không bao giờ in mã.</summary>
        public override string ToString() => "McpToken(***)";
    }
}
