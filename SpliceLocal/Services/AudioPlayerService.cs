using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using NetCoreAudio;

namespace SpliceLocal.Services
{
    public class AudioPlayerService
    {
        private readonly Player _player;

        public AudioPlayerService()
        {
            _player = new Player();
        }

        public async Task Play(string filePath)
        {
             await _player.Stop();
             await _player.Play(filePath);
        }

        public Task Stop()
        {
            return _player.Stop();
        }

        public Task Pause()
        {
            return _player.Pause();
        }

        public Task Resume()
        {
            return _player.Resume();
        }
    }
}
