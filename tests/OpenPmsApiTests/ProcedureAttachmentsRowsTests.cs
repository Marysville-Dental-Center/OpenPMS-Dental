// PROC-ATTACH-UX (docs/specs/procedure-attachments-flow.md): the rows of Attachments for the Claim (ProcedureAttachmentsRows). Procedures on the
// same tooth or area with the same date and provider that wait for the provider share a row; other teeth, dates, providers or states, and a
// draft that differs, start apart; split and join; a shared choice written to each procedure through the fake API, Complete one after another
// with a refusal half-way; what the payers need with the choice on screen; the no-X-ray line; Refresh ticking the API's new suggestions only
// where no picture was chosen; the claim's narrative once for a shared narrative. Fictional numbers and words only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Clearinghouse;
using OpenPmsDentalBusiness.Eclaims;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class ProcedureAttachmentsRowsTests {
		private const long UserNumProvider=7;
		private const long ProvNum=3;
		private static readonly DateTime DateProc=new DateTime(2026,12,14);

		///<summary>A procedure as the window reads it: on tooth (or area) place, with its state and what the primary payer requires.</summary>
		private static ProcedureAttachmentsEntry MakeEntry(long procNum,string code,string toothNum,string state,string[] arrayRequired,
			long[]? arraySuggested=null,long provNum=ProvNum,DateTime? dateProc=null,string surf="",long[]? arrayDocNums=null,string? narrative=null)
		{
			ProcedureAttachments procedureAttachments=new ProcedureAttachments { ProcNum=procNum,ProvNum=provNum,ProcCode=code,State=state,
				SuggestedDocNums=(arraySuggested??Array.Empty<long>()).ToList(),DocNums=(arrayDocNums??Array.Empty<long>()).ToList(),Narrative=narrative,
				Missing=arrayRequired.ToList() };
			if(arrayRequired.Length>0) {
				procedureAttachments.Requirements.Add(new ProcedureAttachmentsRequirementsItem { Ordinal=1,Required=arrayRequired.ToList() });
			}
			ProcedureAttachmentsEntry entry=new ProcedureAttachmentsEntry { ProcNum=procNum,ProvNum=provNum,ProcDate=dateProc??DateProc,ProcCode=code,
				ToothText=toothNum=="" ? surf : toothNum,Attachments=procedureAttachments,ETag="\"pa1\"" };
			entry.PlaceKind=ProcedureAttachmentsRows.GetPlace(toothNum,"",surf,out entry.PlaceKey);
			return entry;
		}

		private static List<ProcedureAttachmentsRow> Build(params ProcedureAttachmentsEntry[] arrayEntries) {
			ProcedureAttachmentsWindowData data=new ProcedureAttachmentsWindowData();
			data.ListEntries.AddRange(arrayEntries);
			data.SetInitialChoices();
			return ProcedureAttachmentsRows.Build(data.ListEntries);
		}

		private static readonly string[] _arrayRbNarrative=new[] { "RB","03" };
		private const string Needed=ProcedureAttachmentsClient.StateNeeded;
		private const string Draft=ProcedureAttachmentsClient.StateDraft;

		#region Grouping
		[TestMethod]
		public void Build_SameToothDateAndProvider_ShareOneRow_WithTheSuggestionsOfBoth() {
			List<ProcedureAttachmentsRow> listRows=Build(MakeEntry(1,"D2740","3",Needed,_arrayRbNarrative,new long[] { 101,103 }),
				MakeEntry(2,"D2950","3",Needed,_arrayRbNarrative,new long[] { 103,106 }),
				MakeEntry(3,"D1110","",ProcedureAttachmentsClient.StateNotNeeded,Array.Empty<string>()));
			Assert.AreEqual(1,listRows.Count,"The crown and its build-up share a row; the prophylaxis needs nothing and is not listed.");
			Assert.AreEqual("D2740, D2950",listRows[0].Codes);
			CollectionAssert.AreEqual(new long[] { 101,103,106 },listRows[0].ListEntries[0].ListDocNumsChosen);
			CollectionAssert.AreEqual(new long[] { 101,103,106 },listRows[0].ListEntries[1].ListDocNumsChosen);
			Assert.IsFalse(listRows[0].ListEntries.Any(x => x.IsEdited),"The suggestions are not the user's change: closing does not ask.");
			Assert.AreEqual("2 procedures on tooth 3 need pictures or a narrative for the claim",ProcedureAttachmentsRows.GetTitleLine(listRows));
		}

		[TestMethod]
		public void Build_OtherTeethDatesProvidersOrStates_Apart() {
			List<ProcedureAttachmentsRow> listRows=Build(MakeEntry(1,"D2740","3",Needed,_arrayRbNarrative),
				MakeEntry(2,"D2740","14",Needed,_arrayRbNarrative),
				MakeEntry(3,"D2950","3",Needed,_arrayRbNarrative,dateProc:DateProc.AddDays(-7)),
				MakeEntry(4,"D2950","3",Needed,_arrayRbNarrative,provNum:4),
				MakeEntry(5,"D2950","3",ProcedureAttachmentsClient.StateCompleted,_arrayRbNarrative),
				MakeEntry(6,"D0150","",Needed,new[] { "03" }),
				MakeEntry(7,"D0140","",Needed,new[] { "03" }));
			Assert.AreEqual(7,listRows.Count,"Every one on its own row.");
			Assert.IsTrue(listRows.All(x => !x.IsShared));
			StringAssert.StartsWith(ProcedureAttachmentsRows.GetTitleLine(listRows),"6 procedures need pictures or a narrative for the claim: tooth 3, tooth 14");
		}

		[TestMethod]
		public void Build_QuadrantsAndArches_ShareByTheirArea() {
			List<ProcedureAttachmentsRow> listRows=Build(MakeEntry(1,"D4341","",Needed,_arrayRbNarrative,surf:"UR"),
				MakeEntry(2,"D4910","",Needed,_arrayRbNarrative,surf:"UR"),
				MakeEntry(3,"D4341","",Needed,_arrayRbNarrative,surf:"UL"),
				MakeEntry(4,"D5211","",Needed,_arrayRbNarrative,surf:"U"),
				MakeEntry(5,"D5212","",Needed,_arrayRbNarrative,surf:"L"));
			Assert.AreEqual(4,listRows.Count);
			Assert.AreEqual("D4341, D4910",listRows[0].Codes);
			Assert.AreEqual("D4341, D4910 (the upper right quadrant)",ProcedureAttachmentsRows.GetRowName(listRows[0]));
			Assert.AreEqual("the upper arch",ProcedureAttachmentsRows.GetPlaceText(listRows[2].First));
			Assert.AreEqual(ProcedurePlaceKind.Teeth,ProcedureAttachmentsRows.GetPlace("","2, 3,4","",out string placeKey));
			Assert.AreEqual("teeth:2,3,4",placeKey);
			Assert.AreEqual(ProcedurePlaceKind.Tooth,ProcedureAttachmentsRows.GetPlace("3","","MOD",out placeKey),"A tooth's surfaces are not an area.");
			Assert.AreEqual("tooth:3",placeKey);
			Assert.AreEqual(ProcedurePlaceKind.None,ProcedureAttachmentsRows.GetPlace("","","",out placeKey));
		}

		[TestMethod]
		public void Build_ADraftThatDiffers_StartsApart_TheSameDraftsShare() {
			List<ProcedureAttachmentsRow> listRows=Build(MakeEntry(1,"D2740","3",Needed,_arrayRbNarrative,new long[] { 101 }),
				MakeEntry(2,"D2950","3",Draft,_arrayRbNarrative,arrayDocNums:new long[] { 103 }));
			Assert.AreEqual(2,listRows.Count);
			Assert.AreEqual(listRows[0].Family,listRows[1].Family,"One family: the Separately box can join them once alike.");
			Assert.IsTrue(ProcedureAttachmentsRows.IsSeparated(listRows,listRows[0]));
			listRows=Build(MakeEntry(1,"D2740","3",Draft,_arrayRbNarrative,arrayDocNums:new long[] { 103 },narrative:"Same words."),
				MakeEntry(2,"D2950","3",Draft,_arrayRbNarrative,arrayDocNums:new long[] { 103 },narrative:" Same words. "));
			Assert.AreEqual(1,listRows.Count,"Drafts saved alike share.");
		}
		#endregion Grouping

		#region Split and join
		[TestMethod]
		public void SplitAndJoin_WithinTheFamily_JoinOnlyWhenAlike() {
			List<ProcedureAttachmentsRow> listRows=Build(MakeEntry(1,"D2740","3",Needed,_arrayRbNarrative,new long[] { 101,103 }),
				MakeEntry(2,"D2950","3",Needed,_arrayRbNarrative,new long[] { 101,103 }),
				MakeEntry(3,"D2740","14",Needed,_arrayRbNarrative));
			Assert.AreEqual(2,listRows.Count);
			Assert.IsTrue(ProcedureAttachmentsRows.CanSeparate(listRows,listRows[0]));
			Assert.IsFalse(ProcedureAttachmentsRows.CanSeparate(listRows,listRows[1]),"Tooth 14 has no other procedure.");
			ProcedureAttachmentsRows.Split(listRows,0);
			Assert.AreEqual(3,listRows.Count);
			CollectionAssert.AreEqual(new long[] { 101,103 },listRows[1].First.ListDocNumsChosen,"Each keeps the shared choice.");
			ProcedureAttachmentsRows.SetPictures(listRows[1],new long[] { 101 },x => true);
			Assert.IsFalse(ProcedureAttachmentsRows.Join(listRows,1,out _),"Their choices differ.");
			Assert.AreEqual(3,listRows.Count);
			ProcedureAttachmentsRows.SetPictures(listRows[1],new long[] { 101,103 },x => true);
			ProcedureAttachmentsRows.SetNarrative(listRows[1],"Words.");
			Assert.IsFalse(ProcedureAttachmentsRows.Join(listRows,1,out _),"The narrative differs.");
			ProcedureAttachmentsRows.SetNarrative(listRows[0],"Words.");
			Assert.IsTrue(ProcedureAttachmentsRows.Join(listRows,1,out int indexJoined));
			Assert.AreEqual(0,indexJoined);
			Assert.AreEqual(2,listRows.Count);
			Assert.AreEqual("D2740, D2950",listRows[0].Codes);
		}

		[TestMethod]
		public void SetPictures_KeepsAChosenPictureTheWindowDoesNotShow() {
			List<ProcedureAttachmentsRow> listRows=Build(MakeEntry(1,"D2740","3",Draft,_arrayRbNarrative,arrayDocNums:new long[] { 101,999 }),
				MakeEntry(2,"D2950","3",Draft,_arrayRbNarrative,arrayDocNums:new long[] { 101,999 }));
			ProcedureAttachmentsRows.SetPictures(listRows[0],new long[] { 103 },x => x!=999);
			CollectionAssert.AreEquivalent(new long[] { 999,103 },listRows[0].ListEntries[1].ListDocNumsChosen);
			Assert.IsTrue(listRows[0].ListEntries.All(x => x.IsChanged));
		}
		#endregion Split and join

		#region Words
		[TestMethod]
		public void NeedsNow_FromTheChoiceOnScreen_NotTheLastSave() {
			List<ProcedureAttachmentsRow> listRows=Build(MakeEntry(1,"D2740","3",Needed,_arrayRbNarrative,new long[] { 101,103,106 }));
			ProcedureAttachmentsRow row=listRows[0];
			Assert.AreEqual("Radiographs: 3 pictures ticked; Narrative: not written yet",ProcedureAttachmentsRows.GetNeedsNowText(row,3,""));
			Assert.AreEqual("Radiographs: 1 picture ticked; Narrative: written",ProcedureAttachmentsRows.GetNeedsNowText(row,1,"Words."));
			Assert.AreEqual("Radiographs: no picture ticked yet; Narrative: not written yet",ProcedureAttachmentsRows.GetNeedsNowText(row,0,"  "));
			Assert.AreEqual("The payers' check runs when you save the draft or complete",ProcedureAttachmentsRows.GetCheckText(row),
				"The suggestions are not saved: the API's Still missing is not of the screen.");
			row.First.Attachments!.DocNums=new List<long> { 101,103,106 };
			row.First.Attachments.Missing=new List<string> { "03" };
			row.First.IsChanged=false;
			Assert.AreEqual("Still missing: a narrative",ProcedureAttachmentsRows.GetCheckText(row),"Saved: the API's check again.");
			row.First.Attachments.State=ProcedureAttachmentsClient.StateCompleted;
			Assert.AreEqual("",ProcedureAttachmentsRows.GetCheckText(row));
			List<ProcedureAttachmentsRow> listRowsPhotos=Build(MakeEntry(2,"D4910","3",Needed,new[] { "XP","P6" }));
			Assert.AreEqual("Photographs, periodontal charts: 2 pictures ticked",ProcedureAttachmentsRows.GetNeedsNowText(listRowsPhotos[0],2,""),
				"The program decides no picture's kind: every picture kind is the pictures ticked.");
		}

		[TestMethod]
		public void Headers_NameTheRow_AndThePayersThatNeedTheNarrative() {
			ProcedureAttachmentsEntry entryCrown=MakeEntry(1,"D2740","3",Needed,_arrayRbNarrative);
			entryCrown.Attachments!.Requirements.Add(new ProcedureAttachmentsRequirementsItem { Ordinal=2,Required=new List<string> { "03" } });
			List<ProcedureAttachmentsRow> listRows=Build(entryCrown,MakeEntry(2,"D2950","3",Needed,_arrayRbNarrative));
			Assert.AreEqual("Pictures for D2740, D2950 (tooth 3): 3 ticked",ProcedureAttachmentsRows.GetPicturesHeader(listRows[0],3));
			Assert.AreEqual("Pictures for D2740, D2950 (tooth 3): none ticked",ProcedureAttachmentsRows.GetPicturesHeader(listRows[0],0));
			Assert.AreEqual("Narrative for D2740, D2950 (tooth 3), needed by the primary and secondary payers",
				ProcedureAttachmentsRows.GetNarrativeHeader(listRows[0]));
			ProcedureAttachmentsEntry entryRecommended=MakeEntry(3,"D2391","14",Needed,new[] { "RB" });
			entryRecommended.Attachments!.Requirements[0].Recommended=new List<string> { "03" };
			Assert.AreEqual("Narrative for D2391 (tooth 14), recommended by the primary payer",ProcedureAttachmentsRows.GetNarrativeHeader(Build(entryRecommended)[0]));
			Assert.AreEqual("Narrative for D2391 (tooth 14), not needed by the payers",
				ProcedureAttachmentsRows.GetNarrativeHeader(Build(MakeEntry(4,"D2391","14",Needed,new[] { "RB" }))[0]));
			Assert.AreEqual("1 procedure on tooth 14 needs pictures or a narrative for the claim",
				ProcedureAttachmentsRows.GetTitleLine(Build(MakeEntry(4,"D2391","14",Needed,new[] { "RB" }))));
		}

		[TestMethod]
		public void NoXray_WhenRadiographsAreRequiredAndNoneIsSuggested() {
			Assert.AreEqual("No X-ray of tooth 3 from the last 12 months. Take one in Imaging, then click Refresh.",
				ProcedureAttachmentsRows.GetNoXrayText(Build(MakeEntry(1,"D2740","3",Needed,_arrayRbNarrative))[0]));
			Assert.AreEqual("",ProcedureAttachmentsRows.GetNoXrayText(Build(MakeEntry(1,"D2740","3",Needed,_arrayRbNarrative,new long[] { 101 }))[0]),
				"An X-ray is suggested.");
			Assert.AreEqual("",ProcedureAttachmentsRows.GetNoXrayText(Build(MakeEntry(1,"D2740","3",Needed,new[] { "03" }))[0]),"No radiographs required.");
			Assert.AreEqual("",ProcedureAttachmentsRows.GetNoXrayText(Build(MakeEntry(1,"D2740","3",ProcedureAttachmentsClient.StateCompleted,
				_arrayRbNarrative))[0]),"Completed: nothing to take.");
		}

		[TestMethod]
		public void NormalizeNarrative_TheTextBoxsLineBreaksAreNoChange() {
			ProcedureAttachments procedureAttachments=new ProcedureAttachments { Narrative="First line.\r\nSecond line." };
			Assert.IsFalse(ProcedureAttachmentsLogic.IsChanged(procedureAttachments,new long[0],"First line.\nSecond line. "));
			Assert.AreEqual("a\r\nb\r\nc",ProcedureAttachmentsLogic.NormalizeLineBreaks("a\nb\rc"));
		}

		[TestMethod]
		public void GetCarried_ASharedNarrative_IsOnTheClaimOnce() {
			ProcedureAttachmentsCarried carried=ProcedureAttachmentsClaim.GetCarried(new List<ProcedureAttachments?> {
				new ProcedureAttachments { State=ProcedureAttachmentsClient.StateCompleted,DocNums=new List<long> { 101,103 },Narrative="Shared narrative.\r\n" },
				new ProcedureAttachments { State=ProcedureAttachmentsClient.StateCompleted,DocNums=new List<long> { 101,103 },Narrative=" Shared narrative." },
				new ProcedureAttachments { State=ProcedureAttachmentsClient.StateCompleted,DocNums=new List<long> { 105 },Narrative="Another narrative." },
			});
			Assert.AreEqual("Shared narrative.\r\nAnother narrative.",carried.Narrative,"Trimmed, an exact duplicate dropped, in the claim's order.");
			CollectionAssert.AreEqual(new long[] { 101,103,105 },carried.ListDocNums);
		}
		#endregion Words

		#region Through the API
		private sealed class Rig:IDisposable {
			public FakeApiServer FakeApiServer { get; }
			public FakeProcedureAttachmentsApi Fake { get; }=new FakeProcedureAttachmentsApi();
			public ApiTransport ApiTransport { get; }
			public ApiSession ApiSession { get; }
			public ProcedureAttachmentsClient Client { get; }

			public Rig() {
				FakeApiServer=ApiTestKit.StartServer();
				Fake.DictUserProvNums[UserNumProvider]=ProvNum;
				Fake.DictDocTypes[101]="RB";
				Fake.DictDocTypes[103]="RB";
				Fake.DictDocTypes[105]="RB";
				FakeApiServer.ProcedureAttachments=Fake;
				ApiTransport=ApiTestKit.CreateTransport(FakeApiServer.Address,new List<string>());
				ApiSession=ApiSession.Open(ApiTransport,TimeProvider.System,UserNumProvider,ApiAuthMethod.Password,"WS-EXAMPLE");
				Client=new ProcedureAttachmentsClient(() => ApiSession);
			}

			///<summary>The procedures as the window reads them (on tooth 3 unless toothNum says otherwise), in their rows.</summary>
			public List<ProcedureAttachmentsRow> ReadRows(params (long procNum,string code,string toothNum)[] arrayProcedures) {
				ProcedureAttachmentsWindowData data=new ProcedureAttachmentsWindowData();
				foreach((long procNum,string code,string toothNum) in arrayProcedures) {
					ProcedureAttachmentsRead procedureAttachmentsRead=Client.Get(procNum);
					ProcedureAttachmentsEntry entry=new ProcedureAttachmentsEntry { ProcNum=procNum,ProvNum=ProvNum,ProcDate=DateProc,ProcCode=code,
						ToothText=toothNum,Attachments=procedureAttachmentsRead.Value,ETag=procedureAttachmentsRead.ETag };
					entry.PlaceKind=ProcedureAttachmentsRows.GetPlace(toothNum,"","",out entry.PlaceKey);
					data.ListEntries.Add(entry);
				}
				data.SetInitialChoices();
				return ProcedureAttachmentsRows.Build(data.ListEntries);
			}

			public void Dispose() {
				ApiTransport.Dispose();
				FakeApiServer.Dispose();
			}
		}

		[TestMethod]
		public void ASharedChoice_IsWrittenToEachProcedure() {
			using Rig rig=new Rig();
			rig.Fake.Add(601,ProvNum,_arrayRbNarrative,new long[] { 101 });
			rig.Fake.Add(602,ProvNum,_arrayRbNarrative,new long[] { 101 });
			List<ProcedureAttachmentsRow> listRows=rig.ReadRows((601,"D2740","3"),(602,"D2950","3"));
			Assert.AreEqual(1,listRows.Count);
			ProcedureAttachmentsRows.SetPictures(listRows[0],new long[] { 101,103 },x => true);
			ProcedureAttachmentsRows.SetNarrative(listRows[0],"Fictional shared narrative.");
			foreach(ProcedureAttachmentsEntry entry in listRows[0].ListEntries) {
				Assert.AreEqual("",ProcedureAttachmentsLogic.SaveDraft(rig.Client,entry));
			}
			List<string> listPuts=rig.Fake.ListCalls.Where(x => x.StartsWith("PUT ",StringComparison.Ordinal)).ToList();
			Assert.AreEqual(2,listPuts.Count);
			StringAssert.StartsWith(listPuts[0],"PUT /procedurelogs/601/Attachments");
			StringAssert.StartsWith(listPuts[1],"PUT /procedurelogs/602/Attachments");
			Assert.AreEqual(rig.Fake.DictItems[601].Narrative,rig.Fake.DictItems[602].Narrative);
			CollectionAssert.AreEqual(rig.Fake.DictItems[601].DocNums,rig.Fake.DictItems[602].DocNums);
			Assert.IsFalse(ProcedureAttachmentsRows.SplitWhereTheyDiffer(listRows),"Both saved alike: still one row.");
		}

		[TestMethod]
		public void Complete_OneAfterAnother_ARefusalHalfway_SplitsTheRow() {
			using Rig rig=new Rig();
			rig.Fake.Add(611,ProvNum,new[] { "RB" },new long[] { 101 });
			rig.Fake.Add(612,ProvNum,_arrayRbNarrative,new long[] { 101 });
			List<ProcedureAttachmentsRow> listRows=rig.ReadRows((611,"D2740","3"),(612,"D2950","3"));
			Assert.AreEqual(1,listRows.Count);
			string message=ProcedureAttachmentsRows.Complete(rig.Client,listRows[0],ProvNum);
			StringAssert.StartsWith(message,"D2950 (tooth 3) was not completed: Something the payers require is missing.");
			StringAssert.Contains(message,"Still missing: a narrative.");
			Assert.IsFalse(message.Contains("D2740"),"The crown was completed.");
			List<string> listCalls=rig.Fake.ListCalls.Skip(2).Select(x => x.Split(' ')[0]+" "+x.Split(' ')[1]).ToList();
			CollectionAssert.AreEqual(new[] { "PUT /procedurelogs/611/Attachments","POST /procedurelogs/611/Attachments/Complete",
				"PUT /procedurelogs/612/Attachments","POST /procedurelogs/612/Attachments/Complete","GET /procedurelogs/612/Attachments" },listCalls,
				"In the row's order; the refused one read again for what is missing.");
			Assert.AreEqual(ProcedureAttachmentsClient.StateCompleted,rig.Fake.DictItems[611].State,"The one that succeeded stays completed.");
			Assert.IsTrue(ProcedureAttachmentsRows.SplitWhereTheyDiffer(listRows));
			Assert.AreEqual(2,listRows.Count,"Split to show each one's state.");
			Assert.AreEqual("Completed",ProcedureAttachmentsRows.GetStateText(listRows[0]));
			Assert.AreEqual("Draft",ProcedureAttachmentsRows.GetStateText(listRows[1]));
		}

		[TestMethod]
		public void Refresh_TicksTheNewSuggestions_OnlyWhereNoPictureWasChosen() {
			using Rig rig=new Rig();
			rig.Fake.Add(621,ProvNum,_arrayRbNarrative);
			rig.Fake.Add(622,ProvNum,_arrayRbNarrative);
			List<ProcedureAttachmentsRow> listRows=rig.ReadRows((621,"D2740","3"),(622,"D2740","19"));
			Assert.AreEqual(2,listRows.Count);
			Assert.AreNotEqual("",ProcedureAttachmentsRows.GetNoXrayText(listRows[0]));
			ProcedureAttachmentsRows.SetPictures(listRows[1],new long[] { 103 },x => true);//chosen by hand for tooth 19
			ProcedureAttachmentsRows.SetNarrative(listRows[0],"Typed before the X-ray was taken.");
			rig.Fake.DictItems[621].SuggestedDocNums=new List<long> { 105 };//an X-ray taken in Imaging since
			rig.Fake.DictItems[622].SuggestedDocNums=new List<long> { 105 };
			Assert.AreEqual("",ProcedureAttachmentsRows.Refresh(rig.Client,listRows));
			CollectionAssert.AreEqual(new long[] { 105 },listRows[0].First.ListDocNumsChosen,"Nothing was chosen: the new suggestion is ticked.");
			Assert.AreEqual("Typed before the X-ray was taken.",listRows[0].First.Narrative,"The narrative on screen is kept.");
			Assert.AreEqual("",ProcedureAttachmentsRows.GetNoXrayText(listRows[0]));
			CollectionAssert.AreEqual(new long[] { 103 },listRows[1].First.ListDocNumsChosen,"A choice made is kept.");
			Assert.IsTrue(listRows.All(x => x.First.IsChanged));
		}
		#endregion Through the API
	}
}
