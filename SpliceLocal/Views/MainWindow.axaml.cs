using Avalonia.Controls;
using Avalonia;
using Avalonia.Input;
using Avalonia.Interactivity;
using SpliceLocal.ViewModels;
using SpliceLocal.Models;
using System.IO;
using System.Linq;
using System;

namespace SpliceLocal.Views
{
    public partial class MainWindow : Window
    {
        public MainWindow()
        {
            InitializeComponent();
            AddHandler(DragDrop.DropEvent, Drop);
        }

        // private void InitializeComponent()
        // {
        //     AvaloniaXamlLoader.Load(this);
        // }

        private async void Drop(object sender, DragEventArgs e)
        {
            if (e.Data.Contains(DataFormats.Files))
            {
                var files = e.Data.GetFiles();
                var vm = DataContext as MainWindowViewModel;
                if (vm != null && files != null)
                {
                    foreach (var file in files)
                    {
                        var path = file.Path.LocalPath;
                        if (Directory.Exists(path))
                        {
                            await vm.ScanFolderAsync(path);
                        }
                    }
                }
            }
        }

        private Point _dragStartPoint;
        private bool _isDragging;

        private void OnDataGridPointerPressed(object sender, PointerPressedEventArgs e)
        {
             _dragStartPoint = e.GetPosition(this);
             _isDragging = false;
        }

        private async void OnDataGridPointerMoved(object sender, PointerEventArgs e)
        {
            if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) return;

            var currentPoint = e.GetPosition(this);
            var diff = _dragStartPoint - currentPoint;

            if (!_isDragging && (Math.Abs(diff.X) > 3 || Math.Abs(diff.Y) > 3))
            {
                _isDragging = true;

                var grid = sender as DataGrid;
                // Find the sample under the mouse if possible, or just use selected
                // Ideally we hit test, but for now SelectedItem is close enough if row selection logic works
                if (grid?.SelectedItem is Sample sample)
                {
                    var dragData = new DataObject();

                    // Essential: Some apps need "FileDrop" specifically formatted as a string array or native file list
                    // Avalonia's DataFormats.Files maps to this, but let's be robust
                    var files = new System.Collections.Generic.List<string> { sample.FilePath };
                    dragData.Set(DataFormats.Files, files);
                    dragData.Set(DataFormats.FileNames, files); // Legacy support

                    // Allow All effects to let the target decide (Copy/Link/Move)
                    await DragDrop.DoDragDrop(e, dragData, DragDropEffects.Copy | DragDropEffects.Link | DragDropEffects.Move);
                }

                _isDragging = false;
            }
        }

        private void OnDataGridPointerReleased(object sender, PointerReleasedEventArgs e)
        {
            _isDragging = false;
        }

        // Seek Logic via Button Command Parameter (width binding issue workaround)
        // Actually, command parameter with binding to bounds width is tricky.
        // Let's implement click handler for the seek button.
        private void OnSeekClicked(object sender, RoutedEventArgs e)
        {
             // This might not be needed if we use Command with PointerPressed on the container
             // But Button Click doesn't give mouse position easily relative to control.
             // We need PointerPressed.
        }

        // This should be wired to the Button or Grid wrapping waveform
        public void OnWaveformPointerPressed(object sender, PointerPressedEventArgs e)
        {
             var control = sender as Control;
             var point = e.GetPosition(control);
             var ratio = point.X / control.Bounds.Width;
             var vm = DataContext as MainWindowViewModel;
             vm?.SeekToRatioAsync(ratio);
        }

        private async void OnAddLibraryClick(object sender, RoutedEventArgs e)
        {
            var storage = this.StorageProvider;
            var result = await storage.OpenFolderPickerAsync(new Avalonia.Platform.Storage.FolderPickerOpenOptions
            {
                Title = "Select Sample Library",
                AllowMultiple = false
            });

            if (result != null && result.Count > 0)
            {
                var path = result[0].Path.LocalPath;
                var vm = DataContext as MainWindowViewModel;
                if (vm != null)
                {
                    vm.ShowImportDialog(path);
                }
            }
        }
    }
}
