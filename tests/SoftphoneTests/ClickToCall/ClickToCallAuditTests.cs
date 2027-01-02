// Click to call (CRM-3c, docs/specs/click-to-call.md, section 11.3): the source of the WinForms and WPF windows is searched for the places a
// phone number can appear (appendix A.4's patterns) and compared with phone-places.tsv, one row per place (file and key): covered (the file
// attaches the call control: a ClickToCall call or a column marked IsPhoneNumber), exempt (with its reason, appendix A.3) or pending (none since slice 6,
// the last: a pending row fails). A place found and missing from the file fails with the file and line, so a number added to a window later gets the
// control or a written reason; a row whose place has gone fails too.
// OPMS_CLICKTOCALL_AUDIT_WRITE=<path> writes the places found, with the file's rows where they exist, for updating the file by hand.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace OpenPmsDentalBusiness.Softphone.Tests {
	[TestClass]
	public class ClickToCallAuditTests {
		///<summary>The patterns of appendix A.4: the phone fields read into a window, the phone controls, the columns and display fields, the
		///formatting helpers and DentalTek's dialling.</summary>
		private static readonly Regex _regexPlace=new Regex(
			@"\.(HmPhone|WkPhone|WirelessPhone|ICEPhone|ApptPhone|PhonePat|PhoneNumberVal|MobilePhoneNumber|Telephone|Phone|OtherPhones)\b"
			+@"|\[""(HmPhone|WkPhone|WirelessPhone|ICEPhone|contactMethod|phone|Phone|Telephone|PhoneNumber)""\]"
			+@"|\bValidPhone\b|PatientL\.ValidPhone_TextChanged"
			+@"|\b(text|label)\w*(Phone|Telephone|Wireless)\w*\b"
			+@"|TelephoneNumbers\.(ReFormat|AutoFormat|FormatNumbersOnly|FormatNumbersExactTen)|CommFormat\.FormatPhone|\bPlaceCall"
			+@"|GridColumn\([^;]*?""(Phone|Ph|Telephone|Wireless|Wireless Phone|Wireless Ph|Cell|Contact|Lab Phone|Wk Phone|Hm Phone|Phone Number)"""
			+@"|case ""(Hm Phone|Wk Phone|Wireless Ph|ICE Phone|Home Phone|Work Phone|Wireless Phone)""",
			RegexOptions.Compiled);
		public const string StatusCovered="covered";
		public const string StatusExempt="exempt";
		public const string StatusPending="pending";

		[TestMethod]
		public void Audit_EveryPhonePlace_IsCoveredExemptOrPending() {
			string root=RepoRoot();
			List<Place> listFound=FindPlaces(root);
			List<PlaceRow> listRows=ReadRows(Path.Combine(root,"tests","SoftphoneTests","ClickToCall","phone-places.tsv"));
			string? pathWrite=Environment.GetEnvironmentVariable("OPMS_CLICKTOCALL_AUDIT_WRITE");
			if(!string.IsNullOrEmpty(pathWrite)) {
				WriteDraft(pathWrite,listFound,listRows);
			}
			List<string> listProblems=new List<string>();
			foreach(Place place in listFound.GroupBy(x => x.File+"\t"+x.Key).Select(x => x.First())) {
				if(!listRows.Any(x => x.File==place.File && x.Key==place.Key)) {
					listProblems.Add(place.File+"("+place.Line+"): "+place.Key+" shows a phone number with no row in phone-places.tsv: give it the call control or a reason.");
				}
			}
			foreach(PlaceRow placeRow in listRows) {
				if(!listFound.Any(x => x.File==placeRow.File && x.Key==placeRow.Key)) {
					listProblems.Add("phone-places.tsv: "+placeRow.File+" "+placeRow.Key+" is no longer in the source: remove the row.");
					continue;
				}
				switch(placeRow.Status) {
					case StatusCovered:
						if(!IsCovered(root,placeRow.File)) {
							listProblems.Add("phone-places.tsv: "+placeRow.File+" "+placeRow.Key+" is covered, but the window attaches no call control (ClickToCall or IsPhoneNumber).");
						}
						break;
					case StatusExempt:
						if(placeRow.Reason=="") {
							listProblems.Add("phone-places.tsv: "+placeRow.File+" "+placeRow.Key+" is exempt without a reason.");
						}
						break;
					case StatusPending:
						//Slice 6 was the last (section 13): no place may wait any more.
						listProblems.Add("phone-places.tsv: "+placeRow.File+" "+placeRow.Key+" is pending: give it the call control or a reason.");
						break;
					default:
						listProblems.Add("phone-places.tsv: "+placeRow.File+" "+placeRow.Key+" has the status '"+placeRow.Status+"' (covered, exempt or pending).");
						break;
				}
			}
			if(listProblems.Count>0) {
				Assert.Fail(listProblems.Count+" problem(s):\r\n"+string.Join("\r\n",listProblems.Take(60)));
			}
		}

		[TestMethod]
		public void Audit_Patterns_FindTheKnownPlaces() {
			List<string> listKeys=new List<string>();
			foreach(string line in new[] { "textHmPhone.Text=_patient.HmPhone;","gridColumn=new GridColumn(Lan.g(this,\"Phone\"),100);","case \"Hm Phone\":",
				"private ValidPhone textPhone;","row[\"contactMethod\"].ToString()","DentalTek.PlaceCall(gridCell.Text);" })
			{
				listKeys.AddRange(_regexPlace.Matches(line).Cast<Match>().Select(x => x.Value));
			}
			CollectionAssert.IsSubsetOf(new[] { ".HmPhone","textHmPhone","case \"Hm Phone\"","ValidPhone","[\"contactMethod\"]","PlaceCall" },listKeys);
			Assert.IsFalse(_regexPlace.IsMatch("string name=patient.LName;"));
			Assert.IsFalse(_regexPlace.IsMatch("ctrlSoundPlaceCall.Follow(_commSoundPlayer);"),"where a recording is heard");
		}

		#region The scan
		public sealed class Place {
			public string File="";
			public string Key="";
			public int Line;
		}

		public sealed class PlaceRow {
			public string File="";
			public string Key="";
			public string Kind="";
			public string Status="";
			public string Reason="";
		}

		///<summary>Every place in OpenPmsDental and WpfControlsOD (.cs and .xaml; the designer files are .cs). The key is the matched text, with
		///GridColumn(... shortened to the column's title.</summary>
		public static List<Place> FindPlaces(string root) {
			List<Place> listPlaces=new List<Place>();
			foreach(string folder in new[] { "OpenPmsDental","WpfControlsOD" }) {
				foreach(string path in Directory.EnumerateFiles(Path.Combine(root,folder),"*.*",SearchOption.AllDirectories)) {
					if(!path.EndsWith(".cs",StringComparison.OrdinalIgnoreCase) && !path.EndsWith(".xaml",StringComparison.OrdinalIgnoreCase)) {
						continue;
					}
					string relative=path.Substring(root.Length+1).Replace('\\','/');
					if(relative.Contains("/bin/") || relative.Contains("/obj/") || relative.EndsWith(".g.cs",StringComparison.OrdinalIgnoreCase)
						|| relative.EndsWith(".g.i.cs",StringComparison.OrdinalIgnoreCase))
					{
						continue;
					}
					string[] arrayLines=File.ReadAllLines(path);
					for(int i=0;i<arrayLines.Length;i++) {
						string line=arrayLines[i];
						if(line.TrimStart().StartsWith("//",StringComparison.Ordinal) || line.TrimStart().StartsWith("///",StringComparison.Ordinal)) {
							continue;
						}
						foreach(Match match in _regexPlace.Matches(line)) {
							listPlaces.Add(new Place { File=relative,Key=GetKey(match.Value),Line=i+1 });
						}
					}
				}
			}
			return listPlaces;
		}

		private static string GetKey(string value) {
			if(value.StartsWith("GridColumn(",StringComparison.Ordinal)) {
				int index=value.LastIndexOf('"',value.Length-2);
				return "column "+value.Substring(index);
			}
			return value;
		}

		///<summary>True when the window of file (its .cs for another part of it or XAML) attaches the call control.</summary>
		public static bool IsCovered(string root,string file) {
			foreach(string candidate in GetCodeFiles(file)) {
				string path=Path.Combine(root,candidate.Replace('/',Path.DirectorySeparatorChar));
				if(!File.Exists(path)) {
					continue;
				}
				string text=File.ReadAllText(path);
				if(text.Contains("ClickToCall.") || text.Contains("ClickToCallWpf.") || Regex.IsMatch(text,@"IsPhoneNumber\s*=\s*true")) {
					return true;
				}
			}
			return false;
		}

		private static IEnumerable<string> GetCodeFiles(string file) {
			yield return file;
			if(file.EndsWith(".xaml",StringComparison.OrdinalIgnoreCase)) {
				yield return file+".cs";
			}
			//Another part of the window (.designer.cs, .Reads.cs): the window itself attaches the control to its boxes
			string name=file.Substring(file.LastIndexOf('/')+1);
			int index=name.IndexOf('.');
			if(file.EndsWith(".cs",StringComparison.Ordinal) && index!=name.Length-".cs".Length) {
				yield return file.Substring(0,file.Length-name.Length+index)+".cs";
			}
		}

		public static List<PlaceRow> ReadRows(string path) {
			List<PlaceRow> listRows=new List<PlaceRow>();
			foreach(string line in File.ReadAllLines(path)) {
				if(line.Trim()=="" || line.StartsWith("#",StringComparison.Ordinal) || line.StartsWith("file\t",StringComparison.Ordinal)) {
					continue;
				}
				string[] arrayParts=line.Split('\t');
				Assert.IsTrue(arrayParts.Length>=4,"phone-places.tsv: a row has fewer than 4 columns: "+line);
				listRows.Add(new PlaceRow { File=arrayParts[0],Key=arrayParts[1],Kind=arrayParts[2],Status=arrayParts[3],Reason=arrayParts.Length>4 ? arrayParts[4] : "" });
			}
			return listRows;
		}

		private static void WriteDraft(string path,List<Place> listFound,List<PlaceRow> listRows) {
			List<string> listLines=new List<string> { "file\tkey\tkind\tstatus\treason" };
			foreach(Place place in listFound.GroupBy(x => x.File+"\t"+x.Key).Select(x => x.First()).OrderBy(x => x.File,StringComparer.Ordinal).ThenBy(x => x.Key,StringComparer.Ordinal)) {
				PlaceRow? placeRow=listRows.FirstOrDefault(x => x.File==place.File && x.Key==place.Key);
				listLines.Add(placeRow==null ? place.File+"\t"+place.Key+"\t\t"+StatusPending+"\t"
					: placeRow.File+"\t"+placeRow.Key+"\t"+placeRow.Kind+"\t"+placeRow.Status+"\t"+placeRow.Reason);
			}
			File.WriteAllLines(path,listLines);
		}

		public static string RepoRoot() {
			string? dir=AppContext.BaseDirectory;
			while(dir!=null && !File.Exists(Path.Combine(dir,"OpenDental.sln"))) {
				dir=Path.GetDirectoryName(dir.TrimEnd(Path.DirectorySeparatorChar));
			}
			Assert.IsNotNull(dir,"the repository root above "+AppContext.BaseDirectory);
			return dir!;
		}
		#endregion The scan
	}
}
