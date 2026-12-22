// SCRIBE-7 (docs/specs/scribe-orders-documents-visits.md, section 2; docs/port-notes/SCRIBE-7.md): what a document written from the chart is made of,
// without a window or a database: the three kinds, the texts it is written from, each ticked and with where it came from, the names the program puts in
// after the draft comes back, and the text sent (DocumentRequestText). The program never writes the patient's name or a number of theirs into it: the
// patient is "[patient]". Same texts, same order, same words each time.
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

	///<summary>What the program writes in place of a draft's placeholders, after it came back.</summary>
	public sealed class DocumentNames {
		public const string Patient="[patient]";
		public const string Doctor="[doctor]";
		public const string Practice="[practice]";
		public const string Phone="[practice phone]";
		private static readonly Regex _regexBlank=new Regex(@"\[[^\[\]\r\n]{1,40}\]",RegexOptions.CultureInvariant);

		///<summary>As the document names the patient: first and last name, or for the patient's own summary the name they go by.</summary>
		public string PatientName { get; set; }="";
		///<summary>Every name of the patient, for finding it again in a text (TakeOut, IsPatientNamed).</summary>
		public IReadOnlyList<string> PatientNames { get; set; }=Array.Empty<string>();
		public string DoctorName { get; set; }="";
		public string PracticeName { get; set; }="";
		public string PracticePhone { get; set; }="";

		private IEnumerable<(string placeholder,string name)> GetAll() {
			yield return (Patient,PatientName);
			yield return (Doctor,DoctorName);
			yield return ("[provider]",DoctorName);
			yield return (Practice,PracticeName);
			yield return (Phone,PracticePhone);
			yield return ("[phone]",PracticePhone);
		}

		///<summary>The placeholders filled. One the program has no name for stays, and is found by HasBlank.</summary>
		public string Fill(string text) {
			foreach((string placeholder,string name) in GetAll()) {
				if(name!="") {
					text=text.Replace(placeholder,name,StringComparison.OrdinalIgnoreCase);
				}
			}
			return text;
		}

		///<summary>Whether something in brackets is left for staff to write in.</summary>
		public static bool HasBlank(string text) {
			return _regexBlank.IsMatch(text);
		}

		///<summary>The other way round, for a text that is sent again: every name of the patient is the placeholder.</summary>
		public string TakeOut(string text) {
			foreach(string name in PatientNames.Append(PatientName).Select(x => x.Trim()).Where(x => x.Length>1).Distinct(StringComparer.OrdinalIgnoreCase)
				.OrderByDescending(x => x.Length))
			{
				text=Regex.Replace(text,@"(?<![\p{L}\p{N}])"+Regex.Escape(name)+@"(?![\p{L}\p{N}])",Patient,RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
			}
			return text;
		}

		public bool IsPatientNamed(string text) {
			return TakeOut(text)!=text;
		}
	}

	///<summary>The text a document is written from, as it is sent. Immutable.</summary>
	public sealed class DocumentRequestText {
		///<summary>The API's bound on a job's SourceText.</summary>
		public const int MaxLength=100000;
		public const int MaxChange=500;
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

		///<summary>The ticked sources under their headings. change: one line of what to change in textBefore, "" for a first draft.</summary>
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
				stringBuilder.Append("- "+documentSource.Text+"\r\n");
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
