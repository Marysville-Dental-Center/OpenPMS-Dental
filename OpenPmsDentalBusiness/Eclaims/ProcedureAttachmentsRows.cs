// PROC-ATTACH-UX (docs/specs/procedure-attachments-flow.md): the rows of Attachments for the Claim, out of its window. Procedures completed together
// that wait for their provider (Needed or Draft) on the same tooth or area, with the same date and provider, share one row: one choice of pictures
// and one narrative, written to each procedure (putProcedureAttachments for each) and completed for each in the row's order (owner, 2026-12-19:
// "Share, can separate (Recommended)"). A row splits into one row per procedure (the window's Separately for each procedure box) and joins again
// when their choices are the same; procedures whose choices differ (a draft saved separately) start apart. Procedures that need nothing are not
// listed. The words the window shows for a row (its title line, its headers, what the payers need with what is chosen on screen, the line when no
// X-ray is suggested) and Refresh (the API read again; its new suggestions ticked only where no picture was chosen) are here. No database, no
// window: the caller gives the entries and the API client. The program classifies no picture: the API does.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Clearinghouse;

namespace OpenPmsDentalBusiness.Eclaims {
	///<summary>One row of Attachments for the Claim: one procedure, or several sharing one choice.</summary>
	public sealed class ProcedureAttachmentsRow {
		///<summary>The row's procedures in the order the window lists them (the order completed), at least one.</summary>
		public List<ProcedureAttachmentsEntry> ListEntries=new List<ProcedureAttachmentsEntry>();
		///<summary>The procedures that may share a row (same place, date and provider, waiting for the provider) have one family; 0 for a procedure
		///that shares with none. Split and join stay within a family.</summary>
		public int Family;

		public ProcedureAttachmentsEntry First => ListEntries[0];
		public bool IsShared => ListEntries.Count>1;
		///<summary>"D2740, D2950".</summary>
		public string Codes => string.Join(", ",ListEntries.Select(x => x.ProcCode).Distinct());
		public IEnumerable<ProcedureAttachments> ListAttachments => ListEntries.Where(x => x.Attachments!=null).Select(x => x.Attachments!);
	}

	public static class ProcedureAttachmentsRows {
		///<summary>The report type of radiographs (PWK01 RB), the kind the API suggests pictures for.</summary>
		public const string ReportTypeRadiographs="RB";

		#region Places
		///<summary>What a procedure is on, from its tooth, range and surface fields as stored: a tooth ("tooth:3"), a range of teeth ("teeth:2,3,4"),
		///an area held in the surface field by a quadrant, arch or sextant procedure ("area:UR"), else none ("").</summary>
		public static ProcedurePlaceKind GetPlace(string? toothNum,string? toothRange,string? surf,out string placeKey) {
			if(!string.IsNullOrWhiteSpace(toothNum)) {
				placeKey="tooth:"+toothNum.Trim();
				return ProcedurePlaceKind.Tooth;
			}
			if(!string.IsNullOrWhiteSpace(toothRange)) {
				placeKey="teeth:"+string.Join(",",toothRange.Split(',').Select(x => x.Trim()).Where(x => x!=""));
				return ProcedurePlaceKind.Teeth;
			}
			if(!string.IsNullOrWhiteSpace(surf)) {
				placeKey="area:"+surf.Trim().ToUpperInvariant();
				return ProcedurePlaceKind.Area;
			}
			placeKey="";
			return ProcedurePlaceKind.None;
		}

		///<summary>The place as a person reads it: "tooth 3", "teeth 2-4", "the upper right quadrant", "the upper arch", "sextant 2"; "" for none.
		///</summary>
		public static string GetPlaceText(ProcedureAttachmentsEntry entry) {
			switch(entry.PlaceKind) {
				case ProcedurePlaceKind.Tooth: return "tooth "+entry.ToothText;
				case ProcedurePlaceKind.Teeth: return "teeth "+entry.ToothText;
				case ProcedurePlaceKind.Area:
					switch(entry.ToothText.Trim().ToUpperInvariant()) {
						case "UR": return "the upper right quadrant";
						case "UL": return "the upper left quadrant";
						case "LR": return "the lower right quadrant";
						case "LL": return "the lower left quadrant";
						case "U": return "the upper arch";
						case "L": return "the lower arch";
						case "1": case "2": case "3": case "4": case "5": case "6": return "sextant "+entry.ToothText.Trim();
						default: return "area "+entry.ToothText;
					}
				default: return "";
			}
		}

		///<summary>The procedures that may share a row: those read, waiting for their provider, on a tooth or area; "" for one that shares with none.
		///</summary>
		public static string GetFamilyKey(ProcedureAttachmentsEntry entry) {
			if(entry.Attachments==null || !ProcedureAttachmentsClient.IsWaitingForProvider(entry.State) || entry.PlaceKind==ProcedurePlaceKind.None
				|| entry.PlaceKey=="")
			{
				return "";
			}
			return entry.PlaceKey+"|"+entry.ProcDate.ToString("yyyyMMdd",CultureInfo.InvariantCulture)+"|"
				+entry.Attachments.ProvNum.ToString(CultureInfo.InvariantCulture);
		}
		#endregion Places

		#region Rows
		///<summary>The rows for the entries (their starting choices already set: ProcedureAttachmentsWindowData.SetInitialChoices): Not needed ones left
		///out; the procedures of a family on one row when their choices are the same. Procedures still Needed (nothing chosen) start with the API's
		///suggestions of the whole family, once each, so a crown and its build-up start alike; a draft keeps its own choice.</summary>
		public static List<ProcedureAttachmentsRow> Build(IEnumerable<ProcedureAttachmentsEntry> listEntries) {
			List<ProcedureAttachmentsEntry> listShown=listEntries.Where(x => x.State!=ProcedureAttachmentsClient.StateNotNeeded).ToList();
			Dictionary<string,int> dictFamilies=new Dictionary<string,int>(StringComparer.Ordinal);
			foreach(string key in listShown.Select(GetFamilyKey).Where(x => x!="")) {
				if(!dictFamilies.ContainsKey(key)) {
					dictFamilies[key]=dictFamilies.Count+1;
				}
			}
			foreach(KeyValuePair<string,int> pair in dictFamilies) {
				List<ProcedureAttachmentsEntry> listFamily=listShown.FindAll(x => GetFamilyKey(x)==pair.Key);
				List<ProcedureAttachmentsEntry> listNeeded=listFamily.FindAll(x => x.State==ProcedureAttachmentsClient.StateNeeded);
				if(listNeeded.Count<2) {
					continue;
				}
				List<long> listSuggested=listNeeded.SelectMany(x => x.Attachments!.SuggestedDocNums).Distinct().ToList();
				foreach(ProcedureAttachmentsEntry entry in listNeeded) {
					entry.ListDocNumsChosen=listSuggested.ToList();
					entry.ListDocNumsStart=listSuggested.ToList();
					entry.IsChanged=ProcedureAttachmentsLogic.IsChanged(entry.Attachments!,entry.ListDocNumsChosen,entry.Narrative);
				}
			}
			List<ProcedureAttachmentsRow> listRows=new List<ProcedureAttachmentsRow>();
			HashSet<int> hashSetFamiliesDone=new HashSet<int>();
			foreach(ProcedureAttachmentsEntry entry in listShown) {
				string key=GetFamilyKey(entry);
				if(key=="") {
					listRows.Add(new ProcedureAttachmentsRow { ListEntries=new List<ProcedureAttachmentsEntry> { entry } });
					continue;
				}
				int family=dictFamilies[key];
				if(!hashSetFamiliesDone.Add(family)) {
					continue;
				}
				List<ProcedureAttachmentsEntry> listFamily=listShown.FindAll(x => GetFamilyKey(x)==key);
				if(listFamily.All(x => IsSameChoice(x,listFamily[0]))) {
					listRows.Add(new ProcedureAttachmentsRow { ListEntries=listFamily,Family=family });
					continue;
				}
				listRows.AddRange(listFamily.Select(x => new ProcedureAttachmentsRow { ListEntries=new List<ProcedureAttachmentsEntry> { x },Family=family }));
			}
			return listRows;
		}

		///<summary>Whether two procedures have the same choice on screen: the same pictures (as a set) and the same narrative (trimmed).</summary>
		public static bool IsSameChoice(ProcedureAttachmentsEntry entryA,ProcedureAttachmentsEntry entryB) {
			return new HashSet<long>(entryA.ListDocNumsChosen).SetEquals(entryB.ListDocNumsChosen)
				&& ProcedureAttachmentsLogic.NormalizeNarrative(entryA.Narrative)==ProcedureAttachmentsLogic.NormalizeNarrative(entryB.Narrative);
		}

		///<summary>Whether the row's family has more than one procedure (the Separately box is offered).</summary>
		public static bool CanSeparate(List<ProcedureAttachmentsRow> listRows,ProcedureAttachmentsRow row) {
			return row.IsShared || (row.Family>0 && listRows.Count(x => x.Family==row.Family)>1);
		}

		///<summary>Whether the row's family is shown as one row per procedure.</summary>
		public static bool IsSeparated(List<ProcedureAttachmentsRow> listRows,ProcedureAttachmentsRow row) {
			return !row.IsShared && row.Family>0 && listRows.Count(x => x.Family==row.Family)>1;
		}

		///<summary>Splits the row at index into one row per procedure, each keeping the choice it had (the shared one). Returns the index of the
		///first.</summary>
		public static int Split(List<ProcedureAttachmentsRow> listRows,int index) {
			ProcedureAttachmentsRow row=listRows[index];
			if(!row.IsShared) {
				return index;
			}
			listRows.RemoveAt(index);
			listRows.InsertRange(index,row.ListEntries.Select(x => new ProcedureAttachmentsRow { ListEntries=new List<ProcedureAttachmentsEntry> { x },Family=row.Family }));
			return index;
		}

		///<summary>Joins the rows of the family of the row at index into one, at the place of its first row, when their choices are the same; false
		///(nothing changed) when they differ. Returns the joined row's index in indexJoined.</summary>
		public static bool Join(List<ProcedureAttachmentsRow> listRows,int index,out int indexJoined) {
			indexJoined=index;
			ProcedureAttachmentsRow row=listRows[index];
			if(row.Family==0) {
				return false;
			}
			List<ProcedureAttachmentsRow> listFamily=listRows.FindAll(x => x.Family==row.Family);
			List<ProcedureAttachmentsEntry> listEntries=listFamily.SelectMany(x => x.ListEntries).ToList();
			if(listFamily.Count<2 || !listEntries.All(x => IsSameChoice(x,listEntries[0]))) {
				return false;
			}
			indexJoined=listRows.IndexOf(listFamily[0]);
			ProcedureAttachmentsRow rowJoined=new ProcedureAttachmentsRow { ListEntries=listEntries,Family=row.Family };
			listRows.RemoveAll(x => x.Family==row.Family);
			listRows.Insert(indexJoined,rowJoined);
			return true;
		}

		///<summary>After Save Draft, Complete or Refresh: a shared row whose procedures now differ in their state, in what is saved (one refused) or in
		///their choice is split, so each shows its own. Returns whether anything was split.</summary>
		public static bool SplitWhereTheyDiffer(List<ProcedureAttachmentsRow> listRows) {
			bool isSplit=false;
			for(int i=listRows.Count-1;i>=0;i--) {
				ProcedureAttachmentsRow row=listRows[i];
				if(row.IsShared && (row.ListEntries.Select(x => x.State).Distinct().Count()>1 || row.ListEntries.Select(x => x.IsChanged).Distinct().Count()>1
					|| !row.ListEntries.All(x => IsSameChoice(x,row.First))))
				{
					Split(listRows,i);
					isSplit=true;
				}
			}
			return isSplit;
		}

		///<summary>The pictures ticked on screen written to each procedure of the row (a shared choice is each one's), and whether each now differs from
		///what the API keeps. funcIsShown: whether the window shows a picture; a chosen picture it does not show (a file of another kind, a folder not
		///chosen for claims) is kept.</summary>
		public static void SetPictures(ProcedureAttachmentsRow row,IEnumerable<long> listDocNumsTicked,Func<long,bool> funcIsShown) {
			List<long> listTicked=listDocNumsTicked.ToList();
			foreach(ProcedureAttachmentsEntry entry in row.ListEntries.Where(x => x.Attachments!=null)) {
				entry.ListDocNumsChosen=entry.ListDocNumsChosen.Where(x => !funcIsShown(x)).Concat(listTicked).Distinct().ToList();
				entry.IsChanged=ProcedureAttachmentsLogic.IsChanged(entry.Attachments!,entry.ListDocNumsChosen,entry.Narrative);
			}
		}

		///<summary>The narrative typed written to each procedure of the row, its line breaks as "\r\n".</summary>
		public static void SetNarrative(ProcedureAttachmentsRow row,string narrative) {
			string text=ProcedureAttachmentsLogic.NormalizeLineBreaks(narrative);
			foreach(ProcedureAttachmentsEntry entry in row.ListEntries.Where(x => x.Attachments!=null)) {
				entry.Narrative=text;
				entry.IsChanged=ProcedureAttachmentsLogic.IsChanged(entry.Attachments!,entry.ListDocNumsChosen,entry.Narrative);
			}
		}
		#endregion Rows

		#region Words
		///<summary>The window's title line: "2 procedures on tooth 3 need pictures or a narrative for the claim"; the places named after a colon when
		///there are several.</summary>
		public static string GetTitleLine(List<ProcedureAttachmentsRow> listRows) {
			List<ProcedureAttachmentsEntry> listWaiting=listRows.SelectMany(x => x.ListEntries)
				.Where(x => ProcedureAttachmentsClient.IsWaitingForProvider(x.State)).ToList();
			if(listWaiting.Count==0) {
				return listRows.Count==0 ? "No procedure here needs pictures or a narrative for the claim"
					: "The procedures' pictures and narratives for the claim are completed";
			}
			string procedures=listWaiting.Count==1 ? "1 procedure" : listWaiting.Count.ToString(CultureInfo.CurrentCulture)+" procedures";
			string need=listWaiting.Count==1 ? "needs" : "need";
			List<string> listPlaces=listWaiting.Select(GetPlaceText).Distinct().ToList();
			if(listPlaces.Count==1 && listPlaces[0]!="") {
				return procedures+" on "+listPlaces[0]+" "+need+" pictures or a narrative for the claim";
			}
			List<string> listNamed=listPlaces.Where(x => x!="").ToList();
			return procedures+" "+need+" pictures or a narrative for the claim"+(listNamed.Count==0 ? "" : ": "+string.Join(", ",listNamed));
		}

		///<summary>"D2740, D2950 (tooth 3)", or the codes alone for a procedure on no tooth.</summary>
		public static string GetRowName(ProcedureAttachmentsRow row) {
			string place=GetPlaceText(row.First);
			return row.Codes+(place=="" ? "" : " ("+place+")");
		}

		///<summary>"Pictures for D2740, D2950 (tooth 3): 3 ticked".</summary>
		public static string GetPicturesHeader(ProcedureAttachmentsRow? row,int countTicked) {
			if(row==null) {
				return "Pictures";
			}
			string ticked=countTicked==0 ? "none ticked" : countTicked.ToString(CultureInfo.CurrentCulture)+" ticked";
			return "Pictures for "+GetRowName(row)+": "+ticked;
		}

		///<summary>"Narrative for D2740, D2950 (tooth 3), needed by the primary payer"; which payers require it (else recommend it), or that none needs
		///one.</summary>
		public static string GetNarrativeHeader(ProcedureAttachmentsRow? row) {
			if(row==null) {
				return "Narrative";
			}
			List<ProcedureAttachmentsRequirementsItem> listItems=row.ListAttachments.SelectMany(x => x.Requirements).ToList();
			List<int> listRequiring=listItems.Where(x => x.Required.Contains(ProcedureAttachmentsClient.ReportTypeNarrative,StringComparer.OrdinalIgnoreCase))
				.Select(x => x.Ordinal).Distinct().OrderBy(x => x).ToList();
			List<int> listRecommending=listItems.Where(x => (x.Recommended??new List<string>()).Contains(ProcedureAttachmentsClient.ReportTypeNarrative,
				StringComparer.OrdinalIgnoreCase)).Select(x => x.Ordinal).Where(x => !listRequiring.Contains(x)).Distinct().OrderBy(x => x).ToList();
			string text="Narrative for "+GetRowName(row);
			if(listRequiring.Count>0) {
				return text+", needed by "+GetPayersText(listRequiring);
			}
			if(listRecommending.Count>0) {
				return text+", recommended by "+GetPayersText(listRecommending);
			}
			return text+", not needed by the payers";
		}

		///<summary>"the primary payer", "the primary and secondary payers", "payers 1 and 3".</summary>
		public static string GetPayersText(List<int> listOrdinals) {
			if(listOrdinals.Count==1) {
				switch(listOrdinals[0]) {
					case 1: return "the primary payer";
					case 2: return "the secondary payer";
					default: return "payer "+listOrdinals[0].ToString(CultureInfo.InvariantCulture);
				}
			}
			if(listOrdinals.Count==2 && listOrdinals[0]==1 && listOrdinals[1]==2) {
				return "the primary and secondary payers";
			}
			return "payers "+string.Join(", ",listOrdinals.Take(listOrdinals.Count-1).Select(x => x.ToString(CultureInfo.InvariantCulture)))
				+" and "+listOrdinals[listOrdinals.Count-1].ToString(CultureInfo.InvariantCulture);
		}

		///<summary>What the payers require, each with what is chosen on screen: "Radiographs: 3 pictures ticked; Narrative: not written yet". Every
		///required kind but the narrative is shown as the pictures ticked (the API decides what kind a picture is). "" when nothing is required.
		///</summary>
		public static string GetNeedsNowText(ProcedureAttachmentsRow row,int countTicked,string narrative) {
			List<string> listTypes=row.ListAttachments.SelectMany(x => x.Requirements).OrderBy(x => x.Ordinal).SelectMany(x => x.Required)
				.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
			List<string> listPictureKinds=listTypes.Where(x => !string.Equals(x,ProcedureAttachmentsClient.ReportTypeNarrative,StringComparison.OrdinalIgnoreCase))
				.Select(x => GetKindHeading(OpenPmsApiAttachmentRequirements.GetTypeName(x))).Distinct().ToList();
			List<string> listParts=new List<string>();
			if(listPictureKinds.Count>0) {
				string ticked=countTicked==0 ? "no picture ticked yet" : countTicked==1 ? "1 picture ticked"
					: countTicked.ToString(CultureInfo.CurrentCulture)+" pictures ticked";
				listParts.Add(string.Join(", ",listPictureKinds.Select((x,i) => i==0 ? x : x.ToLowerInvariant()))+": "+ticked);
			}
			if(listTypes.Contains(ProcedureAttachmentsClient.ReportTypeNarrative,StringComparer.OrdinalIgnoreCase)) {
				listParts.Add("Narrative: "+(ProcedureAttachmentsLogic.NormalizeNarrative(narrative)=="" ? "not written yet" : "written"));
			}
			return string.Join("; ",listParts);
		}

		///<summary>"radiographs" as "Radiographs", "a narrative" as "Narrative", "an explanation of benefits" as "Explanation of benefits".</summary>
		public static string GetKindHeading(string typeName) {
			string text=typeName;
			if(text.StartsWith("a ",StringComparison.Ordinal)) {
				text=text.Substring(2);
			}
			else if(text.StartsWith("an ",StringComparison.Ordinal)) {
				text=text.Substring(3);
			}
			return text.Length==0 ? text : char.ToUpperInvariant(text[0])+text.Substring(1);
		}

		///<summary>The line under what is needed: while the choice on screen is not saved, that the payers' check runs at Save Draft or Complete (the
		///API's "Still missing" is of what it keeps, not of the screen); else what the API says is still missing; "" when nothing is.</summary>
		public static string GetCheckText(ProcedureAttachmentsRow row) {
			if(row.ListEntries.Any(x => x.Attachments!=null && x.IsChanged)) {
				return "The payers' check runs when you save the draft or complete";
			}
			if(row.ListEntries.All(x => x.State==ProcedureAttachmentsClient.StateCompleted)) {
				return "";
			}
			string missing=ProcedureAttachmentsLogic.GetMissingText(row.ListAttachments.Where(x => x.State!=ProcedureAttachmentsClient.StateCompleted)
				.SelectMany(x => x.Missing));
			return missing=="" ? "" : "Still missing: "+missing;
		}

		///<summary>When a payer requires radiographs, the API suggests none for any of the row's procedures and they still wait: "No X-ray of tooth 3
		///from the last 12 months. Take one in Imaging, then click Refresh." Else "".</summary>
		public static string GetNoXrayText(ProcedureAttachmentsRow row) {
			List<ProcedureAttachments> listAttachments=row.ListAttachments.ToList();
			if(listAttachments.Count==0 || !listAttachments.Any(x => ProcedureAttachmentsClient.IsWaitingForProvider(x.State))
				|| !listAttachments.SelectMany(x => x.Requirements).Any(x => x.Required.Contains(ReportTypeRadiographs,StringComparer.OrdinalIgnoreCase))
				|| listAttachments.Any(x => x.SuggestedDocNums.Count>0))
			{
				return "";
			}
			string place=GetPlaceText(row.First);
			return "No X-ray "+(place=="" ? "for "+row.Codes : "of "+place)+" from the last 12 months. Take one in Imaging, then click Refresh.";
		}

		///<summary>The row's state as the grid shows it: each procedure's, once each ("Needed (not saved)", "Completed, Draft").</summary>
		public static string GetStateText(ProcedureAttachmentsRow row) {
			return string.Join(", ",row.ListEntries.Select(ProcedureAttachmentsLogic.GetStateText).Distinct());
		}
		#endregion Words

		#region Complete and Refresh
		///<summary>Complete for the row (off the UI thread): each procedure the user may complete (ProcedureAttachmentsLogic.CanComplete), in the
		///row's order, each saved first when changed (ProcedureAttachmentsLogic.Complete). A refusal does not stop the others: those that succeeded stay
		///completed. Returns one line per refusal, naming the procedure, in the API's words ("" when all were completed).</summary>
		public static string Complete(ProcedureAttachmentsClient procedureAttachmentsClient,ProcedureAttachmentsRow row,long userProvNum) {
			List<string> listRefusals=new List<string>();
			foreach(ProcedureAttachmentsEntry entry in row.ListEntries.Where(x => ProcedureAttachmentsLogic.CanComplete(x,userProvNum)).ToList()) {
				string error=ProcedureAttachmentsLogic.Complete(procedureAttachmentsClient,entry);
				if(error!="") {
					string place=GetPlaceText(entry);
					listRefusals.Add(entry.ProcCode+(place=="" ? "" : " ("+place+")")+" was not completed: "+error);
				}
			}
			return string.Join("\r\n",listRefusals);
		}

		///<summary>Refresh (off the UI thread): each procedure's attachments read again (a new X-ray is suggested by the API once taken). Where no
		///picture was chosen for the row, the API's new suggestions are ticked (those of the row's procedures, once each); a choice made is kept, and
		///the narrative on screen is kept. Returns the reads that failed, one line each ("" when none).</summary>
		public static string Refresh(ProcedureAttachmentsClient procedureAttachmentsClient,List<ProcedureAttachmentsRow> listRows) {
			List<string> listErrors=new List<string>();
			foreach(ProcedureAttachmentsRow row in listRows) {
				bool isNoneChosen=row.ListEntries.All(x => x.ListDocNumsChosen.Count==0);
				foreach(ProcedureAttachmentsEntry entry in row.ListEntries) {
					try {
						ProcedureAttachmentsRead procedureAttachmentsRead=procedureAttachmentsClient.Get(entry.ProcNum);
						bool wasRead=entry.Attachments!=null;
						entry.Attachments=procedureAttachmentsRead.Value;
						entry.ETag=procedureAttachmentsRead.ETag;
						entry.ReadError="";
						if(!wasRead) {
							entry.Narrative=entry.Attachments.Narrative??"";
						}
					}
					catch(ApiException ex) {
						ApiLog.Write("PROC-ATTACH-UX: the attachments of procedure "+entry.ProcNum+" could not be read again: "+ex.ToLogLine());
						listErrors.Add(entry.ProcCode+": "+OpenPmsApiClearinghouse.GetFailureMessage(ex));
					}
				}
				if(isNoneChosen) {
					List<long> listSuggested=row.ListAttachments.Where(x => ProcedureAttachmentsClient.IsWaitingForProvider(x.State) && x.DocNums.Count==0)
						.SelectMany(x => x.SuggestedDocNums).Distinct().ToList();
					foreach(ProcedureAttachmentsEntry entry in row.ListEntries.Where(x => x.Attachments!=null)) {
						entry.ListDocNumsChosen=entry.Attachments!.DocNums.Count>0 ? entry.Attachments.DocNums.Distinct().ToList() : listSuggested.ToList();
						entry.ListDocNumsStart=entry.ListDocNumsChosen.ToList();
					}
				}
				foreach(ProcedureAttachmentsEntry entry in row.ListEntries.Where(x => x.Attachments!=null)) {
					entry.IsChanged=ProcedureAttachmentsLogic.IsChanged(entry.Attachments!,entry.ListDocNumsChosen,entry.Narrative);
				}
			}
			return string.Join("\r\n",listErrors.Distinct());
		}
		#endregion Complete and Refresh
	}
}
