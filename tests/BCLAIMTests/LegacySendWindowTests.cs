// LEGACY-SEND, slice LS-0 (docs/port-notes/LEGACY-LS0.md): Edit Claim and Send Claims around the program's own sending, checked in their source: the windows
// themselves need the program. What they call is tested in LegacySendDbTests.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.IO;
using System.Text.RegularExpressions;
using ForkMigrationTests;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Eclaims;

namespace BCLAIMTests {
	[TestClass]
	public class LegacySendWindowTests {
		private static string GetMethod(string file,string start,string end) {
			string source=File.ReadAllText(TestDb.FindRepoFile(file)).Replace("\r\n","\n");
			int indexStart=source.IndexOf(start,StringComparison.Ordinal);
			Assert.IsTrue(indexStart>=0,"Not found: "+start);
			int indexEnd=source.IndexOf(end,indexStart+start.Length,StringComparison.Ordinal);
			Assert.IsTrue(indexEnd>indexStart,"Not found after it: "+end);
			return source.Substring(indexStart,indexEnd-indexStart);
		}

		private static void AssertOrder(string text,params string[] arrayParts) {
			int index=-1;
			foreach(string part in arrayParts) {
				int indexNext=text.IndexOf(part,index+1,StringComparison.Ordinal);
				Assert.IsTrue(indexNext>index,"Not found, or not in this order: "+part);
				index=indexNext;
			}
		}

		///<summary>LS-6: with nothing selected the windows choose the rows themselves; a claim that is being sent, or that may have gone, is not among them.</summary>
		[TestMethod]
		public void InsuranceClaims_ChoosesNoOpenClaim_ByItself() {
			string source=File.ReadAllText(TestDb.FindRepoFile(@"OpenPmsDental\Forms\FormClaimsSend.cs"));
			string[] arrayLines=Array.FindAll(source.Replace("\r\n","\n").Split('\n'),x => Regex.IsMatch(x,@"^\s*if\(.*\w+\.CanSendElect\b.*\) ?\{"));
			string[] arrayAsking=Array.FindAll(arrayLines,x => x.Contains("!LegacySends_IsOpen("));
			Assert.AreEqual(3,arrayAsking.Length,"Send E-Claims with and without a clearinghouse chosen, and Print.");
			string[] arrayOthers=Array.FindAll(arrayLines,x => !x.Contains("!LegacySends_IsOpen("));
			Assert.AreEqual(2,arrayOthers.Length,"The clearinghouse's name in a row that is selected already. A new one: does it choose claims?\n"+string.Join("\n",arrayOthers));
		}

		///<summary>LS-6: asked before the paper comes out, and before the questions that a send asks; every way to send or print goes through it (ODOPTSTests/MayBeWithPayerWindowTests).</summary>
		[TestMethod]
		public void EveryWayToSendOrPrint_AsksForOpenSendsFirst() {
			string confirm=GetMethod(@"OpenPmsDental\Logic\ClaimL.cs","public static bool ConfirmMayBeWithPayer(","\n\t\t}\n");
			AssertOrder(confirm,"if(!LegacySendL.CanSendOrPrint(listClaimNums,out listClaimNumsConfirmed,isOthersStay)) {","return false;","GetWarned");
		}

		private const string EDIT_CLAIM=@"OpenPmsDental\Forms\FormClaimEdit.cs";

		///<summary>Bug 15: the log said "Claim sent from Claim Edit Window." and the window closed, whatever became of the send.</summary>
		[TestMethod]
		public void EditClaim_WhatWasNotSent_IsNotLoggedAsSent() {
			string sendClaim=GetMethod(EDIT_CLAIM,"private void SendClaim() {","\n\t\t}\n");
			AssertOrder(sendClaim,"ClaimL.ConfirmUnconfirmed(","isSentByProgram=isCanadian || !OpenPmsApiClearinghouse.IsClaimsAreaTheApis();","isSent=Eclaims.SendBatch(",
				"claimSendOutcome=ClaimSendDecision.GetOutcome(isSent,claimLaunchReport.IsUnconfirmed);","finally {","Cursor=Cursors.Default;","ClaimSendDecision.GetNext(",
				"if(claimSendNext.IsDated) {","SaveDatesResent(","if(claimSendNext.IsLogged) {","\"Claim sent from Claim Edit Window.\"","if(claimSendNext.IsReadAgain) {",
				"ReadClaimAgain();","if(claimSendNext.IsClosed) {","SaveCleanup();");
			Assert.AreEqual(1,Regex.Matches(sendClaim,Regex.Escape("SaveCleanup();")).Count-Regex.Matches(sendClaim,Regex.Escape("//	SaveCleanup();")).Count);
		}

		///<summary>Bug 25: the dates of a claim sent again are not in the save before the send.</summary>
		[TestMethod]
		public void EditClaim_TheDatesResent_WaitForTheSend() {
			string sendClaim=GetMethod(EDIT_CLAIM,"private void SendClaim() {","\n\t\t}\n");
			string resend=GetMethod(EDIT_CLAIM,"private void butResend_Click(","\n\t\t}\n");
			foreach(string body in new[] { sendClaim,resend }) {
				Assert.IsFalse(body.Contains("textDateSent.Text=") || body.Contains("_claim.DateResent=") || body.Contains("_claim.DateSent="));
			}
		}

		///<summary>What Edit Claim does after every kind of send (ClaimSendDecision): never a log line, a date or the end of the window for a claim that was
		///refused; nothing logged twice.</summary>
		[TestMethod]
		//outcome, by the program, resend, correction, read-only, received before: logged, dated, read again, closed
		[DataRow(ClaimSendOutcome.Sent,true,false,false,false,false,true,false,false,true)]
		[DataRow(ClaimSendOutcome.Sent,true,true,false,false,false,true,true,false,true)]//resent as the original
		[DataRow(ClaimSendOutcome.Sent,true,true,true,false,false,true,true,false,true)]
		[DataRow(ClaimSendOutcome.Sent,true,false,true,false,false,true,true,false,true)]
		[DataRow(ClaimSendOutcome.Sent,true,true,false,true,false,true,true,false,true)]//the user may send but not change the claim: the day of the resend is kept (also to Canada)
		[DataRow(ClaimSendOutcome.Sent,true,true,true,true,false,true,true,false,true)]
		[DataRow(ClaimSendOutcome.Sent,true,false,true,true,false,true,false,false,true)]//no resend: a type chosen in the window is not saved for them
		[DataRow(ClaimSendOutcome.Sent,false,false,false,false,false,false,false,false,true)]//the API logs and dates its own sends
		[DataRow(ClaimSendOutcome.Sent,false,true,true,false,true,false,false,false,true)]
		[DataRow(ClaimSendOutcome.Sent,false,false,true,false,false,false,false,false,true)]
		[DataRow(ClaimSendOutcome.Sent,false,false,true,false,true,false,true,false,true)]//but not a Received claim's plain send
		[DataRow(ClaimSendOutcome.Sent,false,false,true,true,true,false,false,false,true)]
		[DataRow(ClaimSendOutcome.NotKnown,true,true,true,false,true,false,false,false,true)]
		[DataRow(ClaimSendOutcome.NotKnown,false,true,true,false,true,false,false,false,true)]
		[DataRow(ClaimSendOutcome.NotSent,true,true,true,false,true,false,false,false,false)]
		[DataRow(ClaimSendOutcome.NotSent,false,true,true,false,true,false,false,true,false)]
		public void EditClaim_AfterASend(ClaimSendOutcome claimSendOutcome,bool isSentByProgram,bool isResend,bool isCorrection,bool isReadOnly,bool isReceived,
			bool isLogged,bool isDated,bool isReadAgain,bool isClosed)
		{
			ClaimSendNext claimSendNext=ClaimSendDecision.GetNext(claimSendOutcome,isSentByProgram,isResend,isCorrection,isReadOnly,isReceived);
			Assert.AreEqual((isLogged,isDated,isReadAgain,isClosed),(claimSendNext.IsLogged,claimSendNext.IsDated,claimSendNext.IsReadAgain,claimSendNext.IsClosed));
			Assert.AreEqual(ClaimSendOutcome.Sent,ClaimSendDecision.GetOutcome(isSent:true,isUnconfirmed:false));
			Assert.AreEqual(ClaimSendOutcome.NotKnown,ClaimSendDecision.GetOutcome(isSent:false,isUnconfirmed:true));
			Assert.AreEqual(ClaimSendOutcome.NotSent,ClaimSendDecision.GetOutcome(isSent:false,isUnconfirmed:false));
		}

		///<summary>Bug 16: Cancel at the warnings left the window's "sending" mark set, and the wait cursor.</summary>
		[TestMethod]
		public void EditClaim_Canada_CancelAtTheWarnings_LeavesSendWorking() {
			string send=GetMethod(EDIT_CLAIM,"private bool SendClaimCanadian(","\n\t\t}\n");
			AssertOrder(send,"if(!IsCanadianWarningAccepted(claimSendQueueItem)) {","_isCanadianClaimSending=true;","try {","Canadian.SendClaim(","finally {","_isCanadianClaimSending=false;");
		}

		///<summary>Bug 5, the window's part: the primary went, its secondary's send failed, and the window's Save put the primary back to Waiting to Send.</summary>
		[TestMethod]
		public void EditClaim_Canada_AClaimThatWent_EndsAsSent() {
			string sendClaim=GetMethod(EDIT_CLAIM,"private void SendClaim() {","\n\t\t}\n");
			StringAssert.Contains(sendClaim,"isSent=SendClaimCanadian(clearinghouseClin,claimSendQueueItemsArrayCA[0]) || WasSentBeforeTheError();");
			string was=GetMethod(EDIT_CLAIM,"private bool WasSentBeforeTheError() {","\n\t\t}\n");
			AssertOrder(was,"Claims.GetClaim(_claim.ClaimNum)","claimNow.ClaimStatus!=_claim.ClaimStatus","CanadaTransRefNum");
		}

		///<summary>What keeps a claim from Canada's networks (ClaimsLegacySetting.GetCanadaSendRefusal) is said before the claim is saved, and before Resend asks what kind it is.</summary>
		[TestMethod]
		public void EditClaim_Canada_IsRefused_BeforeAnythingIsSavedOrSent() {
			AssertOrder(GetMethod(EDIT_CLAIM,"private void SendClaim() {","\n\t\t}\n"),"if(IsCanadaRefused(_clearinghouse)) {","return;","ClaimIsValid()","UpdateClaim();","if(IsCanadaRefused(clearinghouseClin)) {",
				"return;","ClaimL.ConfirmUnconfirmed(","SendClaimCanadian(");
			AssertOrder(GetMethod(EDIT_CLAIM,"private void butResend_Click(","\n\t\t}\n"),"if(IsCanadaRefused(_clearinghouse)) {","return;","new FormClaimResend()","SendClaim();");
			AssertOrder(GetMethod(EDIT_CLAIM,"private void butReverse_Click(","\n\t\t}\n"),"if(!CanadaL.IsRequestAvailable(this)) {","return;","if(CanadianRequester.IsUsed()) {",
				"ReverseCanadianRouted(clearinghouseClin,insPlan,insSub);","return;","CanadianOutput.SendClaimReversal(","Claims.Update(_claim);");
		}

		///<summary>While the API sends, a connection to ClaimConnect that is still set up is not asked: its answer was written into the database past the API.</summary>
		[TestMethod]
		public void WhileTheApiSends_NothingIsAskedOfDentalXChange() {
			const string CLAIM_L=@"OpenPmsDental\Logic\ClaimL.cs";
			foreach(string method in new[] { "private void SendClaim() {","private void butSave_Click(" }) {
				AssertOrder(GetMethod(EDIT_CLAIM,method,"\n\t\t}\n"),"isAskedByProgram=!OpenPmsApiClearinghouse.IsSendingTheApis();","if(isAskedByProgram && XConnect.IsEnabled(clearinghouseClin)) {",
					"else if(isAskedByProgram && clearinghouseClin.IsAttachmentSendAllowed","ClaimL.ValidateClaimConnect(_claim)");
			}
			foreach(string method in new[] { "public static bool ValidateXConnectBeforeSend(","public static void ValidateXConnectAfterSave(","private static List<ClaimSendQueueItem> FilterQueueItemsByXConnect(" }) {
				AssertOrder(GetMethod(CLAIM_L,method,"\n\t\t}\n"),"OpenPmsApiClearinghouse.IsSendingTheApis()","return");
			}
			AssertOrder(GetMethod(@"OpenPmsDental\Forms\FormClaimsSend.cs","private void ValidateClaims(List<ClaimSendQueueItem>","\n\t\t}\n"),"isAskedByProgram=!OpenPmsApiClearinghouse.IsSendingTheApis();",
				"isAskedByProgram && XConnect.IsEnabled(clearinghouseClin)","XConnectValidation.Validate(");
			foreach(string file in new[] { "ControlAccount.cs","ControlTreat.cs" }) {
				StringAssert.Contains(File.ReadAllText(TestDb.FindRepoFile(@"OpenPmsDental\Main Modules\"+file)),
					"clearingHouse.CommBridge!=EclaimsCommBridge.ClaimConnect || OpenPmsDentalBusiness.Api.ApiClaims.IsSendingTheApisKept()) {");
			}
		}

		///<summary>Send Claims and the next insurance's claims: a person is asked before a claim that may have gone out is sent again.</summary>
		[TestMethod]
		public void SendClaims_AsksAndWarns() {
			string send=GetMethod(@"OpenPmsDental\Logic\ClaimL.cs","internal static List<ClaimSendQueueItem> SendClaimSendQueueItems(","\n\t\t}\n");
			AssertOrder(send,"UnconfirmedAnswer unconfirmedAnswer=ConfirmUnconfirmed(listClaimSendQueueItems);","claimSendQueueItem.ClaimStatus=\"S\";","listClaimSendQueueItemsRetVal.Add(claimSendQueueItem);",
				"!unconfirmedAnswer.ListClaimNumsSent.Contains(x.ClaimNum) && !unconfirmedAnswer.ListClaimNumsNotMarked.Contains(x.ClaimNum)","if(!unconfirmedAnswer.IsConfirmed || listClaimSendQueueItems.Count==0) {",
				"return listClaimSendQueueItemsRetVal;","listClaimNumsAsked:unconfirmedAnswer.ListClaimNumsAsked","Eclaims.SendBatch(clearinghouseClinic,listClaimSendQueueItemsToSend,");
			string confirm=GetMethod(@"OpenPmsDental\Logic\ClaimL.cs","public static UnconfirmedAnswer ConfirmUnconfirmed(","\n\t\t}\n");
			AssertOrder(confirm,"OpenPmsApiClearinghouse.IsSendingTheApis()","RunWaiting(","LegacySender.GetClaimNumsOpen(listClaimNums)","UnconfirmedSendsAtApi.Read(","unconfirmedSendsAtApi.MarkSent(","UnconfirmedSends.GetQuestion(listClaimSendQueueItems,GetClaimNumsSettled,dictUnconfirmed)","UnconfirmedSendsAtApi.MessageTaken","UnconfirmedSendsAtApi.MessageNotMarked","MessageBoxButtons.YesNo","MessageBoxDefaultButton.Button2");
			string validate=GetMethod(@"OpenPmsDental\Forms\FormClaimsSend.cs","private void ValidateClaims(List<ClaimSendQueueItem>","\n\t\t}\n");
			AssertOrder(validate,"Eclaims.GetMissingData(","UnconfirmedSends.AddWarnings(","FillGrid(true,isRefreshRequired:!IsReadThroughApi);");
		}

		///<summary>A Canadian payer's form overwrites a claim's amounts itself: not while the claims are the OpenPMS API's.</summary>
		[TestMethod]
		public void TheCanadianForm_WritesNothing_WhileTheClaimsAreTheApis() {
			string overwrite=GetMethod(@"OpenPmsDental\Forms\FormCCDPrint.cs","private void butOverride_Click(","\n\t\t}\n");
			AssertOrder(overwrite,"if(CanadianRequester.IsUsed()) {","PostEobRouted();","return;","Canadian.EOBImportHelper(");
		}

		///<summary>LS-4: what may wait long for the OpenPMS API or a receiver runs beside a progress window, in both windows that send; and what the API did not take reaches the screen.</summary>
		[TestMethod]
		public void TheWindows_NeverFreeze_AndShowWhatWasLeft() {
			const string CLAIM_L=@"OpenPmsDental\Logic\ClaimL.cs";
			StringAssert.Contains(GetMethod(CLAIM_L,"internal static List<ClaimSendQueueItem> SendClaimSendQueueItems(","\n\t\t}\n"),"FuncRunWaiting=RunWaiting }");
			StringAssert.Contains(GetMethod(EDIT_CLAIM,"private void SendClaim() {","\n\t\t}\n"),"FuncRunWaiting=ClaimL.RunWaiting,");
			string wait=GetMethod(CLAIM_L,"public static bool RunWaiting(","\n\t\t}\n");
			AssertOrder(wait,"progressWin.ShowCancelButton=isCancelAllowed;","progressWin.MessageCancel=messageCancel;","progressWin.ShowDialog();","IsWorkerStillRunning","exceptionDispatchInfo?.Throw();");
			string validate=GetMethod(CLAIM_L,"public static ClaimConnect.ValidateClaimResponse ValidateClaimConnect(","\n\t\t}\n");
			AssertOrder(validate,"if(!LegacyRequests.IsUsed()) {","return ClaimConnect.ValidateClaim(claim,true);","RunWaiting(");
			Assert.IsFalse(File.ReadAllText(TestDb.FindRepoFile(EDIT_CLAIM)).Contains("ClaimConnect.ValidateClaim(",StringComparison.Ordinal));
			StringAssert.Contains(File.ReadAllText(TestDb.FindRepoFile(@"OpenPmsDental\Main Modules\ProgramEntry.cs")),
				"OpenPmsDentalBusiness.Eclaims.LegacySendRecovery.ShowLeft(x => MessageBox.Show(x));");
		}

		///<summary>LS-5: Get Reports, eligibility and the benefits page ask who sends.</summary>
		[TestMethod]
		public void ReportsAndEligibility_AskWhoSends() {
			string shown=GetMethod(@"OpenPmsDental\Forms\FormClaimReports.cs","private void FormClaimReports_Shown(","\n\t\t}\n");
			AssertOrder(shown,"IsClaimsAreaTheApis() && !","IsSendingTheApis()","ClaimL.RunWaiting(","Clearinghouses.RetrieveAndImport(","else {","Clearinghouses.RetrieveAndImport(");
			string retrieve=GetMethod(@"OpenPmsDental\Forms\FormClaimReports.cs","private void butRetrieve_Click(","\n\t\t}\n");
			AssertOrder(retrieve,"claimsSender=OpenPmsDentalBusiness.Api.ApiClaims.GetSender();","claimsSender==OpenPmsDentalBusiness.Api.ClaimsSender.Api","Connect to clearinghouse to retrieve reports?");
			string print=GetMethod(@"OpenPmsDental\Forms\FormEtrans270Edit.cs","private void butPrint_Click(","\n\t\t}\n");
			AssertOrder(print,"IsSendingTheApis()","isClaimConnect && isClaimsAreaTheApis && string.IsNullOrEmpty(_htmlResponse)","x270Controller.GetBenefitsPage(","else if(isClaimConnect && !OpenPmsDentalBusiness.Eclaims.OpenPmsApiClearinghouse.IsClaimsAreaTheApis() && string.IsNullOrEmpty(_htmlResponse)) {","out etransHtml,");
		}

		///<summary>LS-4 (docs/specs/legacy-claims-sending.md, section 8.1): the places that ask who sends, and not whose the area is, and what they tell the send.</summary>
		[TestMethod]
		public void WhoSends_IsAskedWhereItMatters() {
			string sendClaim=GetMethod(EDIT_CLAIM,"private void SendClaim() {","\n\t\t}\n");
			AssertOrder(sendClaim,"UnconfirmedAnswer unconfirmedAnswer=ClaimL.ConfirmUnconfirmed(","ListClaimNumsNotMarked.Count>0","return;","!isSentAlready && !ClaimL.ConfirmMayBeWithPayer(",
				"listClaimNumsAsked:unconfirmedAnswer.ListClaimNumsAsked)","if(isSentAlready) {","new ClaimLaunchReport {","Context=LegacySendContext.EditClaim,IsResendReplacement=_isResendReplacement }","ResendClaimRouted(claimLaunchReport","Eclaims.SendBatch(");
			//The claims that the API names as received or sent meanwhile leave the list of Insurance Claims; the others stay selected.
			const string CLAIM_L=@"OpenPmsDental\Logic\ClaimL.cs";
			StringAssert.Contains(GetMethod(CLAIM_L,"internal static List<ClaimSendQueueItem> SendClaimSendQueueItems(","\n\t\t}\n"),"claimLaunchReport.ListClaimNumsNotConfirmed.Concat(claimLaunchReport.ListClaimNumsNotWaiting)");
			const string EDIT_CLAIM_MOVE=@"OpenPmsDental\Forms\FormClaimEdit.ClaimsMove.cs";
			StringAssert.Contains(GetMethod(EDIT_CLAIM_MOVE,"private bool ResendClaimRouted(","\n\t\t}\n"),"if(!ApiClaims.IsSendingTheApis()) {");
			StringAssert.Contains(GetMethod(@"OpenPmsDental\Forms\FormClaimsSend.ClaimsMove.cs","private bool ValidateClaimsRouted(","\n\t\t}\n"),"if(!ApiClaims.IsSendingTheApis()) {");
			StringAssert.Contains(GetMethod(@"OpenPmsDental\Forms\FormClearinghouses.cs","private void FormClearinghouses_Load(","\n\t\t}\n"),"ApiClaims.IsSendingTheApisKept()");
			StringAssert.Contains(GetMethod(@"OpenPmsDentalBusiness\Data Interface\PredetPreAuths.cs","public static PredetCheck Send(long claimNum) {","\n\t\t}\n"),"OpenPmsApiClearinghouse.IsSendingTheApis()");
			string next=GetMethod(@"OpenPmsDental\Logic\ClaimL.cs","public static void SendClaimsChosenByQuestion(","\n\t\t}\n");
			AssertOrder(next,"FilterQueueItemsByXConnect(","EdsValidationL.FilterQueueItemsForSend(","SendClaimSendQueueItems(");
			StringAssert.Contains(GetMethod(@"OpenPmsDental\Main Modules\FormOpenDentalThreads.cs","private void BeginLegacySendRecovery() {","\n\t\t}\n"),"LegacySendRecovery.RunInBackground","At sign-in.");
			AssertOrder(GetMethod(@"OpenPmsDental\Main Modules\FormOpenDentalEvents.cs","private void StartWorkstation() {","\n\t\t}\n"),"if(Security.IsUserLoggedIn) {","LegacySendRecovery.RunInBackground",
				"ComputerPrefs.RetrySaves");
			AssertOrder(GetMethod(@"OpenPmsDental\Main Modules\FormOpenDental.cs","private bool PrefsStartup(bool isSilentUpdate,","\n\t\t}\n"),"PrefL.CheckForkVersionGuard(",
				"ClaimsLegacySetting.GetCanadaRefusal(","return false;");
		}

		///<summary>The form of the second carrier's answer, which came inside the first one's, still has the first claim: its amounts could be written there.</summary>
		[TestMethod]
		public void Canada_AnAnswerInsideAnother_IsNotWrittenOnTheFirstClaim() {
			string init=GetMethod(@"OpenPmsDental\Forms\FormCCDPrint.cs","private void Init(){","\n\t\t}\n");
			AssertOrder(GetMethod(@"OpenPmsDental\Forms\FormCCDPrint.cs","private void butOverride_Click(","\n\t\t}\n"),"if(_isInsideAnother) {","return;","Security.IsAuthorized(");
			StringAssert.Contains(init,"ccdFieldEmbeddedTransaction.valuestr,_copiesToPrint,_isAutoPrint,_doPrintPatientCopy,_ccdPrintData,isInsideAnother:true);");
		}
	}
}
