// SCRIBE-4 (docs/specs/scribing.md, 7.1): reads the draft of a dictated treatment. A model wrote it, so it is untrusted. A content of another shape, or over the bounds of a draft,
// is refused as a whole. An item is never dropped and never trusted: a tooth that is none, a surface, a code, a priority that was not sent, a text over its bounds leave that
// field empty with its fault, for a person to settle. No message or log line holds a word of it.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using OpenPmsDentalBusiness.Speech.Readers;

namespace OpenPmsDentalBusiness.Api.Speech {
	public static partial class DictationDraftReader {
		///<summary>Characters of an item's Words and Note.</summary>
		public const int MaxItemText=1000;
		public const int MaxUnits=99;
		private const int _maxTooth=40;
		private static readonly HashSet<string> _hashSetAreas=new HashSet<string>(new[] { "","UR","UL","LL","LR","1","2","3","4","5","6","U","L" },StringComparer.Ordinal);

		///<summary>The draft for a request of DictationDraftRequest.ForTreatment. transcript: the job's, as the API has it. Throws InvalidDataException, saying what is wrong but none of
		///its words, for a draft that is not one or has nothing in it.</summary>
		public static TreatmentDraft ReadTreatment(SpeechDraft speechDraft,DictationDraftRequest dictationDraftRequest,string transcript) {
			TreatmentDraftLists lists=dictationDraftRequest.TreatmentLists??throw new ArgumentException("Not a request for a treatment.",nameof(dictationDraftRequest));
			if(speechDraft.Kind!=dictationDraftRequest.Kind || speechDraft.Content.ValueKind!=JsonValueKind.Object) {
				throw new InvalidDataException("not a draft of the kind asked for");
			}
			Reading reading=new Reading(transcript);
			List<TreatmentDraftItem> listItems=new List<TreatmentDraftItem>();
			foreach(JsonElement jsonElement in GetItems(speechDraft.Content,"Items")) {
				listItems.Add(ReadTreatmentItem(jsonElement,reading,lists));
			}
			bool hasNote=GetItems(speechDraft.Content,"Sentences",isOptional:true).Exists(x => GetText(x,"Text").Trim()!="") || GetText(speechDraft.Content,"Note").Trim()!="";
			DictationDraftText? note=hasNote ? ReadSummary(speechDraft.Content,reading) : null;
			List<string> listQuestions=ReadQuestions(speechDraft.Content);
			if(listItems.Count==0 && note==null && listQuestions.Count==0) {
				throw new InvalidDataException("nothing in it");
			}
			return new TreatmentDraft(listItems,note,listQuestions,lists.Numbering);
		}

		private static TreatmentDraftItem ReadTreatmentItem(JsonElement jsonElement,Reading reading,TreatmentDraftLists lists) {
			TreatmentDraftItem item=new TreatmentDraftItem { Kind=ConditionKind.Finding };
			if(jsonElement.ValueKind!=JsonValueKind.Object) {
				item.Faults=TreatmentDraftFault.Kind|TreatmentDraftFault.Shape;
				return item;
			}
			TreatmentDraftFault faults=TreatmentDraftFault.None;
			//"" for none, for null and for another type, which is a fault.
			string Text(string name,int max) {
				string text;
				try {
					text=GetText(jsonElement,name);
				}
				catch(InvalidDataException) {
					faults|=TreatmentDraftFault.Shape;
					return "";
				}
				text=reading.TakeBeginning(text,max,out bool isCut);
				if(isCut) {
					faults|=TreatmentDraftFault.TextTooLong;
				}
				if(DraftPlaceholders.IsIn(text)) {
					faults|=TreatmentDraftFault.TakenOut;
				}
				return text;
			}
			ConditionKind? kind=Text("Kind",_maxTooth) switch {
				"PlannedTreatment" => (ConditionKind?)ConditionKind.PlannedTreatment,
				"CompletedTreatment" => ConditionKind.CompletedTreatment,
				"ExistingWork" => ConditionKind.ExistingWork,
				"Finding" => ConditionKind.Finding,
				_ => null,
			};
			if(kind==null) {
				faults|=TreatmentDraftFault.Kind;
			}
			item.Kind=kind??ConditionKind.Finding;
			List<string>? listTeeth=ReadTeeth(Text("ToothNum",_maxTooth),lists.Numbering,out bool isRange);
			if(listTeeth==null) {
				faults|=TreatmentDraftFault.Tooth;
			}
			item.ListTeeth=listTeeth??new List<string>();
			item.IsRange=isRange;
			string surfaces=Text("Surfaces",_maxTooth).ToUpperInvariant();
			if(surfaces.Any(x => "MOIDBFLV".IndexOf(x)<0)) {
				faults|=TreatmentDraftFault.Surfaces;
				surfaces="";
			}
			item.Surfaces=new string("MOIDBFLV".Where(x => surfaces.IndexOf(x)>=0).ToArray());
			item.Area=Text("Area",_maxTooth);
			if(!_hashSetAreas.Contains(item.Area)) {
				faults|=TreatmentDraftFault.Area;
				item.Area="";
			}
			//A number: 0 when it is not there or null; one of another type, or that was not sent, is a fault.
			long Number(string name,TreatmentDraftFault faultOfField,Func<long,bool> funcIsSent) {
				if(!jsonElement.TryGetProperty(name,out JsonElement jsonElementNumber) || jsonElementNumber.ValueKind==JsonValueKind.Null) {
					return 0;
				}
				long number=GetInteger(jsonElement,name);
				if(number==0 || (number>0 && funcIsSent(number))) {
					return number;
				}
				faults|=faultOfField;
				return 0;
			}
			bool isFinding=item.Kind==ConditionKind.Finding;
			item.CodeNum=Number("CodeNum",TreatmentDraftFault.Code,x => lists.HasCode(x) || (isFinding && x==lists.Context.ConditionCodeNum));
			item.PriorityDefNum=Number("PriorityDefNum",TreatmentDraftFault.Priority,lists.HasPriority);
			item.PrognosisDefNum=Number("PrognosisDefNum",TreatmentDraftFault.Prognosis,lists.HasPrognosis);
			item.Units=(int)Number("Units",TreatmentDraftFault.Units,x => x<=MaxUnits);
			if(item.Units==0) {
				item.Units=1;
			}
			item.Words=Text("Words",MaxItemText);
			item.Note=Text("Note",MaxItemText);
			item.Question=Text("Question",MaxQuestion);
			List<DictationQuote> listQuotes=new List<DictationQuote>();
			bool isVerified=false;
			try {
				listQuotes=reading.GetQuotes(jsonElement,out isVerified);
			}
			catch(InvalidDataException) {
				faults|=TreatmentDraftFault.Shape;
			}
			item.Quotes=listQuotes;
			item.WordsQuoted=string.Join(". ",listQuotes.OrderBy(x => x.Start).Select(x => reading.GetShown(x)).Distinct(StringComparer.Ordinal));
			item.IsVerified=isVerified && (item.Words=="" || reading.Contains(item.Words));
			if(item.ListTeeth.Count>0 && lists.Numbering==ToothNumberingNomenclature.Haderup && (kind==null || kind==ConditionKind.PlannedTreatment || kind==ConditionKind.CompletedTreatment)) {
				faults|=TreatmentDraftFault.Jaw;
			}
			if(item.ListTeeth.Count>0) {
				HashSet<string> hashSetNamed=GetTeethNamed(item.WordsQuoted,lists.Numbering);
				if(hashSetNamed.Count>0 && !item.ListTeeth.Any(hashSetNamed.Contains)) {
					faults|=TreatmentDraftFault.OtherTooth;
				}
			}
			if(GetBoolean(jsonElement,"DoneHere")) {
				item.IsDoneHere=jsonElement.TryGetProperty("DoneHereQuote",out JsonElement jsonElementQuote) && reading.IsQuoteFound(jsonElementQuote);
				if(!item.IsDoneHere) {
					faults|=TreatmentDraftFault.DoneHere;
					item.IsVerified=false;
				}
			}
			item.Faults=faults;
			return item;
		}

		///<summary>The teeth these words say to be teeth: after "on", "at", "tooth" or "number", and those listed after one. Other numbers ("two carpules") are none.</summary>
		private static HashSet<string> GetTeethNamed(string words,ToothNumberingNomenclature numbering) {
			HashSet<string> hashSetTeeth=new HashSet<string>(StringComparer.Ordinal);
			List<SpokenToken> listTokens=SpokenDental.Tokenize(words);
			for(int i=0;i<listTokens.Count;i++) {
				string word=listTokens[i].Text;
				if(word!="on" && word!="at" && word!="tooth" && word!="number") {
					continue;
				}
				int index=i+1;
				while(index<listTokens.Count) {
					SpokenTooth? spokenTooth=SpokenDental.ReadToothNumber(listTokens,index,numbering);
					if(spokenTooth!=null) {
						hashSetTeeth.Add(spokenTooth.ToothNum);
						index+=spokenTooth.CountTokens;
					}
					else if(listTokens[index].Text=="and" || listTokens[index].Text=="tooth" || listTokens[index].Text=="number") {
						index++;
					}
					else {
						break;
					}
				}
			}
			return hashSetTeeth;
		}

		///<summary>"3", "3,14" or "3-5" in the practice's numbering, as the database has them; empty for none, null when any of it is no tooth. isRange: teeth between two were added.
		///A supernumerary tooth is not taken from speech: its number is more likely another numbering's.</summary>
		internal static List<string>? ReadTeeth(string said,ToothNumberingNomenclature numbering,out bool isRange) {
			isRange=false;
			List<string> listTeeth=new List<string>();
			foreach(string part in said.Split(',').Select(x => x.Trim().TrimStart('#').ToUpperInvariant())) {
				if(part=="") {
					if(said.Trim()=="") {
						return listTeeth;
					}
					return null;
				}
				string? toothNum=ReadTooth(part,numbering);
				if(toothNum!=null) {//first, since Haderup writes "4-"
					listTeeth.Add(toothNum);
					continue;
				}
				string[] arrayEnds=part.Split('-');
				string? toothNumFirst=arrayEnds.Length==2 ? ReadTooth(arrayEnds[0].Trim(),numbering) : null;
				string? toothNumLast=arrayEnds.Length==2 ? ReadTooth(arrayEnds[1].Trim(),numbering) : null;
				List<string>? listBetween=toothNumFirst==null || toothNumLast==null ? null : GetRange(toothNumFirst,toothNumLast);
				if(listBetween==null) {
					return null;
				}
				isRange|=listBetween.Count>2;
				listTeeth.AddRange(listBetween);
			}
			return listTeeth.Distinct(StringComparer.Ordinal).ToList();
		}

		private static string? ReadTooth(string label,ToothNumberingNomenclature numbering) {
			if(!Tooth.IsValidEntry(label,numbering)) {
				return null;
			}
			string toothNum=Tooth.Parse(label,numbering);
			return Tooth.IsSuperNum(toothNum) ? null : toothNum;
		}

		///<summary>Of one arch and one dentition, else null.</summary>
		private static List<string>? GetRange(string toothNumFirst,string toothNumLast) {
			const string primaryUpper="ABCDEFGHIJ";
			const string primaryLower="KLMNOPQRST";
			List<List<string>> listArches=new List<List<string>> {
				Enumerable.Range(1,16).Select(x => Tooth.FromInt(x)).ToList(),Enumerable.Range(17,16).Select(x => Tooth.FromInt(x)).ToList(),
				primaryUpper.Select(x => x.ToString()).ToList(),primaryLower.Select(x => x.ToString()).ToList() };
			List<string>? listArch=listArches.Find(x => x.Contains(toothNumFirst) && x.Contains(toothNumLast));
			if(listArch==null) {
				return null;
			}
			int first=Math.Min(listArch.IndexOf(toothNumFirst),listArch.IndexOf(toothNumLast));
			int last=Math.Max(listArch.IndexOf(toothNumFirst),listArch.IndexOf(toothNumLast));
			return listArch.GetRange(first,last-first+1);
		}
	}
}
