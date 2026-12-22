// SCRIBE-6 (docs/specs/scribe-orders-documents-visits.md, section 1; docs/port-notes/SCRIBE-6.md): reads the draft of next steps, a lab case or medical history. A model wrote it,
// so it is untrusted, and it is read as a treatment's is (DictationDraftReader.Treatment.cs): a content of another shape, or over the bounds of a draft, is refused as a whole;
// an item is never dropped and never trusted. A next step about a prescription is told apart by the program's own words for one, and so is a prescription that was said and
// that the draft left out: prescriptions are not dictated, and none is passed over. No message or log line holds a word of any of it.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace OpenPmsDentalBusiness.Api.Speech {
	public static partial class DictationDraftReader {
		private const int _maxCodes=50;
		private const int _maxLabField=200;
		private static readonly Regex _regexPrescription=new Regex(@"\b(prescribe|prescribes|prescribed|prescribing|prescription|prescriptions|rx|refill|refills|milligram|milligrams|mg)\b",
			RegexOptions.IgnoreCase|RegexOptions.CultureInvariant|RegexOptions.NonBacktracking);

		///<summary>The draft for a request of DictationDraftRequest.ForOrders. transcript: the job's, as the API has it. Throws InvalidDataException, saying what is wrong but none of
		///its words, for a draft that is not one.</summary>
		public static OrderDraft ReadOrders(SpeechDraft speechDraft,DictationDraftRequest dictationDraftRequest,string transcript) {
			if(!DictationDraftRequest.IsOfOrders(dictationDraftRequest.Kind)) {
				throw new ArgumentException("Not a request for orders.",nameof(dictationDraftRequest));
			}
			if(speechDraft.Kind!=dictationDraftRequest.Kind || speechDraft.Content.ValueKind!=JsonValueKind.Object) {
				throw new InvalidDataException("not a draft of the kind asked for");
			}
			Reading reading=new Reading(transcript);
			List<OrderDraftItem> listItems=new List<OrderDraftItem>();
			switch(dictationDraftRequest.Kind) {
				case DictationDraftRequest.KindNextSteps:
					listItems.AddRange(GetItems(speechDraft.Content,"Steps").Select(x => ReadStep(x,reading,dictationDraftRequest)));
					listItems.AddRange(GetPrescriptionsLeftOut(DictationInsertion.Clean(transcript).Trim(),listItems));
					break;
				case DictationDraftRequest.KindLabSlip:
					OrderDraftItem itemLab=ReadLabSlip(speechDraft.Content,reading,dictationDraftRequest.Numbering);
					if(itemLab.Text!="" || itemLab.When!="") {
						listItems.Add(itemLab);
					}
					break;
				default:
					listItems.AddRange(GetItems(speechDraft.Content,"Flags").Select(x => ReadFlag(x,reading)));
					break;
			}
			return new OrderDraft(listItems,ReadQuestions(speechDraft.Content));
		}

		///<summary>The fields of one item, each within its bounds; what is not is named in Faults.</summary>
		private sealed class OrderFields {
			private readonly JsonElement _jsonElement;
			private readonly Reading _reading;
			public OrderDraftFault Faults;

			public OrderFields(JsonElement jsonElement,Reading reading) {
				_jsonElement=jsonElement;
				_reading=reading;
			}

			private bool TryGet(string name,out JsonElement jsonElement) {
				return _jsonElement.TryGetProperty(name,out jsonElement) && jsonElement.ValueKind!=JsonValueKind.Null;
			}

			///<summary>"" for none, for null and for another type, which is a fault.</summary>
			public string Text(string name,int max) {
				if(!TryGet(name,out JsonElement jsonElement)) {
					return "";
				}
				if(jsonElement.ValueKind!=JsonValueKind.String) {
					Faults|=OrderDraftFault.Shape;
					return "";
				}
				return Take(jsonElement.GetString()!,max);
			}

			private string Take(string text,int max) {
				string taken=_reading.TakeBeginning(text,max,out bool isCut);
				if(isCut) {
					Faults|=OrderDraftFault.TextTooLong;
				}
				if(DraftPlaceholders.IsIn(taken)) {
					Faults|=OrderDraftFault.TakenOut;
				}
				return taken;
			}

			///<summary>The texts of a list; one of another shape, or too long, is a fault, and what of it is text is given.</summary>
			public List<string> List(string name,int max) {
				if(!TryGet(name,out JsonElement jsonElement)) {
					return new List<string>();
				}
				if(jsonElement.ValueKind!=JsonValueKind.Array) {
					Faults|=OrderDraftFault.Shape;
					return new List<string>();
				}
				List<JsonElement> listAll=jsonElement.EnumerateArray().Take(max+1).ToList();
				if(listAll.Count>max || listAll.Exists(x => x.ValueKind!=JsonValueKind.String)) {
					Faults|=OrderDraftFault.Shape;
				}
				return listAll.Take(max).Where(x => x.ValueKind==JsonValueKind.String).Select(x => Take(x.GetString()!,_maxTooth)).Where(x => x!="").ToList();
			}

			///<summary>0 for none, -1 for what is no whole number.</summary>
			public long Number(string name) {
				return TryGet(name,out _) ? GetInteger(_jsonElement,name) : 0;
			}

			///<summary>The quotes, and what the item came to.</summary>
			public OrderDraftItem Finish(OrderDraftItem item) {
				List<DictationQuote> listQuotes=new List<DictationQuote>();
				try {
					listQuotes=_reading.GetQuotes(_jsonElement,out bool isVerified);
					item.IsVerified=isVerified;
				}
				catch(InvalidDataException) {
					Faults|=OrderDraftFault.Shape;
				}
				item.Quotes=listQuotes;
				item.WordsQuoted=string.Join(". ",listQuotes.OrderBy(x => x.Start).Select(x => _reading.GetShown(x)).Distinct(StringComparer.Ordinal));
				item.Faults=Faults;
				return item;
			}
		}

		private static OrderDraftItem ReadStep(JsonElement jsonElement,Reading reading,DictationDraftRequest dictationDraftRequest) {
			if(jsonElement.ValueKind!=JsonValueKind.Object) {
				return new OrderDraftItem { Faults=OrderDraftFault.Kind|OrderDraftFault.Shape };
			}
			OrderFields fields=new OrderFields(jsonElement,reading);
			OrderDraftItem item=new OrderDraftItem { Text=fields.Text("Text",MaxItemText),When=fields.Text("When",_maxLabField),Question=fields.Text("Question",MaxQuestion) };
			item.Kind=fields.Text("Kind",_maxTooth) switch {
				"Appointment" => OrderKind.Appointment,
				"Task" => OrderKind.Task,
				"Referral" => OrderKind.Referral,
				_ => OrderKind.Unknown,
			};
			if(item.Kind==OrderKind.Unknown) {
				fields.Faults|=OrderDraftFault.Kind;
			}
			List<long> listCodeNums=new List<long>();
			foreach(string procCode in fields.List("ProcCodes",_maxCodes)) {
				long codeNum=dictationDraftRequest.Context.ProcedureCodes?.Find(x => string.Equals(x.ProcCode,procCode,StringComparison.OrdinalIgnoreCase))?.CodeNum??0;
				if(codeNum==0) {
					fields.Faults|=OrderDraftFault.Code;
				}
				else if(!listCodeNums.Contains(codeNum)) {
					listCodeNums.Add(codeNum);
				}
			}
			item.ListCodeNums=listCodeNums;
			long provNum=fields.Number("ProvNum");
			if(provNum!=0 && dictationDraftRequest.Context.Providers?.Exists(x => x.ProvNum==provNum)!=true) {
				fields.Faults|=OrderDraftFault.Provider;
				provNum=0;
			}
			item.ProvNum=provNum;
			fields.Finish(item);
			if(IsPrescription(item.Text) || IsPrescription(item.WordsQuoted)) {
				item.Kind=OrderKind.Prescription;
			}
			return item;
		}

		private static OrderDraftItem ReadFlag(JsonElement jsonElement,Reading reading) {
			if(jsonElement.ValueKind!=JsonValueKind.Object) {
				return new OrderDraftItem { Faults=OrderDraftFault.Kind|OrderDraftFault.Shape };
			}
			OrderFields fields=new OrderFields(jsonElement,reading);
			OrderDraftItem item=new OrderDraftItem { Text=fields.Text("Text",MaxItemText),Question=fields.Text("Question",MaxQuestion) };
			item.Kind=fields.Text("Kind",_maxTooth) switch {
				"Allergy" => OrderKind.Allergy,
				"Medication" => OrderKind.Medication,
				"Condition" => OrderKind.Problem,
				_ => OrderKind.Unknown,
			};
			if(item.Kind==OrderKind.Unknown) {
				fields.Faults|=OrderDraftFault.Kind;
			}
			return fields.Finish(item);
		}

		///<summary>The one lab case, its instructions written from restoration, teeth, material and shade, then what else was said.</summary>
		private static OrderDraftItem ReadLabSlip(JsonElement jsonElement,Reading reading,ToothNumberingNomenclature numbering) {
			OrderFields fields=new OrderFields(jsonElement,reading);
			OrderDraftItem item=new OrderDraftItem { Kind=OrderKind.LabCase,When=fields.Text("DueDate",_maxLabField) };
			List<string> listTeeth=new List<string>();
			List<string> listTeethNotRead=new List<string>();
			foreach(string said in fields.List("Teeth",_maxCodes)) {
				List<string>? listRead=ReadTeeth(said,numbering,out _);
				if(listRead==null) {
					listTeethNotRead.Add(said);
					fields.Faults|=OrderDraftFault.Tooth;
				}
				else {
					listTeeth.AddRange(listRead);
				}
			}
			item.ListTeeth=listTeeth.Distinct(StringComparer.Ordinal).ToList();
			List<string> listLines=new List<string>();
			void Add(string label,string value) {
				if(value!="") {
					listLines.Add(label+value);
				}
			}
			Add(Lans.g("Dictation","Restoration")+": ",fields.Text("Restoration",_maxLabField));
			Add(Lans.g("Dictation","Teeth")+": ",string.Join(", ",item.ListTeeth.Select(x => Tooth.Display(x,numbering)).Concat(listTeethNotRead)));
			Add(Lans.g("Dictation","Material")+": ",fields.Text("Material",_maxLabField));
			Add(Lans.g("Dictation","Shade")+": ",fields.Text("Shade",_maxLabField));
			Add("",fields.Text("Instructions",MaxItemText));
			item.Text=string.Join("\r\n",listLines);
			return fields.Finish(item);
		}

		#region Prescriptions
		///<summary>Whether these words are about a prescription.</summary>
		public static bool IsPrescription(string text) {
			return _regexPrescription.IsMatch(text);
		}

		///<summary>The sentences that were said about a prescription and are in no item: the draft has no kind for them.</summary>
		private static List<OrderDraftItem> GetPrescriptionsLeftOut(string text,List<OrderDraftItem> listItems) {
			List<string> listListed=listItems.FindAll(x => x.Kind==OrderKind.Prescription && x.WordsQuoted!="").ConvertAll(x => x.WordsQuoted);
			List<OrderDraftItem> listLeftOut=new List<OrderDraftItem>();
			foreach((int start,int length) in SpokenSentences.Split(text)) {
				string sentence=DictationDraftRequest.Cut(text.Substring(start,length),MaxItemText);
				if(listLeftOut.Count<_maxCodes && IsPrescription(sentence)
					&& !listListed.Exists(x => x.Contains(sentence,StringComparison.OrdinalIgnoreCase) || sentence.Contains(x,StringComparison.OrdinalIgnoreCase)))
				{
					listLeftOut.Add(new OrderDraftItem { Kind=OrderKind.Prescription,Text=sentence,WordsQuoted=sentence,Quotes=new[] { new DictationQuote(start,length) },IsVerified=true });
				}
			}
			return listLeftOut;
		}
		#endregion Prescriptions
	}

	///<summary>The sentences of a transcribed text, as places in it: each ends at a full stop, a question or exclamation mark or a semicolon before a space, or at a new line. In
	///"21.5" there is none.</summary>
	public static class SpokenSentences {
		public static List<(int Start,int Length)> Split(string text) {
			List<(int,int)> listSentences=new List<(int,int)>();
			int start=0;
			for(int i=0;i<=text.Length;i++) {
				bool isEnd=i==text.Length || text[i]=='\n' || text[i]=='\r' || (".;!?".IndexOf(text[i])>=0 && (i+1==text.Length || char.IsWhiteSpace(text[i+1])));
				if(!isEnd) {
					continue;
				}
				int first=start;
				int last=i;
				while(first<last && char.IsWhiteSpace(text[first])) {
					first++;
				}
				while(last>first && char.IsWhiteSpace(text[last-1])) {
					last--;
				}
				if(last>first) {
					listSentences.Add((first,last-first));
				}
				start=i+1;
			}
			return listSentences;
		}
	}
}
