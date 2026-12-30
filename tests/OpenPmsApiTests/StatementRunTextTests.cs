// SP-STMT (docs/specs/scheduled-processes-api.md, section 4): the billing windows' words for the OpenPMS API's statement runs (StatementRunText), the
// Billing Options' choices as createBillingStatements' options. The print batch's document is tested in PdfLibraryTests
// (StatementMailingPdfTests). No window, no database. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;
using B=OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class StatementRunTextTests {
		private static WorkflowStatementRun MakeRun(string state,string? step=null) {
			return new WorkflowStatementRun { RunNum=5,JobNum=2,Kind="Send",State=state,Step=step };
		}

		///<summary>No statement is read when the run says which go by e-mail, also when it says that none does.</summary>
		[TestMethod]
		public void StatementsForEmail_AreNamedByTheRun_AndReadOnlyWhenItDoesNot() {
			List<long> listAsked=new List<long>();
			List<B.Statement> read(List<long> listStatementNums) {
				listAsked.AddRange(listStatementNums);
				return new List<B.Statement> { new B.Statement { StatementNum=11,Mode_=B.StatementMode.Mail },new B.Statement { StatementNum=12,Mode_=B.StatementMode.Email } };
			}
			WorkflowStatementRun workflowStatementRun=MakeRun("Done");
			workflowStatementRun.StatementNumsCreated=new List<long> { 11,12,13 };
			workflowStatementRun.StatementNumsForEmail=new List<long> { 13 };
			CollectionAssert.AreEqual(new List<long> { 13 },StatementRunText.GetStatementNumsForEmail(workflowStatementRun,read));
			workflowStatementRun.StatementNumsForEmail=new List<long>();
			Assert.AreEqual(0,StatementRunText.GetStatementNumsForEmail(workflowStatementRun,read).Count);
			Assert.AreEqual(0,listAsked.Count);
			workflowStatementRun.StatementNumsForEmail=null;
			CollectionAssert.AreEqual(new List<long> { 12 },StatementRunText.GetStatementNumsForEmail(workflowStatementRun,read));
			CollectionAssert.AreEqual(new List<long> { 11,12,13 },listAsked);
			workflowStatementRun.StatementNumsCreated=null;
			Assert.AreEqual(0,StatementRunText.GetStatementNumsForEmail(workflowStatementRun,read).Count);
			Assert.AreEqual(3,listAsked.Count);
		}

		[TestMethod]
		public void MakeBillingOptions_MapsTheWindowsChoices() {
			WorkflowStatementBillingOptions options=StatementRunText.MakeBillingOptions(new List<long> { 3,0 },true,new DateTime(2026,11,30),2,
				new List<long> { 41 },2,new List<long> { 7,8 },true,false,12.5m,true,true,false,true,30,true,false,true,false,DateTime.MinValue,
				new DateTime(2026,12,12),true,true,null);
			CollectionAssert.AreEqual(new List<long> { 3,0 },options.ClinicNums);
			Assert.IsTrue(options.UseClinicDefaults);
			Assert.AreEqual(new DateOnly(2026,11,30),options.LastStatementBefore);
			Assert.AreEqual("Over60",options.AgeOfAccount);
			Assert.AreEqual("Chosen",options.InsFilingCodes);
			CollectionAssert.AreEqual(new List<long> { 7,8 },options.InsFilingCodeNums);
			Assert.IsTrue(options.ExcludeNegative,"Show negative off leaves credit balances out.");
			Assert.AreEqual(12.5m,options.ExcludeLessThan);
			Assert.AreEqual(30,options.DaysInsPendingExclude);
			Assert.IsNull(options.DateRangeFrom,"No start date: the whole history.");
			Assert.AreEqual(new DateOnly(2026,12,12),options.DateRangeTo);
			Assert.IsNull(options.Note,"Null: each clinic's own note.");
		}

		///<summary>With every clinic's number the API left out the dunning messages of "All" clinics.</summary>
		[TestMethod]
		public void GetClinicNumsToSend_AllIsAnEmptyList_ButTheClinicsOfALimitedUser() {
			List<long> listClinicNums=new List<long> { 3,4,0 };
			foreach(bool isServed in new[] { false,true }) {
				Assert.AreEqual(0,StatementRunText.GetClinicNumsToSend(listClinicNums,true,false,isServed).Count);
				CollectionAssert.AreEqual(listClinicNums,StatementRunText.GetClinicNumsToSend(listClinicNums,false,false,isServed));
				CollectionAssert.AreEqual(listClinicNums,StatementRunText.GetClinicNumsToSend(listClinicNums,false,true,isServed));
				Assert.AreEqual(0,StatementRunText.GetClinicNumsToSend(new List<long>(),true,true,isServed).Count);
			}
			CollectionAssert.AreEqual(listClinicNums,StatementRunText.GetClinicNumsToSend(listClinicNums,true,true,false),"An API that does not take -2 refuses it.");
			CollectionAssert.AreEqual(new List<long> { 3,4,0,-2 },StatementRunText.GetClinicNumsToSend(listClinicNums,true,true,true),"The messages of \"All\" clinics too.");
		}

		[TestMethod]
		public void IsDunningAllClinicsServed_OnlyWithTheFeatureOfTheJobs() {
			SystemCapabilities NewCapabilities(string path,string feature) {
				return new SystemCapabilities { Parts=new List<SystemPart> { new SystemPart { Enabled=true,Resources=new List<SystemPartResourcesItem> { new SystemPartResourcesItem { Path=path,Features=new List<string> { feature } } } } } };
			}
			Assert.IsFalse(ApiStatements.IsDunningAllClinicsServed(null));
			Assert.IsFalse(ApiStatements.IsDunningAllClinicsServed(NewCapabilities("/workflow/jobs","Statements")));
			Assert.IsFalse(ApiStatements.IsDunningAllClinicsServed(NewCapabilities("/statements","DunningAllClinics")));
			Assert.IsTrue(ApiStatements.IsDunningAllClinicsServed(NewCapabilities("/workflow/jobs","DunningAllClinics")));
		}

		[TestMethod]
		public void MakeBillingOptions_FilingCodesNoneAndAll_SendNoCodes() {
			WorkflowStatementBillingOptions optionsNone=StatementRunText.MakeBillingOptions(new List<long>(),false,DateTime.Today,0,new List<long>(),0,
				new List<long> { 7 },false,true,0,false,false,false,false,0,false,false,false,false,DateTime.MinValue,DateTime.Today,false,false,"Note");
			Assert.AreEqual("None",optionsNone.InsFilingCodes);
			Assert.AreEqual(0,optionsNone.InsFilingCodeNums!.Count);
			Assert.AreEqual("Any",optionsNone.AgeOfAccount);
			Assert.IsFalse(optionsNone.ExcludeNegative);
			Assert.AreEqual("Note",optionsNone.Note);
			WorkflowStatementBillingOptions optionsAll=StatementRunText.MakeBillingOptions(new List<long>(),false,DateTime.Today,3,new List<long>(),1,
				new List<long> { 7 },false,true,0,false,false,false,false,-4,false,false,false,false,DateTime.MinValue,DateTime.Today,false,false,"");
			Assert.AreEqual("All",optionsAll.InsFilingCodes);
			Assert.AreEqual(0,optionsAll.InsFilingCodeNums!.Count);
			Assert.AreEqual("Over90",optionsAll.AgeOfAccount);
			Assert.AreEqual(0,optionsAll.DaysInsPendingExclude,"Never below the specification's minimum.");
		}

		[TestMethod]
		public void GetProgressText_FollowsTheRun() {
			WorkflowStatementRun run=MakeRun("Queued");
			run.Waiting="Aging";
			StringAssert.Contains(StatementRunText.GetProgressText(run),"Aging");
			run=MakeRun("Running","Aging");
			StringAssert.Contains(StatementRunText.GetProgressText(run),"aging");
			run=MakeRun("Running","Send");
			run.StatementsTotal=20;
			run.StatementsDone=5;
			string text=StatementRunText.GetProgressText(run);
			StringAssert.Contains(text,"Sending statements");
			StringAssert.Contains(text,"5");
			StringAssert.Contains(text,"20");
		}

		[TestMethod]
		public void GetCreateResultText_PerClinicAsTheWindowSaidIt() {
			WorkflowStatementRun run=MakeRun("Succeeded");
			run.Created=3;
			run.CreatedByClinic=new List<WorkflowStatementRunCreatedByClinicItem> {
				new WorkflowStatementRunCreatedByClinicItem { ClinicNum=2,Created=3 },
				new WorkflowStatementRunCreatedByClinicItem { ClinicNum=0,Created=0 },
			};
			string text=StatementRunText.GetCreateResultText(run,true,x => "CLN"+x);
			StringAssert.Contains(text,"Unassigned - List of created bills is empty.");
			StringAssert.Contains(text,"CLN2 - Statements created: 3");
			Assert.IsTrue(text.IndexOf("Unassigned",StringComparison.Ordinal)<text.IndexOf("CLN2",StringComparison.Ordinal),"By clinic number.");
			Assert.AreEqual("Statements created: 3\r\n",StatementRunText.GetCreateResultText(run,false,x => "CLN"+x));
			run.Created=0;
			Assert.AreEqual("",StatementRunText.GetCreateResultText(run,true,x => "CLN"+x),"Nothing made: the window says the list is empty.");
		}

		[TestMethod]
		public void GetSkippedText_ListsPatientReasonAndDetail() {
			WorkflowStatementRun run=MakeRun("PartlySucceeded");
			Assert.AreEqual("",StatementRunText.GetSkippedText(run,x => "PatNum: "+x));
			run.Skipped.Add(new WorkflowStatementRunSkippedItem { StatementNum=10,PatNum=44,Reason="NoAddress" });
			run.Skipped.Add(new WorkflowStatementRunSkippedItem { StatementNum=11,PatNum=45,Reason="ProviderRejected",Detail=" code 12 " });
			run.Skipped.Add(new WorkflowStatementRunSkippedItem { StatementNum=12,PatNum=46,Reason="SomethingNew" });
			string text=StatementRunText.GetSkippedText(run,x => "PatNum: "+x);
			StringAssert.Contains(text,"Statements not sent: 3");
			StringAssert.Contains(text,"PatNum: 44 - no e-mail address");
			StringAssert.Contains(text,"PatNum: 45 - the sending service refused it (code 12)");
			StringAssert.Contains(text,"PatNum: 46 - SomethingNew","An unknown reason is shown as the API names it.");
		}

		[TestMethod]
		public void GetSkippedText_ChannelUnavailable_SaysWhichServiceIsNotSetUp() {
			//Spec cd92d6b: an e-mail statement while the API has no e-mail area is skipped ChannelUnavailable; so is an electronic one while the
			//statement service has no credentials. The words say which, by the statement's mode.
			WorkflowStatementRun run=MakeRun("PartlySucceeded");
			run.Skipped.Add(new WorkflowStatementRunSkippedItem { StatementNum=20,PatNum=50,Reason="ChannelUnavailable" });
			run.Skipped.Add(new WorkflowStatementRunSkippedItem { StatementNum=21,PatNum=51,Reason="ChannelUnavailable" });
			run.Skipped.Add(new WorkflowStatementRunSkippedItem { StatementNum=22,PatNum=52,Reason="ChannelUnavailable" });
			run.Skipped.Add(new WorkflowStatementRunSkippedItem { StatementNum=23,PatNum=53,Reason="NoAddress" });
			Dictionary<long,B.StatementMode> dictModes=new Dictionary<long,B.StatementMode> {
				[20]=B.StatementMode.Email,[21]=B.StatementMode.Electronic,[23]=B.StatementMode.Email };
			string text=StatementRunText.GetSkippedText(run,x => "PatNum: "+x,x => dictModes.TryGetValue(x,out B.StatementMode mode) ? mode : (B.StatementMode?)null);
			StringAssert.Contains(text,"PatNum: 50 - not e-mailed: e-mail is not set up in the OpenPMS API");
			StringAssert.Contains(text,"PatNum: 51 - not sent electronically: the statement service is not set up in the OpenPMS API");
			StringAssert.Contains(text,"PatNum: 52 - the sending service is not set up","A statement whose mode is not known: the general words.");
			StringAssert.Contains(text,"PatNum: 53 - no e-mail address","Other reasons read as before.");
			Assert.AreEqual("the sending service is not set up",StatementRunText.GetReasonText("ChannelUnavailable"));
			Assert.AreEqual("the sending service is not set up",StatementRunText.GetReasonText("ChannelUnavailable",B.StatementMode.Mail));
			Assert.AreEqual("not e-mailed: e-mail is not set up in the OpenPMS API",StatementRunText.GetReasonText("ChannelUnavailable",B.StatementMode.Email));
		}

		///<summary>The API answers AlreadySent for one that stands in a print batch too: staff read "already sent" of a statement that nobody had printed.</summary>
		[TestMethod]
		public void GetReasonText_AlreadySent_OfOneToBePrinted_NamesThePrintBatches() {
			Assert.AreEqual("waits in Print Batches, or was sent already",StatementRunText.GetReasonText("AlreadySent",B.StatementMode.Mail));
			Assert.AreEqual("waits in Print Batches, or was sent already",StatementRunText.GetReasonText("AlreadySent",B.StatementMode.InPerson));
			Assert.AreEqual("already sent",StatementRunText.GetReasonText("AlreadySent",B.StatementMode.Email));
			Assert.AreEqual("already sent",StatementRunText.GetReasonText("AlreadySent",null));
		}

		[TestMethod]
		public void CancelledAndLostRuns_AreNotCalledEnded() {
			ApiException apiException=new ApiException("cancelWorkflowRun",403,"forbidden","","No permission.",null);
			StringAssert.Contains(StatementRunText.GetCancelledText(null),"Some statements may have been made or sent already");
			StringAssert.Contains(StatementRunText.GetCancelledText(apiException),"could not be cancelled");
			StringAssert.Contains(StatementRunText.GetCancelledText(apiException),"No permission.");
			Assert.AreEqual("No permission.",StatementRunText.GetLostText(apiException,isStarted:false));
			StringAssert.Contains(StatementRunText.GetLostText(apiException,isStarted:true),"The run goes on.");
			StringAssert.Contains(StatementRunText.GetLostText(new ApiException("sendStatements",503,"","","The server failed.",null),isStarted:false),"may have started all the same");
			Assert.AreEqual("No answer.",StatementRunText.GetLostText(new ApiUnavailableException("sendStatements","No answer."),isStarted:false),"It never reached the API.");
		}

		[TestMethod]
		public void WaitingToPrint_CountsEachUnsentStatementOnce_InBatchesThatWait() {
			List<WorkflowStatementMailing> listMailings=new List<WorkflowStatementMailing> {
				new WorkflowStatementMailing { MailingNum=1,State="Waiting",StatementNums=new List<long> { 11,12,99 } },
				new WorkflowStatementMailing { MailingNum=2,State="Waiting",StatementNums=new List<long> { 12 } },
				new WorkflowStatementMailing { MailingNum=3,State="Printed",StatementNums=new List<long> { 13 } } };
			Assert.AreEqual(2,StatementRunText.CountWaitingToPrint(listMailings,new List<long> { 11,12,13,14 }));
			Assert.AreEqual("",StatementRunText.GetWaitingToPrintText(0));
			StringAssert.Contains(StatementRunText.GetWaitingToPrintText(2),"Waiting in Print Batches to be printed: 2.");
			StringAssert.Contains(StatementRunText.GetWaitingToPrintText(null),"could not be read");
		}

		[TestMethod]
		public void GetFailureText_CancelledAndFailed() {
			WorkflowStatementRun run=MakeRun("Cancelled");
			StringAssert.Contains(StatementRunText.GetFailureText(run),"cancelled");
			run=MakeRun("Failed");
			run.Message="Electronic statements: the service is not set up.";
			string text=StatementRunText.GetFailureText(run);
			StringAssert.Contains(text,"failed");
			StringAssert.Contains(text,"not set up");
			Assert.IsTrue(StatementRunText.IsDone(MakeRun("PartlySucceeded")));
			Assert.IsFalse(StatementRunText.IsDone(MakeRun("Failed")));
		}

		[TestMethod]
		public void GetRunFileFolder_VendorsOutputPathOnlyWhenItExists() {
			Assert.AreEqual(@"X:\pos",StatementRunText.GetRunFileFolder(B.BillingUseElectronicEnum.POS,@"X:\pos",@"X:\eds",x => true,out string initial));
			Assert.AreEqual("",initial);
			Assert.AreEqual("",StatementRunText.GetRunFileFolder(B.BillingUseElectronicEnum.EDS,@"X:\pos",@"X:\eds",x => false,out _),
				"A folder that does not exist: the user picks the file.");
			Assert.AreEqual("",StatementRunText.GetRunFileFolder(B.BillingUseElectronicEnum.ClaimX,"","",x => true,out initial));
			Assert.AreNotEqual("",initial,"ClaimX's own default folder for the dialog.");
			Assert.AreEqual("",StatementRunText.GetRunFileFolder(B.BillingUseElectronicEnum.EHG,@"X:\pos",@"X:\eds",x => true,out _));
		}

		[TestMethod]
		public void GetMailingText_StatementsPagesAndClinic() {
			WorkflowStatementMailing mailing=new WorkflowStatementMailing { MailingNum=3,RunNum=5,State="Waiting",Pages=7,ClinicNum=2,
				DateTimeCreated=new DateTimeOffset(2026,12,12,9,0,0,TimeSpan.Zero),StatementNums=new List<long> { 1,2,3 } };
			string text=StatementRunText.GetMailingText(mailing,x => "CLN"+x);
			StringAssert.Contains(text,"CLN2");
			StringAssert.Contains(text,"3 statements");
			StringAssert.Contains(text,"7 pages");
			mailing.ClinicNum=null;
			Assert.IsFalse(StatementRunText.GetMailingText(mailing,x => "CLN"+x).Contains("CLN"));
		}
	}
}
