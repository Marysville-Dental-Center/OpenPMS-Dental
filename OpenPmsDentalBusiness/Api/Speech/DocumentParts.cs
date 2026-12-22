// SCRIBE-7 (docs/specs/scribe-orders-documents-visits.md, section 2; docs/port-notes/SCRIBE-7.md): what a document written from the chart is made of,
// without a window or a database: the three kinds, the texts it is written from, each ticked and with where it came from, the names the program puts in
// after the draft comes back, and the text sent (DocumentRequestText). The program never writes the patient's name or a number of theirs into it: it has
// four words of its own in brackets, [patient name], [doctor], [practice] and [practice phone], which the API leaves as they are and which alone are filled in
// afterwards. The API's own [patient] stands for whatever it took out (a name, also of the patient's mother or of a doctor of the same name, a birth date, a
// number), so it is never filled: like any other word in brackets it stays to be written in or taken out. Same texts, same order, same words each time.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace OpenPmsDentalBusiness.Api.Speech {
	public enum DocumentKind {
		ClaimNarrative,
		ReferralLetter,
		VisitSummary,
	}

	///<summary>One text of the chart a document is written from.</summary>
	public sealed class DocumentSource {
		public const string HeadingReferral="Referral";
		public const string HeadingClaimProcedures="Procedures of the claim";
		public const string HeadingCompleted="Completed at the visit";
		public const string HeadingFindings="Findings on the chart";
		public const string HeadingPerio="Perio readings";
		public const string HeadingNotes="Notes";
		public const string HeadingPlanned="Planned treatment";
		public const string HeadingNext="Next appointment";
		///<summary>The order in the list and in the text sent.</summary>
		private static readonly string[] _arrayHeadings={ HeadingReferral,HeadingClaimProcedures,HeadingCompleted,HeadingNotes,HeadingFindings,HeadingPerio,
			HeadingPlanned,HeadingNext };

		public string Heading { get; }
		///<summary>In the list staff tick: "D2740 Crown, ceramic, tooth 14".</summary>
		public string What { get; }
		///<summary>Where in the program it is: "Group note, 12/3/2026".</summary>
		public string From { get; }
		///<summary>As it is written into the text sent.</summary>
		public string Text { get; }
		public bool IsTicked { get; set; }=true;

		public DocumentSource(string heading,string what,string from,string text) {
			Heading=heading;
			What=what;
			From=from;
			Text=text;
		}

		public static List<DocumentSource> SortByHeading(IEnumerable<DocumentSource> listSources) {
			return listSources.OrderBy(x => Array.IndexOf(_arrayHeadings,x.Heading)).ToList();//stable: within a heading the order stays
		}
	}

	///<summary>A procedure code completed at a visit, which the practice's own aftercare text goes by.</summary>
	public sealed class DocumentCode {
		public long CodeNum { get; }
		public string ProcCode { get; }
		///<summary>The practice's own description.</summary>
		public string Descript { get; }

		public DocumentCode(long codeNum,string procCode,string descript) {
			CodeNum=codeNum;
			ProcCode=procCode;
			Descript=descript;
		}

		///<summary>An exam or an X-ray (CDT's diagnostic codes): nothing a patient looks after at home.</summary>
		public bool IsDiagnostic {
			get {
				return ProcCode.StartsWith("D0",StringComparison.OrdinalIgnoreCase);
			}
		}
	}

	///<summary>Everything gathered for one document (DocumentSourceReader).</summary>
	public sealed class DocumentSources {
		public IReadOnlyList<DocumentSource> Items { get; set; }=Array.Empty<DocumentSource>();
		public DocumentNames Names { get; set; }=new DocumentNames();
		///<summary>Of a visit summary: the codes completed, each once.</summary>
		public IReadOnlyList<DocumentCode> Codes { get; set; }=Array.Empty<DocumentCode>();
		///<summary>Of a visit summary: the practice's own aftercare texts for these codes.</summary>
		public IReadOnlyList<AftercareText> AftercareTexts { get; set; }=Array.Empty<AftercareText>();
		///<summary>The practice's own names of drugs (its medications and prescriptions), for AftercareCheck.</summary>
		public IReadOnlyList<string> DrugNames { get; set; }=Array.Empty<string>();
		public ToothNumberingNomenclature ToothNumbering { get; set; }=ToothNumberingNomenclature.Universal;
	}

	///<summary>What the program writes in place of its own words in brackets, after the draft came back.</summary>
	public sealed class DocumentNames {
		public const string Patient="[patient name]";
		public const string Doctor="[doctor]";
		public const string Practice="[practice]";
		public const string Phone="[practice phone]";
		///<summary>What the API leaves as it is, spelled so and not otherwise (its redaction has the same list). The program writes no other word in brackets into
		///a text it sends.</summary>
		public static IReadOnlyList<string> Tokens { get; }=Array.AsReadOnly(new[] { Patient,Doctor,Practice,Phone });
		private static readonly Regex _regexTokens=new Regex("("+string.Join("|",Tokens.Concat(DraftPlaceholders.All).Select(Regex.Escape))+")",
			RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
		///<summary>A bracket without its other half is what is left of one.</summary>
		private static readonly Regex _regexBlank=new Regex(@"\[[^\[\]]{0,200}\]|[\[\]]",RegexOptions.CultureInvariant);

		///<summary>As the document names the patient: first and last name, or for the patient's own summary the name they go by.</summary>
		public string PatientName { get; set; }="";
		///<summary>Every name of the patient, for finding it again in a text (TakeOut, IsPatientNamed).</summary>
		public IReadOnlyList<string> PatientNames { get; set; }=Array.Empty<string>();
		public string DoctorName { get; set; }="";
		public string PracticeName { get; set; }="";
		public string PracticePhone { get; set; }="";

		private IEnumerable<(string token,string name)> GetAll() {
			yield return (Patient,PatientName);
			yield return (Doctor,DoctorName);
			yield return (Practice,PracticeName);
			yield return (Phone,PracticePhone);
		}

		///<summary>The program's own words filled in. One the program has no name for stays, and is found by GetBlanks.</summary>
		public string Fill(string text) {
			foreach((string token,string name) in GetAll()) {
				if(name!="") {
					text=text.Replace(token,name,StringComparison.Ordinal);
				}
			}
			return text;
		}

		///<summary>Everything in brackets, for staff to write in or take out.</summary>
		public static List<(int start,string text)> GetBlanks(string text) {
			return _regexBlank.Matches(text).Select(x => (x.Index,x.Value)).ToList();
		}

		public static bool HasBlank(string text) {
			return _regexBlank.IsMatch(text);
		}

		///<summary>Whether a blank stands for something the API took out, and not for something the draft did not know.</summary>
		public static bool IsTakenOut(string blank) {
			return DraftPlaceholders.IsOne(blank);
		}

		///<summary>A text of the chart that has one of the program's own words in brackets (a note's own blank) says it without them: it would be filled in.</summary>
		public static string WithoutTokens(string text) {
			foreach(string token in Tokens) {
				text=text.Replace(token,"("+token.Trim('[',']')+")",StringComparison.OrdinalIgnoreCase);
			}
			return text;
		}

		///<summary>The beginning of a text sent again, at most maxLength long, without half a word in brackets at its end.</summary>
		public static string Cut(string text,int maxLength) {
			string cut=DictationDraftRequest.Cut(text,maxLength);
			int indexOpen=cut.LastIndexOf('[');
			return cut.Length<text.TrimEnd().Length && indexOpen>cut.LastIndexOf(']') ? cut.Substring(0,indexOpen).TrimEnd() : cut;
		}

		///<summary>The other way round, for a text that is sent again: what the program filled in is its own word again, and any other name of the patient is
		///what the API makes of it.</summary>
		public string TakeOut(string text) {
			foreach((string token,string name) in GetAll().Where(x => x.token!=Patient && x.name.Trim().Length>1).OrderByDescending(x => x.name.Length)) {
				text=Replace(text,name.Trim(),token,RegexOptions.None);//as it was filled in, letter for letter
			}
			return TakeOutPatient(text);
		}

		private string TakeOutPatient(string text) {
			foreach(string name in PatientNames.Append(PatientName).Select(x => x.Trim()).Where(x => x.Length>1).Distinct(StringComparer.OrdinalIgnoreCase)
				.OrderByDescending(x => x.Length))
			{
				//A name alone can be someone else's ("Lisa Smith", the mother): only what was filled in, or the whole name, is the patient.
				bool isWhole=name.Any(char.IsWhiteSpace) || string.Equals(name,PatientName.Trim(),StringComparison.OrdinalIgnoreCase);
				text=Replace(text,name,isWhole ? Patient : DictationDraftReader.Placeholder,RegexOptions.IgnoreCase);
			}
			return text;
		}

		private static string Replace(string text,string name,string token,RegexOptions regexOptions) {
			//What is a word in brackets already is left ("[patient name]", for a patient named Name).
			return string.Concat(_regexTokens.Split(text).Select(x => _regexTokens.IsMatch(x) ? x
				: Regex.Replace(x,@"(?<![\p{L}\p{N}])"+Regex.Escape(name)+@"(?![\p{L}\p{N}])",y => token,regexOptions|RegexOptions.CultureInvariant)));
		}

		public bool IsPatientNamed(string text) {
			return TakeOutPatient(text)!=text;
		}
	}

	///<summary>The text a document is written from, as it is sent. Immutable.</summary>
	public sealed class DocumentRequestText {
		///<summary>The API's bound on a job's SourceText.</summary>
		public const int MaxLength=100000;
		public const int MaxChange=500;
		///<summary>The API's bound on the draft before (SpeechDraftContext.Previous).</summary>
		public const int MaxPrevious=20000;
		private const string _headingChange="What to change (asked by the practice; not from the chart)";
		private const string _headingBefore="The draft before (not from the chart)";

		public string Text { get; }
		///<summary>Where the chart's texts end: what comes after was typed for this request, and nothing can rest on it.</summary>
		public int LengthChart { get; }

		private DocumentRequestText(string text,int lengthChart) {
			Text=text;
			LengthChart=lengthChart;
		}

		public string TextChart {
			get {
				return Text.Substring(0,LengthChart);
			}
		}

		///<summary>The ticked sources under their headings. change: one line of what to change in textBefore, "" for a first draft, and always for an API with
		///Feature DocumentChange, which takes both beside the text.</summary>
		public static DocumentRequestText Build(DocumentKind documentKind,IEnumerable<DocumentSource> listSources,string change="",string textBefore="") {
			StringBuilder stringBuilder=new StringBuilder();
			stringBuilder.Append("Patient: "+DocumentNames.Patient+"\r\nTreating provider: "+DocumentNames.Doctor+"\r\nPractice: "+DocumentNames.Practice
				+", telephone "+DocumentNames.Phone+"\r\n");
			if(documentKind==DocumentKind.ReferralLetter) {
				stringBuilder.Append("The practice's letter prints the address, the date, the greeting and the signature around this text.\r\n");
			}
			string heading="";
			foreach(DocumentSource documentSource in DocumentSource.SortByHeading(listSources.Where(x => x.IsTicked))) {
				if(documentSource.Heading!=heading) {
					heading=documentSource.Heading;
					stringBuilder.Append("\r\n"+heading+"\r\n");
				}
				stringBuilder.Append("- "+DocumentNames.WithoutTokens(documentSource.Text)+"\r\n");
			}
			int lengthChart=stringBuilder.Length;
			if(change!="") {
				stringBuilder.Append("\r\n"+_headingChange+"\r\n"+change+"\r\n");
				if(textBefore!="") {
					stringBuilder.Append("\r\n"+_headingBefore+"\r\n"+textBefore+"\r\n");
				}
			}
			return new DocumentRequestText(stringBuilder.ToString(),lengthChart);
		}

		///<summary>A date as it reads in a letter, the same in every culture.</summary>
		public static string FormatDate(DateTime dateTime) {
			return dateTime.ToString("MMMM d, yyyy",CultureInfo.InvariantCulture);
		}
	}
}
