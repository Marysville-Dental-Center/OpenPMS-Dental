// SCRIBE-3 (docs/specs/scribe-structured-entry.md, section 5; scribing.md, section 7): what a draft is asked with. It takes no patient, procedure or
// transcript: every word sent is the practice's own (the tooth numbering, the auto note's prompts and their responses), in the auto note's order, so the
// same template is the same text each time and the provider's cache serves it. The API adds the job's transcript itself, the patient's identifiers taken
// out. What a prompt sent means is kept here (DictationDraftPrompt), for the answer. A prompt that takes several responses is sent as one that takes several,
// to an API that answers by place (Feature TemplateAnswers; docs/port-notes/SCRIBE-API.md); to an older one as a prompt for each response, answered Yes.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace OpenPmsDentalBusiness.Api.Speech {
	///<summary>A prompt as it is sent, and what its answer is for.</summary>
	public sealed class DictationDraftPrompt {
		public string Name { get; }
		public AutoNoteBlank Blank { get; }
		///<summary>The options sent and the practice's response each stands for; empty for a text prompt.</summary>
		public IReadOnlyList<KeyValuePair<string,string>> Options { get; }
		///<summary>More than one of Options can be the answer.</summary>
		public bool IsSeveral { get; }

		public DictationDraftPrompt(string name,AutoNoteBlank autoNoteBlank,IReadOnlyList<KeyValuePair<string,string>> listOptions,bool isSeveral=false) {
			Name=name;
			Blank=autoNoteBlank;
			Options=listOptions;
			IsSeveral=isSeveral;
		}
	}

	///<summary>What createSpeechDraft is asked: a summary, an auto note's blanks, a dictated treatment (SCRIBE-4) or a recorded visit's note (SCRIBE-8). Immutable.</summary>
	public sealed class DictationDraftRequest {
		public const string KindSummary="Summary";
		public const string KindTemplate="Template";
		///<summary>Dictate, Treatment. The job has the same kind.</summary>
		public const string KindTreatmentPlan="TreatmentPlan";
		///<summary>Dictated of a planned procedure being done. The job has the same kind.</summary>
		public const string KindCompleteProcedure="CompleteProcedure";
		///<summary>SCRIBE-6: next steps, a lab case, medical history (ReadOrders). The jobs have the same kinds.</summary>
		public const string KindNextSteps="NextSteps";
		public const string KindLabSlip="LabSlip";
		public const string KindMedHistory="MedHistory";
		///<summary>SCRIBE-8: the note of a recorded visit.</summary>
		public const string KindAmbientNote="AmbientNote";
		private const int _maxProviders=200;
		///<summary>The API's bounds (SpeechDraftContext).</summary>
		public const int MaxPrompts=100;
		public const int MaxOptions=100;
		public const int MaxLength=255;
		///<summary>The answer of a response that was chosen among several.</summary>
		public const string Yes="Yes";
		private const int _maxPart=80;
		private const int _maxResponse=150;
		public string Kind { get; }
		public SpeechDraftContext Context { get; }
		///<summary>Null for a summary.</summary>
		public AutoNoteTemplate? Template { get; }
		public IReadOnlyList<DictationDraftPrompt> Prompts { get; }
		///<summary>What a treatment's draft chose from; null for the other kinds.</summary>
		public TreatmentDraftLists? TreatmentLists { get; }
		///<summary>The answers name Prompts and their Options by their places (Feature TemplateAnswers); else by their texts.</summary>
		public bool IsByPlace { get; }
		///<summary>Of orders: how the draft's teeth are numbered.</summary>
		public ToothNumberingNomenclature Numbering { get; private set; }

		private DictationDraftRequest(string kind,SpeechDraftContext speechDraftContext,AutoNoteTemplate? autoNoteTemplate,
			IReadOnlyList<DictationDraftPrompt> listPrompts,TreatmentDraftLists? treatmentDraftLists=null,bool isByPlace=false)
		{
			IsByPlace=isByPlace;
			Kind=kind;
			Context=speechDraftContext;
			Template=autoNoteTemplate;
			Prompts=listPrompts;
			TreatmentLists=treatmentDraftLists;
		}

		///<summary>hasPlaceholderKinds: Feature PlaceholderKinds.</summary>
		public static DictationDraftRequest ForSummary(ToothNumberingNomenclature toothNumbering,bool hasPlaceholderKinds=false) {
			return new DictationDraftRequest(KindSummary,new SpeechDraftContext { ToothNumbering=GetNumbering(toothNumbering),
				Placeholders=hasPlaceholderKinds ? DraftPlaceholders.Kinds : null },null,Array.Empty<DictationDraftPrompt>());
		}

		///<summary>A dictated treatment: of KindCompleteProcedure when it was started from a planned procedure. Read with DictationDraftReader.ReadTreatment.</summary>
		public static DictationDraftRequest ForTreatment(TreatmentDraftLists treatmentDraftLists,bool isCompleteProcedure=false) {
			return new DictationDraftRequest(isCompleteProcedure ? KindCompleteProcedure : KindTreatmentPlan,treatmentDraftLists.Context,null,Array.Empty<DictationDraftPrompt>(),
				treatmentDraftLists);
		}

		///<summary>SCRIBE-6: next steps choose codes and a provider of the practice; a lab case and medical history choose from no list. Read with DictationDraftReader.ReadOrders.
		///listProviders: those who can be named, as staff abbreviate them.</summary>
		public static DictationDraftRequest ForOrders(string kind,ToothNumberingNomenclature toothNumbering,TreatmentDraftLists? treatmentDraftLists=null,
			IEnumerable<Provider>? listProviders=null)
		{
			if(!IsOfOrders(kind)) {
				throw new ArgumentException("Not a kind of orders.",nameof(kind));
			}
			SpeechDraftContext speechDraftContext=new SpeechDraftContext { ToothNumbering=GetNumbering(toothNumbering) };
			if(kind==KindNextSteps) {
				speechDraftContext.ProcedureCodes=treatmentDraftLists?.Context.ProcedureCodes;
				speechDraftContext.Providers=(listProviders??Array.Empty<Provider>()).Where(x => x.ProvNum>0 && !string.IsNullOrWhiteSpace(x.Abbr)).Take(_maxProviders)
					.Select(x => new SpeechDraftContextProvidersItem { ProvNum=x.ProvNum,Abbr=Cut(CleanLine(x.Abbr),MaxLength) }).ToList();
			}
			return new DictationDraftRequest(kind,speechDraftContext,null,Array.Empty<DictationDraftPrompt>()) { Numbering=toothNumbering };
		}

		public static bool IsOfOrders(string kind) {
			return kind==KindNextSteps || kind==KindLabSlip || kind==KindMedHistory;
		}

		///<summary>What the draft of a dictation for the Chart's list is asked with, from the program's caches as they are now. In the background.</summary>
		public static DictationDraftRequest ForList(DictationTarget dictationTarget) {
			if(dictationTarget.Kind==DictationPlaceKind.Treatment) {
				return ForTreatment(TreatmentDraftLists.Load(),isCompleteProcedure:dictationTarget.ProcNum>0);
			}
			ToothNumberingNomenclature toothNumbering=(ToothNumberingNomenclature)PrefC.GetInt(PrefName.UseInternationalToothNumbers);
			string kind=DictationListKinds.GetJobKind(dictationTarget.Kind,0);
			return kind!=KindNextSteps ? ForOrders(kind,toothNumbering)
				: ForOrders(kind,toothNumbering,TreatmentDraftLists.Load(),Providers.GetWhere(x => !x.IsNotPerson,isShort:true));
		}

		///<summary>SCRIBE-8: the note of a recorded visit, by section (VisitNoteReader).</summary>
		public static DictationDraftRequest ForAmbientNote(ToothNumberingNomenclature toothNumbering) {
			return new DictationDraftRequest(KindAmbientNote,new SpeechDraftContext { ToothNumbering=GetNumbering(toothNumbering) },null,
				Array.Empty<DictationDraftPrompt>());
		}

		///<summary>A blank with more responses than the API takes, or one there is no room for, is not sent: it stays open in the note. The auto note's own
		///blanks come before those its responses bring in. hasTemplateAnswers and hasPlaceholderKinds: the API's Features.</summary>
		public static DictationDraftRequest ForTemplate(ToothNumberingNomenclature toothNumbering,AutoNoteTemplate autoNoteTemplate,bool hasTemplateAnswers=false,
			bool hasPlaceholderKinds=false)
		{
			List<DictationDraftPrompt> listPrompts=new List<DictationDraftPrompt>();
			HashSet<string> hashSetNames=new HashSet<string>(StringComparer.Ordinal);
			foreach(AutoNoteBlank autoNoteBlank in autoNoteTemplate.Blanks) {
				bool isRepeated=autoNoteTemplate.Blanks.Count(x => x.Descript==autoNoteBlank.Descript && x.Parent==autoNoteBlank.Parent
					&& x.ParentOption==autoNoteBlank.ParentOption)>1;
				string question=GetQuestion(autoNoteBlank,isRepeated);
				List<string> listResponses=autoNoteBlank.Options.Where(x => CleanLine(x)!="").Distinct(StringComparer.Ordinal).ToList();
				bool isMulti=autoNoteBlank.Kind==AutoNoteBlankKind.MultiResponse && !hasTemplateAnswers;//a prompt for each response
				if(autoNoteBlank.Kind!=AutoNoteBlankKind.Text && listResponses.Count==0) {
					continue;//there is nothing to choose
				}
				if(listPrompts.Count+(isMulti ? listResponses.Count : 1)>MaxPrompts || (!isMulti && listResponses.Count>MaxOptions)) {
					continue;
				}
				if(!isMulti) {
					listPrompts.Add(new DictationDraftPrompt(MakeUnique(question,"",hashSetNames),autoNoteBlank,GetOptions(listResponses),
						autoNoteBlank.Kind==AutoNoteBlankKind.MultiResponse));
					continue;
				}
				foreach(string response in listResponses) {
					listPrompts.Add(new DictationDraftPrompt(MakeUnique(question,": "+Cut(CleanLine(response),_maxResponse),hashSetNames),autoNoteBlank,
						new[] { new KeyValuePair<string,string>(Yes,response) }));
				}
			}
			SpeechDraftContext speechDraftContext=new SpeechDraftContext { ToothNumbering=GetNumbering(toothNumbering),
				Placeholders=hasPlaceholderKinds ? DraftPlaceholders.Kinds : null,
				TemplatePrompts=listPrompts.Select(x => new SpeechDraftContextTemplatePromptsItem { Name=x.Name,
					Options=x.Options.Count==0 ? null : x.Options.Select(y => y.Key).ToList(),Several=x.IsSeveral ? true : (bool?)null }).ToList() };
			return new DictationDraftRequest(KindTemplate,speechDraftContext,autoNoteTemplate,listPrompts,isByPlace:hasTemplateAnswers);
		}

		///<summary>What the model reads of a blank: its name and what it asks; the response that brought it in, when one did; and, for a prompt the note has
		///more than once, the words before it.</summary>
		private static string GetQuestion(AutoNoteBlank autoNoteBlank,bool isRepeated) {
			string name=CleanLine(autoNoteBlank.Descript);
			string label=CleanLine(autoNoteBlank.Label);
			string question=name+(label=="" || string.Equals(label,name,StringComparison.OrdinalIgnoreCase) ? "" : " ("+Cut(label,_maxResponse)+")");
			string before=CleanLine(TakeOutPrompts(autoNoteBlank.TextBefore));
			if(isRepeated && before!="") {
				question+=", after \""+(before.Length<=_maxPart ? before : before.Substring(before.Length-_maxPart).TrimStart())+"\"";
			}
			if(autoNoteBlank.Parent!=null) {
				question=Cut(CleanLine(autoNoteBlank.Parent.Descript),_maxPart)+" is "+Cut(CleanLine(autoNoteBlank.ParentOption),_maxPart)+" > "+question;
			}
			return question;
		}

		///<summary>The words before a blank without the prompts among them: those are the auto note's syntax.</summary>
		private static string TakeOutPrompts(string text) {
			foreach(Match match in AutoNoteControls.GetPrompts(text)) {
				text=text.Replace(match.Value," ",StringComparison.Ordinal);
			}
			return text;
		}

		///<summary>The responses as sent: one line each, as long as the API takes, no two the same.</summary>
		private static List<KeyValuePair<string,string>> GetOptions(List<string> listResponses) {
			HashSet<string> hashSetOptions=new HashSet<string>(StringComparer.Ordinal);
			return listResponses.Select(x => new KeyValuePair<string,string>(MakeUnique(CleanLine(x),"",hashSetOptions),x)).ToList();
		}

		///<summary>text and end within MaxLength, text cut where needed; numbered when that is taken.</summary>
		private static string MakeUnique(string text,string end,HashSet<string> hashSetTaken) {
			for(int i=1;;i++) {
				string number=i==1 ? "" : " ("+i.ToString(CultureInfo.InvariantCulture)+")";
				string name=Cut(text,MaxLength-end.Length-number.Length)+end+number;
				if(hashSetTaken.Add(name)) {
					return name;
				}
			}
		}

		internal static string Cut(string text,int maxLength) {
			if(text.Length<=maxLength) {
				return text;
			}
			int length=char.IsHighSurrogate(text[maxLength-1]) ? maxLength-1 : maxLength;
			return text.Substring(0,length).TrimEnd();
		}

		///<summary>One line of printable characters with single spaces.</summary>
		internal static string CleanLine(string text) {
			return string.Join(" ",new string(text.Select(x => char.IsControl(x) ? ' ' : x).ToArray()).Split(' ',StringSplitOptions.RemoveEmptyEntries));
		}

		internal static string GetNumbering(ToothNumberingNomenclature toothNumbering) {
			switch(toothNumbering) {
				case ToothNumberingNomenclature.FDI: return "FDI";
				case ToothNumberingNomenclature.Haderup: return "Haderup";
				case ToothNumberingNomenclature.Palmer: return "Palmer";
				default: return "Universal";
			}
		}
	}
}
