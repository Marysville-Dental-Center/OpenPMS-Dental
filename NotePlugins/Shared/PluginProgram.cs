// Note plug-ins: the plug-in's program link and its settings in programproperty rows.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.VendorDirect;

namespace NotePlugins
{
    /// <summary>One property a plug-in keeps on its program link (programproperty, ClinicNum 0), with its default.</summary>
    internal sealed class PropertyDefault
    {
        public PropertyDefault(string desc, string value, bool isSecret = false)
        {
            Desc = desc;
            Value = value;
            IsSecret = isSecret;
        }

        public string Desc { get; }
        public string Value { get; }
        /// <summary>A secret row: blank, masked and high security (VendorCredentials.EnsureSecret); editing it needs
        /// ManageHighSecurityProgProperties.</summary>
        public bool IsSecret { get; }
    }

    /// <summary>The plug-in's program link (the program row whose Plug-in DLL name is this plug-in's file, which the office adds in Setup > Program
    /// Links: the loader only loads a plug-in from such a row) and its settings, kept as programproperty rows edited in Setup > Program Links, as
    /// other program links keep theirs. Missing rows are added with their defaults (VendorCredentials, ProgramProperties.InsertIfMissing), so
    /// there is no schema change.</summary>
    internal static class PluginProgram
    {
        /// <summary>The enabled program link that loads dllFileName (e.g. "WaveNotes.dll"), or null.</summary>
        public static Program? Find(string dllFileName)
        {
            return Programs.GetFirstOrDefault(x => x.Enabled && IsThisDll(x.PluginDllName, dllFileName));
        }

        /// <summary>Whether a program link's Plug-in DLL name (a file name or a path below the program folder, possibly with the loader's
        /// "[VersionMajMin]" marker) names dllFileName. Compared ordinally, ignoring case, as Windows file names are.</summary>
        public static bool IsThisDll(string? pluginDllName, string dllFileName)
        {
            if (string.IsNullOrWhiteSpace(pluginDllName))
            {
                return false;
            }
            string name = Path.GetFileName(pluginDllName.Replace("[VersionMajMin]", "", StringComparison.Ordinal).Trim());
            return string.Equals(name, dllFileName, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>Adds the rows of defaults that the program link does not have yet (ClinicNum 0). Returns true when any row was added; the
        /// caches are refreshed and the other workstations told (InvalidType.Programs) then.</summary>
        public static bool EnsureDefaults(long programNum, IEnumerable<PropertyDefault> defaults)
        {
            HashSet<string> setHave = new HashSet<string>(ProgramProperties.GetListForProgramAndClinic(programNum, 0).Select(x => x.PropertyDesc),
                StringComparer.Ordinal);
            bool isAdded = false;
            foreach (PropertyDefault propertyDefault in defaults)
            {
                if (setHave.Contains(propertyDefault.Desc))
                {
                    continue;
                }
                if (propertyDefault.IsSecret)
                {
                    VendorCredentials.EnsureSecret(programNum, propertyDefault.Desc, 0);
                }
                else
                {
                    VendorCredentials.EnsureSetting(programNum, propertyDefault.Desc, 0, propertyDefault.Value);
                }
                isAdded = true;
            }
            if (isAdded)
            {
                RefreshAndSignal();
            }
            return isAdded;
        }

        /// <summary>The program link's ClinicNum 0 values by property description, from the cache.</summary>
        public static Dictionary<string, string> ReadValues(long programNum)
        {
            Dictionary<string, string> dict = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (ProgramProperty programProperty in ProgramProperties.GetListForProgramAndClinic(programNum, 0))
            {
                if (!string.IsNullOrEmpty(programProperty.PropertyDesc) && !dict.ContainsKey(programProperty.PropertyDesc))
                {
                    dict[programProperty.PropertyDesc] = programProperty.PropertyValue ?? "";
                }
            }
            return dict;
        }

        public static void RefreshAndSignal()
        {
            Programs.RefreshCache();
            ProgramProperties.RefreshCache();
            Signalods.SetInvalid(InvalidType.Programs);
        }

        // ---------------------------------------------------------------- reading values

        public static string GetText(IReadOnlyDictionary<string, string> values, string desc, string defaultValue)
        {
            return values.TryGetValue(desc, out string? value) && value != null ? value : defaultValue;
        }

        /// <summary>"1", "true", "yes", "on" are true; "0", "false", "no", "off" false (any case); blank, missing or anything else the default.</summary>
        public static bool GetBool(IReadOnlyDictionary<string, string> values, string desc, bool defaultValue)
        {
            switch (GetText(values, desc, "").Trim().ToLowerInvariant())
            {
                case "1": case "true": case "yes": case "on": return true;
                case "0": case "false": case "no": case "off": return false;
                default: return defaultValue;
            }
        }

        /// <summary>A whole number within [min, max]: a smaller or larger one is clamped; blank, missing or not a number gives the default.</summary>
        public static int GetInt(IReadOnlyDictionary<string, string> values, string desc, int defaultValue, int min, int max)
        {
            if (!int.TryParse(GetText(values, desc, "").Trim(), System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out int n))
            {
                return defaultValue;
            }
            return Math.Max(min, Math.Min(max, n));
        }
    }
}
