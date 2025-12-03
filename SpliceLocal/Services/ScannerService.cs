using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using SpliceLocal.Models;

namespace SpliceLocal.Services
{
    public class ScannerService
    {
        private readonly MetadataService _metadataService;
        private readonly DatabaseService _databaseService;

        public ScannerService(DatabaseService databaseService)
        {
            _databaseService = databaseService;
            _metadataService = new MetadataService();
        }

        public async Task ScanFolderAsync(string folderPath, string libraryName = null)
        {
            if (string.IsNullOrEmpty(libraryName))
            {
                libraryName = new DirectoryInfo(folderPath).Name;
            }

            var allowedExtensions = new[] { ".wav", ".mp3", ".aiff", ".flac", ".ogg" };
            var files = Directory.GetFiles(folderPath, "*.*", SearchOption.AllDirectories)
                .Where(f => allowedExtensions.Contains(Path.GetExtension(f).ToLower()));

            var newSamples = new List<Sample>();

            foreach (var file in files)
            {
                if (await _databaseService.SampleExistsAsync(file)) continue;

                var fileInfo = new FileInfo(file);
                var parentFolder = fileInfo.Directory?.Name ?? "";

                var (key, bpm, category, subCategory) = _metadataService.ExtractMetadataFromName(fileInfo.Name, parentFolder);
                var duration = _metadataService.GetDuration(file);

                var sample = new Sample
                {
                    FilePath = file,
                    FileName = fileInfo.Name,
                    LibraryName = libraryName,
                    Category = category,
                    SubCategory = subCategory,
                    Key = key,
                    Bpm = bpm,
                    DurationInSeconds = duration,
                    DateAdded = DateTime.Now,
                    IsFavorite = false
                };
                newSamples.Add(sample);
            }

            if (newSamples.Count > 0)
            {
                await _databaseService.InsertAllAsync(newSamples);
            }
        }
    }
}
