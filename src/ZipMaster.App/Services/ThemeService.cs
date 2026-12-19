using System.Windows;
using System.Windows.Interop;
using Microsoft.Win32;
using ZipMaster.App.Interop;
using ZipMaster.Core.Models;

namespace ZipMaster.App.Services;

/// <summary>Switches between the light and dark resource dictionaries at runtime.</summary>
public sealed class ThemeService
{
    private static readonly Uri LightUri = new("pack://application:,,,/ZIPMASTER;component/Themes/Light.xaml", UriKind.Absolute);
    private static readonly Uri DarkUri = new("pack://application:,,,/ZIPMASTER;component/Themes/Dark.xaml", UriKind.Absolute);

    public bool IsDark { get; private set; }

    public event EventHandler? ThemeChanged;

    public void Apply(AppTheme theme)
    {
        var dark = theme switch
        {
            AppTheme.Dark => true,
            AppTheme.System => IsSystemInDarkMode(),
            _ => false,
        };

        var dictionaries = Application.Current.Resources.MergedDictionaries;
        var replacement = new ResourceDictionary { Source = dark ? DarkUri : LightUri };
        var existing = dictionaries.FirstOrDefault(d =>
            d.Source is not null && (d.Source.OriginalString.EndsWith("Light.xaml", StringComparison.OrdinalIgnoreCase) ||
                                     d.Source.OriginalString.EndsWith("Dark.xaml", StringComparison.OrdinalIgnoreCase)));
        if (existing is not null)
        {
            var index = dictionaries.IndexOf(existing);
            dictionaries[index] = replacement;
        }
        else
        {
            dictionaries.Insert(0, replacement);
        }

        IsDark = dark;
        foreach (Window window in Application.Current.Windows)
        {
            ApplyTitleBar(window);
        }

        ThemeChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Makes the native title bar follow the theme (Windows 10 20H1+ and Windows 11).</summary>
    public void ApplyTitleBar(Window window)
    {
        try
        {
            var handle = new WindowInteropHelper(window).Handle;
            if (handle == IntPtr.Zero)
            {
                return;
            }

            var value = IsDark ? 1 : 0;
            if (NativeMethods.DwmSetWindowAttribute(handle, NativeMethods.DWMWA_USE_IMMERSIVE_DARK_MODE, ref value, sizeof(int)) != 0)
            {
                NativeMethods.DwmSetWindowAttribute(handle, NativeMethods.DWMWA_USE_IMMERSIVE_DARK_MODE_BEFORE_20H1, ref value, sizeof(int));
            }
        }
        catch (Exception)
        {
            // Older Windows versions simply keep the default title bar.
        }
    }

    /// <summary>Hooks a window so its title bar follows the theme as soon as it is created.</summary>
    public void Attach(Window window)
    {
        window.SourceInitialized += (_, _) => ApplyTitleBar(window);
    }

    public static bool IsSystemInDarkMode()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            return key?.GetValue("AppsUseLightTheme") is int value && value == 0;
        }
        catch (Exception)
        {
            return false;
        }
    }
}
