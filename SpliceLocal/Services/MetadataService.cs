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

            if (lowerName.Contains("kick") || lowerFolder.Contains("kick")) { category = "Drums"; subCategory = "Kick"; }
            else if (lowerName.Contains("snare") || lowerFolder.Contains("snare")) { category = "Drums"; subCategory = "Snare"; }
            else if (lowerName.Contains("clap") || lowerFolder.Contains("clap")) { category = "Drums"; subCategory = "Clap"; }
            else if (lowerName.Contains("hat") || lowerFolder.Contains("hat") || lowerName.Contains("cymbal")) { category = "Drums"; subCategory = "HiHat"; }
            else if (lowerName.Contains("bass") || lowerFolder.Contains("bass")) { category = "Bass"; subCategory = "Bass"; }
            else if (lowerName.Contains("synth") || lowerFolder.Contains("synth") || lowerName.Contains("lead")) { category = "Synth"; subCategory = "Lead"; }
            else if (lowerName.Contains("fx") || lowerFolder.Contains("fx")) { category = "FX"; subCategory = "FX"; }
            else if (lowerName.Contains("loop") || lowerFolder.Contains("loop")) { category = "Loops"; subCategory = "Loop"; }
            else if (lowerName.Contains("vocal") || lowerFolder.Contains("vocal")) { category = "Vocals"; subCategory = "Vocal"; }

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
