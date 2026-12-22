// SCRIBE-7 (docs/specs/scribe-orders-documents-visits.md, section 2, "Aftercare"; docs/port-notes/SCRIBE-7.md): the practice's own aftercare texts, kept
// with Use This Next Time for the procedure codes they were read for, and then used word for word in place of the language model's. Each code has a row
// of the program's own settings table (forksetting, key VisitAftercare and the CodeNum), which holds the text and every code it is for, so a visit's
// texts are read by its codes; a text is used only at a visit that had all of its codes. Saved with the Setup permission and logged by code, never by
// its words. A text names no patient, and no medicine, dose or time of one: what was right for one patient is no advice for the next.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;

namespace OpenPmsDentalBusiness.Api.Speech {
	///<summary>A text of the practice's own and the procedure codes it is for.</summary>
	public sealed class AftercareText {
		public IReadOnlyList<long> CodeNums { get; }
		///<summary>With Windows' new lines.</summary>
		public string Text { get; }

		public AftercareText(IEnumerable<long> listCodeNums,string text) {
			CodeNums=listCodeNums.Distinct().OrderBy(x => x).ToList();
			Text=text;
		}
	}

	public static class AftercareTexts {
		public const string KeyPrefix="VisitAftercare";
		///<summary>A text for more codes than one save may write is not kept.</summary>
		public const int MaxCodes=ForkSettings.PAIRS_MAX;

		///<summary>As a row holds it.</summary>
		private sealed class Stored {
			public List<long> CodeNums { get; set; }=new List<long>();
			public string Text { get; set; }="";
		}

		public static string GetKey(long codeNum) {
			return KeyPrefix+codeNum.ToString(CultureInfo.InvariantCulture);
		}

		///<summary>Whether a setting's key is one of these: its value is then not written into the security log.</summary>
		public static bool IsKey(string key) {
			return key.Length>KeyPrefix.Length && key.StartsWith(KeyPrefix,StringComparison.OrdinalIgnoreCase) && key.Skip(KeyPrefix.Length).All(char.IsAsciiDigit);
		}

		///<summary>The texts used at a visit with these codes completed. In the background.</summary>
		public static List<AftercareText> ReadFor(IReadOnlyCollection<DocumentCode> listCodes) {
			List<AftercareText> listTexts=new List<AftercareText>();
			foreach(string[] arrayKeys in listCodes.Select(x => GetKey(x.CodeNum)).Chunk(ForkSettings.PAIRS_MAX)) {
				listTexts.AddRange(ForkSettings.GetValues(arrayKeys).Values.Select(Read).OfType<AftercareText>());
			}
			return Choose(listTexts,listCodes.Select(x => x.CodeNum).ToList());
		}

		///<summary>Those whose codes the visit all had, each once, the one for the most codes first; one whose every code another already covers is left out.
		///</summary>
		public static List<AftercareText> Choose(IEnumerable<AftercareText> listTexts,IReadOnlyCollection<long> listCodeNumsVisit) {
			List<AftercareText> listChosen=new List<AftercareText>();
			foreach(AftercareText aftercareText in listTexts.Where(x => x.CodeNums.Count>0 && x.CodeNums.All(listCodeNumsVisit.Contains))
				.OrderByDescending(x => x.CodeNums.Count).ThenBy(x => x.CodeNums[0]))
			{
				if(aftercareText.CodeNums.Any(x => !listChosen.Any(y => y.CodeNums.Contains(x)))) {
					listChosen.Add(aftercareText);
				}
			}
			return listChosen;
		}

		///<summary>Null for a row that holds none (taken away, or not one of these).</summary>
		private static AftercareText? Read(string value) {
			if(value=="") {
				return null;
			}
			try {
				Stored? stored=JsonSerializer.Deserialize<Stored>(value);
				return stored?.CodeNums==null || string.IsNullOrWhiteSpace(stored.Text) ? null
					: new AftercareText(stored.CodeNums,DictationInsertion.Clean(stored.Text));
			}
			catch(JsonException) {
				ApiLog.Write("A row of the practice's aftercare texts is not one and is not used.");
				return null;
			}
		}

		///<summary>Why the text cannot be kept, "" when it can.</summary>
		public static string GetProblem(AftercareText aftercareText) {
			if(string.IsNullOrWhiteSpace(aftercareText.Text)) {
				return "There is no aftercare to keep.";
			}
			List<AftercareFinding> listFindings=new AftercareCheck(Array.Empty<string>()).FindAll(aftercareText.Text);
			if(listFindings.Count>0) {//the window knows the practice's own drug names besides (DocumentDraft.GetKeepProblem)
				return DocumentDraftTexts.GetKeepNamesMedicine(listFindings.Select(x => x.Text));
			}
			if(aftercareText.CodeNums.Count==0) {
				return "Tick at least one procedure the text is for.";
			}
			if(aftercareText.CodeNums.Count>MaxCodes) {
				return "One text can be kept for at most "+MaxCodes.ToString(CultureInfo.CurrentCulture)+" procedures.";
			}
			int countOver=GetValue(aftercareText).Length-ForkSettings.VALUE_LENGTH_MAX;
			return countOver<=0 ? "" : "The text is about "+countOver.ToString(CultureInfo.CurrentCulture)+" characters too long to keep. Shorten it.";
		}

		private static string GetValue(AftercareText aftercareText) {
			return JsonSerializer.Serialize(new Stored { CodeNums=aftercareText.CodeNums.ToList(),Text=aftercareText.Text });
		}

		///<summary>Keeps the text for its codes, in place of what each had. Throws ApplicationException for one that cannot be kept, or without the Setup
		///permission. In the background.</summary>
		public static void Save(AftercareText aftercareText) {
			string problem=GetProblem(aftercareText);
			if(problem!="") {
				throw new ApplicationException(problem);
			}
			SaveValue(aftercareText.CodeNums,GetValue(aftercareText));
		}

		///<summary>The texts of these codes are not used any more: the language model writes the aftercare again.</summary>
		public static void Remove(IReadOnlyCollection<long> listCodeNums) {
			SaveValue(listCodeNums,"");
		}

		private static void SaveValue(IReadOnlyCollection<long> listCodeNums,string value) {
			ForkSettings.Save(listCodeNums.Select(x => new ForkSetting { SettingKey=GetKey(x),SettingValue=value }).ToList(),EnumPermType.Setup,
				"The practice's aftercare text for "+string.Join(", ",listCodeNums.Select(x => ProcedureCodes.GetStringProcCode(x)))+(value=="" ? ", taken away" : ""));
		}
	}
}
