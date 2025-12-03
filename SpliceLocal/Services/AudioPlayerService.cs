using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Timers;
using CommunityToolkit.Mvvm.ComponentModel;
using NAudio.Wave;

namespace SpliceLocal.Services
{
    public partial class AudioPlayerService : ObservableObject
    {
        // Windows
        private IWavePlayer _waveOut;
        private AudioFileReader _audioFileReader;

        // Mac/Linux
        private Process _playbackProcess;
        private string _currentFilePath;

        // State
        [ObservableProperty]
        private bool _isPlaying;

        [ObservableProperty]
        private double _currentTime;

        [ObservableProperty]
        private double _totalTime;

        private Timer _timer;

        public event EventHandler PlaybackStopped;

        public AudioPlayerService()
        {
            _timer = new Timer(100);
            _timer.Elapsed += OnTimerElapsed;
        }

        private void OnTimerElapsed(object sender, ElapsedEventArgs e)
        {
            if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            {
                if (_audioFileReader != null)
                {
                    CurrentTime = _audioFileReader.CurrentTime.TotalSeconds;
                    // Check manual stop? WaveOut fires event
                }
            }
            else
            {
                 // Estimate? or read? Mac afplay doesn't output progress easily.
                 // We will just increment timer for visual feedback if process is running
                 if (_playbackProcess != null && !_playbackProcess.HasExited)
                 {
                     CurrentTime += 0.1;
                 }
                 else if (IsPlaying)
                 {
                     // Process exited
                     Stop().Wait();
                     PlaybackStopped?.Invoke(this, EventArgs.Empty);
                 }
            }
        }

        public async Task Play(string filePath)
        {
            await Stop();

            _currentFilePath = filePath;
            CurrentTime = 0;
            // Approximate Total Time (will be updated for Windows, maybe calculated for Mac)
            // Ideally we get duration from MetadataService or File, but here we can try:
            TotalTime = 0; // Reset

            if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            {
                PlayWindows(filePath);
            }
            else if (RuntimeInformation.IsOSPlatform(OSPlatform.OSX))
            {
                PlayMac(filePath, 0);
            }
            else
            {
                PlayLinux(filePath);
            }

            IsPlaying = true;
            _timer.Start();
        }

        public async Task Pause()
        {
            if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            {
                _waveOut?.Pause();
                IsPlaying = false;
                _timer.Stop();
            }
            else
            {
                await Stop(); // No easy pause for afplay, just stop. Resume will need Seek.
            }
        }

        public async Task Resume()
        {
            if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            {
                _waveOut?.Play();
                IsPlaying = true;
                _timer.Start();
            }
            else
            {
                if (!string.IsNullOrEmpty(_currentFilePath))
                {
                    if (RuntimeInformation.IsOSPlatform(OSPlatform.OSX))
                         PlayMac(_currentFilePath, CurrentTime); // Seek resume
                    else
                         PlayLinux(_currentFilePath); // Restart (Linux simple)

                    IsPlaying = true;
                    _timer.Start();
                }
            }
        }

        public async Task Stop()
        {
            _timer.Stop();
            IsPlaying = false;

            if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            {
                _waveOut?.Stop();
                _waveOut?.Dispose();
                _waveOut = null;
                _audioFileReader?.Dispose();
                _audioFileReader = null;
            }
            else
            {
                if (_playbackProcess != null && !_playbackProcess.HasExited)
                {
                    _playbackProcess.Kill();
                    _playbackProcess.Dispose();
                }
                _playbackProcess = null;
            }
        }

        public async Task Seek(double seconds)
        {
            if (seconds < 0) seconds = 0;

            CurrentTime = seconds;

            if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            {
                if (_audioFileReader != null)
                {
                    _audioFileReader.CurrentTime = TimeSpan.FromSeconds(seconds);
                }
            }
            else if (RuntimeInformation.IsOSPlatform(OSPlatform.OSX))
            {
                // Restart afplay at new time
                bool wasPlaying = IsPlaying;
                await Stop();
                _timer.Stop();
                PlayMac(_currentFilePath, seconds);
                if (wasPlaying)
                {
                    IsPlaying = true;
                    _timer.Start();
                }
            }
        }

        private void PlayWindows(string filePath)
        {
            try
            {
                _waveOut = new WaveOutEvent();
                _waveOut.PlaybackStopped += (s, e) => {
                     if (IsPlaying) {
                         IsPlaying = false;
                         _timer.Stop();
                         PlaybackStopped?.Invoke(this, EventArgs.Empty);
                     }
                };

                _audioFileReader = new AudioFileReader(filePath);
                TotalTime = _audioFileReader.TotalTime.TotalSeconds;
                _waveOut.Init(_audioFileReader);
                _waveOut.Play();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error playing on Windows: {ex.Message}");
            }
        }

        private void PlayMac(string filePath, double offsetSeconds)
        {
            try
            {
                // Use array for arguments
                // afplay -t <seconds> <file>
                var args = new System.Collections.Generic.List<string>();
                if (offsetSeconds > 0)
                {
                    args.Add("-t");
                    args.Add(offsetSeconds.ToString(System.Globalization.CultureInfo.InvariantCulture));
                }
                args.Add(filePath);

                _playbackProcess = Process.Start(new ProcessStartInfo
                {
                    FileName = "afplay",
                    ArgumentList = { "-t", offsetSeconds.ToString(System.Globalization.CultureInfo.InvariantCulture), filePath },
                    UseShellExecute = false,
                    CreateNoWindow = true
                });

                // Note: We need TotalTime for progress bar.
                // We rely on MetadataService passing Duration to Sample, and Sample to VM.
                // AudioPlayerService might not know TotalTime on Mac unless we inspect file.
                // We will rely on VM setting TotalTime if needed, or just let Timer increment.
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error playing on Mac: {ex.Message}");
            }
        }

        private void PlayLinux(string filePath)
        {
            try
            {
                // Use ArgumentList for safety with spaces
                string player = "paplay";

                _playbackProcess = Process.Start(new ProcessStartInfo
                {
                    FileName = player,
                    ArgumentList = { filePath },
                    UseShellExecute = false,
                    CreateNoWindow = true
                });
            }
            catch
            {
                try
                {
                    _playbackProcess = Process.Start(new ProcessStartInfo
                    {
                        FileName = "aplay",
                        ArgumentList = { filePath },
                        UseShellExecute = false,
                        CreateNoWindow = true
                    });
                }
                catch {}
            }
        }
    }
}
