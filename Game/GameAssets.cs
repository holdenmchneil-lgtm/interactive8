using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Interactive8.Game;

/// <summary>
/// Builds the character portraits for the overlay from the player's own installed copy of FF8, at runtime.
/// Nothing from the game is shipped with this app: the images are read from Data\lang-xx\menu.fs next to
/// the running FF8_EN.exe and written to %AppData%\Interactive8\icons on the player's own computer.
/// </summary>
public static class GameAssets
{
    public static readonly string IconDir = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Interactive8", "icons");

    private const int FaceW = 32, FaceH = 48, FaceCount = 8;   // face1.TEX: 256x128, 8bpp, one 256-color palette

    private static Dictionary<int, string> _areaNames = new();

    /// <summary>Area name shown in the game's menu for an area id, or null if unknown.</summary>
    public static int AreaNameCount => _areaNames.Count;

    public static string? AreaName(int id) => _areaNames.TryGetValue(id, out var n) ? n : null;

    public static void ExtractPortraits(string? exePath)
    {
        try
        {
            if (string.IsNullOrEmpty(exePath)) return;
            var gameDir = Path.GetDirectoryName(exePath)!;
            var dataDir = Path.Combine(gameDir, "Data");
            var fs = Directory.Exists(dataDir)
                ? Directory.EnumerateFiles(dataDir, "menu.fs", SearchOption.AllDirectories).FirstOrDefault()
                : null;
            if (fs == null) { AppLog.Write("[assets] couldn't find Data\\...\\menu.fs in the game folder; overlay portraits disabled."); return; }

            LoadAreaNames(fs);

            var tex = ReadArchiveFile(fs, "face1.TEX");
            if (tex == null || tex.Length < 0xF0 + 1024 + 256 * 128)
            {
                AppLog.Write("[assets] face1.TEX not readable from menu.fs; overlay portraits disabled.");
                return;
            }

            Directory.CreateDirectory(IconDir);
            const int palOff = 0xF0, pixOff = palOff + 1024;
            for (var face = 0; face < FaceCount; face++)
            {
                var px = new byte[FaceW * FaceH * 4];
                for (var y = 0; y < FaceH; y++)
                    for (var x = 0; x < FaceW; x++)
                    {
                        var idx = tex[pixOff + y * 256 + face * FaceW + x];
                        var p = palOff + idx * 4;                  // palette entries are B,G,R,A
                        var o = (y * FaceW + x) * 4;
                        px[o] = tex[p]; px[o + 1] = tex[p + 1]; px[o + 2] = tex[p + 2]; px[o + 3] = 255;
                    }
                var bmp = BitmapSource.Create(FaceW, FaceH, 96, 96, PixelFormats.Bgra32, null, px, FaceW * 4);
                bmp.Freeze();
                var enc = new PngBitmapEncoder();
                enc.Frames.Add(BitmapFrame.Create(bmp));
                using var f = File.Create(Path.Combine(IconDir, $"face-{face}.png"));
                enc.Save(f);
            }
            AppLog.Write($"[assets] saved {FaceCount} character portraits from your game files to {IconDir}");
        }
        catch (Exception ex)
        {
            AppLog.Write($"[assets] portrait extraction failed: {ex.Message}");
        }
    }

    /// <summary>
    /// Reads the location names from areames.dc1: a table of u16 offsets (entry 0 is a second table, entry N is
    /// area N) followed by FF8-encoded strings (A=0x45, a=0x5F, 0x0E xx inserts a region name).
    /// </summary>
    private static void LoadAreaNames(string fsPath)
    {
        try
        {
            var data = ReadArchiveFile(fsPath, "areames.dc1");
            if (data == null || data.Length < 4) return;
            var first = BitConverter.ToUInt16(data, 0);
            var count = first / 2;
            var offsets = new List<int>();
            for (var i = 0; i < count && i * 2 + 1 < data.Length; i++) offsets.Add(BitConverter.ToUInt16(data, i * 2));
            offsets.Add(data.Length);

            var names = new Dictionary<int, string>();
            for (var id = 1; id < offsets.Count - 1; id++)
            {
                var text = DecodeText(data, offsets[id], Math.Min(offsets[id + 1], data.Length));
                if (text.Length > 0 && text != "///") names[id] = text;
            }
            _areaNames = names;
        }
        catch (Exception ex)
        {
            AppLog.Write($"[assets] couldn't read area names: {ex.Message}");
        }
    }

    private static string Region(int arg) => arg switch
    {
        0x21 => "Esthar", 0x22 => "Balamb", 0x23 => "Galbadia", 0x24 => "Timber", 0x25 => "Trabia", 0x26 => "Centra",
        0x3E => "Garden",
        _ => "",
    };

    /// <summary>Decodes FF8 menu text (A=0x45, a=0x5F, 0x32 is a hyphen, 0x0E xx inserts a name); the game shows e.g. "B-Garden- Hall".</summary>
    private static string DecodeText(byte[] b, int start, int end)
    {
        var sb = new System.Text.StringBuilder();
        for (var i = start; i < end; i++)
        {
            var c = b[i];
            if (c == 0) break;
            if (c == 0x0E && i + 1 < end) sb.Append(Region(b[++i]));
            else if (c >= 0x45 && c <= 0x5E) sb.Append((char)('A' + c - 0x45));
            else if (c >= 0x5F && c <= 0x78) sb.Append((char)('a' + c - 0x5F));
            else if (c == 0x20) sb.Append(' ');
            else if (c == 0x32) sb.Append('-');
            else if (c == 0x43) sb.Append('\'');
        }
        return sb.ToString().Trim().Replace("  ", " ");
    }

    /// <summary>Reads one file out of a Square archive (.fs with .fi index and .fl name list beside it).</summary>
    private static byte[]? ReadArchiveFile(string fsPath, string fileName)
    {
        var fi = Path.ChangeExtension(fsPath, ".fi");
        var fl = Path.ChangeExtension(fsPath, ".fl");
        if (!File.Exists(fi) || !File.Exists(fl)) return null;

        var names = File.ReadAllLines(fl).Where(l => l.Trim().Length > 0)
            .Select(l => l.Trim().Split('\\', '/').Last()).ToList();
        var index = names.FindIndex(n => n.Equals(fileName, StringComparison.OrdinalIgnoreCase));
        if (index < 0) return null;

        var entry = File.ReadAllBytes(fi).AsSpan(index * 12, 12);
        var size = BitConverter.ToUInt32(entry[..4]);
        var offset = BitConverter.ToUInt32(entry[4..8]);
        var compression = BitConverter.ToUInt32(entry[8..12]);

        using var stream = new FileStream(fsPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        stream.Seek(offset, SeekOrigin.Begin);
        if (compression == 0)
        {
            var raw = new byte[size];
            stream.ReadExactly(raw);
            return raw;
        }
        if (compression != 1) return null;                          // only LZS is handled

        var lenBytes = new byte[4];
        stream.ReadExactly(lenBytes);
        var compressed = new byte[BitConverter.ToUInt32(lenBytes)];
        stream.ReadExactly(compressed);
        return Lzs(compressed, (int)size);
    }

    /// <summary>The LZSS variant used by FF7/FF8 archives: 4 KB ring buffer starting at 0xFEE, flag bytes read LSB first.</summary>
    private static byte[] Lzs(byte[] src, int expected)
    {
        var output = new List<byte>(expected);
        var ring = new byte[4096];
        var r = 0xFEE;
        var i = 0;
        while (i < src.Length && output.Count < expected)
        {
            int flags = src[i++];
            for (var bit = 0; bit < 8 && i < src.Length && output.Count < expected; bit++)
            {
                if ((flags >> bit & 1) != 0)
                {
                    var c = src[i++];
                    output.Add(c);
                    ring[r] = c;
                    r = (r + 1) & 0xFFF;
                }
                else
                {
                    if (i + 1 >= src.Length) break;
                    int lo = src[i++], hi = src[i++];
                    var from = lo | (hi & 0xF0) << 4;
                    var len = (hi & 0x0F) + 3;
                    for (var k = 0; k < len; k++)
                    {
                        var c = ring[(from + k) & 0xFFF];
                        output.Add(c);
                        ring[r] = c;
                        r = (r + 1) & 0xFFF;
                    }
                }
            }
        }
        return output.ToArray();
    }
}