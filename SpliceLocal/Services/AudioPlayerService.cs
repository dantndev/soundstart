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
        public string CurrentFilePath => _currentFilePath;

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
                    try {
                       CurrentTime = _audioFileReader.CurrentTime.TotalSeconds;
                    } catch {}
                }
            }
            else
            {
                 // Estimate for Mac/Linux as we can't easily read progress from afplay/paplay
                 if (_playbackProcess != null && !_playbackProcess.HasExited)
                 {
                     CurrentTime += 0.1;
                 }
                 else if (IsPlaying && _playbackProcess != null && _playbackProcess.HasExited)
                 {
                     // Process exited naturally
                     // We invoke stop logic but without killing process
                     IsPlaying = false;
                     _timer.Stop();
                     PlaybackStopped?.Invoke(this, EventArgs.Empty);
                 }
            }
        }

        public async Task Play(string filePath)
        {
            // Ensure we stop previous playback completely
            await Stop();

            _currentFilePath = filePath;
            CurrentTime = 0;
            TotalTime = 0; // Reset, caller usually sets this if known, or we read it

            if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            {
                await Task.Run(() => PlayWindows(filePath));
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
                await Stop(); // No easy pause for afplay/aplay CLI, just stop. Resume will need Seek.
            }
        }

        public async Task Resume()
        {
            if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            {
                if (_waveOut != null && _audioFileReader != null)
                {
                    _waveOut.Play();
                    IsPlaying = true;
                    _timer.Start();
                }
                else if (!string.IsNullOrEmpty(_currentFilePath))
                {
                    await Play(_currentFilePath);
                }
            }
            else
            {
                if (!string.IsNullOrEmpty(_currentFilePath))
                {
                    // Resume logic for Mac/Linux involves restarting at Last Time
                    await PlayAtTime(_currentFilePath, CurrentTime);
                }
            }
        }

        // Helper for Resume on Mac/Linux
        private async Task PlayAtTime(string filePath, double time)
        {
            await Stop();
            _currentFilePath = filePath;
            CurrentTime = time;

            if (RuntimeInformation.IsOSPlatform(OSPlatform.OSX)) PlayMac(filePath, time);
            else PlayLinux(filePath); // Linux basic (no seek implemented for paplay here yet)

            IsPlaying = true;
            _timer.Start();
        }

        public async Task Stop()
        {
            _timer.Stop();
            IsPlaying = false;

            if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            {
                if (_waveOut != null)
                {
                    try
                    {
                        _waveOut.Stop();
                        _waveOut.Dispose();
                    } catch {}
                    _waveOut = null;
                }
                if (_audioFileReader != null)
                {
                    try { _audioFileReader.Dispose(); } catch {}
                    _audioFileReader = null;
                }
            }
            else
            {
                if (_playbackProcess != null)
                {
                    try
                    {
                        if (!_playbackProcess.HasExited) _playbackProcess.Kill();
                        _playbackProcess.Dispose();
                    } catch {}
                    _playbackProcess = null;
                }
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
                     // Check if this event is relevant (not caused by manual Stop)
                     // If we manually called Stop(), IsPlaying is already false.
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
                // Fallback
            }
        }
    }
}
