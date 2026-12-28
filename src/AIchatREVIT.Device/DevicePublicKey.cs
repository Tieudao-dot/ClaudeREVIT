using System;
using System.Security.Cryptography;
using System.Text;
using AIchatREVIT.Json;

namespace AIchatREVIT.Device
{
    /// <summary>
    /// Khoá công khai RSA 2048 bit của máy chủ quản lý, dạng <c>{"Modulus":"…","Exponent":"AQAB"}</c> (giao-thuc.md mục 4.2).
    /// Không dùng PEM: <c>ImportFromPem</c> / <c>ImportSubjectPublicKeyInfo</c> không có trên .NET Framework 4.8 và .NET Standard 2.0.
    /// </summary>
    public sealed class DevicePublicKey
    {
        /// <summary>RSA 2048 bit: modulus đúng 256 byte (số kỹ thuật của giao thức).</summary>
        public const int ModulusBytes = 256;

        private readonly byte[] _modulus;
        private readonly byte[] _exponent;

        private DevicePublicKey(byte[] modulus, byte[] exponent)
        {
            _modulus = modulus;
            _exponent = exponent;
            Fingerprint = ComputeFingerprint(modulus);
        }

        /// <summary>Dấu vân tay để chủ dự án đối chiếu với Sheet: 16 hex đầu (chữ hoa) của SHA-256 các byte Modulus, nhóm 4.</summary>
        public string Fingerprint { get; }

        /// <summary>Đọc dòng khoá công khai. Sai dạng, không phải 2048 bit, hay số mũ lạ thì trả false.</summary>
        public static bool TryParse(string? json, out DevicePublicKey? key)
        {
            key = null;
            if (string.IsNullOrWhiteSpace(json) || !JsonParser.TryParse(json, 4096, out JsonValue root) || root.Kind != JsonKind.Object)
            {
                return false;
            }

            byte[]? modulus = FromBase64(root["Modulus"].AsString);
            byte[]? exponent = FromBase64(root["Exponent"].AsString);
            if (modulus == null || exponent == null || modulus.Length != ModulusBytes || (modulus[0] & 0x80) == 0
                || exponent.Length == 0 || exponent.Length > 4 || exponent[0] == 0 || (exponent[exponent.Length - 1] & 1) == 0)
            {
                return false;
            }

            key = new DevicePublicKey(modulus, exponent);
            return true;
        }

        /// <summary>
        /// Kiểm chữ ký RSASSA-PKCS1-v1_5 SHA-256 trên các byte ASCII của đúng chuỗi <paramref name="signedText"/> (chuỗi base64
        /// <c>noiDung</c>, chưa giải mã), giao-thuc.md mục 4.
        /// </summary>
        public bool Verify(string signedText, string signatureBase64)
        {
            if (signedText == null || signatureBase64 == null)
            {
                return false;
            }

            byte[]? signature = FromBase64(signatureBase64);
            if (signature == null || signature.Length != ModulusBytes)
            {
                return false;
            }

            try
            {
                using (RSA rsa = RSA.Create())
                {
                    rsa.ImportParameters(new RSAParameters { Modulus = (byte[])_modulus.Clone(), Exponent = (byte[])_exponent.Clone() });
                    return rsa.VerifyData(Encoding.ASCII.GetBytes(signedText), signature, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
                }
            }
            catch (CryptographicException)
            {
                return false;
            }
        }

        internal static string ComputeFingerprint(byte[] modulus)
        {
            byte[] hash;
            using (SHA256 sha = SHA256.Create())
            {
                hash = sha.ComputeHash(modulus);
            }

            string hex = BitConverter.ToString(hash, 0, 8).Replace("-", string.Empty);
            return hex.Substring(0, 4) + "-" + hex.Substring(4, 4) + "-" + hex.Substring(8, 4) + "-" + hex.Substring(12, 4);
        }

        private static byte[]? FromBase64(string? text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return null;
            }

            try
            {
                return Convert.FromBase64String(text);
            }
            catch (FormatException)
            {
                return null;
            }
        }
    }
}
