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

        // Track if we are in a playback session to auto-play next tracks
        private bool _isPlayingSession;

        async partial void OnSelectedSampleChanged(Sample value)
        {
            if (_isPlayingSession && value != null)
            {
                await PlaySampleAsync(value);
            }
        }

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
            _player.PlaybackStopped += OnPlaybackStopped;
            _samples = new ObservableCollection<Sample>();
            _libraries = new ObservableCollection<LibraryItem>();

            // Load initial data
            LoadSamplesAsync();
        }

        private void OnPlaybackStopped(object sender, System.EventArgs e)
        {
            // Auto-play next if in session and natural stop
            // But we need to know if it was natural stop or user stop.
            // For now, PlaybackStopped is fired on natural stop in Service (or full Stop).
            // We can assume if IsPlayingSession is true, and we are not selecting another sample, we might play next.
            // But usually Splice loops the one-shot or stops.
            // User requested: "Si le doy play... y bajo con flechas... reproduzca". That is handled by SelectionChanged.
            // User requested: "Play toggle pause".
            // User requested: "Automatically change to play icon when finish". -> Handled by IsPlaying property binding.

            // Let's reset session if stopped naturally?
            // _isPlayingSession = false; // Maybe?
        }

        public AudioPlayerService Player => _player; // Expose for bindings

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

            _isPlayingSession = true;

            if (SelectedSample != sample)
            {
                SelectedSample = sample;
                return; // Let OnSelectedSampleChanged handle it
            }

            // If already playing THIS sample, toggle pause
            if (_player.IsPlaying && _player.CurrentTime > 0)
            {
                 await _player.Pause();
                 return;
            }
            else if (!_player.IsPlaying && _player.CurrentTime > 0)
            {
                 // Resume
                 await _player.Resume();
                 return;
            }

            // Start new playback
            System.Threading.ThreadPool.QueueUserWorkItem(state => {
                 var wave = _audioAnalysis.GetWaveform(sample.FilePath, 200);
                 Avalonia.Threading.Dispatcher.UIThread.Post(() => CurrentWaveform = wave);
            });

            // Pass total duration if possible for progress calculation on Mac
            _player.TotalTime = sample.DurationInSeconds;
            await _player.Play(sample.FilePath);
        }

        [RelayCommand]
        public async Task SeekToRatioAsync(double ratio)
        {
             if (SelectedSample != null && _player.TotalTime > 0)
             {
                 await _player.Seek(ratio * _player.TotalTime);
             }
        }

        [RelayCommand]
        public async Task PlayNextAsync()
        {
             if (Samples == null || SelectedSample == null) return;
             var index = Samples.IndexOf(SelectedSample);
             if (index >= 0 && index < Samples.Count - 1)
             {
                 SelectedSample = Samples[index + 1]; // Will trigger auto-play
             }
        }

        [RelayCommand]
        public async Task PlayPreviousAsync()
        {
             if (Samples == null || SelectedSample == null) return;
             var index = Samples.IndexOf(SelectedSample);
             if (index > 0)
             {
                 SelectedSample = Samples[index - 1]; // Will trigger auto-play
             }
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

        [RelayCommand]
        public async Task DeleteLibraryAsync(LibraryItem lib)
        {
             if (lib == null) return;
             await _db.DeleteLibraryAsync(lib.Name);
             await LoadSamplesAsync(); // Reload all
        }

        [RelayCommand]
        public async Task OpenLibraryFolderCommand(LibraryItem lib)
        {
             // We need to find at least one path
             if (lib == null) return;
             var samples = await _db.GetSamplesByLibraryAsync(lib.Name);
             if (samples.Count > 0)
             {
                 var path = System.IO.Path.GetDirectoryName(samples[0].FilePath);
                 if (System.IO.Directory.Exists(path))
                 {
                      try
                      {
                          // Platform specific open
                          if (System.Runtime.InteropServices.RuntimeInformation.IsOSPlatform(System.Runtime.InteropServices.OSPlatform.Windows))
                          {
                              System.Diagnostics.Process.Start("explorer.exe", path);
                          }
                          else if (System.Runtime.InteropServices.RuntimeInformation.IsOSPlatform(System.Runtime.InteropServices.OSPlatform.OSX))
                          {
                              System.Diagnostics.Process.Start("open", path);
                          }
                          else
                          {
                              System.Diagnostics.Process.Start("xdg-open", path);
                          }
                      }
                      catch {}
                 }
             }
        }

        [RelayCommand]
        public void RenameLibraryCommand(LibraryItem lib)
        {
            IsRenameVisible = true;
            RenameSourceLibrary = lib;
            NewLibraryName = lib.Name;
        }

        [RelayCommand]
        public async Task MergeLibraryCommand(LibraryItem lib)
        {
            IsMergeVisible = true;
            RenameSourceLibrary = lib; // Reuse for source

            // Populate target libraries (exclude current)
            var libs = await _db.GetLibrariesAsync();
            MergeTargetLibraries = new ObservableCollection<LibraryItem>(libs.Where(l => l.Name != lib.Name));
        }

        [ObservableProperty]
        private bool _isRenameVisible;

        [ObservableProperty]
        private bool _isMergeVisible;

        [ObservableProperty]
        private LibraryItem _renameSourceLibrary;

        [ObservableProperty]
        private string _newLibraryName;

        [ObservableProperty]
        private ObservableCollection<LibraryItem> _mergeTargetLibraries;

        [ObservableProperty]
        private LibraryItem _selectedMergeTarget;

        [RelayCommand]
        public async Task ConfirmRenameAsync()
        {
             if (RenameSourceLibrary != null && !string.IsNullOrWhiteSpace(NewLibraryName))
             {
                 await _db.RenameLibraryAsync(RenameSourceLibrary.Name, NewLibraryName);
                 IsRenameVisible = false;
                 await LoadSamplesAsync();
             }
        }

        [RelayCommand]
        public async Task ConfirmMergeAsync()
        {
             if (RenameSourceLibrary != null && SelectedMergeTarget != null)
             {
                 await _db.MergeLibraryAsync(RenameSourceLibrary.Name, SelectedMergeTarget.Name);
                 IsMergeVisible = false;
                 await LoadSamplesAsync();
             }
        }

        [RelayCommand]
        public void CancelRename()
        {
            IsRenameVisible = false;
            IsMergeVisible = false;
        }

        // Import Overlay Logic
        [ObservableProperty]
        private bool _isImportVisible;

        [ObservableProperty]
        private string _importPath;

        [ObservableProperty]
        private string _importLibraryName;

        [ObservableProperty]
        private string _importGenre;

        public void ShowImportDialog(string path)
        {
             ImportPath = path;
             ImportLibraryName = new System.IO.DirectoryInfo(path).Name;
             ImportGenre = "";
             IsImportVisible = true;
        }

        [RelayCommand]
        public async Task ConfirmImportAsync()
        {
             if (!string.IsNullOrWhiteSpace(ImportPath))
             {
                 // We can pass ImportGenre to scanner?
                 // Current scanner heuristic overrides genre.
                 // But we can add a fallback or override.
                 // For now, let's just use the Name.
                 // TODO: Update ScannerService to accept default genre if needed.

                 StatusMessage = $"Scanning {ImportPath}...";
                 IsImportVisible = false;

                 await _scanner.ScanFolderAsync(ImportPath, ImportLibraryName);
                 await LoadSamplesAsync();
                 StatusMessage = "Scan complete.";
             }
        }

        [RelayCommand]
        public void CancelImport()
        {
            IsImportVisible = false;
        }
    }
}
