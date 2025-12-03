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
            var keyMatch = Regex.Match(fileName, @"([A-G][#b]?)\s?(maj|min|m)?", RegexOptions.IgnoreCase);
            if (keyMatch.Success)
            {
                key = keyMatch.Value.Trim();
                if (key.EndsWith("_") || key.EndsWith("-")) key = key.Substring(0, key.Length - 1);
            }
            else
            {
                key = "";
            }

            // Normalization
            string lowerName = fileName.ToLower();
            string lowerFolder = parentFolder.ToLower();

            // ---------------------------------------------------------
            // HEURISTIC DETECTION
            // ---------------------------------------------------------

            // DRUMS
            if (IsMatch(lowerName, lowerFolder, "kick", "bd")) { category = "Drums"; subCategory = "Kick"; }
            else if (IsMatch(lowerName, lowerFolder, "snare", "sd")) { category = "Drums"; subCategory = "Snare"; }
            else if (IsMatch(lowerName, lowerFolder, "clap", "cp")) { category = "Drums"; subCategory = "Clap"; }
            else if (IsMatch(lowerName, lowerFolder, "hat", "hihat", "cymbal", "crash", "ride", "oh", "ch")) { category = "Drums"; subCategory = "HiHat"; }
            else if (IsMatch(lowerName, lowerFolder, "perc", "bongo", "conga", "shaker", "tamb")) { category = "Drums"; subCategory = "Percussion"; }
            else if (IsMatch(lowerName, lowerFolder, "tom")) { category = "Drums"; subCategory = "Tom"; }
            else if (IsMatch(lowerName, lowerFolder, "fill")) { category = "Drums"; subCategory = "Fill"; }

            // BASS
            else if (IsMatch(lowerName, lowerFolder, "bass", "808", "sub")) { category = "Bass"; subCategory = "Bass"; }

            // SYNTHS
            else if (IsMatch(lowerName, lowerFolder, "synth", "lead", "pluck", "arp")) { category = "Synth"; subCategory = "Lead"; }
            else if (IsMatch(lowerName, lowerFolder, "pad", "atmosphere", "drone")) { category = "Synth"; subCategory = "Pad"; }
            else if (IsMatch(lowerName, lowerFolder, "chord", "stab")) { category = "Synth"; subCategory = "Chord"; }

            // KEYS
            else if (IsMatch(lowerName, lowerFolder, "piano", "keys", "rhodes", "organ")) { category = "Keys"; subCategory = "Piano"; }

            // GUITARS
            else if (IsMatch(lowerName, lowerFolder, "guitar", "gtr", "acoustic", "electric")) { category = "Guitar"; subCategory = "Guitar"; }

            // ORCHESTRAL / STRINGS / BRASS
            else if (IsMatch(lowerName, lowerFolder, "string", "violin", "cello", "viola", "orchestra", "quartet")) { category = "Orchestral"; subCategory = "Strings"; }
            else if (IsMatch(lowerName, lowerFolder, "brass", "trumpet", "sax", "horn", "tuba", "trombone")) { category = "Orchestral"; subCategory = "Brass"; }
            else if (IsMatch(lowerName, lowerFolder, "flute", "clarinet", "oboe", "woodwind")) { category = "Orchestral"; subCategory = "Woodwind"; }

            // VOCALS
            else if (IsMatch(lowerName, lowerFolder, "vocal", "vox", "acapella", "phrase", "chop")) { category = "Vocals"; subCategory = "Vocal"; }

            // FX
            else if (IsMatch(lowerName, lowerFolder, "fx", "riser", "uplifter", "downlifter", "impact", "noise", "sweep")) { category = "FX"; subCategory = "FX"; }

            // LOOP VS ONE-SHOT (Refinement)
            // If explicit "loop" is present, override category to "Loops" IF requested,
            // but usually it's better to keep "Drum Loop" or "Synth Loop".
            // The user asked for "Loops" to be detected.
            // If the user wants a "Loops" filter, we can use the SubCategory or check duration.

            bool isLoop = IsMatch(lowerName, lowerFolder, "loop");

            if (isLoop)
            {
                 // If we already have a category (e.g. Drums), we might want to keep it?
                 // But for the "Pool" global search, user wants to filter by "Loops".
                 // Let's create a Category "Loops" if it's generic, or rely on a Tag system?
                 // Given the current Model has "Category" and "SubCategory",
                 // We can append "Loop" to SubCategory? e.g. "Kick Loop".
                 // Or if it was just "Drums", make it "Drum Loop".

                 if (subCategory != "Other")
                 {
                     if (!subCategory.ToLower().Contains("loop"))
                        subCategory += " Loop";
                 }
                 else
                 {
                     category = "Loops";
                     subCategory = "Loop";
                 }
            }

            return (key, bpm, category, subCategory);
        }

        private bool IsMatch(string name, string folder, params string[] keywords)
        {
            foreach (var k in keywords)
            {
                if (name.Contains(k) || folder.Contains(k)) return true;
            }
            return false;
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
