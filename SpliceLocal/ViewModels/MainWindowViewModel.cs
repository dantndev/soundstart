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
        private string _searchQuery = "";

        [ObservableProperty]
        private string? _selectedCategory;

        [ObservableProperty]
        private LibraryItem? _selectedLibrary;

        [ObservableProperty]
        private bool _filterFavorites;

        // Active View State for Sidebar highlighting
        // "AllSounds", "Favorites", "Library"
        [ObservableProperty]
        private string _activeView = "AllSounds";

        [ObservableProperty]
        private ObservableCollection<Sample> _samples;

        [ObservableProperty]
        private ObservableCollection<LibraryItem> _libraries;

        [ObservableProperty]
        private Sample? _selectedSample;

        // Track if we are in a playback session to auto-play next tracks
        private bool _isPlayingSession;

        async partial void OnSelectedSampleChanged(Sample? value)
        {
            if (_isPlayingSession && value != null)
            {
                // Only auto-play if the change wasn't caused by a manual Play command
                // that already started playback.
                // But simplified: Just calling PlaySampleAsync handles logic.
                // However, we must ensure we don't double-trigger if PlaySampleAsync SET the selection.
                // We'll rely on PlaySampleAsync logic to handle "New Track".

                // If the user clicked the row (not play button), we want to preview.
                // But we don't know the source of change easily here without complex flags.
                // Let's assume if session is active, we preview.
                await PlaySampleAsync(value);
            }
        }

        [ObservableProperty]
        private string _statusMessage = "";

        [ObservableProperty]
        private string _currentViewTitle = "All Sounds";

        [ObservableProperty]
        private ObservableCollection<string> _dynamicFilterTags;

        [ObservableProperty]
        private float[] _currentWaveform = new float[0];

        public MainWindowViewModel(DatabaseService db, ScannerService scanner, AudioAnalysisService audio, AudioPlayerService player)
        {
            _db = db;
            _scanner = scanner;
            _audioAnalysis = audio;
            _player = player;
            _player.PlaybackStopped += OnPlaybackStopped;
            _samples = new ObservableCollection<Sample>();
            _libraries = new ObservableCollection<LibraryItem>();
            _dynamicFilterTags = new ObservableCollection<string>();

            // Load initial data
            LoadSamplesAsync();
        }

        private void OnPlaybackStopped(object? sender, System.EventArgs e)
        {
             // Optional: Reset session or handle queue?
        }

        public AudioPlayerService Player => _player;

        [RelayCommand]
        public async Task LoadSamplesAsync()
        {
            // Reset filters
            SelectedLibrary = null;
            SelectedCategory = null;
            FilterFavorites = false;
            SearchQuery = "";
            ActiveView = "AllSounds";

            CurrentViewTitle = "All Sounds";

            var data = await _db.GetSamplesAsync();
            Samples = new ObservableCollection<Sample>(data);
            StatusMessage = $"{Samples.Count} samples loaded.";

            UpdateDynamicTags(data);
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
             SelectedCategory = null;
             FilterFavorites = false;
             ActiveView = "Library";

             CurrentViewTitle = lib.Name;

             await ApplyFiltersAsync();
        }

        [RelayCommand]
        public async Task FilterByFavoritesAsync()
        {
             FilterFavorites = true;
             SelectedLibrary = null;
             SelectedCategory = null;
             CurrentViewTitle = "Favorites";
             ActiveView = "Favorites";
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
                 // Filter by Category OR SubCategory (if matches tag)
                 data = data.Where(s =>
                     s.Category.Equals(SelectedCategory, System.StringComparison.OrdinalIgnoreCase) ||
                     s.SubCategory.Equals(SelectedCategory, System.StringComparison.OrdinalIgnoreCase)
                 ).ToList();
             }

             // Apply Search Filter
             if (!string.IsNullOrEmpty(SearchQuery))
             {
                 var q = SearchQuery.ToLower();
                 data = data.Where(s => s.FileName.ToLower().Contains(q) || s.Key.ToLower().Contains(q)).ToList();
             }

             Samples = new ObservableCollection<Sample>(data);
             StatusMessage = $"Showing {Samples.Count} samples.";

             // Update tags only if we changed Library or Global view (not when clicking a tag itself)
             // But if we click a tag, we might want to drill down?
             // Splice logic: The tags bar usually shows *available* tags in the current context.
             // If I am in "All Sounds", tags are genres.
             // If I am in a Library, tags are subfolders/instruments.
             // We should update tags based on the *Base* data (before category filter) to allow switching.

             // We need the data *before* category filter for tags.
             System.Collections.Generic.List<Sample> baseData;
             if (FilterFavorites) baseData = await _db.GetFavoritesAsync();
             else if (SelectedLibrary != null) baseData = await _db.GetSamplesByLibraryAsync(SelectedLibrary.Name);
             else baseData = await _db.GetSamplesAsync();

             UpdateDynamicTags(baseData);
         }

         private void UpdateDynamicTags(System.Collections.Generic.List<Sample> data)
         {
             if (data == null || data.Count == 0)
             {
                 DynamicFilterTags = new ObservableCollection<string>();
                 return;
             }

             // Logic:
             // 1. Collect all distinct Categories and SubCategories.
             // 2. If in Library, prioritize SubCategories (Folder names usually map to this or Category).
             // 3. Exclude "Other".

             var categories = data.Select(s => s.Category)
                                  .Where(s => !string.IsNullOrEmpty(s) && s != "Other")
                                  .Distinct();

             var subCategories = data.Select(s => s.SubCategory)
                                     .Where(s => !string.IsNullOrEmpty(s) && s != "Other" && s != "Loop") // "Loop" generic is boring
                                     .Distinct();

             // Combine and sort
             var allTags = categories.Concat(subCategories).Distinct().OrderBy(s => s).ToList();

             // Limit if too many?
             DynamicFilterTags = new ObservableCollection<string>(allTags);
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
        public async Task PlaySampleAsync(Sample? sample)
        {
            if (sample == null) return;

            _isPlayingSession = true;

            // Check if this is the currently playing track
            bool isCurrentTrack = _player.CurrentFilePath == sample.FilePath;

            // Handle Selection
            if (SelectedSample != sample)
            {
                // This will trigger OnSelectedSampleChanged -> PlaySampleAsync(sample) again.
                // We should avoid double play call.
                // But changing SelectedSample is necessary for UI highlight.
                // To avoid recursion loop or double play, we can check if we are already playing this sample logic.
                // Actually, if we set SelectedSample, the OnChanged handler calls PlaySampleAsync.
                // So we can just return here?
                // BUT: If the user clicks "Play" on a row, they expect it to play.
                // If we return, OnChanged calls Play. That works.
                SelectedSample = sample;
                return;
            }

            if (isCurrentTrack)
            {
                // Toggle Logic
                if (_player.IsPlaying)
                {
                     await _player.Pause();
                     return;
                }
                else if (_player.CurrentTime > 0) // Paused
                {
                     await _player.Resume();
                     return;
                }
                // If stopped but isCurrent (rare), just play from start
            }

            // Start new playback
            System.Threading.ThreadPool.QueueUserWorkItem(state => {
                 var wave = _audioAnalysis.GetWaveform(sample.FilePath, 200);
                 Avalonia.Threading.Dispatcher.UIThread.Post(() => CurrentWaveform = wave);
            });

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
        public async Task SeekToTimeAsync(double time)
        {
             if (SelectedSample != null)
             {
                 await _player.Seek(time);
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
        public async Task ToggleFavoriteAsync(Sample? sample)
        {
             if (sample == null) return;
             sample.IsFavorite = !sample.IsFavorite;
             await _db.SaveSampleAsync(sample);

             // If we are in Favorites view, we should refresh?
             if (FilterFavorites && !sample.IsFavorite)
             {
                 Samples.Remove(sample);
             }
        }

        async partial void OnSearchQueryChanged(string value)
        {
            await ApplyFiltersAsync();
        }

        [RelayCommand]
        public async Task DeleteLibraryAsync(LibraryItem? lib)
        {
             if (lib == null) return;
             await _db.DeleteLibraryAsync(lib.Name);
             await LoadSamplesAsync();
        }

        [RelayCommand]
        public async Task OpenLibraryFolderCommand(LibraryItem? lib)
        {
             if (lib == null) return;
             var samples = await _db.GetSamplesByLibraryAsync(lib.Name);
             if (samples.Count > 0)
             {
                 var path = System.IO.Path.GetDirectoryName(samples[0].FilePath);
                 if (System.IO.Directory.Exists(path))
                 {
                      try
                      {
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
            RenameSourceLibrary = lib;
            var libs = await _db.GetLibrariesAsync();
            MergeTargetLibraries = new ObservableCollection<LibraryItem>(libs.Where(l => l.Name != lib.Name));
        }

        [ObservableProperty]
        private bool _isRenameVisible;

        [ObservableProperty]
        private bool _isMergeVisible;

        [ObservableProperty]
        private LibraryItem? _renameSourceLibrary;

        [ObservableProperty]
        private string _newLibraryName = "";

        [ObservableProperty]
        private ObservableCollection<LibraryItem> _mergeTargetLibraries = new();

        [ObservableProperty]
        private LibraryItem? _selectedMergeTarget;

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
        private string _importPath = "";

        [ObservableProperty]
        private string _importLibraryName = "";

        [ObservableProperty]
        private string _importGenre = "";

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
