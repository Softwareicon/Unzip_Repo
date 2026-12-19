using System.Collections.Concurrent;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using ZipMaster.App.Interop;

namespace ZipMaster.App.Services;

/// <summary>
/// Returns the real Windows icons and type names for file extensions (the same ones Explorer shows),
/// without touching any file on disk. Results are cached per extension.
/// </summary>
public static class ShellIconService
{
    private static readonly ConcurrentDictionary<string, ImageSource?> Icons = new(StringComparer.OrdinalIgnoreCase);
    private static readonly ConcurrentDictionary<string, string> TypeNames = new(StringComparer.OrdinalIgnoreCase);
    private const string FolderKey = "<folder>";

    public static ImageSource? GetIcon(string name, bool isFolder)
    {
        var key = isFolder ? FolderKey : NormalizeExtension(name);
        return Icons.GetOrAdd(key, k => LoadIcon(k, isFolder));
    }

    public static string GetTypeName(string name, bool isFolder)
    {
        var key = isFolder ? FolderKey : NormalizeExtension(name);
        return TypeNames.GetOrAdd(key, k => LoadTypeName(k, isFolder));
    }

    private static string NormalizeExtension(string name)
    {
        var extension = Path.GetExtension(name);
        return string.IsNullOrEmpty(extension) ? ".file" : extension.ToLowerInvariant();
    }

    private static ImageSource? LoadIcon(string key, bool isFolder)
    {
        try
        {
            var info = new NativeMethods.SHFILEINFO();
            var path = isFolder ? "folder" : "file" + key;
            var attributes = isFolder ? NativeMethods.FILE_ATTRIBUTE_DIRECTORY : NativeMethods.FILE_ATTRIBUTE_NORMAL;
            var flags = NativeMethods.SHGFI_ICON | NativeMethods.SHGFI_SMALLICON | NativeMethods.SHGFI_USEFILEATTRIBUTES;
            var result = NativeMethods.SHGetFileInfo(path, attributes, ref info, (uint)Marshal.SizeOf(info), flags);
            if (result == IntPtr.Zero || info.hIcon == IntPtr.Zero)
            {
                return null;
            }

            try
            {
                var source = Imaging.CreateBitmapSourceFromHIcon(info.hIcon, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
                source.Freeze();
                return source;
            }
            finally
            {
                NativeMethods.DestroyIcon(info.hIcon);
            }
        }
        catch (Exception)
        {
            return null;
        }
    }

    private static string LoadTypeName(string key, bool isFolder)
    {
        if (isFolder)
        {
            return "File folder";
        }

        try
        {
            var info = new NativeMethods.SHFILEINFO();
            var flags = NativeMethods.SHGFI_TYPENAME | NativeMethods.SHGFI_USEFILEATTRIBUTES;
            NativeMethods.SHGetFileInfo("file" + key, NativeMethods.FILE_ATTRIBUTE_NORMAL, ref info, (uint)Marshal.SizeOf(info), flags);
            if (!string.IsNullOrWhiteSpace(info.szTypeName))
            {
                return info.szTypeName;
            }
        }
        catch (Exception)
        {
            // fall through
        }

        return key == ".file" ? "File" : key.TrimStart('.').ToUpperInvariant() + " File";
    }
}
