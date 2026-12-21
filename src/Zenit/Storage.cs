using System.IO;

namespace Zenit;

internal static class Storage
{
    /// <summary>Dosyayı atomik yazar: önce .tmp, sonra taşır (yarım kalmış JSON riskini azaltır).</summary>
    public static void WriteAtomic(string path, string contents)
    {
        var dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dir))
        {
            Directory.CreateDirectory(dir);
        }

        var temp = path + ".tmp";
        File.WriteAllText(temp, contents);
        File.Move(temp, path, overwrite: true);
    }
}
