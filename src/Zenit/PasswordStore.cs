using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;

namespace Zenit;

public sealed class PasswordEntry
{
    public string Origin { get; set; } = string.Empty;
    public string Username { get; set; } = string.Empty;
    /// <summary>DPAPI (Windows) ile korunan parola; Base64.</summary>
    public string PasswordProtected { get; set; } = string.Empty;
    public DateTime UpdatedUtc { get; set; } = DateTime.UtcNow;
}

/// <summary>
/// Yerel parola yöneticisi: oturum açma bilgilerini kullanıcı profilinde saklar.
/// Parola alanı Windows DPAPI ile korunur (aynı Windows kullanıcısı dışından okunamaz).
/// </summary>
public static class PasswordStore
{
    private static readonly List<PasswordEntry> _items = new();
    private static bool _loaded;

    public static event Action? Changed;

    private static string StorePath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "Zenit",
        "passwords.json");

    private static void EnsureLoaded()
    {
        if (_loaded)
        {
            return;
        }

        _loaded = true;
        try
        {
            if (!File.Exists(StorePath))
            {
                return;
            }

            var items = JsonSerializer.Deserialize<List<PasswordEntry>>(File.ReadAllText(StorePath));
            if (items is not null)
            {
                foreach (var item in items)
                {
                    if (string.IsNullOrWhiteSpace(item.Origin) || string.IsNullOrWhiteSpace(item.Username))
                    {
                        continue;
                    }

                    item.Origin = NormalizeOrigin(item.Origin);
                    _items.Add(item);
                }
            }
        }
        catch
        {
            // Bozuk dosya
        }
    }

    public static IReadOnlyList<PasswordEntry> All()
    {
        EnsureLoaded();
        return _items
            .OrderBy(x => x.Origin, StringComparer.OrdinalIgnoreCase)
            .ThenBy(x => x.Username, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public static IReadOnlyList<(string Username, string Password)> FindForOrigin(string origin)
    {
        EnsureLoaded();
        origin = NormalizeOrigin(origin);
        var result = new List<(string Username, string Password)>();
        foreach (var item in _items.Where(x => string.Equals(x.Origin, origin, StringComparison.OrdinalIgnoreCase)))
        {
            var pwd = Unprotect(item.PasswordProtected);
            if (pwd is not null)
            {
                result.Add((item.Username, pwd));
            }
        }
        return result;
    }

    public static void Save(string origin, string username, string password)
    {
        if (string.IsNullOrWhiteSpace(origin) || string.IsNullOrWhiteSpace(username))
        {
            return;
        }

        EnsureLoaded();
        origin = NormalizeOrigin(origin);
        username = username.Trim();

        var protectedPwd = Protect(password ?? string.Empty);
        var existing = _items.FirstOrDefault(x =>
            string.Equals(x.Origin, origin, StringComparison.OrdinalIgnoreCase) &&
            string.Equals(x.Username, username, StringComparison.Ordinal));

        if (existing is not null)
        {
            existing.PasswordProtected = protectedPwd;
            existing.UpdatedUtc = DateTime.UtcNow;
        }
        else
        {
            _items.Add(new PasswordEntry
            {
                Origin = origin,
                Username = username,
                PasswordProtected = protectedPwd,
                UpdatedUtc = DateTime.UtcNow,
            });
        }

        Persist();
        Changed?.Invoke();
    }

    public static void Remove(string origin, string username)
    {
        EnsureLoaded();
        origin = NormalizeOrigin(origin);
        var removed = _items.RemoveAll(x =>
            string.Equals(x.Origin, origin, StringComparison.OrdinalIgnoreCase) &&
            string.Equals(x.Username, username, StringComparison.Ordinal));
        if (removed > 0)
        {
            Persist();
            Changed?.Invoke();
        }
    }

    public static void Clear()
    {
        EnsureLoaded();
        if (_items.Count == 0)
        {
            return;
        }

        _items.Clear();
        Persist();
        Changed?.Invoke();
    }

    public static string NormalizeOrigin(string? origin)
    {
        if (string.IsNullOrWhiteSpace(origin))
        {
            return string.Empty;
        }

        if (Uri.TryCreate(origin, UriKind.Absolute, out var uri))
        {
            return uri.Scheme + "://" + uri.Host + (uri.IsDefaultPort ? string.Empty : ":" + uri.Port);
        }

        return origin.Trim();
    }

    public static int Count
    {
        get
        {
            EnsureLoaded();
            return _items.Count;
        }
    }

    private static void Persist()
    {
        try
        {
            Storage.WriteAtomic(StorePath, JsonSerializer.Serialize(_items));
        }
        catch
        {
            // Yazılamadı
        }
    }

    private static string Protect(string plain)
    {
        try
        {
            var data = Encoding.UTF8.GetBytes(plain);
            var protectedBytes = DpapiProtect(data);
            if (protectedBytes is not null)
            {
                return "dpapi:" + Convert.ToBase64String(protectedBytes);
            }
        }
        catch
        {
            // DPAPI yoksa düz base64 (yalnızca gizleme, güçlü koruma değil)
        }

        return "b64:" + Convert.ToBase64String(Encoding.UTF8.GetBytes(plain));
    }

    private static string? Unprotect(string? stored)
    {
        if (string.IsNullOrEmpty(stored))
        {
            return string.Empty;
        }

        try
        {
            if (stored.StartsWith("dpapi:", StringComparison.Ordinal))
            {
                var bytes = Convert.FromBase64String(stored["dpapi:".Length..]);
                var plain = DpapiUnprotect(bytes);
                return plain is null ? null : Encoding.UTF8.GetString(plain);
            }

            if (stored.StartsWith("b64:", StringComparison.Ordinal))
            {
                return Encoding.UTF8.GetString(Convert.FromBase64String(stored["b64:".Length..]));
            }

            // Eski düz değer
            return stored;
        }
        catch
        {
            return null;
        }
    }

    // --- Windows DPAPI (CryptProtectData / CryptUnprotectData) ---

    private static byte[]? DpapiProtect(byte[] data)
    {
        if (!OperatingSystem.IsWindows())
        {
            return null;
        }

        var blobIn = new DATA_BLOB();
        var blobOut = new DATA_BLOB();
        try
        {
            blobIn.cbData = data.Length;
            blobIn.pbData = Marshal.AllocHGlobal(data.Length);
            Marshal.Copy(data, 0, blobIn.pbData, data.Length);

            if (!CryptProtectData(ref blobIn, "Zenit", IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, 0, ref blobOut))
            {
                return null;
            }

            var result = new byte[blobOut.cbData];
            Marshal.Copy(blobOut.pbData, result, 0, blobOut.cbData);
            return result;
        }
        finally
        {
            if (blobIn.pbData != IntPtr.Zero) Marshal.FreeHGlobal(blobIn.pbData);
            if (blobOut.pbData != IntPtr.Zero) Marshal.FreeHGlobal(blobOut.pbData);
        }
    }

    private static byte[]? DpapiUnprotect(byte[] data)
    {
        if (!OperatingSystem.IsWindows())
        {
            return null;
        }

        var blobIn = new DATA_BLOB();
        var blobOut = new DATA_BLOB();
        try
        {
            blobIn.cbData = data.Length;
            blobIn.pbData = Marshal.AllocHGlobal(data.Length);
            Marshal.Copy(data, 0, blobIn.pbData, data.Length);

            if (!CryptUnprotectData(ref blobIn, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, 0, ref blobOut))
            {
                return null;
            }

            var result = new byte[blobOut.cbData];
            Marshal.Copy(blobOut.pbData, result, 0, blobOut.cbData);
            return result;
        }
        finally
        {
            if (blobIn.pbData != IntPtr.Zero) Marshal.FreeHGlobal(blobIn.pbData);
            if (blobOut.pbData != IntPtr.Zero) Marshal.FreeHGlobal(blobOut.pbData);
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct DATA_BLOB
    {
        public int cbData;
        public IntPtr pbData;
    }

    [DllImport("crypt32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern bool CryptProtectData(ref DATA_BLOB pDataIn, string? szDataDescr, IntPtr pOptionalEntropy, IntPtr pvReserved, IntPtr pPromptStruct, int dwFlags, ref DATA_BLOB pDataOut);

    [DllImport("crypt32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern bool CryptUnprotectData(ref DATA_BLOB pDataIn, IntPtr ppszDataDescr, IntPtr pOptionalEntropy, IntPtr pvReserved, IntPtr pPromptStruct, int dwFlags, ref DATA_BLOB pDataOut);
}
