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
             var data = await _db.GetSamplesByLibraryAsync(lib.Name);
             Samples = new ObservableCollection<Sample>(data);
             StatusMessage = $"Library: {lib.Name} ({data.Count})";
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
            if (string.IsNullOrWhiteSpace(value))
            {
                await LoadSamplesAsync();
            }
            else
            {
                var data = await _db.SearchSamplesAsync(value);
                Samples = new ObservableCollection<Sample>(data);
            }
        }
    }
}
