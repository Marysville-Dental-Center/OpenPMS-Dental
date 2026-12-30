// WaveNotes: the Wave API client (import, upload, summary, transcript, key check).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Linq;
using System.Text.Json;
using NotePlugins;

namespace WaveNotes
{
    internal sealed class WaveNote
    {
        public string Summary;
        public string Transcript;
    }

    /// <summary>A failure with a message that can be shown to the user as is. Never contains note text or the API key.</summary>
    internal sealed class WaveException : Exception
    {
        public WaveException(string message, Exception inner = null) : base(message, inner) { }
    }

    /// <summary>One audio file to send. Key and RecordedAt stay the same across retries, so that Wave
    /// answers a repeated request with the same session instead of making (and charging for) a second one.</summary>
    internal sealed class WaveAudio
    {
        public string FilePath;
        public string ContentType;
        public string Key;
        public DateTime RecordedAtUtc;
    }

    /// <summary>Where and how to reach Wave: the address, the API key and the instructions for the summary. From WaveSettings (the program link's
    /// properties); never logged. ToString leaves the key out.</summary>
    internal sealed class WaveConnection
    {
        public WaveConnection(string baseUrl, string apiKey, string instructions)
        {
            BaseUrl = (baseUrl ?? "").TrimEnd('/');
            ApiKey = apiKey;
            Instructions = instructions;
        }

        public string BaseUrl { get; }
        public string ApiKey { get; }
        public string Instructions { get; }

        public override string ToString() => "Wave at " + BaseUrl;
    }

    /// <summary>
    /// Client for the Wave API (https://wave.co/openapi.json): ask for an upload, PUT the audio, wait, read
    /// the summary and transcript. No patient name, number or date of birth is sent; the audio itself is PHI.
    /// </summary>
    internal static class WaveClient
    {
        /// <summary>Wave's API address, the default of WaveSettings.BaseUrl.</summary>
        public const string DefaultBaseUrl = "https://api.wave.co";
        /// <summary>The instructions sent with each recording, the default of WaveSettings.SoapInstructions.</summary>
        public const string DefaultInstructions = "Dental visit. Write the summary as a clinical chart note with exactly these sections: "
            + "Subjective, Objective, Assessment, Plan. Use only what was said. Keep tooth numbers, surfaces, materials, "
            + "anesthetic amounts, medications and allergies exactly as spoken. Do not add findings that were not mentioned.";
        private static readonly TimeSpan CallTimeout = TimeSpan.FromSeconds(60);
        private static readonly TimeSpan UploadTimeout = TimeSpan.FromMinutes(14); // the signed URL lasts 15
        private static readonly TimeSpan ProcessingTimeout = TimeSpan.FromMinutes(20);

        // Timeouts are set per request, because an upload may take far longer than an API call.
        private static readonly HttpClient Http = new HttpClient { Timeout = Timeout.InfiniteTimeSpan };

        /// <summary>Content type for a file Wave accepts, or null.</summary>
        public static string GetContentType(string path)
        {
            switch (Path.GetExtension(path).ToLowerInvariant())
            {
                case ".wav": return "audio/wav";
                case ".mp3": return "audio/mpeg";
                case ".m4a": case ".mp4": return "audio/mp4";
                case ".aac": return "audio/aac";
                case ".flac": return "audio/flac";
                case ".ogg": case ".opus": return "audio/ogg";
                case ".webm": return "audio/webm";
                default: return null;
            }
        }

        /// <summary>Safe to call again with the same audio after a failure: it continues where Wave is.</summary>
        public static async Task<WaveNote> CreateNoteAsync(WaveConnection connection, WaveAudio audio, IProgress<string> progress, CancellationToken cancel)
        {
            progress.Report("Contacting Wave...");
            Dictionary<string, object> import = await StartImportAsync(connection, audio, cancel).ConfigureAwait(false);
            string id = GetString(import, "id");
            if (string.IsNullOrEmpty(id))
            {
                throw new WaveException("Wave sent an unexpected answer.");
            }
            // No upload instructions means an earlier attempt already delivered the file.
            if (import.TryGetValue("upload", out object value) && value is Dictionary<string, object> upload)
            {
                progress.Report("Sending the audio to Wave...");
                await UploadAsync(audio, upload, cancel).ConfigureAwait(false);
            }
            progress.Report("Wave is writing the note...");
            string summary = await WaitForSummaryAsync(connection, id, cancel).ConfigureAwait(false);
            Dictionary<string, object> transcript = await SendAsync(connection, HttpMethod.Get, SessionUrl(id) + "/transcript", null, null, cancel).ConfigureAwait(false);
            WaveNote note = new WaveNote { Summary = CleanSummary(summary), Transcript = GetString(transcript, "transcript") ?? "" };
            if (note.Summary.Length == 0 && note.Transcript.Trim().Length == 0)
            {
                throw new WaveException("Wave heard no speech in the recording.");
            }
            return note;
        }

        private static Task<Dictionary<string, object>> StartImportAsync(WaveConnection connection, WaveAudio audio, CancellationToken cancel)
        {
            var body = new Dictionary<string, object>
            {
                ["upload"] = new Dictionary<string, object>
                {
                    ["content_type"] = audio.ContentType,
                    ["filename"] = "visit" + Path.GetExtension(audio.FilePath).ToLowerInvariant(), // never the real name, which may hold a patient's
                    ["size_bytes"] = new FileInfo(audio.FilePath).Length
                },
                ["title"] = "Dental visit",
                ["language"] = "en",
                ["notes"] = connection.Instructions,
                ["recorded_at"] = audio.RecordedAtUtc.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", System.Globalization.CultureInfo.InvariantCulture)
            };
            return SendAsync(connection, HttpMethod.Post, "/v1/sessions/import", body, audio.Key, cancel);
        }

        private static async Task UploadAsync(WaveAudio audio, Dictionary<string, object> upload, CancellationToken cancel)
        {
            if (!Uri.TryCreate(GetString(upload, "url"), UriKind.Absolute, out Uri url) || url.Scheme != Uri.UriSchemeHttps)
            {
                throw new WaveException("Wave sent an unexpected upload address.");
            }
            using (FileStream file = new FileStream(audio.FilePath, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, useAsync: true))
            using (HttpRequestMessage request = new HttpRequestMessage(HttpMethod.Put, url)) // signed URL: the API key is not sent here
            {
                request.Content = new StreamContent(file);
                if (upload.TryGetValue("headers", out object value) && value is Dictionary<string, object> headers)
                {
                    foreach (KeyValuePair<string, object> header in headers)
                    {
                        if (header.Key.Equals("Content-Type", StringComparison.OrdinalIgnoreCase))
                        {
                            request.Content.Headers.TryAddWithoutValidation(header.Key, Convert.ToString(header.Value, System.Globalization.CultureInfo.InvariantCulture));
                        }
                        else
                        {
                            request.Headers.TryAddWithoutValidation(header.Key, Convert.ToString(header.Value, System.Globalization.CultureInfo.InvariantCulture));
                        }
                    }
                }
                using (HttpResponseMessage response = await SendRawAsync(request, UploadTimeout, cancel).ConfigureAwait(false))
                {
                    // 412: the file is already there from an earlier attempt.
                    if (!response.IsSuccessStatusCode && response.StatusCode != HttpStatusCode.PreconditionFailed)
                    {
                        throw new WaveException("The audio could not be sent to Wave (error " + (int)response.StatusCode + ").");
                    }
                }
            }
        }

        private static async Task<string> WaitForSummaryAsync(WaveConnection connection, string id, CancellationToken cancel)
        {
            DateTime deadline = DateTime.UtcNow + ProcessingTimeout;
            int failures = 0;
            while (DateTime.UtcNow < deadline)
            {
                await Task.Delay(TimeSpan.FromSeconds(4), cancel).ConfigureAwait(false);
                Dictionary<string, object> session;
                try
                {
                    session = await SendAsync(connection, HttpMethod.Get, SessionUrl(id), null, null, cancel).ConfigureAwait(false);
                    failures = 0;
                }
                catch (WaveException) when (++failures < 4)
                {
                    continue; // a short network drop should not lose the visit
                }
                switch (GetString(session, "processing_status"))
                {
                    case "completed":
                        return GetString(session, "summary") ?? "";
                    case "failed":
                        throw new WaveException("Wave could not process the recording.");
                }
            }
            throw new WaveException("Wave is taking longer than expected. Try again in a few minutes.");
        }

        private static async Task<Dictionary<string, object>> SendAsync(WaveConnection connection, HttpMethod method, string path, object body, string idempotencyKey, CancellationToken cancel)
        {
            string key = string.IsNullOrEmpty(connection?.ApiKey) ? throw new WaveException("No Wave API key is set up on this computer.") : connection.ApiKey;
            using (HttpRequestMessage request = new HttpRequestMessage(method, connection.BaseUrl + path))
            {
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", key);
                if (idempotencyKey != null)
                {
                    request.Headers.Add("Idempotency-Key", idempotencyKey);
                }
                if (body != null)
                {
                    request.Content = new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json");
                }
                using (HttpResponseMessage response = await SendRawAsync(request, CallTimeout, cancel).ConfigureAwait(false))
                {
                    string text = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
                    Dictionary<string, object> result = null;
                    try
                    {
                        result = ParseJsonObject(text);
                    }
                    catch (JsonException) { } // not JSON
                    if (!response.IsSuccessStatusCode)
                    {
                        throw new WaveException(DescribeError((int)response.StatusCode, result));
                    }
                    return result ?? throw new WaveException("Wave sent an unexpected answer.");
                }
            }
        }

        private static async Task<HttpResponseMessage> SendRawAsync(HttpRequestMessage request, TimeSpan timeout, CancellationToken cancel)
        {
            using (CancellationTokenSource source = CancellationTokenSource.CreateLinkedTokenSource(cancel))
            {
                source.CancelAfter(timeout);
                try
                {
                    return await Http.SendAsync(request, source.Token).ConfigureAwait(false);
                }
                catch (OperationCanceledException e) when (!cancel.IsCancellationRequested)
                {
                    throw new WaveException("Wave did not answer in time. Check the internet connection.", e);
                }
                catch (HttpRequestException e)
                {
                    throw new WaveException("Wave could not be reached. Check the internet connection.", e);
                }
            }
        }

        /// <summary>Reads a JSON object into nested dictionaries (objects), object arrays (arrays), strings, numbers (long or double),
        /// booleans and nulls, the shapes the rest of this class reads. Anything that is not a JSON object gives null.</summary>
        internal static Dictionary<string, object> ParseJsonObject(string text)
        {
            if (string.IsNullOrWhiteSpace(text))
            {
                return null;
            }
            using (JsonDocument doc = JsonDocument.Parse(text, new JsonDocumentOptions { MaxDepth = 64 }))
            {
                return ToValue(doc.RootElement) as Dictionary<string, object>;
            }
        }

        private static object ToValue(JsonElement element)
        {
            switch (element.ValueKind)
            {
                case JsonValueKind.Object:
                    var map = new Dictionary<string, object>(StringComparer.Ordinal);
                    foreach (JsonProperty property in element.EnumerateObject())
                    {
                        map[property.Name] = ToValue(property.Value);
                    }
                    return map;
                case JsonValueKind.Array:
                    return element.EnumerateArray().Select(ToValue).ToArray();
                case JsonValueKind.String:
                    return element.GetString();
                case JsonValueKind.Number:
                    return element.TryGetInt64(out long whole) ? whole : (object)element.GetDouble();
                case JsonValueKind.True:
                    return true;
                case JsonValueKind.False:
                    return false;
                default:
                    return null;
            }
        }

        /// <summary>Checks the key without recording or uploading anything: asks for a session that does not exist. Wave answers 404 when it
        /// accepts the key, 401 or 403 when it does not. Returns null when the key works, else the reason.</summary>
        public static async Task<string> TestKeyAsync(WaveConnection connection, CancellationToken cancel)
        {
            if (string.IsNullOrEmpty(connection?.ApiKey))
            {
                return "No key was entered.";
            }
            using (HttpRequestMessage request = new HttpRequestMessage(HttpMethod.Get, connection.BaseUrl + SessionUrl("openpms-key-check-" + Guid.NewGuid().ToString("N"))))
            {
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", connection.ApiKey);
                using (HttpResponseMessage response = await SendRawAsync(request, CallTimeout, cancel).ConfigureAwait(false))
                {
                    int status = (int)response.StatusCode;
                    if (status == 404 || response.IsSuccessStatusCode)
                    {
                        return null;
                    }
                    string text = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
                    Dictionary<string, object> result = null;
                    try
                    {
                        result = ParseJsonObject(text);
                    }
                    catch (JsonException) { } // not JSON: the status alone describes it
                    return DescribeError(status, result);
                }
            }
        }

        internal static string DescribeError(int status, Dictionary<string, object> result)
        {
            string code = result != null && result.TryGetValue("error", out object value) && value is Dictionary<string, object> error
                ? GetString(error, "code") : null;
            switch (code)
            {
                case "subscription_required": return "The Wave plan's minutes for this month are used up.";
                case "import_restricted": return "Wave has restricted this account from importing recordings.";
                case "import_rate_limited": return "Wave's upload limit for this hour or day is reached. Try again later.";
                case "unsupported_media_type": return "Wave does not accept this type of audio file.";
            }
            if (status == 401)
            {
                return "Wave did not accept the API key.";
            }
            if (status == 403)
            {
                return "The Wave API key lacks a permission. It needs sessions:import, sessions:read and transcripts:read.";
            }
            return "Wave reported an error (" + status + (code == null ? "" : ", " + code) + ").";
        }

        /// <summary>The program's notes are plain text: drops Markdown headings and bold marks, keeps the "- " bullets.
        /// A heading needs a space after its marks, so that a tooth number ("#30") at the start of a line survives.</summary>
        internal static string CleanSummary(string markdown)
        {
            string text = Regex.Replace(markdown ?? "", @"(?m)^[ \t]*#{1,6}[ \t]+", "");
            text = text.Replace("**", "");
            return DictationText.Normalize(Regex.Replace(text, @"(\r?\n){3,}", "\n\n"));
        }

        private static string SessionUrl(string id) => "/v1/sessions/" + Uri.EscapeDataString(id);

        private static string GetString(Dictionary<string, object> source, string name)
            => source.TryGetValue(name, out object value) ? value as string : null;
    }
}
