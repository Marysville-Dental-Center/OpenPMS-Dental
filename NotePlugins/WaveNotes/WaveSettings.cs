// WaveNotes: its settings and API key, programproperty rows of its program link.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using CodeBase;
using NotePlugins;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.VendorDirect;

namespace WaveNotes
{
    /// <summary>WaveNotes' settings: programproperty rows (ClinicNum 0) of its program link, edited in Setup > Program Links. The API Key row is a
    /// secret row (masked, high security: editing it needs ManageHighSecurityProgProperties) stored as the program stores integration secrets
    /// (osd1$, VendorDirect.SecretValue), which hides the key in the database but does not protect it from anyone with database access and the
    /// program. WaveNotes works only when Enabled is on and a key is stored.</summary>
    internal sealed class WaveSettings
    {
        public const string DescEnabled = "Enabled";
        public const string DescApiKey = "API Key";
        public const string DescMaxMinutes = "Max recording minutes";
        public const string DescKeepRecordings = "Keep recordings after the draft";
        public const string DescRecordingsFolder = "Recordings folder";
        public const string DescInstructions = "SOAP formatting instructions";

        public const int DefaultMaxMinutes = 120;
        public const int MaxMinutesAllowed = 240;

        /// <summary>The rows WaveNotes adds to its program link when they are missing, with their defaults.</summary>
        public static IReadOnlyList<PropertyDefault> Defaults { get; } = new[]
        {
            new PropertyDefault(DescEnabled, "0"),
            new PropertyDefault(DescApiKey, "", isSecret: true),
            new PropertyDefault(DescMaxMinutes, DefaultMaxMinutes.ToString(System.Globalization.CultureInfo.InvariantCulture)),
            new PropertyDefault(DescKeepRecordings, "0"),
            new PropertyDefault(DescRecordingsFolder, ""),
            new PropertyDefault(DescInstructions, WaveClient.DefaultInstructions),
        };

        public bool Enabled { get; private set; }
        /// <summary>The plain key, read from the stored value. Never logged or shown.</summary>
        public string ApiKey { get; private set; } = "";
        public int MaxRecordingMinutes { get; private set; } = DefaultMaxMinutes;
        public bool KeepRecordingsAfterDraft { get; private set; }
        public string RecordingsFolder { get; private set; } = "";
        public string SoapInstructions { get; private set; } = WaveClient.DefaultInstructions;

        public bool HasKey => ApiKey.Length > 0;
        /// <summary>Enabled and a key stored: the toolbar button and the menu item record visits.</summary>
        public bool IsReady => Enabled && HasKey;
        public bool DeleteRecordingAfterDraft => !KeepRecordingsAfterDraft;
        public TimeSpan MaxRecordingLength => TimeSpan.FromMinutes(MaxRecordingMinutes);

        /// <summary>Why WaveNotes is not ready, or null when it is.</summary>
        public string? NotReadyReason
        {
            get
            {
                if (!HasKey)
                {
                    return "No Wave API key is stored on WaveNotes' program link.";
                }
                return Enabled ? null : "WaveNotes' program link has Enabled set to 0.";
            }
        }

        /// <summary>Recordings folder when it is set and a full path, else %LOCALAPPDATA%\OpenPMS-Dental\WaveNotes\recordings.</summary>
        public string RecordingsFolderPath
        {
            get
            {
                string folder = (RecordingsFolder ?? "").Trim();
                if (folder.Length > 0 && Path.IsPathFullyQualified(folder))
                {
                    return folder;
                }
                return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), ProgramNames.LocalAppDataFolderName,
                    PluginInfo.Name, "recordings");
            }
        }

        public WaveConnection ToConnection() => new WaveConnection(WaveClient.DefaultBaseUrl, ApiKey, SoapInstructions);

        /// <summary>The settings from the program link's values (description to stored value).</summary>
        /// <param name="readSecret">The plain text of a stored secret, "" when it cannot be read: SecretValue for real use, a stand-in in tests.</param>
        public static WaveSettings FromValues(IReadOnlyDictionary<string, string> values, Func<string, string> readSecret)
        {
            string instructions = PluginProgram.GetText(values, DescInstructions, "").Trim();
            return new WaveSettings
            {
                Enabled = PluginProgram.GetBool(values, DescEnabled, false),
                ApiKey = (readSecret(PluginProgram.GetText(values, DescApiKey, "")) ?? "").Trim(),
                MaxRecordingMinutes = PluginProgram.GetInt(values, DescMaxMinutes, DefaultMaxMinutes, 1, MaxMinutesAllowed),
                KeepRecordingsAfterDraft = PluginProgram.GetBool(values, DescKeepRecordings, false),
                RecordingsFolder = PluginProgram.GetText(values, DescRecordingsFolder, "").Trim(),
                SoapInstructions = instructions.Length > 0 ? instructions : WaveClient.DefaultInstructions,
            };
        }

        /// <summary>A stored key's plain text: an osd1$ value decrypted, a key the office typed as plain text used as is (and encrypted by
        /// EncryptTypedKey), "" when blank or unreadable (an Open Dental ciphertext must be entered again).</summary>
        public static string ReadStoredKey(string stored) => SecretValue.ReadOrBlank(stored, LegacyPolicy.AcceptPlaintext);

        /// <summary>The settings of the program link, from the cache.</summary>
        public static WaveSettings Load(long programNum) => FromValues(PluginProgram.ReadValues(programNum), ReadStoredKey);

        /// <summary>A key typed as plain text in Setup > Program Links (the generic property window encrypts only rows that are already
        /// encrypted or named a password) is encrypted in place, as the program does with such keys on their next save. Returns true when it
        /// rewrote the row.</summary>
        public static bool EncryptTypedKey(long programNum)
        {
            string stored = PluginProgram.GetText(PluginProgram.ReadValues(programNum), DescApiKey, "");
            if (stored.Length == 0 || Secrets.IsEncrypted(stored))
            {
                return false;
            }
            SecretReadResult result = SecretValue.Read(stored, LegacyPolicy.AcceptPlaintext);
            if (result.Status != SecretReadStatus.Legacy || string.IsNullOrEmpty(result.PlainText))
            {
                return false;
            }
            if (!VendorCredentials.WriteSecret(programNum, DescApiKey, 0, result.PlainText.Trim()))
            {
                return false;
            }
            PluginProgram.RefreshAndSignal();
            return true;
        }
    }
}
