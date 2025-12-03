using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using NAudio.Wave;

namespace SpliceLocal.Services
{
    public class AudioPlayerService
    {
        // Windows
        private IWavePlayer _waveOut;
        private AudioFileReader _audioFileReader;

        // Mac/Linux
        private Process _playbackProcess;

        public async Task Play(string filePath)
        {
            await Stop();

            if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            {
                PlayWindows(filePath);
            }
            else if (RuntimeInformation.IsOSPlatform(OSPlatform.OSX))
            {
                PlayMac(filePath);
            }
            else
            {
                // Linux fallback
                PlayLinux(filePath);
            }
        }

        public Task Stop()
        {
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
            return Task.CompletedTask;
        }

        private void PlayWindows(string filePath)
        {
            try
            {
                _waveOut = new WaveOutEvent();
                _audioFileReader = new AudioFileReader(filePath);
                _waveOut.Init(_audioFileReader);
                _waveOut.Play();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error playing on Windows: {ex.Message}");
            }
        }

        private void PlayMac(string filePath)
        {
            try
            {
                // Use array for arguments to avoid shell injection/quoting issues
                _playbackProcess = Process.Start(new ProcessStartInfo
                {
                    FileName = "afplay",
                    ArgumentList = { filePath },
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
