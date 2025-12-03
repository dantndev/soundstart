using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Input;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SpliceLocal.Models;
using SpliceLocal.Services;

namespace SpliceLocal.ViewModels
{
    public partial class MainWindowViewModel : ViewModelBase
    {
        private readonly DatabaseService _db;
        private readonly ScannerService _scanner;
        private readonly AudioAnalysisService _audioAnalysis;
        private readonly AudioPlayerService _player;

        [ObservableProperty]
        private string _searchQuery;

        [ObservableProperty]
        private string _selectedCategory;

        [ObservableProperty]
        private LibraryItem _selectedLibrary;

        [ObservableProperty]
        private bool _filterFavorites;

        [ObservableProperty]
        private ObservableCollection<Sample> _samples;

        [ObservableProperty]
        private ObservableCollection<LibraryItem> _libraries;

        [ObservableProperty]
        private Sample _selectedSample;

        [ObservableProperty]
        private string _statusMessage;

        [ObservableProperty]
        private float[] _currentWaveform;

        public MainWindowViewModel(DatabaseService db, ScannerService scanner, AudioAnalysisService audio, AudioPlayerService player)
        {
            _db = db;
            _scanner = scanner;
            _audioAnalysis = audio;
            _player = player;
            _samples = new ObservableCollection<Sample>();
            _libraries = new ObservableCollection<LibraryItem>();

            // Load initial data
            LoadSamplesAsync();
        }

        [RelayCommand]
        public async Task LoadSamplesAsync()
        {
            // Reset filters
            SelectedLibrary = null;
            SelectedCategory = null;
            FilterFavorites = false;
            SearchQuery = "";

            var data = await _db.GetSamplesAsync();
            Samples = new ObservableCollection<Sample>(data);
            StatusMessage = $"{Samples.Count} samples loaded.";
            await RefreshLibrariesAsync();
        }

        public async Task RefreshLibrariesAsync()
        {
            var libs = await _db.GetLibrariesAsync();
            Libraries = new ObservableCollection<LibraryItem>(libs);
        }

        [RelayCommand]
        public async Task FilterByLibraryAsync(LibraryItem lib)
        {
             if (lib == null) return;
             SelectedLibrary = lib;
             SelectedCategory = null; // Reset category when changing library? Or keep it?
             FilterFavorites = false;

             await ApplyFiltersAsync();
        }

        [RelayCommand]
        public async Task FilterByFavoritesAsync()
        {
             FilterFavorites = true;
             SelectedLibrary = null;
             SelectedCategory = null;
             await ApplyFiltersAsync();
        }

        [RelayCommand]
        public async Task FilterByCategoryAsync(string category)
        {
            if (SelectedCategory == category)
                SelectedCategory = null; // Toggle off
            else
                SelectedCategory = category;

            await ApplyFiltersAsync();
        }

        private async Task ApplyFiltersAsync()
        {
             // Start with all or by library
             System.Collections.Generic.List<Sample> data;

             if (FilterFavorites)
             {
                 data = await _db.GetFavoritesAsync();
             }
             else if (SelectedLibrary != null)
             {
                 data = await _db.GetSamplesByLibraryAsync(SelectedLibrary.Name);
             }
             else
             {
                 data = await _db.GetSamplesAsync();
             }

             // Apply Category Filter
             if (!string.IsNullOrEmpty(SelectedCategory))
             {
                 data = data.Where(s => s.Category.Equals(SelectedCategory, System.StringComparison.OrdinalIgnoreCase)).ToList();
             }

             // Apply Search Filter
             if (!string.IsNullOrEmpty(SearchQuery))
             {
                 var q = SearchQuery.ToLower();
                 data = data.Where(s => s.FileName.ToLower().Contains(q) || s.Key.ToLower().Contains(q)).ToList();
             }

             Samples = new ObservableCollection<Sample>(data);
             StatusMessage = $"Showing {Samples.Count} samples.";
        }

        [RelayCommand]
        public async Task ScanFolderAsync(string path)
        {
            StatusMessage = $"Scanning {path}...";
            await _scanner.ScanFolderAsync(path);
            await LoadSamplesAsync();
            StatusMessage = "Scan complete.";
        }

        [RelayCommand]
        public async Task PlaySampleAsync(Sample sample)
        {
            if (sample == null) return;
            SelectedSample = sample; // Ensure selection

            // Generate waveform (async to not block UI)
            // Ideally this should be cached or done efficiently
            System.Threading.ThreadPool.QueueUserWorkItem(state => {
                 var wave = _audioAnalysis.GetWaveform(sample.FilePath, 200);
                 Avalonia.Threading.Dispatcher.UIThread.Post(() => CurrentWaveform = wave);
            });

            await _player.Play(sample.FilePath);
        }

        [RelayCommand]
        public async Task ToggleFavoriteAsync(Sample sample)
        {
             if (sample == null) return;
             sample.IsFavorite = !sample.IsFavorite;
             await _db.SaveSampleAsync(sample);
             // Trigger update if needed
        }

        async partial void OnSearchQueryChanged(string value)
        {
            await ApplyFiltersAsync();
        }
    }
}
