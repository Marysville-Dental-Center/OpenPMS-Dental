// This file is part of the open source dental practice management software derived from Open Dental.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;

namespace ImagingDeviceManager.Capture {
	///<summary>One custom capability of the open source with the name it gives it (IMG-CAPLABEL): MSG_GETLABEL and MSG_GETHELP, checked by
	///TwainCapabilityLabels.</summary>
	public sealed class TwainCapabilityLabel {
		public ushort Number { get; set; }
		public string Label { get; set; }="";
		///<summary>"" when the source gives no help, or its help was refused.</summary>
		public string Help { get; set; }="";
	}

	///<summary>IMG-CAPLABEL (docs/specs/capture-capability-labels.md): the names a TWAIN source gives its custom capabilities, so that Capture
	///settings shows "Continuous mode" instead of 0x8001. The source is untrusted input: a label is kept only when it passes CleanLabel, help
	///only when it passes CleanHelp. The session saves them beside capture.ini (GetFileName), like the driver's settings description, and
	///Capture settings reads them from there. This program names no source's capabilities itself.</summary>
	public static class TwainCapabilityLabels {
		///<summary>The first custom capability number (TWAIN's CAP_CUSTOMBASE).</summary>
		public const ushort CustomBase=0x8000;
		///<summary>The most custom capabilities whose names are read and kept.</summary>
		public const int CountMax=64;
		public const int LabelLengthMax=64;
		public const int HelpLengthMax=255;
		///<summary>The most bytes of the saved file that are read back.</summary>
		private const int FileBytesMax=64*1024;
		private const string LabelPunctuation="-()/.,'+&:";
		private const string HelpPunctuation=LabelPunctuation+";!?";

		///<summary>"source-capabilities-12.json": the names of device 12's source, beside capture.ini.</summary>
		public static string GetFileName(long imagingDeviceNum) {
			return "source-capabilities-"+imagingDeviceNum.ToString(CultureInfo.InvariantCulture)+".json";
		}

		///<summary>The label as kept: trimmed, inner runs of spaces made one, 1 to LabelLengthMax characters of letters, digits, spaces and
		///LabelPunctuation. Null when it does not pass; refusal says why.</summary>
		public static string CleanLabel(string text,out string refusal) {
			return Clean(text,LabelLengthMax,LabelPunctuation,false,out refusal);
		}

		///<summary>The help as kept: as CleanLabel with HelpPunctuation, up to HelpLengthMax characters; a longer help is cut at the last space
		///before the limit and ends with "...". Null when it does not pass ("" text gives null with no refusal).</summary>
		public static string CleanHelp(string text,out string refusal) {
			return Clean(text,HelpLengthMax,HelpPunctuation,true,out refusal);
		}

		private static string Clean(string text,int lengthMax,string punctuation,bool isCutAllowed,out string refusal) {
			refusal="";
			string trimmed=string.Join(" ",(text??"").Split(new[] { ' ' },StringSplitOptions.RemoveEmptyEntries));
			if(trimmed=="") {
				if(!isCutAllowed) {
					refusal="empty";
				}
				return null;
			}
			foreach(char c in trimmed) {
				if(!char.IsLetterOrDigit(c) && c!=' ' && punctuation.IndexOf(c)<0) {
					refusal=char.IsControl(c) ? "a control character" : "the character '"+c+"'";
					return null;
				}
			}
			if(trimmed.Length<=lengthMax) {
				return trimmed;
			}
			if(!isCutAllowed) {
				refusal="longer than "+lengthMax.ToString(CultureInfo.InvariantCulture)+" characters";
				return null;
			}
			string cut=trimmed.Substring(0,lengthMax-3);
			int idxSpace=cut.LastIndexOf(' ');
			if(idxSpace>lengthMax/2) {
				cut=cut.Substring(0,idxSpace);
			}
			return cut.TrimEnd(' ',',',';',':')+"...";
		}

		///<summary>The saved file's text: the source's name and version, then the names in number order. Stable for the same input, so the file
		///is rewritten only when a name changed.</summary>
		public static string ToJson(string productName,string version,IEnumerable<TwainCapabilityLabel> listLabels) {
			using(MemoryStream memoryStream=new MemoryStream()) {
			using(Utf8JsonWriter writer=new Utf8JsonWriter(memoryStream,new JsonWriterOptions { Indented=true })) {
				writer.WriteStartObject();
				writer.WriteString("source",productName??"");
				writer.WriteString("version",version??"");
				writer.WriteStartArray("capabilities");
				foreach(TwainCapabilityLabel label in listLabels.OrderBy(x => x.Number)) {
					writer.WriteStartObject();
					writer.WriteNumber("number",label.Number);
					writer.WriteString("label",label.Label);
					writer.WriteString("help",label.Help??"");
					writer.WriteEndObject();
				}
				writer.WriteEndArray();
				writer.WriteEndObject();
			}
			return Encoding.UTF8.GetString(memoryStream.ToArray());
			}
		}

		///<summary>The names in json, each checked again (the file is beside capture.ini, so it is input too): a number outside the custom range,
		///a label that does not pass CleanLabel or a number listed twice is left out; at most CountMax. Empty for text that is no such file;
		///error then says why.</summary>
		public static List<TwainCapabilityLabel> Parse(string json,out string error) {
			error="";
			List<TwainCapabilityLabel> listLabels=new List<TwainCapabilityLabel>();
			if(string.IsNullOrWhiteSpace(json)) {
				return listLabels;
			}
			try {
				using(JsonDocument document=JsonDocument.Parse(json,new JsonDocumentOptions { MaxDepth=8 })) {
				if(document.RootElement.ValueKind!=JsonValueKind.Object
					|| !document.RootElement.TryGetProperty("capabilities",out JsonElement elementList) || elementList.ValueKind!=JsonValueKind.Array)
				{
					error="no list of capabilities";
					return listLabels;
				}
				foreach(JsonElement element in elementList.EnumerateArray()) {
					if(listLabels.Count>=CountMax) {
						break;
					}
					if(element.ValueKind!=JsonValueKind.Object || !element.TryGetProperty("number",out JsonElement elementNumber)
						|| !elementNumber.TryGetInt32(out int number) || number<CustomBase || number>ushort.MaxValue
						|| listLabels.Any(x => x.Number==number))
					{
						continue;
					}
					string label=CleanLabel(GetString(element,"label"),out _);
					if(label==null) {
						continue;
					}
					listLabels.Add(new TwainCapabilityLabel { Number=(ushort)number,Label=label,Help=CleanHelp(GetString(element,"help"),out _)??"" });
				}
				}
			}
			catch(JsonException ex) {
				error=ex.Message;
				listLabels.Clear();
			}
			return listLabels;
		}

		private static string GetString(JsonElement element,string name) {
			return element.TryGetProperty(name,out JsonElement value) && value.ValueKind==JsonValueKind.String ? (value.GetString()??"") : "";
		}

		///<summary>Writes json as device imagingDeviceNum's file in folderImaging, only when it differs from what is there. Returns "" or the
		///error. Never throws.</summary>
		public static string Save(string folderImaging,long imagingDeviceNum,string json) {
			try {
				if(string.IsNullOrWhiteSpace(folderImaging) || imagingDeviceNum<=0 || string.IsNullOrEmpty(json)) {
					return "nothing to save";
				}
				string path=Path.Combine(folderImaging,GetFileName(imagingDeviceNum));
				if(File.Exists(path) && File.ReadAllText(path,Encoding.UTF8)==json) {
					return "";
				}
				Directory.CreateDirectory(folderImaging);
				string pathTemp=path+".tmp";
				File.WriteAllText(pathTemp,json,new UTF8Encoding(false));
				File.Copy(pathTemp,path,true);
				File.Delete(pathTemp);
				return "";
			}
			catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException || ex is NotSupportedException) {
				return ex.Message;
			}
		}

		///<summary>The names saved for the device in folderImaging; empty when there is no file or it cannot be read. Never throws.</summary>
		public static List<TwainCapabilityLabel> Read(string folderImaging,long imagingDeviceNum) {
			try {
				if(string.IsNullOrWhiteSpace(folderImaging) || imagingDeviceNum<=0) {
					return new List<TwainCapabilityLabel>();
				}
				string path=Path.Combine(folderImaging,GetFileName(imagingDeviceNum));
				if(!File.Exists(path) || new FileInfo(path).Length>FileBytesMax) {
					return new List<TwainCapabilityLabel>();
				}
				return Parse(File.ReadAllText(path,Encoding.UTF8),out _);
			}
			catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException || ex is NotSupportedException) {
				return new List<TwainCapabilityLabel>();
			}
		}
	}
}
