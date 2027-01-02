// SP-STMT (docs/specs/scheduled-processes-api.md, section 4): the statements area and aging through the OpenPMS API: the program's own business
// methods with the area routed, against the fake API's statements part (FakeStatementsApi). No database exists in this suite, so any direct database
// access by a routed method fails: the write guard. Also the adapter's mapping, the ETags, the runs and print batches, and the answers it turns into
// the program's messages. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.StatementsArea;
using B=OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class StatementsApiTests {
		private FakeApiServer _server=null!;
		private ApiTransport _transport=null!;
		private ApiSession _session=null!;
		private FakeStatementsApi Fake => _server.Statements!;

		[TestInitialize]
		public void TestInitialize() {
			_server=ApiTestKit.StartServer();
			_server.Statements=new FakeStatementsApi();
			_transport=ApiTestKit.CreateTransport(_server.Address,new List<string>());
			_session=ApiSession.Open(_transport,TimeProvider.System,7,ApiAuthMethod.Password,"WORKSTATION-1",null);
			ApiConnection.ETags.Clear();
			ApiStatements.FuncGetSessionOverride=() => _session;
			ApiRouting.FuncIsRoutedOverride=x => x==ApiArea.Statements;
		}

		[TestCleanup]
		public void TestCleanup() {
			ApiRouting.FuncIsRoutedOverride=null;
			ApiStatements.FuncGetSessionOverride=null;
			ApiStatements.FuncGetCapabilitiesOverride=null;
			ApiConnection.ETags.Clear();
			_transport.Dispose();
			_server.Dispose();
		}

		private static B.Statement NewStatement(long patNum) {
			return new B.Statement { PatNum=patNum,DateSent=new DateTime(2026,12,12),DateRangeFrom=new DateTime(2026,11,1),DateRangeTo=new DateTime(2026,12,12),
				Note="Thank you.",NoteBold="",Mode_=B.StatementMode.InPerson,HidePayment=false,SinglePatient=true,Intermingled=false,IsSent=false,
				StatementType=B.StmtType.NotSet,EmailSubject="",EmailBody="" };
		}

		#region Statements
		[TestMethod]
		public void Insert_Routed_CreateStatement_NumberAndComputedFiguresSetBack() {
			B.Statement statement=NewStatement(5001);
			long statementNum=B.Statements.Insert(statement);
			Assert.IsTrue(statementNum>0);
			Assert.AreEqual(statementNum,statement.StatementNum);
			Assert.AreEqual(125.50,statement.BalTotal,0.001,"The API computes the balance; the program takes it back.");
			Assert.IsTrue(statement.IsBalValid);
			Assert.AreEqual("POST /statements",Fake.ListRequests.Single());
			Statement statementApi=Fake.DictStatements[statementNum];
			Assert.AreEqual(5001L,statementApi.PatNum);
			Assert.AreEqual("InPerson",statementApi.Mode);
			Assert.AreEqual("Thank you.",statementApi.Note);
			Assert.AreEqual(new DateOnly(2026,11,1),statementApi.DateRangeFrom);
		}

		[TestMethod]
		public void Update_Routed_ReadsForTheETag_PutsWithIfMatch_NeverSendsDocNum() {
			long statementNum=Fake.Add(5002).StatementNum!.Value;
			B.Statement statement=ApiStatements.Get(statementNum);
			statement.Note="Second notice";
			statement.DocNum=999;//Only the document operations set it.
			Fake.ListRequests.Clear();
			B.Statements.Update(statement);
			CollectionAssert.AreEqual(new[] { "GET /statements/"+statementNum,"PUT /statements/"+statementNum },Fake.ListRequests);
			Assert.AreEqual("Second notice",Fake.DictStatements[statementNum].Note);
			Assert.AreEqual(0L,Fake.DictStatements[statementNum].DocNum??0,"DocNum is not sent.");
			Assert.IsFalse(Fake.ListBodies.Last().Item2.Contains("\"DocNum\"",StringComparison.Ordinal));
		}

		///<summary>"Since the balance was zero": the API works the first day out with the save, so no day is sent with it, and what it found comes back.</summary>
		[TestMethod]
		public void SinceBalZero_TheApiWorksOutTheFirstDay() {
			B.Statement statement=NewStatement(5006);
			ApiStatements.Create(statement,isSinceBalZero:true);
			string body=Fake.ListBodies.Last().Item2;
			Assert.IsTrue(body.Contains("\"IsSinceBalZero\":true",StringComparison.Ordinal));
			Assert.IsFalse(body.Contains("DateRangeFrom",StringComparison.Ordinal),"The API refuses both.");
			Fake.DictStatements[statement.StatementNum].DateRangeFrom=new DateOnly(2026,9,30);
			foreach(DateTime dateFrom in new[] { new DateTime(2026,11,1),DateTime.MinValue }) {
				statement.DateRangeFrom=dateFrom;
				ApiStatements.Update(statement,isSinceBalZero:true);
				body=Fake.ListBodies.Last().Item2;
				Assert.IsTrue(body.Contains("\"IsSinceBalZero\":true",StringComparison.Ordinal));
				Assert.IsFalse(body.Contains("DateRangeFrom",StringComparison.Ordinal));
			}
			statement.DateRangeFrom=new DateTime(2026,11,1);
			ApiStatements.Update(statement);
			Assert.IsFalse(Fake.ListBodies.Last().Item2.Contains("IsSinceBalZero",StringComparison.Ordinal));
		}

		[TestMethod]
		public void Update_WithOld_NothingChanged_NoRequest() {
			long statementNum=Fake.Add(5003).StatementNum!.Value;
			B.Statement statement=ApiStatements.Get(statementNum);
			Fake.ListRequests.Clear();
			Assert.IsFalse(B.Statements.Update(ApiStatements.Get(statementNum),statement));
			Assert.AreEqual(1,Fake.ListRequests.Count,"Only the read of this test.");
			B.Statement statementNew=ApiStatements.Get(statementNum);
			statementNew.IsSent=true;
			Assert.IsTrue(B.Statements.Update(statementNew,statement));
			Assert.IsTrue(Fake.DictStatements[statementNum].IsSent);
		}

		[TestMethod]
		public void MarkSent_Routed_UpdateStatement_SentAndDate() {
			long statementNum=Fake.Add(5004).StatementNum!.Value;
			B.Statements.MarkSent(statementNum,new DateTime(2026,12,11));
			Assert.IsTrue(Fake.DictStatements[statementNum].IsSent);
			Assert.AreEqual(new DateOnly(2026,12,11),Fake.DictStatements[statementNum].DateSent);
		}

		[TestMethod]
		public void DeleteStatements_Routed_DocumentsAndFrom_RefusalThrowsWithReason() {
			long statementNum1=Fake.Add(5005).StatementNum!.Value;
			long statementNum2=Fake.Add(5005).StatementNum!.Value;
			B.Statements.DeleteStatements(new List<B.Statement> { new B.Statement { StatementNum=statementNum1 } });
			B.Statements.DeleteStatements(new List<B.Statement> { new B.Statement { StatementNum=statementNum2 } },forceImageDelete:true,
				from:ApiStatements.FromAccountModule);
			Assert.AreEqual("WhenPermitted",Fake.ListDeletes[0].documents);
			Assert.AreEqual("StatementWindow",Fake.ListDeletes[0].from);
			Assert.AreEqual("Cancelled",Fake.ListDeletes[1].documents);
			Assert.AreEqual("AccountModule",Fake.ListDeletes[1].from);
			Assert.AreEqual(0,Fake.DictStatements.Count);
			long statementNum3=Fake.Add(5006).StatementNum!.Value;
			Fake.DictDeleteRefusals[statementNum3]="a_later_reason";
			ApplicationException ex=Assert.ThrowsExactly<ApplicationException>(
				() => B.Statements.DeleteStatements(new List<B.Statement> { new B.Statement { StatementNum=statementNum3 } }));
			StringAssert.EndsWith(ex.Message,": It could not be deleted.");
			foreach((string reason,string text) in new[] { ("on_a_sheet","Its stored copy is referenced by sheets."),
				("file_in_use","The file of its stored copy is open somewhere. Close it and try again."),("images_unavailable","The images folder cannot be reached. Try again later.") })
			{
				Fake.DictDeleteRefusals[statementNum3]=reason;
				ex=Assert.ThrowsExactly<ApplicationException>(() => B.Statements.DeleteAll(new List<long> { statementNum3 }));
				StringAssert.EndsWith(ex.Message,": "+text);
			}
		}

		[TestMethod]
		public void DeleteAll_Routed_BillingList_DocumentsNever_InChunks() {
			List<long> listStatementNums=Enumerable.Range(0,1500).Select(x => Fake.Add(6000+x).StatementNum!.Value).ToList();
			B.Statements.DeleteAll(listStatementNums);
			Assert.AreEqual(2,Fake.ListDeletes.Count,"At most 1000 a call.");
			Assert.AreEqual(1000,Fake.ListDeletes[0].statementNums.Count);
			Assert.IsTrue(Fake.ListDeletes.All(x => x.documents=="Never" && x.from=="BillingList"));
			Assert.AreEqual(0,Fake.DictStatements.Count);
		}

		///<summary>The Billing List is closed after a colleague sent one of its statements. An API older than getBillingList passes over UnsentOnly and would delete that one while the program takes it for left:
		///it is asked as before.</summary>
		[TestMethod]
		public void DeleteAllUnsent_LeavesASentOne_AndAsksOnlyAnApiThatKnowsHow() {
			long statementNumSent=Fake.Add(6101).StatementNum!.Value;
			long statementNumUnsent=Fake.Add(6102).StatementNum!.Value;
			Fake.DictStatements[statementNumSent].IsSent=true;
			SystemPart systemPart=FakeStatementsApi.MakePart();
			SystemCapabilities systemCapabilities=new SystemCapabilities { Parts=new List<SystemPart> { systemPart } };
			ApiStatements.FuncGetCapabilitiesOverride=() => systemCapabilities;
			systemPart.Resources[0].Operations.Remove("getBillingList");
			Assert.IsFalse(ApiStatements.IsUnsentOnlyServed(null));
			Assert.IsFalse(ApiStatements.IsUnsentOnlyServed(systemCapabilities));
			Assert.AreEqual(0,B.Statements.DeleteAllUnsent(new List<long> { 999999 }));
			Assert.IsNull(Fake.ListUnsentOnly.Single(),"not named to an older API");
			systemPart.Resources[0].Operations.Add("getBillingList");
			Assert.AreEqual(1,B.Statements.DeleteAllUnsent(new List<long> { statementNumSent,statementNumUnsent }));
			Assert.IsTrue(Fake.ListUnsentOnly.Last());
			Assert.AreEqual(statementNumSent,Fake.DictStatements.Keys.Single());
			Assert.AreEqual(("Never","BillingList"),(Fake.ListDeletes.Last().documents,Fake.ListDeletes.Last().from));
			Fake.DictDeleteRefusals[statementNumSent]="on_a_sheet";
			ApplicationException ex=Assert.ThrowsExactly<ApplicationException>(() => B.Statements.DeleteAllUnsent(new List<long> { statementNumSent }));
			StringAssert.EndsWith(ex.Message,"Its stored copy is referenced by sheets.");
			Assert.AreEqual(0,B.Statements.DeleteAllUnsent(new List<long>()));
		}

		///<summary>deleteStatements and sendStatements write their line themselves: one of the window's would be a second one.</summary>
		[TestMethod]
		public void BillingList_WritesOnlyTheLinesThatTheApiDoesNot() {
			Assert.AreEqual("",B.Statements.GetLogTextDeleteAllUnsent());
			ApiRouting.FuncIsRoutedOverride=x => false;
			Assert.AreEqual("Billing: Unsent statements were deleted.",B.Statements.GetLogTextDeleteAllUnsent());
			B.Statement statementMail=new B.Statement { Mode_=B.StatementMode.Mail };
			B.Statement statementElectronic=new B.Statement { Mode_=B.StatementMode.Electronic,DateRangeFrom=new DateTime(2026,1,1) };
			Assert.IsFalse(ApiStatements.IsAllDatesLogged(new[] { statementMail,statementElectronic }));
			statementElectronic.DateRangeFrom=DateTime.MinValue;
			Assert.IsTrue(ApiStatements.IsAllDatesLogged(new[] { statementMail,statementElectronic }));
		}

		[TestMethod]
		public void DetachDocFromStatements_Routed_DetachStatementDocument() {
			Statement statement=Fake.Add(5007);
			statement.DocNum=77;
			B.Statements.DetachDocFromStatements(77);
			CollectionAssert.AreEqual(new[] { 77L },Fake.ListDocsDetached);
			Assert.AreEqual(0L,statement.DocNum);
			Fake.ListRequests.Clear();
			B.Statements.DetachDocFromStatements(0);
			Assert.AreEqual(0,Fake.ListRequests.Count,"Nothing to detach for no document.");
		}

		[TestMethod]
		public void DirectWrites_Routed_Refused() {
			Assert.ThrowsExactly<InvalidOperationException>(() => B.Statements.InsertMany(new List<B.Statement> { NewStatement(5008) }));
			Assert.ThrowsExactly<InvalidOperationException>(() => B.Statements.AttachDoc(1,new B.Document { DocNum=2 }));
			Assert.ThrowsExactly<InvalidOperationException>(() => B.Statements.SyncStatementProdsForStatement(new System.Data.DataSet(),1,2));
			Assert.ThrowsExactly<InvalidOperationException>(() => B.StatementProds.SyncForMultipleStatements(new List<B.StatementData>()));
			Assert.AreEqual(0,Fake.ListRequests.Count);
		}

		[TestMethod]
		public void CreateLimitedStatement_Routed_OneCall_WithItsLinks() {
			B.Statement statement=B.Statements.CreateLimitedStatement(new List<long> { 5009,5010 },5009,new List<long> { 31 },new List<long> { 41 },
				new List<long> { 51 },new List<long> { 61,62 },superFamily:0,B.EnumLimitedCustomFamily.Family);
			Assert.IsTrue(statement.StatementNum>0);
			Assert.AreEqual(B.StmtType.LimitedStatement,statement.StatementType);
			Assert.AreEqual(B.EnumLimitedCustomFamily.Family,statement.LimitedCustomFamily);
			Assert.AreEqual("POST /statements/Limited",Fake.ListRequests.Single());
			string body=Fake.ListBodies.Single().Item2;
			StringAssert.Contains(body,"\"ProcNums\":[61,62]");
			StringAssert.Contains(body,"\"PatNums\":[5009,5010]");
		}

		[TestMethod]
		public void Documents_CreateAndDelete_AndPdf_FreshAsAsked() {
			long statementNum=Fake.Add(5011).StatementNum!.Value;
			B.Statement statement=ApiStatements.CreateDocument(statementNum,isIncludePatientLastName:false,isExcludeTransfers:false);
			Assert.AreNotEqual(0L,statement.DocNum);
			byte[] pdf=ApiStatements.GetPdf(statementNum,isFresh:true,isIncludePatientLastName:false,isExcludeTransfers:false);
			Assert.IsTrue(ApiStatements.IsPdf(pdf));
			StringAssert.Contains(Encoding.ASCII.GetString(pdf),"fresh=true");
			StringAssert.Contains(Fake.ListRequests.Last(),"Fresh=true");
			Fake.IsDocumentOnASheet=true;
			long docNum=statement.DocNum;
			ApiException exOnASheet=Assert.ThrowsExactly<ApiException>(() => ApiStatements.DeleteDocument(statementNum,docNum,
				x => x.DocNum==docNum ? new List<DateTime> { new DateTime(2026,3,2) } : new List<DateTime>()));
			Assert.AreEqual("Cannot delete image, it is referenced by sheets with the following dates:\r\n"+new DateTime(2026,3,2).ToShortDateString(),exOnASheet.Message);
			Fake.IsDocumentOnASheet=false;
			statement=ApiStatements.DeleteDocument(statementNum,docNum);
			Assert.AreEqual(0L,statement.DocNum);
			Fake.IsLayoutUnusable=true;
			ApiException ex=Assert.ThrowsExactly<ApiException>(() => ApiStatements.GetPdf(statementNum,false,false,false));
			Assert.AreEqual(422,ex.Status);
			Assert.IsFalse(ex.Message.Contains("Synthetic detail",StringComparison.Ordinal),"The problem's detail never reaches the user.");
		}

		///<summary>The account changed after the statement was made: the API ages before it draws, and the statement that the window holds takes the balances of its document. One family and a super family.
		///</summary>
		[TestMethod]
		public void Document_BringsTheBalancesOfTheAgingBeforeIt() {
			foreach(long superFamily in new long[] { 0,5030 }) {
				B.Statement statement=NewStatement(5030);
				statement.SuperFamily=superFamily;
				B.Statements.Insert(statement);
				Fake.DictBalancesNow[statement.StatementNum]=(180.25m,20);
				ApiStatements.CopyFiled(ApiStatements.CreateDocument(statement.StatementNum,false,false),statement);
				Assert.AreEqual(180.25,statement.BalTotal,0.001);
				Assert.AreEqual(20,statement.InsEst,0.001);
				Assert.AreEqual(180.25m,Fake.DictStatements[statement.StatementNum].BalTotal,"The row that the e-mail's [StatementBalance] is read from.");
				Assert.AreNotEqual(0L,statement.DocNum);
				Assert.AreEqual(new DateTime(2026,12,12),statement.DateSent);
			}
		}

		[TestMethod]
		public void AgingUnavailable_NoStatement_TheApisOwnWordsAreShown() {
			const string TITLE="The balances of this account cannot be calculated now, so no statement was made. Try again in a minute.";
			Fake.TitleAgingUnavailable=TITLE;
			B.Statement statement=NewStatement(5031);
			ApiException ex=Assert.ThrowsExactly<ApiException>(() => B.Statements.Insert(statement));
			Assert.AreEqual(503,ex.Status);
			Assert.AreEqual("aging_unavailable",ex.Code);
			Assert.AreEqual(TITLE,ex.Message);
			Assert.AreEqual(0L,statement.StatementNum);
			Assert.AreEqual(0,Fake.DictStatements.Count);
			long statementNum=Fake.Add(5031).StatementNum!.Value;
			ex=Assert.ThrowsExactly<ApiException>(() => ApiStatements.CreateDocument(statementNum,false,false));
			Assert.AreEqual(TITLE,ex.Message);
		}
		#endregion Statements

		#region Late charges, e-bills, dunning
		[TestMethod]
		public void LateCharges_SetAndClear_Routed() {
			B.StatementProds.UpdateLateChargeAdjNumForMany(900,new List<long> { 1,2 },new List<long>(),null!,new DateTime(2026,12,1));
			SetStatementProdsLateChargeRequest request=Fake.ListLateChargesSet.Single();
			Assert.AreEqual(900L,request.AdjNum);
			CollectionAssert.AreEqual(new[] { 1L,2L },request.ProcNums);
			Assert.AreEqual(new DateOnly(2026,12,1),request.DateMax);
			B.StatementProds.UpdateLateChargeAdjNumForMany(0,900,901);
			CollectionAssert.AreEqual(new[] { 900L,901L },Fake.ListLateChargesCleared);
			Assert.ThrowsExactly<InvalidOperationException>(() => B.StatementProds.UpdateLateChargeAdjNumForMany(902,900));
		}

		[TestMethod]
		public void Ebills_Sync_CreatesUpdatesDeletes_CredentialsOnlyThroughTheirOperation() {
			List<B.Ebill> listOld=new List<B.Ebill>();
			B.Ebill ebillDefault=new B.Ebill { ClinicNum=0,ClientAcctNumber="ACCT-1",PracticeAddress=B.EbillAddress.PracticePhysical,
				RemitAddress=B.EbillAddress.PracticeBilling,ElectUserName="should-not-be-sent",ElectPassword="should-not-be-sent" };
			Assert.IsTrue(B.Ebills.Sync(new List<B.Ebill> { ebillDefault },listOld));
			Assert.AreNotEqual(0L,ebillDefault.EbillNum);
			Assert.IsFalse(Fake.ListBodies.Any(x => x.Item2.Contains("should-not-be-sent",StringComparison.Ordinal)),"The sign-in never goes with the row.");
			B.Ebill ebillOld=ebillDefault.Copy();
			B.Ebill ebillNew=ebillDefault.Copy();
			ebillNew.ClientAcctNumber="ACCT-2";
			Assert.IsTrue(B.Ebills.Sync(new List<B.Ebill> { ebillNew },new List<B.Ebill> { ebillOld }));
			Assert.AreEqual("ACCT-2",Fake.DictEbills[ebillDefault.EbillNum].ClientAcctNumber);
			Assert.IsFalse(B.Ebills.Sync(new List<B.Ebill> { ebillNew },new List<B.Ebill> { ebillNew.Copy() }),"Nothing changed.");
			ApiStatements.SetEbillCredentials(ebillDefault.EbillNum,"office-user","synthetic-secret");
			Assert.IsTrue(Fake.DictEbills[ebillDefault.EbillNum].HasCredentials);
			Assert.IsTrue(ApiStatements.ListEbills().Single().HasCredentials);
			Assert.IsTrue(B.Ebills.Sync(new List<B.Ebill>(),new List<B.Ebill> { ebillNew }));
			Assert.AreEqual(0,Fake.DictEbills.Count);
		}

		///<summary>LOST-CHANGES: two people with Electronic Billing open. The accounts are saved one after the other, so what was saved before a refusal is not saved again.</summary>
		[TestMethod]
		public void Ebills_WhatSomebodyElseChanged_Stays_OrIsSaidWithItsClinic_AndNothingIsAddedTwice() {
			B.Ebill NewEbill(long clinicNum,string account) => new B.Ebill { ClinicNum=clinicNum,ClientAcctNumber=account,PracticeAddress=B.EbillAddress.PracticePhysical,RemitAddress=B.EbillAddress.PracticeBilling };
			List<B.Ebill> listOld=new List<B.Ebill>();
			List<B.Ebill> listNew=new List<B.Ebill> { NewEbill(0,"ACCT-1"),NewEbill(3,"ACCT-3") };
			Assert.IsTrue(B.Ebills.Sync(listNew,listOld));
			Assert.IsFalse(B.Ebills.Sync(listNew,listOld),"Save again has nothing to do.");
			Assert.AreEqual(2,Fake.DictEbills.Count);
			Ebill ebillStored=Fake.DictEbills[listNew[1].EbillNum];
			ebillStored.RemitAddress="ClinicBilling";
			listNew[1].ClientAcctNumber="ACCT-33";
			Assert.IsTrue(B.Ebills.Sync(listNew,listOld));
			Assert.AreEqual(("ACCT-33","ClinicBilling"),(ebillStored.ClientAcctNumber,ebillStored.RemitAddress),"Theirs stays.");
			//Both change the same, and a clinic is added in the same Save.
			ebillStored.ClientAcctNumber="ACCT-9";
			listNew[1].ClientAcctNumber="ACCT-34";
			listNew.Insert(0,NewEbill(4,"ACCT-4"));
			OpenPmsDentalBusiness.Api.Rows.ApiFieldsChangedException ex=Assert.ThrowsExactly<OpenPmsDentalBusiness.Api.Rows.ApiFieldsChangedException>(() => B.Ebills.Sync(listNew,listOld));
			Assert.AreEqual("ClinicNum=3,ClientAcctNumber=ACCT-9",string.Join(",",ex.Stored.Select(x => x.Key+"="+x.Value)));
			Assert.AreEqual("ACCT-9",ebillStored.ClientAcctNumber);
			ex.Accept();
			Assert.IsTrue(B.Ebills.Sync(listNew,listOld));
			Assert.AreEqual("ACCT-34",ebillStored.ClientAcctNumber);
			Assert.AreEqual(3,Fake.DictEbills.Count,"The new clinic's account is there once.");
		}

		///<summary>A kept sign-in could not be taken away: blank boxes keep it.</summary>
		[TestMethod]
		public void Ebill_SignIn_IsTypedKeptAndRemoved() {
			B.Ebill ebill=new B.Ebill { ClinicNum=0,ClientAcctNumber="ACCT-1",PracticeAddress=B.EbillAddress.PracticePhysical,RemitAddress=B.EbillAddress.PracticeBilling };
			B.Ebills.Sync(new List<B.Ebill> { ebill },new List<B.Ebill>());
			B.EbillSignIns ebillSignIns=new B.EbillSignIns(new long[0]);
			ebillSignIns.SetTyped(ebill,"office-user","synthetic-secret");
			Assert.AreEqual(("office-user","synthetic-secret"),ebillSignIns.GetTyped(ebill));
			ebillSignIns.Save();
			Assert.IsTrue(Fake.DictEbills[ebill.EbillNum].HasCredentials);
			int count=Fake.ListBodies.Count;
			ebillSignIns=new B.EbillSignIns(new[] { ebill.EbillNum });//the window opened again
			ebillSignIns.SetTyped(ebill,"","");
			ebillSignIns.Save();
			Assert.AreEqual(count,Fake.ListBodies.Count,"Blank boxes keep it, and nothing is sent.");
			Assert.IsTrue(ebillSignIns.IsKept(ebill));
			ebillSignIns.Remove(ebill);
			Assert.IsTrue(ebillSignIns.IsRemoved(ebill));
			ebillSignIns.SetTyped(ebill,"","");//Save reads the boxes, which are blank
			ebillSignIns.Save();
			System.Text.Json.Nodes.JsonObject jsonObject=System.Text.Json.Nodes.JsonNode.Parse(Fake.ListBodies.Last().Item2)!.AsObject();
			CollectionAssert.AreEquivalent(new[] { "UserName","Password" },jsonObject.Select(x => x.Key).ToList(),"Both by name: an empty body is refused.");
			Assert.IsTrue(jsonObject.All(x => x.Value==null));
			Assert.IsFalse(Fake.DictEbills[ebill.EbillNum].HasCredentials);
			Assert.IsFalse(ebillSignIns.IsKept(ebill));
			ebillSignIns.Remove(new B.Ebill());
			ebillSignIns.Save();
			Assert.AreEqual(count+1,Fake.ListBodies.Count,"A row that has none has nothing to remove.");
		}

		[TestMethod]
		public void Dunnings_InsertUpdateDelete_Routed() {
			B.Dunning dunning=new B.Dunning { DunMessage="Please pay.",BillingType=0,AgeAccount=30,InsIsPending=B.YN.Unknown,MessageBold="",
				EmailSubject="",EmailBody="",ClinicNum=0 };
			long dunningNum=B.Dunnings.Insert(dunning);
			Assert.AreEqual(dunningNum,dunning.DunningNum);
			B.Dunning dunningOld=dunning.Copy();
			dunning.DunMessage="Please pay soon.";
			B.Dunnings.Update(dunning,dunningOld);
			Assert.AreEqual("Please pay soon.",Fake.DictDunnings[dunningNum].DunMessage);
			B.Dunnings.Delete(dunning);
			Assert.AreEqual(0,Fake.DictDunnings.Count);
		}
		#endregion Late charges, e-bills, dunning

		#region Aging
		[TestMethod]
		public void ComputeAging_OneFamily_UpdateAccountAging_SeveralUpdateFamiliesAging_AllRefused() {
			B.Ledgers.ComputeAging(5012,DateTime.Today);
			Assert.AreEqual("POST /accountmodules/5012/Aging",Fake.ListRequests.Single());
			B.Ledgers.ComputeAging(new List<long> { 5013,5014 },DateTime.Today);
			Assert.AreEqual("POST /accountmodules/Aging",Fake.ListRequests.Last());
			CollectionAssert.AreEqual(new[] { 5012L,5013L,5014L },Fake.ListPatNumsAged);
			Fake.HashSetAgingFails.Add(5015);
			Assert.ThrowsExactly<ApplicationException>(() => B.Ledgers.ComputeAging(new List<long> { 5015,5016 },DateTime.Today));
			Assert.ThrowsExactly<InvalidOperationException>(() => B.Ledgers.ComputeAging(0,DateTime.Today),"All families: the Aging job's run.");
		}

		[TestMethod]
		public void StartAging_EachWhen() {
			//Not run today: every kind starts it.
			AccountModuleAgingRun? run=ApiStatements.StartAging(AgingRunWhen.AskWhenDoneToday,x => throw new AssertFailedException("Not asked."));
			Assert.IsNotNull(run);
			Assert.AreEqual("Running",run.State);
			run=ApiStatements.WaitForAgingRun(run,null,TimeSpan.FromMilliseconds(1),CancellationToken.None);
			Assert.AreEqual("Succeeded",run.State);
			Assert.AreEqual("",ApiStatements.GetAgingRunFailureText(run));
			Assert.AreEqual(1,Fake.CountAgingRuns);
			//Done today: on load nothing to do; asked "Run anyway?" No: nothing, Yes: runs with Force; Always: runs with Force.
			Assert.IsNull(ApiStatements.StartAging(AgingRunWhen.SkipWhenDoneToday,x => throw new AssertFailedException("Not asked.")));
			DateOnly? dateAsked=null;
			Assert.IsNull(ApiStatements.StartAging(AgingRunWhen.AskWhenDoneToday,x => { dateAsked=x; return false; }));
			Assert.AreEqual(new DateOnly(2026,12,12),dateAsked);
			Assert.AreEqual(1,Fake.CountAgingRuns);
			run=ApiStatements.StartAging(AgingRunWhen.AskWhenDoneToday,x => true);
			Assert.AreEqual(2,Fake.CountAgingRuns);
			ApiStatements.WaitForAgingRun(run!,null,TimeSpan.FromMilliseconds(1),CancellationToken.None);
			ApiStatements.StartAging(AgingRunWhen.Always,x => throw new AssertFailedException("Not asked."));
			Assert.AreEqual(3,Fake.CountAgingRuns);
			StringAssert.Contains(Fake.ListBodies.Last(x => x.Item1=="POST /accountmodules/RunAging").Item2,"\"Force\":true");
		}

		[TestMethod]
		public void WaitForAgingRun_ProgressEachPoll_CancelStopsWaitingOnly() {
			AccountModuleAgingRun run=ApiStatements.RunAging(isForce:false);
			List<int> listDone=new List<int>();
			Fake.AgingPollsToEnd=3;
			run=ApiStatements.WaitForAgingRun(run,x => listDone.Add(x.FamiliesDone),TimeSpan.FromMilliseconds(1),CancellationToken.None);
			CollectionAssert.AreEqual(new[] { 0,2,4,4 },listDone);
			run=ApiStatements.RunAging(isForce:true);
			using CancellationTokenSource cancellationTokenSource=new CancellationTokenSource();
			cancellationTokenSource.Cancel();
			run=ApiStatements.WaitForAgingRun(run,null,TimeSpan.FromMilliseconds(1),cancellationTokenSource.Token);
			Assert.AreEqual("Running",run.State,"The program stops waiting; the API's run goes on.");
			Assert.IsFalse(Fake.ListRequests.Any(x => x.Contains("Cancel",StringComparison.Ordinal)));
		}

		[TestMethod]
		public void AgingRunFailureText_EachState() {
			Assert.AreEqual("",ApiStatements.GetAgingRunFailureText(new AccountModuleAgingRun { State="Succeeded" }));
			StringAssert.Contains(ApiStatements.GetAgingRunFailureText(new AccountModuleAgingRun { State="PartlySucceeded" }),"some families");
			StringAssert.Contains(ApiStatements.GetAgingRunFailureText(new AccountModuleAgingRun { State="Failed" }),"failed");
			StringAssert.Contains(ApiStatements.GetAgingRunFailureText(new AccountModuleAgingRun { State="Cancelled" }),"cancelled");
		}

		[TestMethod]
		public void PaysplitsOtherFamilies_Routed_UpdateFamiliesAging_FailureIsTheMessage() {
			//Patients.GetFamily and GetGuarantorsForPatNums read the database, which this suite has none of; the routed branch is reached from the
			//guarantors, so it is checked through ComputeAging's list form above and the adapter here.
			CollectionAssert.AreEqual(new List<long>(),ApiStatements.UpdateFamiliesAging(new List<long> { 5017,5017,0 }));
			Assert.AreEqual(1,Fake.ListBodies.Count(x => x.Item1=="POST /accountmodules/Aging"));
			StringAssert.Contains(Fake.ListBodies.Last().Item2,"[5017]");
		}
		#endregion Aging

		#region The Account's statement, receipt and walkout (StatementMaker)
		private static StatementMaker MakeReceipt(bool isPdfNeeded=true) {
			B.Statement statement=NewStatement(5041);
			statement.IsSent=true;
			statement.IsReceipt=true;
			return new StatementMaker(statement,isSinceBalZero:false,isPdfNeeded);
		}

		private void AssertTakenBack() {
			Assert.AreEqual(0,Fake.DictStatements.Count,"Nobody got it: it does not stay in the account as sent.");
			(List<long> statementNums,string documents,string from)=Fake.ListDeletes.Single();
			Assert.AreEqual((1,ApiStatements.DocumentsCancelled,ApiStatements.FromAccountModule),(statementNums.Count,documents,from));
		}

		[TestMethod]
		public void Receipt_IsMadeAndDrawn() {
			StatementMaker statementMaker=MakeReceipt();
			statementMaker.Make(CancellationToken.None);
			Assert.IsTrue(ApiStatements.IsPdf(statementMaker.Pdf!));
			Assert.AreEqual("",statementMaker.GetLeftText());
			Assert.IsTrue(Fake.DictStatements.Single().Value.DocNum>0);
			Assert.AreEqual(0,Fake.ListDeletes.Count);
			statementMaker=MakeReceipt(isPdfNeeded:false);
			statementMaker.Make(CancellationToken.None);
			Assert.IsNull(statementMaker.Pdf);
		}

		[TestMethod]
		public void Receipt_ThatCannotBeDrawn_IsDeletedAgain() {
			foreach(bool isPdf in new[] { false,true }) {
				Fake.ListDeletes.Clear();
				Fake.HashSetForbidden.Clear();
				Fake.IsLayoutUnusable=isPdf;
				if(!isPdf) {
					Fake.HashSetForbidden.Add("createStatementDocument");
				}
				StatementMaker statementMaker=MakeReceipt();
				ApiException apiException=Assert.Throws<ApiException>(() => statementMaker.Make(CancellationToken.None));
				Assert.AreEqual(isPdf ? 422 : 403,apiException.Status);
				Assert.AreEqual("",statementMaker.GetLeftText());
				AssertTakenBack();
			}
		}

		[TestMethod]
		public async System.Threading.Tasks.Task Receipt_ThatIsCancelled_IsDeletedAgain_AlsoAfterItsLastStep() {
			using CancellationTokenSource cancellationTokenSource=new CancellationTokenSource();
			cancellationTokenSource.Cancel();
			StatementMaker statementMaker=MakeReceipt();
			Assert.ThrowsExactly<OperationCanceledException>(() => statementMaker.Make(cancellationTokenSource.Token));
			AssertTakenBack();
			Fake.ListDeletes.Clear();
			statementMaker=MakeReceipt();
			statementMaker.Make(CancellationToken.None);
			await statementMaker.EndAfterCancelAsync();
			statementMaker.TakeBack();
			AssertTakenBack();
			Assert.AreEqual("",statementMaker.GetLeftText());
		}

		[TestMethod]
		public async System.Threading.Tasks.Task Receipt_ThatCannotBeDeletedAgain_IsSaid_AndSoIsOneThatNobodyAnswered() {
			Fake.HashSetForbidden.Add("createStatementDocument");
			Fake.HashSetForbidden.Add("deleteStatements");
			StatementMaker statementMaker=MakeReceipt();
			ApiException apiException=Assert.Throws<ApiException>(() => statementMaker.Make(CancellationToken.None));
			Assert.AreEqual(403,apiException.Status);
			StringAssert.Contains(statementMaker.GetLeftText(),"could not be deleted again");
			Assert.AreEqual(1,Fake.DictStatements.Count);
			Fake.HashSetForbidden.Clear();
			Fake.DictNoAnswers["createStatement"]=100;
			statementMaker=MakeReceipt();
			Assert.ThrowsExactly<ApiUnavailableException>(() => statementMaker.Make(CancellationToken.None));
			await statementMaker.EndAfterCancelAsync();
			StringAssert.Contains(statementMaker.GetLeftText(),"Look there before you make it again.");
			Assert.AreEqual(0,Fake.ListDeletes.Count);
		}
		#endregion The Account's statement, receipt and walkout (StatementMaker)

		#region Statement runs and print batches
		[TestMethod]
		public void SendRun_PollsToTheEnd_MailInAPrintBatch_SkippedListed() {
			long statementMail=Fake.Add(5018,"Mail").StatementNum!.Value;
			long statementEmail=Fake.Add(5019,"Email").StatementNum!.Value;
			long statementSkipped=Fake.Add(5020,"Email").StatementNum!.Value;
			Fake.DictSendSkips[statementSkipped]="NoEmailAddress";
			WorkflowStatementRun run=ApiStatements.SendStatements(new List<long> { statementMail,statementEmail,statementSkipped });
			Assert.AreEqual("Running",run.State);
			List<int> listDone=new List<int>();
			run=ApiStatements.WaitForRun(run,x => listDone.Add(x.StatementsDone),TimeSpan.FromMilliseconds(1),CancellationToken.None);
			Assert.AreEqual("PartlySucceeded",run.State);
			Assert.AreEqual(1,run.Printed);
			Assert.AreEqual(1,run.Emailed);
			Assert.AreEqual(statementSkipped,run.Skipped.Single().StatementNum);
			Assert.IsTrue(listDone.Count>=2);
			WorkflowStatementMailing mailing=ApiStatements.GetMailing(run.MailingNum!.Value);
			CollectionAssert.AreEqual(new[] { statementMail },mailing.StatementNums);
			Assert.AreEqual(mailing.MailingNum,ApiStatements.ListMailingsWaiting().Single().MailingNum);
			byte[] pdf=ApiStatements.GetMailingDocument(mailing.MailingNum);
			Assert.IsTrue(ApiStatements.IsPdf(pdf));
			byte[] pdfOne=ApiStatements.GetMailingDocument(mailing.MailingNum,new List<long> { statementMail });
			StringAssert.Contains(Encoding.ASCII.GetString(pdfOne),"statements "+statementMail);
			ApiStatements.MarkMailingPrinted(mailing.MailingNum);
			Assert.IsTrue(Fake.DictStatements[statementMail].IsSent);
			Assert.AreEqual(0,ApiStatements.ListMailingsWaiting().Count(x => x.State=="Waiting"));
		}

		[TestMethod]
		public void SendRun_Cancelled_AsksTheApiOnce_ReturnsTheRun() {
			long statementNum=Fake.Add(5021,"Email").StatementNum!.Value;
			Fake.RunPollsToEnd=100;
			WorkflowStatementRun run=ApiStatements.SendStatements(new List<long> { statementNum });
			using CancellationTokenSource cancellationTokenSource=new CancellationTokenSource();
			cancellationTokenSource.Cancel();
			run=ApiStatements.WaitForRun(run,null,TimeSpan.FromMilliseconds(1),cancellationTokenSource.Token);
			Assert.AreEqual("Cancelled",run.State);
			CollectionAssert.AreEqual(new[] { run.RunNum },Fake.ListRunsCancelled);
		}

		///<summary>What the progress window does when staff press Cancel as it shows a new count: the report stops the action with this exception. The run went on, and the program said that it had not started.</summary>
		[TestMethod]
		public void SendRun_CancelledInItsProgressReport_IsCancelledInTheApiToo() {
			Fake.RunPollsToEnd=100;
			WorkflowStatementRun run=ApiStatements.SendStatements(new List<long> { Fake.Add(5031,"Email").StatementNum!.Value });
			int countReports=0;
			run=ApiStatements.WaitForRun(run,x => {
				if(++countReports==2) {
					throw new OperationCanceledException();
				}
			},TimeSpan.FromMilliseconds(1),CancellationToken.None);
			Assert.AreEqual("Cancelled",run.State);
			Assert.AreEqual(2,countReports);
			CollectionAssert.AreEqual(new[] { run.RunNum },Fake.ListRunsCancelled);
		}

		[TestMethod]
		public void SendRun_ACancelWithoutAnAnswer_IsAskedAgain() {
			Fake.RunPollsToEnd=100;
			WorkflowStatementRun run=ApiStatements.SendStatements(new List<long> { Fake.Add(5032,"Email").StatementNum!.Value });
			Fake.DictNoAnswers["cancelWorkflowRun"]=6;
			using CancellationTokenSource cancellationTokenSource=new CancellationTokenSource();
			cancellationTokenSource.Cancel();
			run=ApiStatements.WaitForRun(run,null,TimeSpan.FromMilliseconds(1),cancellationTokenSource.Token);
			Assert.AreEqual("Cancelled",run.State);
			Assert.AreEqual(0,Fake.DictNoAnswers["cancelWorkflowRun"]);
		}

		///<summary>The API refuses the cancel then (409). Staff read that the run could not be cancelled, and its results were lost.</summary>
		[TestMethod]
		public void SendRun_ThatEndedJustBeforeTheCancel_IsReturnedWithItsResults() {
			WorkflowStatementRun run=ApiStatements.SendStatements(new List<long> { Fake.Add(5034,"Mail").StatementNum!.Value });
			Fake.RunPollsToEnd=1;
			ApiStatements.GetStatementRun(run.RunNum);
			using CancellationTokenSource cancellationTokenSource=new CancellationTokenSource();
			cancellationTokenSource.Cancel();
			run=ApiStatements.WaitForRun(new WorkflowStatementRun { RunNum=run.RunNum,State="Running" },null,TimeSpan.FromMilliseconds(1),cancellationTokenSource.Token);
			Assert.AreEqual("Succeeded",run.State);
			Assert.IsNotNull(run.MailingNum);
		}

		[TestMethod]
		public void PrintBatches_OfEveryPage() {
			for(long mailingNum=1;mailingNum<=5;mailingNum++) {
				Fake.DictMailings[mailingNum]=new WorkflowStatementMailing { MailingNum=mailingNum,State="Waiting" };
			}
			Fake.MailingsPerPage=2;
			CollectionAssert.AreEqual(new long[] { 5,4,3,2,1 },ApiStatements.ListMailingsWaiting().Select(x => x.MailingNum).ToArray());
			Assert.AreEqual(3,Fake.ListRequests.Count);
		}

		///<summary>One read without an answer ended the watching, and nobody was told of the statements to print.</summary>
		[TestMethod]
		public void SendRun_ReadsWithoutAnAnswer_AreAskedAgain_ToTheEnd() {
			WorkflowStatementRun run=ApiStatements.SendStatements(new List<long> { Fake.Add(5033,"Mail").StatementNum!.Value });
			Fake.RunPollsToEnd=12;
			Fake.DictNoAnswers["getStatementRun"]=8;
			run=ApiStatements.WaitForRun(run,null,TimeSpan.FromMilliseconds(1),CancellationToken.None);
			Assert.AreEqual("Succeeded",run.State);
			Assert.IsNotNull(run.MailingNum);
			Assert.AreEqual(0,Fake.DictNoAnswers["getStatementRun"]);
			Assert.AreEqual(0,Fake.ListRunsCancelled.Count);
		}

		[TestMethod]
		public void CreateRun_StatementsMade_ElectronicFileSaved() {
			Fake.ListToBill.Add((5022,"Electronic"));
			Fake.ListToBill.Add((5023,"Mail"));
			WorkflowStatementRun run=ApiStatements.CreateBillingStatements(new WorkflowStatementBillingOptions());
			run=ApiStatements.WaitForRun(run,null,TimeSpan.FromMilliseconds(1),CancellationToken.None);
			Assert.AreEqual("Succeeded",run.State);
			Assert.AreEqual(2,run.StatementNumsCreated.Count);
			Fake.IsElectronicToFile=true;
			WorkflowStatementRun runSend=ApiStatements.SendStatements(new List<long> { run.StatementNumsCreated[0] });
			runSend=ApiStatements.WaitForRun(runSend,null,TimeSpan.FromMilliseconds(1),CancellationToken.None);
			WorkflowStatementRunFilesItem file=runSend.Files.Single();
			byte[] xml=ApiStatements.GetRunFile(runSend.RunNum,file.FileNum);
			StringAssert.StartsWith(Encoding.UTF8.GetString(xml),"<EISStatementFile");
		}

		[TestMethod]
		public void SendStatements_None_OrTooMany_Refused() {
			Assert.ThrowsExactly<ArgumentException>(() => ApiStatements.SendStatements(new List<long>()));
			Assert.ThrowsExactly<ArgumentException>(() => ApiStatements.SendStatements(Enumerable.Range(1,10001).Select(x => (long)x).ToList()));
			Assert.AreEqual(0,Fake.ListRequests.Count);
		}

		[TestMethod]
		public void MailingKey_IsStablePerMailingAndAction() {
			Assert.AreEqual(ApiStatements.MakeMailingKey(12,"print"),ApiStatements.MakeMailingKey(12,"print"));
			Assert.AreNotEqual(ApiStatements.MakeMailingKey(12,"print"),ApiStatements.MakeMailingKey(13,"print"));
		}
		#endregion Statement runs and print batches

		#region Not served
		[TestMethod]
		public void NotServed_WritesRefused_WithTheAreasMessage() {
			ApiRouting.FuncIsRoutedOverride=null;
			//With no API address on this computer, the routed area refuses rather than writing to a database.
			ApiAreaUnavailableException ex=Assert.ThrowsExactly<ApiAreaUnavailableException>(() => B.Statements.Insert(NewStatement(5024)));
			StringAssert.StartsWith(ex.Message,"Open PMS uses the OpenPMS API for the statements area (statements and aging)");
			Assert.ThrowsExactly<ApiAreaUnavailableException>(() => B.Ledgers.ComputeAging(5024,DateTime.Today));
			Assert.AreEqual(0,Fake.ListRequests.Count);
		}
		#endregion Not served
	}
}
