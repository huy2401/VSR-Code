using System.Security.Cryptography;
using System.Text;

namespace VSRAuto.Tasks;

/// <summary>Mã hóa mật khẩu/token API bằng Windows DPAPI theo tài khoản Windows hiện tại.</summary>
public static class SecretProtector
{
    private static readonly byte[] Entropy = Encoding.UTF8.GetBytes("VSRAuto.ApiSecret.v1");

    public static string Protect(string plain) => string.IsNullOrEmpty(plain)
        ? string.Empty
        : Convert.ToBase64String(ProtectedData.Protect(Encoding.UTF8.GetBytes(plain), Entropy, DataProtectionScope.CurrentUser));

    public static string Unprotect(string protectedValue)
    {
        if (string.IsNullOrEmpty(protectedValue)) return string.Empty;
        try { return Encoding.UTF8.GetString(ProtectedData.Unprotect(Convert.FromBase64String(protectedValue), Entropy, DataProtectionScope.CurrentUser)); }
        catch (CryptographicException) { throw new InvalidOperationException("Không giải mã được mật khẩu API (lưu bởi tài khoản Windows khác?). Nhập lại mật khẩu cho tác vụ."); }
    }
}
