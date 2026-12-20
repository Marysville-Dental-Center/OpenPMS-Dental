// NAMES (docs/specs/record-names.md, section 5): a text that names records by number (an alert, a run item's detail, a refusal) shown with
// each named record's name in place of its number, and the spans of the names, so a double-click on one opens it. Without a database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace OpenPmsDentalBusiness {
	///<summary>NAMES: where a name is in a shown text, and the record it names.</summary>
	public sealed class RecordNameSpan {
		public int Start { get; }
		public int Length { get; }
		public RecordName RecordName { get; }

		public RecordNameSpan(int start,int length,RecordName recordName) {
			Start=start;
			Length=length;
			RecordName=recordName;
		}
	}

	///<summary>NAMES: a text with its records named, and where each name is.</summary>
	public sealed class RecordNamedText {
		public string Text { get; }
		public List<RecordNameSpan> ListSpans { get; }

		public RecordNamedText(string text,List<RecordNameSpan> listSpans) {
			Text=text;
			ListSpans=listSpans;
		}

		///<summary>The record whose name is at the character index, null when none is.</summary>
		public RecordName? GetAt(int index) {
			return ListSpans.FirstOrDefault(x => index>=x.Start && index<x.Start+x.Length)?.RecordName;
		}
	}

	///<summary>NAMES (record-names.md, section 6): which named records open on a double-click, and the names' places in a box that keeps its lines
	///with "\n" only (a RichTextBox).</summary>
	public static class RecordNameOpen {
		///<summary>Whether a double-click on the name opens the record: a claim (Edit Claim), a patient (Account), an appointment (Appointments on its
		///day), a procedure (the patient's Chart), a task, a payment, an ERA, a delivery or a mailing (Claims to Send); not a gone record.</summary>
		public static bool CanOpen(RecordName? recordName) {
			if(recordName==null || !recordName.IsFound) {
				return false;
			}
			switch(recordName.Kind) {
				case RecordKind.Claim:
				case RecordKind.Patient:
				case RecordKind.Appointment:
				case RecordKind.Procedure:
				case RecordKind.Task:
				case RecordKind.Payment:
				case RecordKind.Era:
				case RecordKind.Delivery:
				case RecordKind.Mailing:
					return true;
				default:
					return false;
			}
		}

		///<summary>The spans counted in the text with "\r\n" as one character, as a RichTextBox keeps it.</summary>
		public static List<RecordNameSpan> ToSingleNewLines(RecordNamedText recordNamedText) {
			List<RecordNameSpan> listSpans=new List<RecordNameSpan>();
			foreach(RecordNameSpan recordNameSpan in recordNamedText.ListSpans) {
				int countBefore=CountCrLf(recordNamedText.Text,recordNameSpan.Start);
				int countWithin=CountCrLf(recordNamedText.Text,recordNameSpan.Start+recordNameSpan.Length)-countBefore;
				listSpans.Add(new RecordNameSpan(recordNameSpan.Start-countBefore,recordNameSpan.Length-countWithin,recordNameSpan.RecordName));
			}
			return listSpans;
		}

		private static int CountCrLf(string text,int indexEnd) {
			int count=0;
			for(int i=0;i+1<Math.Min(indexEnd,text.Length);i++) {
				if(text[i]=='\r' && text[i+1]=='\n') {
					count++;
				}
			}
			return count;
		}
	}

	public static class RecordNameText {
		///<summary>The words a text puts before a record's number, by kind (the API's texts and the program's own: "claim 1234", "Claim #1234",
		///"PatNum: 2", "task 88"). Matched whole, case ignored, then an optional "#" or ":" and the number.</summary>
		private static readonly Dictionary<RecordKind,string[]> _dictWords=new Dictionary<RecordKind,string[]> {
			{ RecordKind.Claim,new[] { "claim","ClaimNum","preauthorization" } },
			{ RecordKind.Patient,new[] { "patient","PatNum" } },
			{ RecordKind.Procedure,new[] { "procedure","ProcNum" } },
			{ RecordKind.Appointment,new[] { "appointment","AptNum" } },
			{ RecordKind.Task,new[] { "task","TaskNum" } },
			{ RecordKind.TaskList,new[] { "task list" } },
			{ RecordKind.Delivery,new[] { "delivery" } },
			{ RecordKind.Mailing,new[] { "mailing" } },
			{ RecordKind.Era,new[] { "ERA","EtransNum" } },
			{ RecordKind.Payment,new[] { "payment","PayNum" } },
			{ RecordKind.InsPlan,new[] { "plan","PlanNum" } },
			{ RecordKind.Carrier,new[] { "carrier","CarrierNum" } },
			{ RecordKind.Clearinghouse,new[] { "clearinghouse","ClearinghouseNum" } },
		};

		///<summary>At most this many references are taken from one API answer.</summary>
		public const int ApiReferencesMax=50;

		///<summary>NAMES (record-names.md, section 8): the OpenPMS API's references for a text (RecordReference: the kind, the number, the exact words),
		///as untrusted input: a known kind, a positive number, words of at most 200 characters that occur in the text; at most ApiReferencesMax.
		///Any other is left out (its words stay as they are). NAMES-API: a reference's name (RecordReference.Name) is kept when it is at most
		///ApiNameMax characters with no control character, else the reference has none (the program names it, GetApiName). NAMES-WITHHELD: a
		///reference whose name the API withheld (withheld true) has no name, whatever name says; its words are checked as any, and when they fail it
		///is kept without words (the record the text is about), so the record's key never brings the program's own name back.</summary>
		public static List<RecordReference> FromApi(IEnumerable<(string? kind,long num,string? text,string? name,bool? withheld)>? enumerableApi,string? textSearched) {
			List<RecordReference> listReferences=new List<RecordReference>();
			if(enumerableApi==null) {
				return listReferences;
			}
			string text=textSearched??"";
			foreach((string? kind,long num,string? words,string? name,bool? withheld) in enumerableApi.Take(ApiReferencesMax)) {
				if(num<=0 || string.IsNullOrEmpty(kind) || !Enum.TryParse(kind,ignoreCase:false,out RecordKind recordKind) || !Enum.IsDefined(typeof(RecordKind),recordKind)
					|| kind!.Any(x => !char.IsLetter(x)))
				{
					continue;
				}
				bool isWithheld=withheld==true;
				bool areWordsValid=!string.IsNullOrWhiteSpace(words) && words!.Length<=200 && text.IndexOf(words,StringComparison.Ordinal)>=0;
				if(!areWordsValid && !isWithheld) {
					continue;
				}
				listReferences.Add(new RecordReference(recordKind,num,areWordsValid ? words! : "",isWithheld ? null : GetApiName(name),isWithheld));
			}
			return listReferences;
		}

		///<summary>The most characters of a name the OpenPMS API gives a reference (the specification's maxLength).</summary>
		public const int ApiNameMax=400;

		///<summary>NAMES-API: the API's name of a reference, trimmed, as untrusted input: null when there is none, or when it is longer than ApiNameMax
		///or holds a control character (a line break would break a list's row), refused whole; the program then names the record itself.</summary>
		public static string? GetApiName(string? name) {
			string nameTrimmed=(name??"").Trim();
			if(nameTrimmed=="" || nameTrimmed.Length>ApiNameMax || nameTrimmed.Any(x => char.IsControl(x))) {
				return null;
			}
			return nameTrimmed;
		}

		///<summary>NAMES-API (record-names.md, section 8): the names of the records the references name: the OpenPMS API's own names (Name) as they
		///are, without reading the practice database, and a withheld name by the record's kind alone; funcRead (RecordNameReader.ReadAsSeen) only for
		///the records it neither named nor withheld.</summary>
		public static RecordNameBook ReadNames(IEnumerable<RecordReference> enumerableReferences,Func<IEnumerable<(RecordKind kind,long num)>,RecordNameBook> funcRead) {
			List<RecordReference> listReferences=enumerableReferences.ToList();
			RecordNameBook recordNameBookApi=new RecordNameBook();
			foreach(RecordReference recordReference in listReferences) {
				RecordName? recordName=RecordNames.GetFromApi(recordReference);
				if(recordName!=null && (recordNameBookApi.Get(recordName.Kind,recordName.Num)==null || recordReference.IsWithheld)) {//withheld wins
					recordNameBookApi.Add(recordName);
				}
			}
			List<(RecordKind kind,long num)> listToRead=listReferences.Where(x => x.Num>0).Select(x => (x.Kind,x.Num)).Distinct()
				.Where(x => recordNameBookApi.Get(x.Kind,x.Num)==null).ToList();
			if(listToRead.Count==0) {
				return recordNameBookApi;
			}
			return RecordNameBook.Merge(funcRead(listToRead),recordNameBookApi);
		}

		///<summary>NAMES: the API's references first; then each key they do not cover, found by its words (FindByKeys).</summary>
		public static List<RecordReference> Combine(List<RecordReference> listReferencesApi,string? text,IEnumerable<(RecordKind kind,long num)> enumerableKeys) {
			List<RecordReference> listReferences=new List<RecordReference>(listReferencesApi);
			List<(RecordKind kind,long num)> listKeysLeft=enumerableKeys.Where(x => !listReferencesApi.Any(y => y.Kind==x.kind && y.Num==x.num)).ToList();
			listReferences.AddRange(FindByKeys(text,listKeysLeft));
			return listReferences;
		}

		///<summary>The references of the records a text is about, from their keys (an alert's ActionKeys and Resource, a run item's numbers): for each
		///key, its words in the text ("claim 1234" for the claim 1234) when the text has them, else a reference without words (the text is about it
		///without naming it). Only the key's own number is matched: any other number stays (a payer's claim number, an amount, a count).</summary>
		public static List<RecordReference> FindByKeys(string? text,IEnumerable<(RecordKind kind,long num)> enumerableKeys) {
			List<RecordReference> listReferences=new List<RecordReference>();
			string textSearched=text??"";
			foreach((RecordKind kind,long num) in enumerableKeys.Where(x => x.num>0).Distinct()) {
				string words=FindWords(textSearched,kind,num);
				listReferences.Add(new RecordReference(kind,num,words));
			}
			return listReferences;
		}

		///<summary>The records a text names by a database key's own label ("PatNum: 2", "ClaimNum 1234", "AptNum: 301"): a label says which key the
		///number is, so it is never another number. The program's own stored texts (a program alert) use these.</summary>
		public static List<RecordReference> FindLabelled(string? text) {
			List<RecordReference> listReferences=new List<RecordReference>();
			if(string.IsNullOrEmpty(text)) {
				return listReferences;
			}
			foreach(Match match in _regexLabelled.Matches(text!)) {
				if(!long.TryParse(match.Groups[2].Value,NumberStyles.None,CultureInfo.InvariantCulture,out long num) || num<=0) {
					continue;
				}
				RecordKind recordKind;
				switch(match.Groups[1].Value) {
					case "PatNum": recordKind=RecordKind.Patient; break;
					case "ClaimNum": recordKind=RecordKind.Claim; break;
					case "AptNum": recordKind=RecordKind.Appointment; break;
					case "ProcNum": recordKind=RecordKind.Procedure; break;
					case "TaskNum": recordKind=RecordKind.Task; break;
					case "PayNum": recordKind=RecordKind.Payment; break;
					default: recordKind=RecordKind.InsPlan; break;
				}
				listReferences.Add(new RecordReference(recordKind,num,match.Value));
			}
			return listReferences;
		}

		private static readonly Regex _regexLabelled=new Regex(@"(?<![\w])(PatNum|ClaimNum|AptNum|ProcNum|TaskNum|PayNum|PlanNum)\s*[:#]?\s*([1-9][0-9]{0,18})(?![\w])",
			RegexOptions.CultureInvariant,TimeSpan.FromSeconds(1));

		///<summary>The first words in the text that name the record ("claim 1234", "Claim #1234", "PatNum: 2"), "" when there are none.</summary>
		public static string FindWords(string text,RecordKind recordKind,long num) {
			if(!_dictWords.TryGetValue(recordKind,out string[]? arrayWords)) {
				return "";
			}
			string number=num.ToString(CultureInfo.InvariantCulture);
			string pattern=@"(?<![\w])(?:"+string.Join("|",arrayWords.Select(Regex.Escape))+@")s?\s*[#:]?\s*"+number+@"(?![\w])";
			Match match=Regex.Match(text,pattern,RegexOptions.IgnoreCase|RegexOptions.CultureInvariant,TimeSpan.FromSeconds(1));
			return match.Success ? match.Value : "";
		}

		///<summary>The text with every place a reference's words stand (whole: no letter or digit right before or after) replaced by the record's
		///name, Short or Full; where two references' words overlap, the earlier and then the longer wins. A reference whose record was not read, or
		///whose words are not in the text, leaves the text as it is.</summary>
		public static RecordNamedText Render(string? text,IEnumerable<RecordReference> enumerableReferences,RecordNameBook recordNameBook,bool isShort) {
			string textIn=text??"";
			List<(int index,int length,RecordName recordName)> listMatches=new List<(int,int,RecordName)>();
			foreach(RecordReference recordReference in enumerableReferences) {
				if(recordReference.Text=="") {
					continue;
				}
				RecordName? recordName=recordNameBook.Get(recordReference.Kind,recordReference.Num);
				if(recordName==null) {
					continue;
				}
				int index=textIn.IndexOf(recordReference.Text,0,StringComparison.Ordinal);
				while(index>=0) {
					int indexEnd=index+recordReference.Text.Length;
					bool isWhole=(index==0 || !char.IsLetterOrDigit(textIn[index-1])) && (indexEnd==textIn.Length || !char.IsLetterOrDigit(textIn[indexEnd]));
					if(isWhole) {
						listMatches.Add((index,recordReference.Text.Length,recordName));
					}
					index=textIn.IndexOf(recordReference.Text,index+1,StringComparison.Ordinal);
				}
			}
			StringBuilder stringBuilder=new StringBuilder();
			List<RecordNameSpan> listSpans=new List<RecordNameSpan>();
			int indexFrom=0;
			foreach((int index,int length,RecordName recordName) in listMatches.OrderBy(x => x.index).ThenByDescending(x => x.length)) {
				if(index<indexFrom) {
					continue;//inside a name already put in
				}
				stringBuilder.Append(textIn,indexFrom,index-indexFrom);
				string name=isShort ? recordName.Short : recordName.Full;
				if(IsSentenceStart(textIn,index)) {
					name=Capitalize(name);
				}
				listSpans.Add(new RecordNameSpan(stringBuilder.Length,name.Length,recordName));
				stringBuilder.Append(name);
				indexFrom=index+length;
			}
			stringBuilder.Append(textIn,indexFrom,textIn.Length-indexFrom);
			return new RecordNamedText(stringBuilder.ToString(),listSpans);
		}

		///<summary>The records a text is about but does not name (references without words), for a list's row: ": Sampleton, Alex, 06/10/2026,
		///Example Dental Benefits" after its title. "" when there are none or their names were not read.</summary>
		public static string GetSubject(IEnumerable<RecordReference> enumerableReferences,RecordNameBook recordNameBook,string textShown) {
			List<string> listNames=new List<string>();
			foreach(RecordReference recordReference in enumerableReferences) {
				RecordName? recordName=recordNameBook.Get(recordReference.Kind,recordReference.Num);
				if(recordName==null || !recordName.IsFound || listNames.Any(x => x.Contains(recordName.Subject)) || textShown.Contains(recordName.Subject)) {
					continue;
				}
				listNames.Add(recordName.Subject);
			}
			return string.Join("; ",listNames);
		}

		///<summary>The details' last line for support: "Numbers: claim 1234, patient 2." for each record named; "" when none was.</summary>
		public static string GetNumbersLine(IEnumerable<RecordReference> enumerableReferences,RecordNameBook recordNameBook) {
			List<string> listParts=new List<string>();
			foreach(RecordReference recordReference in enumerableReferences) {
				if(recordNameBook.Get(recordReference.Kind,recordReference.Num)==null) {
					continue;
				}
				string part=RecordNames.GetKindWord(recordReference.Kind)+" "+recordReference.Num.ToString(CultureInfo.InvariantCulture);
				if(!listParts.Contains(part)) {
					listParts.Add(part);
				}
			}
			return listParts.Count==0 ? "" : "Numbers: "+string.Join(", ",listParts)+".";
		}

		private static bool IsSentenceStart(string text,int index) {
			int i=index-1;
			while(i>=0 && text[i]==' ') {
				i--;
			}
			return i<0 || text[i]=='.' || text[i]=='\n';
		}

		private static string Capitalize(string name) {
			if(name=="" || !char.IsLower(name[0])) {
				return name;
			}
			return char.ToUpper(name[0],CultureInfo.CurrentCulture)+name.Substring(1);
		}
	}
}
