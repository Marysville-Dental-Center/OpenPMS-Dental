// SCRIBE-2b (docs/specs/scribe-structured-entry.md, sections 1 and 4): what staff read while an exam is dictated onto the tooth chart, and the words a phrase of it is
// transcribed with (ObservationPrompt). No window, database or API. What was said is patient data: it is shown, never logged.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using CodeBase;
using OpenPmsDentalBusiness.Speech.Charting;
using OpenPmsDentalBusiness.Speech.Readers;

namespace OpenPmsDentalBusiness.Api.Speech {
	public static class ObservationTexts {
		public const string Start="Voice Charting";
		public const string Stop="Stop Voice Charting";
		public const string NoPatient="Select a patient first.";
		public const string Failed="Voice charting stopped: Open PMS could not read what was heard. Check the last lines.";
		public const string NotCaughtOnce="Did not catch that.";
		public const string LeftChart="Voice charting stopped when you left the Chart.";
		public const string OtherProvider="These lines were dictated by another provider. Add them, or throw them away, first.";
		public const string OtherPatient="Lines dictated for another patient wait. Go back to that patient first.";
		public const string OpenAlready="The window of this line is open.";
		public const string NothingRead="Nothing in this dictation could be put on the tooth chart.";
		public const string LineGone="This line is not in the list any more.";
		public const string NotSaved="The lines could not be added to the chart. They are still in the list: try again.";
		public const string NoProvider="Choose who dictated this (Dictated by).";
		public const string ChangedAfterSaving="A correction was said of a line that is on the chart already. It was not changed there: correct it in Progress Notes or on the tooth chart.";

		///<summary>The same while it listens, to be read across the room.</summary>
		public const string OnChartAlready="On the chart already: correct it there";

		///<summary>Why a phrase gave no line, in a few words; the list has the words themselves.</summary>
		public static string GetNotRead(ConditionNotReadReason reason) {
			switch(reason) {
				case ConditionNotReadReason.Treatment:
					return "Not added: that is treatment. Use Dictate, Treatment.";
				case ConditionNotReadReason.Ambiguous:
					return "Not added: it can mean two things.";
				case ConditionNotReadReason.Incomplete:
					return "Not added: something was missing.";
				case ConditionNotReadReason.Question:
					return "Not added: a question.";
				case ConditionNotReadReason.NothingToCorrect:
					return "Nothing to correct.";
				default:
					return "Not understood.";
			}
		}

		///<summary>What the last phrase put into the list, to be read across the room: "14 Crown", "1, 16 and 17 missing", "3 MO Amalgam and 5 more".</summary>
		public static string GetLarge(IReadOnlyList<ObservationItem> listItems,ToothNumberingNomenclature numbering) {
			List<string> listParts=new List<string>();
			foreach(IGrouping<string,ObservationItem> grouping in listItems.GroupBy(x => x.Kind+"|"+x.WorkKey+"|"+x.Surfaces+"|"+x.Kind)) {
				List<string> listPlaces=grouping.Select(x => GetPlace(x,numbering)).Distinct().ToList();
				ObservationItem item=grouping.First();
				string surfaces=item.Surfaces=="" ? "" : " "+(item.ToothNum=="" ? item.Surfaces : Tooth.SurfTidyFromDbToDisplay(item.Surfaces,item.ToothNum));
				string what=item.Kind==ConditionKind.MissingTooth ? "missing" : item.Kind==ConditionKind.Finding ? "finding" : GetWork(item.WorkKey);
				listParts.Add(Join(listPlaces)+surfaces+" "+what);
			}
			const int countShown=2;
			return string.Join(", ",listParts.Take(countShown))+(listParts.Count>countShown ? " and "+(listParts.Count-countShown)+" more" : "");
		}

		///<summary>Without what is said in brackets of it: the line's mark says that.</summary>
		private static string GetWork(string workKey) {
			string name=WorkWords.Find(workKey)?.Name??"";
			int index=name.IndexOf(" (",StringComparison.Ordinal);
			return index<0 ? name : name.Substring(0,index);
		}

		private static string GetPlace(ObservationItem item,ToothNumberingNomenclature numbering) {
			if(item.ToothNum!="") {
				return Tooth.Display(item.ToothNum,numbering);
			}
			return item.Area=="" ? "Mouth" : item.Area=="U" ? "Upper" : item.Area=="L" ? "Lower" : item.Area;
		}

		private static string Join(List<string> listTexts) {
			return listTexts.Count<2 ? string.Concat(listTexts) : string.Join(", ",listTexts.Take(listTexts.Count-1))+" and "+listTexts[listTexts.Count-1];
		}

		///<summary>"4 lines" as staff read it.</summary>
		public static string GetCount(int count) {
			return count==1 ? "1 line" : count+" lines";
		}

		public static string GetAskThrowAway(int count,bool isRecorded) {
			return "Throw away "+GetCount(count)+"? Nothing of "+(count==1 ? "it" : "them")+" is put on the chart."+(isRecorded ? " The recording stays in Dictations." : "");
		}

		///<summary>What Add to Chart does with the ticked lines that are treatment, and what it charges: "To plan: 1. To set complete: 2, $1,334.00 (1 for 12/21/2026)."; "" for none.
		///</summary>
		public static string GetTreatment(IEnumerable<IChartLine> chartLines) {
			List<IChartLine> listTicked=chartLines.Where(x => x.IsTicked).ToList();
			int countPlan=listTicked.Count(x => x.IsPlan);
			List<IChartLine> listComplete=listTicked.FindAll(x => x.IsSetComplete);
			string days=string.Join(", ",listComplete.Where(x => x.DateEntered!=null).GroupBy(x => x.DateEntered!.Value).OrderBy(x => x.Key).Select(x => x.Count()+" for "+x.Key.ToShortDateString()));
			return ((countPlan==0 ? "" : "To plan: "+countPlan+". ")
				+(listComplete.Count==0 ? "" : "To set complete: "+listComplete.Count+", "+listComplete.Sum(x => x.Fee).ToStringNetFx("c",CultureInfo.CurrentCulture)
					+(days=="" ? "" : " ("+days+")")+".")).Trim();
		}

		///<summary>Under the lines a visit's note did not take, which are shown to be copied.</summary>
		public const string StaysInList="It is in the list again, and its recording is kept, until it is added or its line is removed.";
		///<summary>The mark of such a line.</summary>
		public static string GetNoteRefused(DateTime dateVisit) {
			return "It was not added to the note of the visit of "+dateVisit.ToShortDateString()+": tick it again when that note can take it, or remove the line once it is where it belongs";
		}
		public const string ChooseSpeakerFirst="Choose who dictated the lines that wait (Dictated by) first.";
		public const string SpeakerNotKnown="It is not known who dictated this. Add the lines that wait, or throw them away, first.";

		///<summary>What is asked before another patient takes the place of the one these lines are of. Add to Chart adds the ticked ones. treatment: GetTreatment. isRecorded: some of it
		///came from a recording.</summary>
		public static string GetLeaveQuestion(string patientName,int count,int countTicked,bool isAnythingLost,string treatment="",bool isRecorded=false) {
			return "What was dictated for "+patientName+" is still in the list: "+GetCount(count)+", "+(countTicked==0 ? "none ticked" : countTicked==count ? "all ticked" : countTicked+" ticked")+"."
				+(treatment=="" ? "" : " "+treatment)+(isAnythingLost ? " The last words said were not read." : "")+(isRecorded ? " A recording thrown away here stays in Dictations." : "");
		}

		public static string GetWordsLost(string patientName) {
			return "The last words said for the exam of "+patientName+" were not read.";
		}

		///<summary>Told to the same user after a log off that could not wait: what was in the list, so that it can be entered again.</summary>
		public static string GetNotAdded(string patientName,IEnumerable<IChartLine> chartLines) {
			List<string> listTexts=chartLines.Where(x => x.Role!=ChartLineRole.Question).Select(x => x.DescriptionText!="" ? (x.PlaceText+" "+x.SurfacesText+" "+x.DescriptionText).Trim() : "\""+x.WordsText+"\"").ToList();
			return "You were logged off before what was dictated for "+patientName+" was added to the chart. Nothing of it was saved:\r\n"+string.Join("\r\n",listTexts);
		}
	}

	///<summary>The words a live phrase of an exam is transcribed with, so that teeth come as figures, surfaces as letters, and the kinds of work are spelled as the reader
	///knows them. Nothing of the patient's. A recognizer given noise may answer with its prompt, so the prompt holds nothing that reads as an entry.</summary>
	public static class ObservationPrompt {
		private const string Words="Dental exam charting. Existing amalgam, composite, sealant, veneer, inlay, onlay, crown, PFM, zirconia, ceramic, stainless steel crown, root canal, post and core, "
			+"buildup, implant, bridge, abutment, pontic, denture, partial. Caries, fracture, watch, missing. Surfaces M, O, D, B, F, L, I, MO, DO, MOD, occlusal, mesial, distal, buccal, lingual. "
			+"Done here, done elsewhere, undo, stop.";

		public static string Get(ToothNumberingNomenclature numbering) {
			return Words+" "+LivePrompt.GetTeeth(numbering)+(numbering==ToothNumberingNomenclature.Universal ? " Primary teeth A to T." : "");
		}
	}
}
