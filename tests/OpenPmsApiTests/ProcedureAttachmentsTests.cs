// CH-AUTO-3 (docs/specs/clearinghouse-automation-program.md, part D): a procedure's attachments through the OpenPMS API (get, Save Draft,
// Complete) against the fake API, and the prompt's rules without it: who is asked (the procedure's own provider, billed to insurance), the choice
// the window starts with (the API's suggestions while nothing is chosen), what the payers need in the specification's words, and what a refusal
// says (the API's own words). Fictional numbers only; the narrative is never logged.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Clearinghouse;
using OpenPmsDentalBusiness.Eclaims;
using ClaimProc=OpenPmsDentalBusiness.ClaimProc;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class ProcedureAttachmentsTests {
		private const long UserNumProvider=7;
		private const long UserNumAssistant=8;
		private const long ProvNum=3;

		private sealed class Rig:IDisposable {
			public FakeApiServer FakeApiServer { get; }
			public FakeProcedureAttachmentsApi Fake { get; }=new FakeProcedureAttachmentsApi();
			public ApiTransport ApiTransport { get; }
			public ApiSession ApiSession { get; }
			public ProcedureAttachmentsClient Client { get; }

			public Rig(long userNum,bool isServed=true) {
				FakeApiServer=ApiTestKit.StartServer();
				Fake.IsServed=isServed;
				Fake.DictUserProvNums[UserNumProvider]=ProvNum;
				Fake.DictDocTypes[101]="RB";
				Fake.DictDocTypes[102]="RB";
				FakeApiServer.ProcedureAttachments=Fake;
				ApiTransport=ApiTestKit.CreateTransport(FakeApiServer.Address,new List<string>());
				ApiSession=ApiSession.Open(ApiTransport,TimeProvider.System,userNum,ApiAuthMethod.Password,"WS-EXAMPLE");
				Client=new ProcedureAttachmentsClient(() => ApiSession);
			}

			public ProcedureAttachmentsEntry Read(long procNum) {
				ProcedureAttachmentsRead procedureAttachmentsRead=Client.Get(procNum);
				ProcedureAttachmentsEntry entry=new ProcedureAttachmentsEntry { ProcNum=procNum,ProvNum=ProvNum,ProcCode="D2740",
					Attachments=procedureAttachmentsRead.Value,ETag=procedureAttachmentsRead.ETag };
				entry.ListDocNumsChosen=ProcedureAttachmentsLogic.GetInitialChoice(entry.Attachments);
				entry.ListDocNumsStart=entry.ListDocNumsChosen.ToList();
				entry.Narrative=entry.Attachments.Narrative??"";
				entry.IsChanged=ProcedureAttachmentsLogic.IsChanged(entry.Attachments,entry.ListDocNumsChosen,entry.Narrative);
				return entry;
			}

			public void Dispose() {
				ApiTransport.Dispose();
				FakeApiServer.Dispose();
			}
		}

		#region Through the API
		[TestMethod]
		public void IsServed_NeedsTheFeatureAndTheOperations() {
			using(Rig rig=new Rig(UserNumProvider)) {
				Assert.IsTrue(ProcedureAttachmentsClient.IsServed(rig.ApiSession.Send<SystemCapabilities>(new ApiCall(ApiOperations.GetCapabilities)).Value));
			}
			using(Rig rig=new Rig(UserNumProvider,isServed:false)) {
				Assert.IsFalse(ProcedureAttachmentsClient.IsServed(rig.ApiSession.Send<SystemCapabilities>(new ApiCall(ApiOperations.GetCapabilities)).Value));
			}
			Assert.IsFalse(ProcedureAttachmentsClient.IsServed(null),"Capabilities that could not be read serve nothing.");
		}

		[TestMethod]
		public void Read_StartsWithTheApisSuggestions_AndCountsThemAsUnsaved() {
			using Rig rig=new Rig(UserNumProvider);
			rig.Fake.Add(501,ProvNum,new[] { "RB" },new long[] { 102,101 });
			ProcedureAttachmentsEntry entry=rig.Read(501);
			Assert.AreEqual(ProcedureAttachmentsClient.StateNeeded,entry.State);
			CollectionAssert.AreEqual(new long[] { 102,101 },entry.ListDocNumsChosen,"The API's suggestions are ticked as it gives them.");
			Assert.IsTrue(entry.IsChanged,"The suggestions are not saved until Save Draft or Complete.");
			Assert.IsFalse(entry.IsEdited,"Nothing the user changed: closing does not ask.");
		}

		[TestMethod]
		public void SaveDraft_SendsTheChoiceWithIfMatch_AndABlankNarrativeAsNull() {
			using Rig rig=new Rig(UserNumAssistant);
			rig.Fake.Add(502,ProvNum,new[] { "RB","03" },new long[] { 101 });
			ProcedureAttachmentsEntry entry=rig.Read(502);
			entry.Narrative="   ";
			Assert.AreEqual("",ProcedureAttachmentsLogic.SaveDraft(rig.Client,entry));
			Assert.AreEqual(ProcedureAttachmentsClient.StateDraft,entry.State);
			Assert.IsFalse(entry.IsChanged);
			string call=rig.Fake.ListCalls.Last();
			StringAssert.StartsWith(call,"PUT /procedurelogs/502/Attachments \"pa1\"");
			StringAssert.Contains(rig.Fake.ListBodies.Last(),"\"Narrative\":null");
			StringAssert.Contains(rig.Fake.ListBodies.Last(),"\"DocNums\":[101]");
			CollectionAssert.AreEqual(new[] { "03" },entry.Attachments!.Missing);
			Assert.AreEqual("",ProcedureAttachmentsLogic.SaveDraft(rig.Client,entry),"Nothing unsaved: nothing is sent.");
			Assert.AreEqual(2,rig.Fake.ListCalls.Count);
		}

		[TestMethod]
		public void Complete_ByTheProvider_SavesFirstThenCompletesWithTheNewETag() {
			using Rig rig=new Rig(UserNumProvider);
			rig.Fake.Add(503,ProvNum,new[] { "RB","03" },new long[] { 101 });
			ProcedureAttachmentsEntry entry=rig.Read(503);
			entry.Narrative="Fictional narrative for a test.";
			entry.IsChanged=ProcedureAttachmentsLogic.IsChanged(entry.Attachments!,entry.ListDocNumsChosen,entry.Narrative);
			Assert.IsTrue(ProcedureAttachmentsLogic.CanComplete(entry,ProvNum));
			Assert.AreEqual("",ProcedureAttachmentsLogic.Complete(rig.Client,entry));
			Assert.AreEqual(ProcedureAttachmentsClient.StateCompleted,entry.State);
			Assert.AreEqual(UserNumProvider,entry.Attachments!.CompletedByUserNum);
			List<string> listCalls=rig.Fake.ListCalls.Skip(1).ToList();
			StringAssert.StartsWith(listCalls[0],"PUT /procedurelogs/503/Attachments \"pa1\"");
			StringAssert.StartsWith(listCalls[1],"POST /procedurelogs/503/Attachments/Complete \"pa2\" opms-pa503-");
			Assert.IsFalse(ProcedureAttachmentsLogic.CanComplete(entry,ProvNum),"Completed and unchanged: nothing to complete.");
		}

		[TestMethod]
		public void Complete_BySomeoneElse_ShowsTheApisWords() {
			using Rig rig=new Rig(UserNumAssistant);
			rig.Fake.Add(504,ProvNum,new[] { "RB" },new long[] { 101 });
			ProcedureAttachmentsEntry entry=rig.Read(504);
			string message=ProcedureAttachmentsLogic.Complete(rig.Client,entry);
			StringAssert.StartsWith(message,"Only the procedure's provider can complete its attachments.");//and the detail, for no permission would have changed it
			Assert.AreEqual(ProcedureAttachmentsClient.StateDraft,entry.State,"The choice was saved before the refusal; it stays a draft.");
		}

		[TestMethod]
		public void Complete_WithSomethingMissing_SaysWhatIsMissing() {
			using Rig rig=new Rig(UserNumProvider);
			rig.Fake.Add(505,ProvNum,new[] { "RB","03" });
			ProcedureAttachmentsEntry entry=rig.Read(505);
			entry.ListDocNumsChosen=new List<long> { 101 };
			entry.IsChanged=true;
			string message=ProcedureAttachmentsLogic.Complete(rig.Client,entry);
			StringAssert.StartsWith(message,"Something the payers require is missing.");
			StringAssert.Contains(message,"Still missing: a narrative.");
			Assert.AreEqual(ProcedureAttachmentsClient.StateDraft,entry.State);
		}

		[TestMethod]
		public void Save_ChangedElsewhere_SaysToOpenAgain() {
			using Rig rig=new Rig(UserNumProvider);
			rig.Fake.Add(506,ProvNum,new[] { "RB" },new long[] { 101 });
			ProcedureAttachmentsEntry entry=rig.Read(506);
			entry.ETag="\"pa9\"";//another computer saved since
			StringAssert.Contains(ProcedureAttachmentsLogic.SaveDraft(rig.Client,entry),"changed on another computer");
		}
		#endregion Through the API

		#region The rules
		[TestMethod]
		public void GetProcNumsToAsk_OnlyTheProvidersOwnBilledProcedures() {
			List<ProcedureToAsk> listProcedures=new List<ProcedureToAsk> {
				new ProcedureToAsk { ProcNum=1,ProvNum=3,HasInsurance=true },
				new ProcedureToAsk { ProcNum=2,ProvNum=4,HasInsurance=true },
				new ProcedureToAsk { ProcNum=3,ProvNum=3,HasInsurance=false },
				new ProcedureToAsk { ProcNum=4,ProvNum=3,HasInsurance=true },
			};
			CollectionAssert.AreEqual(new long[] { 1,4 },ProcedureAttachmentsLogic.GetProcNumsToAsk(listProcedures,3));
			Assert.AreEqual(0,ProcedureAttachmentsLogic.GetProcNumsToAsk(listProcedures,0).Count,"A user linked to no provider is never asked.");
			Assert.AreEqual(0,ProcedureAttachmentsLogic.GetProcNumsToAsk(listProcedures,9).Count);
		}

		[TestMethod]
		public void HasInsurance_AnEstimateOrClaimLineThatBills() {
			Assert.IsTrue(ProcedureAttachmentsLogic.HasInsurance(new[] { new ClaimProc { PlanNum=5,Status=ClaimProcStatus.Estimate } }));
			Assert.IsTrue(ProcedureAttachmentsLogic.HasInsurance(new[] { new ClaimProc { PlanNum=5,Status=ClaimProcStatus.CapComplete } }));
			Assert.IsFalse(ProcedureAttachmentsLogic.HasInsurance(new[] { new ClaimProc { PlanNum=5,Status=ClaimProcStatus.Estimate,NoBillIns=true } }));
			Assert.IsFalse(ProcedureAttachmentsLogic.HasInsurance(new[] { new ClaimProc { PlanNum=5,Status=ClaimProcStatus.Preauth } }));
			Assert.IsFalse(ProcedureAttachmentsLogic.HasInsurance(new[] { new ClaimProc { PlanNum=5,Status=ClaimProcStatus.InsHist } }));
			Assert.IsFalse(ProcedureAttachmentsLogic.HasInsurance(new[] { new ClaimProc { PlanNum=0,Status=ClaimProcStatus.Estimate } }));
			Assert.IsFalse(ProcedureAttachmentsLogic.HasInsurance(new ClaimProc[0]));
		}

		[TestMethod]
		public void GetInitialChoice_KeepsADraft_ElseTheSuggestions() {
			ProcedureAttachments procedureAttachments=new ProcedureAttachments { State=ProcedureAttachmentsClient.StateNeeded,SuggestedDocNums=new List<long> { 7,8 } };
			CollectionAssert.AreEqual(new long[] { 7,8 },ProcedureAttachmentsLogic.GetInitialChoice(procedureAttachments));
			procedureAttachments.State=ProcedureAttachmentsClient.StateDraft;
			procedureAttachments.DocNums=new List<long> { 9 };
			CollectionAssert.AreEqual(new long[] { 9 },ProcedureAttachmentsLogic.GetInitialChoice(procedureAttachments));
			procedureAttachments.DocNums=new List<long>();
			Assert.AreEqual(0,ProcedureAttachmentsLogic.GetInitialChoice(procedureAttachments).Count,"A draft of a narrative alone keeps no picture ticked.");
		}

		[TestMethod]
		public void GetNeedsText_BothPayersInTheSpecificationsWords() {
			ProcedureAttachments procedureAttachments=new ProcedureAttachments();
			procedureAttachments.Requirements.Add(new ProcedureAttachmentsRequirementsItem { Ordinal=2,Required=new List<string> { "RB" } });
			procedureAttachments.Requirements.Add(new ProcedureAttachmentsRequirementsItem { Ordinal=1,Required=new List<string> { "RB","03" },
				Recommended=new List<string> { "XP","RB" } });
			Assert.AreEqual("Primary payer: radiographs, a narrative (recommended: photographs)\r\nSecondary payer: radiographs",
				ProcedureAttachmentsLogic.GetNeedsText(procedureAttachments));
			Assert.AreEqual("radiographs, a narrative",ProcedureAttachmentsLogic.GetNeedsShort(procedureAttachments));
			Assert.AreEqual("Nothing",ProcedureAttachmentsLogic.GetNeedsText(new ProcedureAttachments()));
		}

		[TestMethod]
		public void CanComplete_OnlyTheProceduresProvider() {
			ProcedureAttachmentsEntry entry=new ProcedureAttachmentsEntry {
				Attachments=new ProcedureAttachments { ProvNum=3,State=ProcedureAttachmentsClient.StateNeeded } };
			Assert.IsTrue(ProcedureAttachmentsLogic.CanComplete(entry,3));
			Assert.IsFalse(ProcedureAttachmentsLogic.CanComplete(entry,4));
			Assert.IsFalse(ProcedureAttachmentsLogic.CanComplete(entry,0));
			StringAssert.StartsWith(ProcedureAttachmentsLogic.GetCompleteNotOfferedText(entry,4,"DOC1"),"Only DOC1, the procedure's provider, can complete");
			Assert.AreEqual("",ProcedureAttachmentsLogic.GetCompleteNotOfferedText(entry,3,"DOC1"));
			entry.Attachments.State=ProcedureAttachmentsClient.StateNotNeeded;
			Assert.IsFalse(ProcedureAttachmentsLogic.CanComplete(entry,3));
			entry.Attachments.State=ProcedureAttachmentsClient.StateCompleted;
			Assert.IsFalse(ProcedureAttachmentsLogic.CanComplete(entry,3));
			entry.IsChanged=true;
			Assert.IsTrue(ProcedureAttachmentsLogic.CanComplete(entry,3),"Changed after completion: complete again.");
		}

		[TestMethod]
		public void IsWaitingForProvider_NeededOrDraft() {
			Assert.IsTrue(ProcedureAttachmentsClient.IsWaitingForProvider(ProcedureAttachmentsClient.StateNeeded));
			Assert.IsTrue(ProcedureAttachmentsClient.IsWaitingForProvider(ProcedureAttachmentsClient.StateDraft));
			Assert.IsFalse(ProcedureAttachmentsClient.IsWaitingForProvider(ProcedureAttachmentsClient.StateCompleted));
			Assert.IsFalse(ProcedureAttachmentsClient.IsWaitingForProvider(ProcedureAttachmentsClient.StateNotNeeded));
		}
		#endregion The rules

		#region Carried onto the claim
		[TestMethod]
		public void GetCarried_CompletedOnly_InTheClaimsOrder() {
			List<ProcedureAttachments?> listRead=new List<ProcedureAttachments?> {
				new ProcedureAttachments { State=ProcedureAttachmentsClient.StateCompleted,DocNums=new List<long> { 12,11 },Narrative=" First narrative. " },
				null,//not read
				new ProcedureAttachments { State=ProcedureAttachmentsClient.StateDraft,DocNums=new List<long> { 99 },Narrative="A draft is not carried." },
				new ProcedureAttachments { State=ProcedureAttachmentsClient.StateNeeded,SuggestedDocNums=new List<long> { 98 } },
				new ProcedureAttachments { State=ProcedureAttachmentsClient.StateCompleted,DocNums=new List<long> { 11,13 },Narrative="Second narrative." },
				new ProcedureAttachments { State=ProcedureAttachmentsClient.StateCompleted,DocNums=new List<long>(),Narrative="Second narrative." },
			};
			ProcedureAttachmentsCarried carried=ProcedureAttachmentsClaim.GetCarried(listRead);
			CollectionAssert.AreEqual(new long[] { 12,11,13 },carried.ListDocNums,"Each image once, in the claim's procedure order.");
			Assert.AreEqual("First narrative.\r\nSecond narrative.",carried.Narrative);
			ProcedureAttachmentsCarried carriedNone=ProcedureAttachmentsClaim.GetCarried(listRead.Skip(1).Take(3));
			Assert.AreEqual(0,carriedNone.ListDocNums.Count);
			Assert.AreEqual("",carriedNone.Narrative);
		}

		[TestMethod]
		public void JoinNarrative_AfterWhatTheClaimHas() {
			Assert.AreEqual("Carried.",ProcedureAttachmentsClaim.JoinNarrative("","Carried."));
			Assert.AreEqual("Carried.",ProcedureAttachmentsClaim.JoinNarrative(null,"Carried."));
			Assert.AreEqual("Typed.\r\nCarried.",ProcedureAttachmentsClaim.JoinNarrative("Typed. ","Carried."));
			Assert.AreEqual("Typed. ",ProcedureAttachmentsClaim.JoinNarrative("Typed. ",""),"Nothing carried: the claim's own text is untouched.");
		}

		[TestMethod]
		public void GetProcNumsInClaimOrder_ByLineNumber() {
			List<ClaimProc> listClaimProcs=new List<ClaimProc> {
				new ClaimProc { ClaimProcNum=1,ProcNum=30,LineNumber=3 },new ClaimProc { ClaimProcNum=2,ProcNum=10,LineNumber=1 },
				new ClaimProc { ClaimProcNum=3,ProcNum=0,LineNumber=0 },//a total payment line
				new ClaimProc { ClaimProcNum=4,ProcNum=20,LineNumber=2 },new ClaimProc { ClaimProcNum=5,ProcNum=10,LineNumber=4 },
			};
			CollectionAssert.AreEqual(new long[] { 10,20,30 },ProcedureAttachmentsClaim.GetProcNumsInClaimOrder(listClaimProcs));
		}

		///<summary>The prompt and the copy are wired where every path reaches them: the copy in ClaimL.CreateClaim right after the claim is made (before
		///the missing-data check, so a check that counts attachments sees them), the prompt after the Materials used panel, which collects
		///ProcCompleted from every completion path.</summary>
		[TestMethod]
		public void Wiring_CopyAtClaimCreation_PromptAfterCompletion() {
			string root=FindRepoRoot();
			string sourceClaimL=System.IO.File.ReadAllText(System.IO.Path.Combine(root,"OpenPmsDental","Logic","ClaimL.cs"));
			int indexCreate=sourceClaimL.IndexOf("claim=AccountModules.CreateClaim(",StringComparison.Ordinal);
			int indexCopy=sourceClaimL.IndexOf("CopyProcedureAttachments(claim);",StringComparison.Ordinal);
			int indexMissing=sourceClaimL.IndexOf("if(PrefC.GetBool(PrefName.ClaimEditRequireNoMissingData))",indexCreate,StringComparison.Ordinal);
			Assert.IsTrue(indexCreate>0 && indexCopy>indexCreate && indexCopy<indexMissing,"Copied right after the claim is made.");
			//SILENT-READS: said once for the claims of an action, never by the copy itself; a batch's window says it for all.
			string sourceCopy=sourceClaimL.Substring(sourceClaimL.IndexOf("private static ProcedureAttachmentsCopy CopyProcedureAttachments(",StringComparison.Ordinal));
			sourceCopy=sourceCopy.Substring(0,sourceCopy.IndexOf("private static void NoteAttachments(",StringComparison.Ordinal));
			Assert.IsFalse(sourceCopy.Contains("MessageBox.Show("));
			string sourceBatch=System.IO.File.ReadAllText(System.IO.Path.Combine(root,"OpenPmsDental","Forms Reports","FormRpProcNotBilledIns.cs"));
			int indexLoop=sourceBatch.IndexOf("ClaimL.CreateClaimFromWrapper(false,",StringComparison.Ordinal);
			Assert.IsTrue(sourceBatch.IndexOf("ProcedureAttachmentsClaim.GetBatchText(",StringComparison.Ordinal)>sourceBatch.IndexOf("FillGrid();",indexLoop,StringComparison.Ordinal),"After the loop.");
			string sourceBusiness=System.IO.File.ReadAllText(System.IO.Path.Combine(root,"OpenPmsDentalBusiness","Eclaims","ProcedureAttachmentsClaim.cs"));
			Assert.AreEqual(3,sourceBusiness.Split("FailureLog.Write(").Length-1,"Each way not to read them has its line in the failure log.");
			string sourceMaterials=System.IO.File.ReadAllText(System.IO.Path.Combine(root,"OpenPmsDental","Logic","MaterialsUsedL.cs"));
			StringAssert.Contains(sourceMaterials,"InventoryTracking.ProcCompleted+=");
			StringAssert.Contains(sourceMaterials,"ProcedureAttachmentsPromptL.Prompt(formActive,listProcNums);");
			string sourcePrompt=System.IO.File.ReadAllText(System.IO.Path.Combine(root,"OpenPmsDental","Logic","ProcedureAttachmentsPromptL.cs"));
			StringAssert.Contains(sourcePrompt,"await Task.Run(","The API is read off the UI thread.");
			Assert.IsFalse(sourcePrompt.Contains(".Result") || sourcePrompt.Contains(".Wait()"),"Never blocks the UI thread.");
			Assert.IsFalse(System.IO.File.ReadAllText(System.IO.Path.Combine(root,"OpenPmsDental","Forms","FormProcedureAttachments.cs")).Contains("SecurityLogs.MakeLogEntry"),
				"The API writes the completion's security log, not the program.");
		}

		private static string FindRepoRoot() {
			System.IO.DirectoryInfo? directoryInfo=new System.IO.DirectoryInfo(AppContext.BaseDirectory);
			while(directoryInfo!=null && !System.IO.Directory.Exists(System.IO.Path.Combine(directoryInfo.FullName,"db","migrations"))) {
				directoryInfo=directoryInfo.Parent;
			}
			return directoryInfo?.FullName??throw new InvalidOperationException("The repository root was not found.");
		}
		#endregion Carried onto the claim
	}
}
