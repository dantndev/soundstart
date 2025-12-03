using System;
using SQLite;

namespace SpliceLocal.Models
{
    public class Sample
    {
        [PrimaryKey, AutoIncrement]
        public int Id { get; set; }

        [Indexed]
        public string FilePath { get; set; }

        public string FileName { get; set; }
        public string LibraryName { get; set; }
        public string Category { get; set; } // e.g., "Drums", "Bass"
        public string SubCategory { get; set; } // e.g., "Kick", "Snare"

        public string Key { get; set; }
        public int Bpm { get; set; }
        public double DurationInSeconds { get; set; }

        public bool IsFavorite { get; set; }
        public DateTime DateAdded { get; set; }

        [Ignore]
        public string DisplayDuration => TimeSpan.FromSeconds(DurationInSeconds).ToString(@"mm\:ss");
    }
}
