using System;
using System.IO;
using System.Text.RegularExpressions;
using TagLib;

namespace SpliceLocal.Services
{
    public class MetadataService
    {
        public (string Key, int Bpm, string Category, string SubCategory) ExtractMetadataFromName(string fileName, string parentFolder)
        {
            string key = "";
            int bpm = 0;
            string category = "Other";
            string subCategory = "Other";

            // Extract BPM
            var bpmMatch = Regex.Match(fileName, @"(\d+)\s?bpm", RegexOptions.IgnoreCase);
            if (!bpmMatch.Success)
            {
                bpmMatch = Regex.Match(fileName, @"_(\d{2,3})_", RegexOptions.IgnoreCase); // e.g. _120_
            }
            if (bpmMatch.Success && int.TryParse(bpmMatch.Groups[1].Value, out int parsedBpm))
            {
                bpm = parsedBpm;
            }

            // Extract Key
            // Patterns: Cm, C min, C minor, C#, C#m, etc.
            // Simplified regex for standard keys
            var keyMatch = Regex.Match(fileName, @"([A-G][#b]?)\s?(maj|min|m)?", RegexOptions.IgnoreCase);
            if (keyMatch.Success)
            {
                // Refine logic could be added here to standardise key names
                key = keyMatch.Value.Trim();
                if (key.EndsWith("_") || key.EndsWith("-")) key = key.Substring(0, key.Length - 1);
            }
            else
            {
                key = "";
            }

            // Category/SubCategory based on Folder Name or File Name
            string lowerName = fileName.ToLower();
            string lowerFolder = parentFolder.ToLower();

            // Refined Instrument/Category detection
            if (lowerName.Contains("kick") || lowerFolder.Contains("kick")) { category = "Drums"; subCategory = "Kick"; }
            else if (lowerName.Contains("snare") || lowerFolder.Contains("snare")) { category = "Drums"; subCategory = "Snare"; }
            else if (lowerName.Contains("clap") || lowerFolder.Contains("clap")) { category = "Drums"; subCategory = "Clap"; }
            else if (lowerName.Contains("hat") || lowerFolder.Contains("hat") || lowerName.Contains("cymbal")) { category = "Drums"; subCategory = "HiHat"; }
            else if (lowerName.Contains("perc") || lowerFolder.Contains("perc")) { category = "Drums"; subCategory = "Percussion"; }
            else if (lowerName.Contains("bass") || lowerFolder.Contains("bass")) { category = "Bass"; subCategory = "Bass"; }
            else if (lowerName.Contains("synth") || lowerFolder.Contains("synth") || lowerName.Contains("lead")) { category = "Synth"; subCategory = "Lead"; }
            else if (lowerName.Contains("piano") || lowerFolder.Contains("piano") || lowerName.Contains("keys")) { category = "Instruments"; subCategory = "Piano"; }
            else if (lowerName.Contains("guitar") || lowerFolder.Contains("guitar")) { category = "Instruments"; subCategory = "Guitar"; }
            else if (lowerName.Contains("string") || lowerFolder.Contains("string") || lowerName.Contains("orchestra")) { category = "Instruments"; subCategory = "Strings"; }
            else if (lowerName.Contains("fx") || lowerFolder.Contains("fx") || lowerName.Contains("riser") || lowerName.Contains("downlifter")) { category = "FX"; subCategory = "FX"; }
            else if (lowerName.Contains("vocal") || lowerFolder.Contains("vocal") || lowerName.Contains("acapella")) { category = "Vocals"; subCategory = "Vocal"; }

            // Loop vs One-Shot refinement
            // If explicit "loop" in name/folder, allow override or dual tag?
            // For now, Category prevails.
            // We can detect Loop by duration if not explicit.
            // But user asked for "Loops", "Shots" as filters.
            // Let's create a derived property or just put it in SubCategory/Category?
            // User asked: "En el menu de filtros que haya mas opciones como loops, shots".
            // I'll try to append it or use a separate logic.
            // Actually, if it's a loop, maybe Category="Loops" is too broad if it's a "Drum Loop".
            // Let's stick to "Loops" as a Category if explicitly named, otherwise Instruments.

            if (lowerName.Contains("loop") || lowerFolder.Contains("loop"))
            {
                // If it was Drums, keep Drums but maybe append?
                // For simplicity in this app structure (Single Category string),
                // I will prioritize "Loops" if the user wants a Loops tab.
                // Or I can add "Loops" as a separate tag?
                // Let's try to detect if it is a Loop and set Category="Loops" if it wasn't already specific?
                // Or user prefers "Loops" as a main filter.
                // Let's set Category="Loops" if explicit, BUT if it's "Drum Loop", maybe "Drums"?
                // Let's check duration. > 30s is likely a track/stem.
                // 2s - 30s could be loop.
                // < 2s is One-Shot.
                // This is heuristic.
                // I will adhere to "Loops" category if filename says "loop".
                if (!category.Equals("Drums") && !category.Equals("Bass")) // Keep instrument context if possible?
                    category = "Loops";
            }

            return (key, bpm, category, subCategory);
        }

        public double GetDuration(string filePath)
        {
            try
            {
                using var tfile = TagLib.File.Create(filePath);
                return tfile.Properties.Duration.TotalSeconds;
            }
            catch
            {
                return 0;
            }
        }
    }
}
