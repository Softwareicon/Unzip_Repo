using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using ZipMaster.App.ViewModels;

namespace ZipMaster.App.Views;

/// <summary>
/// View-only behaviour of the archive browser: multi-selection, double-click, keyboard shortcuts and
/// column-header sorting are forwarded to <see cref="ArchiveBrowserViewModel"/>.
/// </summary>
public partial class ArchiveBrowserView : UserControl
{
    private ArchiveBrowserViewModel? _viewModel;

    public ArchiveBrowserView()
    {
        InitializeComponent();
        DataContextChanged += OnDataContextChanged;
        ItemsGrid.SelectionChanged += (_, _) => PushSelection();
        ItemsGrid.MouseDoubleClick += OnDoubleClick;
        ItemsGrid.Sorting += OnSorting;
        ItemsGrid.PreviewKeyDown += OnGridKeyDown;
        PreviewKeyDown += OnViewKeyDown;
    }

    private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (_viewModel is not null)
        {
            _viewModel.SelectAllRequested -= OnSelectAllRequested;
            _viewModel.PropertyChanged -= OnViewModelPropertyChanged;
        }

        _viewModel = e.NewValue as ArchiveBrowserViewModel;
        if (_viewModel is not null)
        {
            _viewModel.SelectAllRequested += OnSelectAllRequested;
            _viewModel.PropertyChanged += OnViewModelPropertyChanged;
            UpdateFolderColumn();
            UpdateSortIndicators();
        }
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        switch (e.PropertyName)
        {
            case nameof(ArchiveBrowserViewModel.IsSearching):
                UpdateFolderColumn();
                break;
            case nameof(ArchiveBrowserViewModel.SortColumn):
            case nameof(ArchiveBrowserViewModel.SortDescending):
                UpdateSortIndicators();
                break;
        }
    }

    private void UpdateFolderColumn()
    {
        FolderColumn.Visibility = _viewModel?.IsSearching == true ? Visibility.Visible : Visibility.Collapsed;
    }

    private void PushSelection()
    {
        _viewModel?.UpdateSelection(ItemsGrid.SelectedItems.OfType<ArchiveItemViewModel>().ToList());
    }

    private void OnSelectAllRequested()
    {
        ItemsGrid.Focus();
        ItemsGrid.SelectAll();
    }

    private void OnDoubleClick(object sender, MouseButtonEventArgs e)
    {
        var row = FindParent<DataGridRow>(e.OriginalSource as DependencyObject);
        if (row?.Item is ArchiveItemViewModel item)
        {
            _viewModel?.OpenItemCommand.Execute(item);
            e.Handled = true;
        }
    }

    private void OnOpenFolderMenu(object sender, RoutedEventArgs e)
    {
        if (ItemsGrid.SelectedItem is ArchiveItemViewModel { IsFolder: true } item)
        {
            _viewModel?.OpenItemCommand.Execute(item);
        }
    }

    private void OnGridKeyDown(object sender, KeyEventArgs e)
    {
        if (_viewModel is null)
        {
            return;
        }

        switch (e.Key)
        {
            case Key.Enter when ItemsGrid.SelectedItems.Count == 1 && ItemsGrid.SelectedItem is ArchiveItemViewModel { IsFolder: true } folder:
                _viewModel.OpenItemCommand.Execute(folder);
                e.Handled = true;
                break;
            case Key.Back:
                if (_viewModel.UpCommand.CanExecute(null))
                {
                    _viewModel.UpCommand.Execute(null);
                }

                e.Handled = true;
                break;
            case Key.Delete:
                if (_viewModel.DeleteSelectedCommand.CanExecute(null))
                {
                    _viewModel.DeleteSelectedCommand.Execute(null);
                }

                e.Handled = true;
                break;
            case Key.F2:
                if (_viewModel.RenameSelectedCommand.CanExecute(null))
                {
                    _viewModel.RenameSelectedCommand.Execute(null);
                }

                e.Handled = true;
                break;
        }
    }

    private void OnViewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.F && Keyboard.Modifiers == ModifierKeys.Control)
        {
            SearchBox.Focus();
            SearchBox.SelectAll();
            e.Handled = true;
        }
        else if (e.Key == Key.Escape && SearchBox.IsKeyboardFocused && _viewModel is not null)
        {
            _viewModel.SearchText = string.Empty;
            ItemsGrid.Focus();
            e.Handled = true;
        }
    }

    private void OnSorting(object sender, DataGridSortingEventArgs e)
    {
        // Sorting is done by the view model so folders always stay on top.
        e.Handled = true;
        if (_viewModel is null)
        {
            return;
        }

        var column = e.Column.SortMemberPath switch
        {
            "TypeName" => SortColumn.Type,
            "Size" => SortColumn.Size,
            "PackedSize" => SortColumn.Packed,
            "Modified" => SortColumn.Date,
            _ => SortColumn.Name,
        };
        _viewModel.SortBy(column);
    }

    private void UpdateSortIndicators()
    {
        if (_viewModel is null)
        {
            return;
        }

        var path = _viewModel.SortColumn switch
        {
            SortColumn.Type => "TypeName",
            SortColumn.Size => "Size",
            SortColumn.Packed => "PackedSize",
            SortColumn.Date => "Modified",
            _ => "Name",
        };

        var marked = false;
        foreach (var column in ItemsGrid.Columns)
        {
            if (!marked && column.SortMemberPath == path)
            {
                column.SortDirection = _viewModel.SortDescending
                    ? ListSortDirection.Descending
                    : ListSortDirection.Ascending;
                marked = true;
            }
            else
            {
                column.SortDirection = null;
            }
        }
    }

    private static T? FindParent<T>(DependencyObject? child) where T : DependencyObject
    {
        while (child is not null)
        {
            if (child is T match)
            {
                return match;
            }

            child = child is Visual or System.Windows.Media.Media3D.Visual3D
                ? VisualTreeHelper.GetParent(child)
                : LogicalTreeHelper.GetParent(child);
        }

        return null;
    }
}
