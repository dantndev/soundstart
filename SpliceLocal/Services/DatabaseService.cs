using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using SQLite;
using SpliceLocal.Models;

namespace SpliceLocal.Services
{
    public class DatabaseService
    {
        private SQLiteAsyncConnection _database;

        public DatabaseService()
        {
            var folder = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            Directory.CreateDirectory(Path.Combine(folder, "SpliceLocal"));
            var path = Path.Combine(folder, "SpliceLocal", "samples.db3");
            _database = new SQLiteAsyncConnection(path);
            _database.CreateTableAsync<Sample>().Wait();
        }

        public Task<List<Sample>> GetSamplesAsync()
        {
            return _database.Table<Sample>().ToListAsync();
        }

        public Task<List<Sample>> GetSamplesByLibraryAsync(string libraryName)
        {
            return _database.Table<Sample>().Where(s => s.LibraryName == libraryName).ToListAsync();
        }

        public Task<List<Sample>> GetFavoritesAsync()
        {
            return _database.Table<Sample>().Where(s => s.IsFavorite).ToListAsync();
        }

        public Task<int> SaveSampleAsync(Sample sample)
        {
            if (sample.Id != 0)
            {
                return _database.UpdateAsync(sample);
            }
            else
            {
                return _database.InsertAsync(sample);
            }
        }

        public async Task InsertAllAsync(IEnumerable<Sample> samples)
        {
            await _database.InsertAllAsync(samples);
        }

        public Task<int> DeleteSampleAsync(Sample sample)
        {
            return _database.DeleteAsync(sample);
        }

        public async Task<bool> SampleExistsAsync(string filePath)
        {
             var count = await _database.Table<Sample>().Where(s => s.FilePath == filePath).CountAsync();
             return count > 0;
        }

        public Task<List<Sample>> SearchSamplesAsync(string query)
        {
            return _database.Table<Sample>()
                            .Where(s => s.FileName.Contains(query) || s.LibraryName.Contains(query) || s.Category.Contains(query) || s.Key.Contains(query))
                            .ToListAsync();
        }

        public async Task<List<LibraryItem>> GetLibrariesAsync()
        {
             var samples = await _database.Table<Sample>().ToListAsync();
             var grouped = new List<LibraryItem>();

             // Group by in memory since SQLite-net-pcl doesn't support GroupBy properly in async
             // Optimize this for production with raw SQL if needed
             var dict = new Dictionary<string, int>();
             foreach(var s in samples)
             {
                 if (!string.IsNullOrEmpty(s.LibraryName))
                 {
                     if (!dict.ContainsKey(s.LibraryName)) dict[s.LibraryName] = 0;
                     dict[s.LibraryName]++;
                 }
             }

             foreach(var kvp in dict)
             {
                 grouped.Add(new LibraryItem { Name = kvp.Key, Count = kvp.Value });
             }

             return grouped;
        }

        public async Task DeleteLibraryAsync(string libraryName)
        {
             var samples = await _database.Table<Sample>().Where(s => s.LibraryName == libraryName).ToListAsync();
             foreach(var s in samples)
             {
                 await _database.DeleteAsync(s);
             }
        }

        public async Task RenameLibraryAsync(string oldName, string newName)
        {
             var samples = await _database.Table<Sample>().Where(s => s.LibraryName == oldName).ToListAsync();
             foreach(var s in samples)
             {
                 s.LibraryName = newName;
                 await _database.UpdateAsync(s);
             }
        }

        // Technically same as Rename logic, but semantically distinct for UI use
        public async Task MergeLibraryAsync(string sourceName, string targetName)
        {
             await RenameLibraryAsync(sourceName, targetName);
        }
    }
}
