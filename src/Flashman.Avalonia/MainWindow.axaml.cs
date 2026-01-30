using System;
using Avalonia.Controls;
using Avalonia.Interactivity;

namespace Flashman.Avalonia;

public sealed partial class MainWindow : Window
{
    private readonly MainViewModel _vm;

    public MainWindow()
    {
        InitializeComponent();
        _vm = new MainViewModel();
        DataContext = _vm;

        var refreshButton = this.FindControl<Button>("RefreshButton");
        refreshButton.Click += (_, _) => _vm.RefreshPorts();

        var browseFileButton = this.FindControl<Button>("BrowseFileButton");
        browseFileButton.Click += OnBrowseFile;

        var browseDevCfgButton = this.FindControl<Button>("BrowseDevCfgButton");
        browseDevCfgButton.Click += OnBrowseDevCfg;

        var programButton = this.FindControl<Button>("ProgramButton");
        programButton.Click += async (_, _) => await _vm.ProgramAsync();

        Closing += (_, _) => _vm.Dispose();
    }

    private async void OnBrowseFile(object? sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = "Select binary file",
            AllowMultiple = false
        };

        var result = await dialog.ShowAsync(this);
        if (result is { Length: > 0 })
        {
            _vm.FilePath = result[0];
        }
    }

    private async void OnBrowseDevCfg(object? sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = "Select device config file",
            AllowMultiple = false
        };

        var result = await dialog.ShowAsync(this);
        if (result is { Length: > 0 })
        {
            _vm.DevCfgPath = result[0];
        }
    }
}
