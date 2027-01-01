using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Text;

namespace DropShelf
{
    public enum ShelfItemKind
    {
        File,
        Folder,
        TextSnippet,
        ImageClip
    }

    public sealed class ShelfItem : IDisposable
    {
        public string Id { get; set; }
        public ShelfItemKind Kind { get; set; }
        public string FilePath { get; set; }
        public string DisplayName { get; set; }
        public string ExtensionLabel { get; set; }
        public string TextContent { get; set; }
        public long SizeBytes { get; set; }
        public bool IsTemporaryOwned { get; set; }
        public Bitmap Thumbnail { get; set; }

        public ShelfItem()
        {
            Id = Guid.NewGuid().ToString("N");
        }

        public void Dispose()
        {
            if (Thumbnail != null)
            {
                Thumbnail.Dispose();
                Thumbnail = null;
            }
        }
    }

    public sealed class ShelfCollection : IDisposable
    {
        private readonly List<ShelfItem> _items = new List<ShelfItem>();

        public IList<ShelfItem> Items
        {
            get { return _items; }
        }

        public int Count
        {
            get { return _items.Count; }
        }

        public long TotalSizeBytes
        {
            get
            {
                long total = 0;
                for (int i = 0; i < _items.Count; i++)
                {
                    if (_items[i].SizeBytes > 0) total += _items[i].SizeBytes;
                }
                return total;
            }
        }

        public int AddFilePaths(IEnumerable<string> paths, bool loadIcons)
        {
            if (paths == null) return 0;
            int added = 0;

            foreach (string raw in paths)
            {
                if (string.IsNullOrWhiteSpace(raw)) continue;
                string fullPath;
                try
                {
                    fullPath = Path.GetFullPath(raw.Trim());
                }
                catch
                {
                    continue;
                }

                if (ContainsPath(fullPath)) continue;

                bool isDir = Directory.Exists(fullPath);
                bool isFile = !isDir && File.Exists(fullPath);
                if (!isDir && !isFile) continue;

                ShelfItem item = new ShelfItem();
                item.FilePath = fullPath;
                item.DisplayName = Path.GetFileName(fullPath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
                if (string.IsNullOrEmpty(item.DisplayName)) item.DisplayName = fullPath;

                if (isDir)
                {
                    item.Kind = ShelfItemKind.Folder;
                    item.ExtensionLabel = string.Empty;
                    item.SizeBytes = 0;
                }
                else
                {
                    item.Kind = ShelfItemKind.File;
                    string ext = Path.GetExtension(fullPath);
                    item.ExtensionLabel = string.IsNullOrEmpty(ext) ? "FILE" : ext.TrimStart('.').ToUpperInvariant();
                    try
                    {
                        item.SizeBytes = new FileInfo(fullPath).Length;
                    }
                    catch
                    {
                        item.SizeBytes = 0;
                    }
                }

                if (loadIcons)
                {
                    item.Thumbnail = CreateThumbnailForItem(item);
                }

                _items.Add(item);
                added++;
            }

            return added;
        }

        public ShelfItem AddTextSnippet(string text, string tempDir, bool loadIcons)
        {
            if (string.IsNullOrWhiteSpace(text)) return null;

            if (!Directory.Exists(tempDir))
            {
                Directory.CreateDirectory(tempDir);
            }

            string stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss_fff", CultureInfo.InvariantCulture);
            string filePath = Path.Combine(tempDir, "Note_" + stamp + ".txt");
            File.WriteAllText(filePath, text, new UTF8Encoding(false));
            ShelfStorage.TrackOwnedTempFile(filePath);

            string preview = text.Trim().Replace("\r", " ").Replace("\n", " ");
            if (preview.Length > 42) preview = preview.Substring(0, 42) + "…";

            ShelfItem item = new ShelfItem();
            item.Kind = ShelfItemKind.TextSnippet;
            item.FilePath = filePath;
            item.DisplayName = preview;
            item.ExtensionLabel = "TXT";
            item.TextContent = text;
            item.IsTemporaryOwned = true;
            try
            {
                item.SizeBytes = new FileInfo(filePath).Length;
            }
            catch
            {
                item.SizeBytes = Encoding.UTF8.GetByteCount(text);
            }

            if (loadIcons)
            {
                item.Thumbnail = NativeMethods.ExtractShellIconBitmap(filePath, false, 32);
            }

            _items.Add(item);
            return item;
        }

        public ShelfItem AddImageClip(Image image, string tempDir, bool loadIcons)
        {
            if (image == null) return null;

            if (!Directory.Exists(tempDir))
            {
                Directory.CreateDirectory(tempDir);
            }

            string stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss_fff", CultureInfo.InvariantCulture);
            string filePath = Path.Combine(tempDir, "Clip_" + stamp + ".png");
            image.Save(filePath, ImageFormat.Png);
            ShelfStorage.TrackOwnedTempFile(filePath);

            ShelfItem item = new ShelfItem();
            item.Kind = ShelfItemKind.ImageClip;
            item.FilePath = filePath;
            item.DisplayName = Path.GetFileName(filePath);
            item.ExtensionLabel = "PNG";
            item.IsTemporaryOwned = true;
            try
            {
                item.SizeBytes = new FileInfo(filePath).Length;
            }
            catch
            {
                item.SizeBytes = 0;
            }

            if (loadIcons)
            {
                item.Thumbnail = CreateScaledImageThumb(image, 32);
            }

            _items.Add(item);
            return item;
        }

        public bool RemoveById(string id)
        {
            for (int i = 0; i < _items.Count; i++)
            {
                if (_items[i].Id == id)
                {
                    _items[i].Dispose();
                    _items.RemoveAt(i);
                    return true;
                }
            }
            return false;
        }

        public void Clear()
        {
            for (int i = 0; i < _items.Count; i++)
            {
                _items[i].Dispose();
            }
            _items.Clear();
        }

        public List<string> GetExistingFilePaths()
        {
            List<string> paths = new List<string>();
            for (int i = 0; i < _items.Count; i++)
            {
                string p = _items[i].FilePath;
                if (!string.IsNullOrEmpty(p) && (File.Exists(p) || Directory.Exists(p)))
                {
                    paths.Add(p);
                }
            }
            return paths;
        }

        private bool ContainsPath(string fullPath)
        {
            for (int i = 0; i < _items.Count; i++)
            {
                if (string.Equals(_items[i].FilePath, fullPath, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
            return false;
        }

        private static Bitmap CreateThumbnailForItem(ShelfItem item)
        {
            if (item.Kind == ShelfItemKind.File && !string.IsNullOrEmpty(item.FilePath))
            {
                string ext = Path.GetExtension(item.FilePath).ToLowerInvariant();
                if (ext == ".png" || ext == ".jpg" || ext == ".jpeg" || ext == ".bmp" || ext == ".gif")
                {
                    try
                    {
                        using (FileStream fs = new FileStream(item.FilePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                        using (Image img = Image.FromStream(fs))
                        {
                            return CreateScaledImageThumb(img, 32);
                        }
                    }
                    catch
                    {
                        // Fall back to shell icon
                    }
                }
            }
            return NativeMethods.ExtractShellIconBitmap(item.FilePath, item.Kind == ShelfItemKind.Folder, 32);
        }

        private static Bitmap CreateScaledImageThumb(Image src, int targetSize)
        {
            Bitmap bmp = new Bitmap(targetSize, targetSize, PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.Clear(Color.Transparent);
                g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;

                float ratio = Math.Max(targetSize / (float)Math.Max(1, src.Width), targetSize / (float)Math.Max(1, src.Height));
                float drawW = src.Width * ratio;
                float drawH = src.Height * ratio;
                float ox = (targetSize - drawW) / 2.0f;
                float oy = (targetSize - drawH) / 2.0f;
                using (System.Drawing.Drawing2D.GraphicsPath clip = ThemePalette.CreateRoundedRectPath(0, 0, targetSize, targetSize, 6.0f))
                {
                    g.SetClip(clip);
                    g.DrawImage(src, ox, oy, drawW, drawH);
                }
            }
            return bmp;
        }

        public static string FormatByteSize(long bytes, bool russian)
        {
            if (bytes < 0) bytes = 0;
            if (bytes < 1024)
            {
                return bytes.ToString(CultureInfo.InvariantCulture) + (russian ? " Б" : " B");
            }
            double kb = bytes / 1024.0;
            if (kb < 1024.0)
            {
                return kb.ToString(kb >= 100.0 ? "0" : "0.0", CultureInfo.InvariantCulture) + (russian ? " КБ" : " KB");
            }
            double mb = kb / 1024.0;
            if (mb < 1024.0)
            {
                return mb.ToString("0.0", CultureInfo.InvariantCulture) + (russian ? " МБ" : " MB");
            }
            double gb = mb / 1024.0;
            return gb.ToString("0.00", CultureInfo.InvariantCulture) + (russian ? " ГБ" : " GB");
        }

        public void Dispose()
        {
            Clear();
        }
    }

    public static class ShelfStorage
    {
        private static readonly object TempLock = new object();
        private static readonly List<string> OwnedTempFiles = new List<string>();

        public static string GetTempDirectory()
        {
            string dir = Path.Combine(Path.GetTempPath(), "DropShelf");
            if (!Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }
            return dir;
        }

        public static void TrackOwnedTempFile(string path)
        {
            if (string.IsNullOrEmpty(path)) return;
            lock (TempLock)
            {
                OwnedTempFiles.Add(path);
            }
        }

        public static string CreateZipArchive(IList<ShelfItem> items, string outputDirectory)
        {
            if (items == null || items.Count == 0)
            {
                return null;
            }

            if (!Directory.Exists(outputDirectory))
            {
                Directory.CreateDirectory(outputDirectory);
            }

            string stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss_fff", CultureInfo.InvariantCulture);
            string zipPath = Path.Combine(outputDirectory, "DropShelf_" + stamp + ".zip");
            HashSet<string> usedEntries = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            int packedCount = 0;
            using (FileStream fs = File.Create(zipPath))
            using (ZipArchive archive = new ZipArchive(fs, ZipArchiveMode.Create))
            {
                for (int i = 0; i < items.Count; i++)
                {
                    string path = items[i].FilePath;
                    if (string.IsNullOrEmpty(path)) continue;

                    if (File.Exists(path))
                    {
                        string entryName = MakeUniqueEntryName(Path.GetFileName(path), usedEntries);
                        archive.CreateEntryFromFile(path, entryName, CompressionLevel.Optimal);
                        packedCount++;
                    }
                    else if (Directory.Exists(path))
                    {
                        string rootName = Path.GetFileName(path.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
                        if (string.IsNullOrEmpty(rootName)) rootName = "folder";
                        AddDirectoryRecursive(archive, path, rootName, usedEntries, ref packedCount);
                    }
                }
            }

            if (packedCount == 0)
            {
                try { File.Delete(zipPath); } catch { }
                return null;
            }

            TrackOwnedTempFile(zipPath);
            return zipPath;
        }

        private static void AddDirectoryRecursive(ZipArchive archive, string dirPath, string entryPrefix, HashSet<string> usedEntries, ref int packedCount)
        {
            string[] files;
            try
            {
                files = Directory.GetFiles(dirPath);
            }
            catch
            {
                files = new string[0];
            }

            for (int i = 0; i < files.Length; i++)
            {
                string name = entryPrefix + "/" + Path.GetFileName(files[i]);
                string unique = MakeUniqueEntryName(name, usedEntries);
                archive.CreateEntryFromFile(files[i], unique, CompressionLevel.Optimal);
                packedCount++;
            }

            string[] subDirs;
            try
            {
                subDirs = Directory.GetDirectories(dirPath);
            }
            catch
            {
                subDirs = new string[0];
            }

            for (int i = 0; i < subDirs.Length; i++)
            {
                string subName = Path.GetFileName(subDirs[i]);
                AddDirectoryRecursive(archive, subDirs[i], entryPrefix + "/" + subName, usedEntries, ref packedCount);
            }
        }

        private static string MakeUniqueEntryName(string rawName, HashSet<string> used)
        {
            string candidate = rawName.Replace('\\', '/');
            if (used.Add(candidate)) return candidate;

            string dir = Path.GetDirectoryName(rawName);
            string stem = Path.GetFileNameWithoutExtension(rawName);
            string ext = Path.GetExtension(rawName);
            for (int idx = 2; idx < 1000; idx++)
            {
                string filePart = stem + "_" + idx.ToString(CultureInfo.InvariantCulture) + ext;
                candidate = string.IsNullOrEmpty(dir) ? filePart : (dir.Replace('\\', '/') + "/" + filePart);
                if (used.Add(candidate)) return candidate;
            }
            return candidate;
        }

        public static void CleanupOwnedTempFiles()
        {
            lock (TempLock)
            {
                for (int i = 0; i < OwnedTempFiles.Count; i++)
                {
                    try
                    {
                        if (File.Exists(OwnedTempFiles[i]))
                        {
                            File.Delete(OwnedTempFiles[i]);
                        }
                    }
                    catch
                    {
                        // Ignore files currently in use by a drop target
                    }
                }
                OwnedTempFiles.Clear();
            }
        }
    }
}
