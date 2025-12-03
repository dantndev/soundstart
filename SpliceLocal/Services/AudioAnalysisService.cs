using System;
using System.IO;
using System.Linq;
using NAudio.Wave;
using NLayer;

namespace SpliceLocal.Services
{
    public class AudioAnalysisService
    {
        public float[] GetWaveform(string filePath, int points)
        {
            try
            {
                var extension = Path.GetExtension(filePath).ToLower();
                if (extension == ".mp3")
                {
                    return GetMp3Waveform(filePath, points);
                }
                else if (extension == ".wav")
                {
                    return GetWavWaveform(filePath, points);
                }
                // Fallback for others or unimplemented
                return new float[points];
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error analyzing audio: {ex.Message}");
                return new float[points];
            }
        }

        private float[] GetWavWaveform(string filePath, int points)
        {
            using var reader = new AudioFileReader(filePath);
            return ReadWaveform(reader, points);
        }

        private float[] GetMp3Waveform(string filePath, int points)
        {
            try
            {
                // Try NAudio first (works well on Windows)
                using var reader = new AudioFileReader(filePath);
                return ReadWaveform(reader, points);
            }
            catch
            {
                // Fallback to NLayer (Managed MP3 decoder) for Linux/Mac
                try
                {
                    using var mp3File = new MpegFile(filePath);
                    return ReadWaveformMpeg(mp3File, points);
                }
                catch
                {
                     return new float[points];
                }
            }
        }

        private float[] ReadWaveform(AudioFileReader reader, int points)
        {
             long length = reader.Length;
             int bytesPerSample = reader.WaveFormat.BitsPerSample / 8;
             int channels = reader.WaveFormat.Channels;

             // Step size in bytes
             long step = Math.Max(1, length / points);
             step = step - (step % (bytesPerSample * channels));

             var waveform = new float[points];

             for (int i = 0; i < points; i++)
             {
                 if (reader.Position >= length) break;

                 int samplesToRead = 100;
                 var windowBuffer = new float[samplesToRead * channels];
                 int read = reader.Read(windowBuffer, 0, samplesToRead * channels);

                 if (read == 0) break;

                 float max = 0;
                 for (int j = 0; j < read; j++)
                 {
                     if (Math.Abs(windowBuffer[j]) > max) max = Math.Abs(windowBuffer[j]);
                 }
                 waveform[i] = max;

                 long newPos = reader.Position + step;
                 if (newPos < length)
                    reader.Position = newPos;
             }

             return waveform;
        }

        private float[] ReadWaveformMpeg(MpegFile reader, int points)
        {
             long length = reader.Length; // Length in samples * channels * bytes? NLayer Length is PCM bytes.
             int channels = reader.Channels;

             // NLayer ReadSamples returns floats directly
             // Step size in samples (floats)
             // Length is bytes. Float is 4 bytes.
             long totalSamples = length / 4;
             long step = Math.Max(1, totalSamples / points);

             var waveform = new float[points];
             var buffer = new float[1024];

             for (int i = 0; i < points; i++)
             {
                 if (reader.Position >= length) break;

                 int read = reader.ReadSamples(buffer, 0, Math.Min(buffer.Length, (int)step));
                 if (read == 0) break;

                 float max = 0;
                 for (int j = 0; j < read; j++)
                 {
                     if (Math.Abs(buffer[j]) > max) max = Math.Abs(buffer[j]);
                 }
                 waveform[i] = max;

                 // NLayer doesn't have easy Seek like Stream, but ReadSamples advances position.
                 // We read a chunk, processed it. Now skip the rest of the step?
                 // Actually ReadSamples advances. If we want to skip, we might need to SetTime or Read and discard.
                 // For simplicity/performance, let's just use what we read as representative of the chunk if step is large.
                 // But if step is huge, we are missing data. The simplistic "Max of first 100 samples" is an approximation.

                 // Skip logic:
                 long currentPos = reader.Position; // Bytes
                 long targetPos = currentPos + (step * 4) - (read * 4); // simplistic skip
                 if (targetPos < length)
                    reader.Position = targetPos;
             }

             return waveform;
        }
    }
}
