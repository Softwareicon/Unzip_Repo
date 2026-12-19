using System.Collections;
using System.Globalization;
using System.Windows;
using System.Windows.Data;
using ZipMaster.App.Services;
using ZipMaster.App.ViewModels;
using ZipMaster.Core.Utilities;

namespace ZipMaster.App.Converters;

/// <summary>true → Visible. Pass "Invert" as parameter to reverse.</summary>
public sealed class BoolToVisibilityConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object? parameter, CultureInfo culture)
    {
        var flag = value is true;
        if (parameter is string p && p.Equals("Invert", StringComparison.OrdinalIgnoreCase))
        {
            flag = !flag;
        }

        return flag ? Visibility.Visible : Visibility.Collapsed;
    }

    public object ConvertBack(object value, Type targetType, object? parameter, CultureInfo culture) =>
        value is Visibility.Visible;
}

public sealed class InverseBoolConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object? parameter, CultureInfo culture) => value is not true;
    public object ConvertBack(object value, Type targetType, object? parameter, CultureInfo culture) => value is not true;
}

/// <summary>Visible when the value is not null / not an empty string / not an empty collection / not zero.</summary>
public sealed class HasValueToVisibilityConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        var hasValue = value switch
        {
            null => false,
            string s => !string.IsNullOrWhiteSpace(s),
            int i => i != 0,
            long l => l != 0,
            ICollection c => c.Count > 0,
            _ => true,
        };

        if (parameter is string p && p.Equals("Invert", StringComparison.OrdinalIgnoreCase))
        {
            hasValue = !hasValue;
        }

        return hasValue ? Visibility.Visible : Visibility.Collapsed;
    }

    public object ConvertBack(object value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

/// <summary>Compares an enum (or any value) with the parameter: true when equal. Two-way for radio buttons.</summary>
public sealed class EqualsConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        var equal = value is not null && parameter is not null &&
                    string.Equals(value.ToString(), parameter.ToString(), StringComparison.OrdinalIgnoreCase);
        if (targetType == typeof(Visibility))
        {
            return equal ? Visibility.Visible : Visibility.Collapsed;
        }

        return equal;
    }

    public object ConvertBack(object value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is true && parameter is not null)
        {
            if (targetType.IsEnum)
            {
                return Enum.Parse(targetType, parameter.ToString()!, ignoreCase: true);
            }

            return parameter;
        }

        return Binding.DoNothing;
    }
}

/// <summary>Formats a byte count ("12.4 MB"); negative values show as "—".</summary>
public sealed class FileSizeConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) => value switch
    {
        long l => SizeFormatter.Format(l),
        int i => SizeFormatter.Format(i),
        double d => SizeFormatter.Format((long)d),
        _ => string.Empty,
    };

    public object ConvertBack(object value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

public sealed class DateTimeConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) => value switch
    {
        DateTime dt when dt.Year > 1601 => dt.ToString(parameter as string ?? "g", culture),
        _ => "—",
    };

    public object ConvertBack(object value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

/// <summary>Returns the Windows shell icon for an archive item or a file path.</summary>
public sealed class ShellIconConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) => value switch
    {
        ArchiveItemViewModel item => ShellIconService.GetIcon(item.Name, item.IsFolder),
        SourceItemViewModel source => ShellIconService.GetIcon(source.Name, source.IsFolder),
        string path => ShellIconService.GetIcon(path, parameter is string p && p == "Folder"),
        _ => null,
    };

    public object ConvertBack(object value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

public sealed class PercentConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) => value switch
    {
        double d => d.ToString("0.#", culture) + "%",
        _ => string.Empty,
    };

    public object ConvertBack(object value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
