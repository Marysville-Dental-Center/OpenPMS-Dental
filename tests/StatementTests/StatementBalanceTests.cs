// SP-STMT (docs/port-notes/SP-STMT.md, "The balance on a statement's row"): the row of a statement has the balances of the account after the aging that comes before the statement is drawn, so that
// [StatementBalance] in the e-mail, the statement attached and the row name the same amount. The direct way, on a scratch database with synthetic patients; the routed way is
// OpenPmsApiTests.StatementsApiTests. Skipped (inconclusive) when the local MariaDB does not answer.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.IO;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;

namespace StatementTests {
	[TestClass]
	public class StatementBalanceTests {
		private static readonly string DB_NAME=TestDb.ScratchName("balance");
		private static string? _skipReason;

		[ClassInitialize]
		public static void ClassInitialize(TestContext testContext) {
			OpenPmsDentalBusiness.Api.ApiRouting.FuncIsRoutedOverride=x => false;
			_skipReason=TestDb.GetSkipReason();
			if(_skipReason!=null) {
				return;
			}
			TestDb.DropStaleScratchDatabases();
			TestDb.CreateMigrated(DB_NAME);
		}

		[ClassCleanup]
		public static void ClassCleanup() {
			if(_skipReason==null) {
				TestDb.Drop(DB_NAME);
			}
		}

		[TestInitialize]
		public void TestInitialize() {
			if(_skipReason!=null) {
				Assert.Inconclusive(_skipReason);
			}
			TestDb.Connect(DB_NAME);
			Security.CurUser=Security.CurUser??new Userod();
			SetPref(false);
		}

		#region Helpers
		private static void SetPref(bool isInsNotSubtracted) {
			Prefs.UpdateBool(PrefName.BalancesDontSubtractIns,isInsNotSubtracted);
			Cache.Refresh(InvalidType.Prefs);
		}

		///<summary>A made-up guarantor who owed amountAged at the last aging and has had amountSince charged after it.</summary>
		private static Patient CreateGuarantor(string lName,double amountAged,double amountSince,long superFamily=0,bool hasSuperBilling=false) {
			Patient patient=new Patient { LName=lName,FName="Synthetic",PatStatus=PatientStatus.Patient,Address="1 Test Street",City="Testville",State="OR",Zip="97000",
				BillingType=PrefC.GetLong(PrefName.PracticeDefaultBillType),Birthdate=new DateTime(1980,1,1),Email=lName+Guid.NewGuid().ToString("N")+"@example.com" };
			patient.PatNum=OpenPmsDentalBusiness.Crud.PatientCrud.Insert(patient);
			Patient patientOld=patient.Copy();
			patient.Guarantor=patient.PatNum;
			patient.SuperFamily=superFamily==-1 ? patient.PatNum : superFamily;//-1: the head
			patient.HasSuperBilling=hasSuperBilling;
			OpenPmsDentalBusiness.Crud.PatientCrud.Update(patient,patientOld);
			InsertAdjustment(patient.PatNum,amountAged,0);
			Ledgers.ComputeAging(patient.PatNum,DateTime.Today);
			InsertAdjustment(patient.PatNum,amountSince,0);
			Assert.AreEqual(amountAged,Patients.GetPat(patient.PatNum).BalTotal,0.001,"The stored aging is older than the last charge.");
			return patient;
		}

		private static long InsertAdjustment(long patNum,double amount,long statementNum) {
			return OpenPmsDentalBusiness.Crud.AdjustmentCrud.Insert(new Adjustment { PatNum=patNum,AdjAmt=amount,AdjDate=DateTime.Today,ProcDate=DateTime.Today,DateEntry=DateTime.Today,
				AdjType=Defs.GetDefsForCategory(DefCat.AdjTypes,true).First().DefNum,StatementNum=statementNum });
		}

		private static Statement NewStatement(long patNum,long superFamily=0) {
			return new Statement { PatNum=patNum,SuperFamily=superFamily,DateSent=DateTime.Today,DateRangeFrom=DateTime.MinValue,DateRangeTo=DateTime.Today,Mode_=StatementMode.Email,
				Intermingled=superFamily==0,StatementType=StmtType.NotSet,Note="",NoteBold="" };
		}

		///<summary>What [StatementBalance] and [StatementInsuranceEst] become in the statement's e-mail.</summary>
		private static string GetEmailText(Statement statement,bool isExcludeTransfers=false) {
			statement.EmailSubject="Statement";
			statement.EmailBody="[StatementBalance] and [StatementInsuranceEst]";
			return Statements.GetEmailMessageForStatement(statement,Patients.GetPat(statement.PatNum),new EmailAddress { SenderAddress="office@example.com",EmailUsername="office@example.com" },isExcludeTransfers).BodyText;
		}

		///<summary>The total that the statement itself shows, drawn from its layout as the program does.</summary>
		private static string GetTotalShown(Statement statement,string fieldName="totalValue",bool isExcludeTransfers=false) {
			DataSet dataSet=statement.SuperFamily!=0 ? AccountModules.GetSuperFamAccount(statement,isComputeAging:false,doExcludeTxfrs:isExcludeTransfers)
				: AccountModules.GetAccount(Statements.GetPatNumForGetAccount(statement),statement,isComputeAging:false,doExcludeTxfrs:isExcludeTransfers);
			Sheet sheet=SheetUtil.CreateSheet(SheetUtil.GetStatementSheetDef(statement),statement.PatNum,statement.HidePayment);
			sheet.Parameters.Add(new SheetParameter(true,"Statement") { ParamValue=statement });
			SheetFiller.FillFields(sheet,dataSet,statement);
			SheetField? sheetField=sheet.SheetFields.FirstOrDefault(x => x.FieldName==fieldName);
			if(sheetField==null) {//not on this layout
				sheetField=new SheetField { FieldType=SheetFieldType.OutputText,FieldName=fieldName };
				sheet.SheetFields=new List<SheetField> { sheetField };
				SheetFiller.FillFields(sheet,dataSet,statement);
			}
			return sheetField.FieldValue;
		}

		private static void AssertOneAmount(double amount,Statement statement) {
			Assert.AreEqual(amount,Statements.GetStatement(statement.StatementNum).BalTotal,0.001,"The row.");
			Assert.IsTrue(statement.IsBalValid);
			Assert.AreEqual(amount.ToString("c",CultureInfo.CurrentCulture),GetTotalShown(statement),"The statement.");
			Assert.AreEqual(amount.ToString("0.00",CultureInfo.CurrentCulture)+" and 0.00",GetEmailText(statement),"The e-mail.");
		}
		#endregion Helpers

		[TestMethod]
		public void AccountChangedSinceItsAging_TheEmailTheStatementAndTheRowNameOneAmount() {
			Patient patient=CreateGuarantor("BalanceFamily",100,25.50);
			Statement statement=Statements.GenerateStatement(patient,DateTime.MinValue,DateTime.MinValue,StatementMode.Email);
			statement.Intermingled=true;
			Assert.AreEqual(100,statement.BalTotal,0.001);
			Statements.AgeAndSetBalances(statement);
			statement.StatementNum=Statements.Insert(statement);
			AssertOneAmount(125.50,statement);
		}

		[TestMethod]
		public void SuperFamily_EveryFamilyThatIsBilledIsAged_TheOthersAreNot() {
			foreach(bool isInsNotSubtracted in new[] { false,true }) {
				SetPref(isInsNotSubtracted);
				Patient patientHead=CreateGuarantor("BalanceSuperHead",100,10,superFamily:-1,hasSuperBilling:true);
				CreateGuarantor("BalanceSuperOther",200,5,patientHead.PatNum,hasSuperBilling:true);
				CreateGuarantor("BalanceSuperNowACredit",50,-80,patientHead.PatNum,hasSuperBilling:true);//counted until now, and not any more
				CreateGuarantor("BalanceSuperNowACharge",-50,90,patientHead.PatNum,hasSuperBilling:true);//40.00, not counted until now
				Patient patientNotBilled=CreateGuarantor("BalanceSuperNotBilled",1000,1,patientHead.PatNum,hasSuperBilling:false);
				Statement statement=NewStatement(patientHead.PatNum);
				statement.InsEst=77;//of an earlier fill
				Statements.AgeAndSetBalances(statement,isSuperFamily:true);
				statement.SuperFamily=patientHead.PatNum;//as the window's save does
				statement.StatementNum=Statements.Insert(statement);
				AssertOneAmount(110+205+40,statement);
				Assert.AreEqual(1000,Patients.GetPat(patientNotBilled.PatNum).BalTotal,0.001,"Not on the statement, so not aged for it.");
			}
		}

		[TestMethod]
		public void LimitedStatement_HasTheBalanceOfNow_NotZero() {
			Patient patient=CreateGuarantor("BalanceLimited",100,25);
			long adjNum=InsertAdjustment(patient.PatNum,15,0);
			InsertAdjustment(patient.PatNum,-15,0);
			Statement statement=Statements.CreateLimitedStatement(new List<long> { patient.PatNum },patient.PatNum,new List<long>(),new List<long> { adjNum },new List<long>(),new List<long>());
			Assert.AreEqual(0,statement.BalTotal,0.001);
			Statements.AgeAndSetBalances(statement);
			Statements.Update(statement);
			Assert.AreEqual(125,Statements.GetStatement(statement.StatementNum).BalTotal,0.001);
			AssertEmailNamesThePart(15,0,statement);
		}

		[TestMethod]
		public void LimitedStatementOfSeveralFamilies_AgesTheFamiliesOfItsPatients() {
			Patient patientHead=CreateGuarantor("BalanceCustomHead",100,10,superFamily:-1,hasSuperBilling:true);
			Patient patientNotBilled=CreateGuarantor("BalanceCustomNotBilled",30,7,patientHead.PatNum,hasSuperBilling:false);
			Statement statement=Statements.CreateLimitedStatement(new List<long> { patientHead.PatNum,patientNotBilled.PatNum },patientHead.PatNum,new List<long>(),new List<long>(),new List<long>(),
				new List<long>(),superFamily:patientHead.PatNum,limitedCustomFamily:EnumLimitedCustomFamily.SuperFamily);
			Statements.AgeAndSetBalances(statement);
			Assert.AreEqual(110,statement.BalTotal,0.001,"The families that are billed with the super family.");
			Assert.AreEqual(37,Patients.GetPat(patientNotBilled.PatNum).BalTotal,0.001,"Its lines are on the statement.");
		}

		[TestMethod]
		public void Invoice_KeepsTheTotalOfItsAdjustments() {
			Patient patient=CreateGuarantor("BalanceInvoice",100,25);
			Statement statement=NewStatement(patient.PatNum);
			statement.IsInvoice=true;
			statement.StatementNum=Statements.Insert(statement);
			InsertAdjustment(patient.PatNum,12.34,statement.StatementNum);
			Statements.AgeAndSetBalances(statement);
			Assert.AreEqual(12.34,statement.InsEst,0.001);
			Assert.AreEqual(137.34,statement.BalTotal,0.001);
		}

		#region The e-mail of a statement that covers only part of the account
		///<summary>The row keeps the balance of the account, and the e-mail names the amounts that the attached statement shows.</summary>
		private static void AssertEmailNamesThePart(double balance,double insEst,Statement statement,bool isExcludeTransfers=false) {
			string text="";
			foreach(bool isRouted in new[] { false,true }) {//the e-mail's text is the program's own also when the OpenPMS API draws the statement
				OpenPmsDentalBusiness.Api.ApiRouting.FuncIsRoutedOverride=x => isRouted;
				try {
					text=GetEmailText(statement,isExcludeTransfers);
				}
				finally {
					OpenPmsDentalBusiness.Api.ApiRouting.FuncIsRoutedOverride=x => false;
				}
				Assert.AreEqual(balance.ToString("0.00",CultureInfo.CurrentCulture)+" and "+insEst.ToString("0.00",CultureInfo.CurrentCulture),text);
			}
			Assert.AreEqual(balance.ToString("c",CultureInfo.CurrentCulture),GetTotalShown(statement,statement.IsInvoice ? "invoiceTotalValue" : "totalValue",isExcludeTransfers),"The statement.");
			if(!statement.IsInvoice && !PrefC.GetBool(PrefName.BalancesDontSubtractIns)) {
				Assert.AreEqual(insEst.ToString("c",CultureInfo.CurrentCulture),GetTotalShown(statement,"insEstValue",isExcludeTransfers),"The statement.");
			}
		}

		///<summary>A child of the family with a completed procedure, its insurance estimate, and what the child owes for it.</summary>
		private static Patient CreateChild(Patient patientGuarantor,double fee,double insEst,out long procNum) {
			Patient patient=new Patient { LName=patientGuarantor.LName,FName="Child",PatStatus=PatientStatus.Patient,BillingType=patientGuarantor.BillingType,Birthdate=new DateTime(2015,1,1),
				Guarantor=patientGuarantor.PatNum,Email="child"+Guid.NewGuid().ToString("N")+"@example.com" };
			patient.PatNum=OpenPmsDentalBusiness.Crud.PatientCrud.Insert(patient);
			long codeNum=OpenPmsDentalBusiness.Crud.ProcedureCodeCrud.Insert(new ProcedureCode { ProcCode="S"+Guid.NewGuid().ToString("N").Substring(0,8),Descript="Synthetic",AbbrDesc="Syn",
				ProcCat=Defs.GetDefsForCategory(DefCat.ProcCodeCats,true).First().DefNum });
			ProcedureCodes.RefreshCache();
			procNum=OpenPmsDentalBusiness.Crud.ProcedureCrud.Insert(new Procedure { PatNum=patient.PatNum,CodeNum=codeNum,ProcFee=fee,ProcStatus=ProcStat.C,ProcDate=DateTime.Today,
				DateEntryC=DateTime.Today,ProvNum=PrefC.GetLong(PrefName.PracticeDefaultProv) });
			OpenPmsDentalBusiness.Crud.ClaimProcCrud.Insert(new ClaimProc { PatNum=patient.PatNum,ProcNum=procNum,Status=ClaimProcStatus.NotReceived,InsPayEst=insEst,ClaimNum=1,
				ProcDate=DateTime.Today,DateCP=DateTime.Today });
			return patient;
		}

		private static void Pay(long patNum,long procNum,double amount,long payType) {
			Payment payment=new Payment { PatNum=patNum,PayAmt=payType==0 ? 0 : amount,PayDate=DateTime.Today,DateEntry=DateTime.Today,PayType=payType,PayNote="" };
			payment.PayNum=OpenPmsDentalBusiness.Crud.PaymentCrud.Insert(payment);
			OpenPmsDentalBusiness.Crud.PaySplitCrud.Insert(new PaySplit { PatNum=patNum,PayNum=payment.PayNum,ProcNum=procNum,SplitAmt=amount,DatePay=DateTime.Today,ProcDate=DateTime.Today,
				DateEntry=DateTime.Today });
		}

		[TestMethod]
		public void SinglePatient_TheEmailNamesThePatientsBalance_TheFamilysStaysOnTheRow() {
			foreach(bool isInsNotSubtracted in new[] { false,true }) {
				SetPref(isInsNotSubtracted);
				Patient patientGuarantor=CreateGuarantor("BalanceSingle",100,0);
				Patient patientChild=CreateChild(patientGuarantor,80,50,out _);
				foreach(bool isReceipt in new[] { false,true }) {
					Statement statement=NewStatement(patientChild.PatNum);
					statement.SinglePatient=true;
					statement.Intermingled=false;
					statement.IsReceipt=isReceipt;
					Statements.AgeAndSetBalances(statement);
					statement.StatementNum=Statements.Insert(statement);
					Assert.AreEqual(180,Statements.GetStatement(statement.StatementNum).BalTotal,0.001,"The row.");
					AssertEmailNamesThePart(80,50,statement);
				}
				Statement statementFamily=NewStatement(patientChild.PatNum);
				Statements.AgeAndSetBalances(statementFamily);
				statementFamily.StatementNum=Statements.Insert(statementFamily);
				Assert.AreEqual("180.00 and 50.00",GetEmailText(statementFamily),"The whole family's: as before.");
			}
		}

		[TestMethod]
		public void LimitedStatement_TheEmailNamesTheTotalOfItsLines() {
			foreach(bool isInsNotSubtracted in new[] { false,true }) {
				SetPref(isInsNotSubtracted);
				Patient patientGuarantor=CreateGuarantor("BalanceLimitedLines",100,0,superFamily:-1,hasSuperBilling:true);
				Patient patientChild=CreateChild(patientGuarantor,80,50,out long procNum);
				Pay(patientChild.PatNum,procNum,20,Defs.GetDefsForCategory(DefCat.PaymentTypes,true).First().DefNum);
				Pay(patientChild.PatNum,procNum,7,0);//an income transfer
				foreach(bool isCustom in new[] { false,true }) {
					Statement statement=Statements.CreateLimitedStatement(new List<long> { patientChild.PatNum },patientGuarantor.PatNum,new List<long>(),new List<long>(),new List<long>(),
						new List<long> { procNum },isCustom ? patientGuarantor.PatNum : 0,isCustom ? EnumLimitedCustomFamily.SuperFamily : EnumLimitedCustomFamily.None);
					Statements.AgeAndSetBalances(statement);
					Statements.Update(statement);
					Assert.AreEqual(153,Statements.GetStatement(statement.StatementNum).BalTotal,0.001,"The row.");
					AssertEmailNamesThePart(53,50,statement);
					AssertEmailNamesThePart(60,50,statement,isExcludeTransfers:true);
				}
			}
		}

		[TestMethod]
		public void Invoice_TheEmailNamesWhatRemainsOfIt_NoEstimate() {
			Patient patientGuarantor=CreateGuarantor("BalanceInvoiceLines",100,0);
			Patient patientChild=CreateChild(patientGuarantor,80,50,out long procNum);
			Statement statement=NewStatement(patientChild.PatNum);
			statement.IsInvoice=true;
			statement.SinglePatient=true;
			statement.Intermingled=false;
			statement.StatementNum=Statements.Insert(statement);
			OpenPmsDentalBusiness.DataCore.NonQ("UPDATE procedurelog SET StatementNum="+POut.Long(statement.StatementNum)+" WHERE ProcNum="+POut.Long(procNum));
			InsertAdjustment(patientChild.PatNum,-5.50,statement.StatementNum);
			Pay(patientChild.PatNum,procNum,20,Defs.GetDefsForCategory(DefCat.PaymentTypes,true).First().DefNum);
			Statements.AgeAndSetBalances(statement);
			Statements.Update(statement);
			Assert.AreEqual(154.50,Statements.GetStatement(statement.StatementNum).BalTotal,0.001,"The row.");
			AssertEmailNamesThePart(54.50,0,statement);
		}

		///<summary>Every way to e-mail a statement takes its text from the one place, and the two windows that can leave out income transfers say so.</summary>
		[TestMethod]
		public void EveryWay_TakesTheTextFromOnePlace() {
			string root=Directory.GetParent(TestDb.FindRepoFile(Path.Combine("OpenPmsDental","Forms","FormStatementOptions.cs")))!.Parent!.Parent!.FullName;
			List<string> listFiles=new List<string>();
			foreach(string project in new[] { "OpenPmsDental","OpenPmsDentalBusiness" }) {
				foreach(string file in Directory.EnumerateFiles(Path.Combine(root,project),"*.cs",SearchOption.AllDirectories)) {
					if(!file.Contains(Path.DirectorySeparatorChar+"obj"+Path.DirectorySeparatorChar,StringComparison.Ordinal) && File.ReadAllText(file).Contains("STATEMENT_BALANCE_TAG",StringComparison.Ordinal)) {
						listFiles.Add(Path.GetFileName(file));
					}
				}
			}
			Assert.AreEqual("MessageTagReplacer.cs",listFiles.Single());
			StringAssert.Contains(File.ReadAllText(Path.Combine(root,"OpenPmsDental","Forms","FormStatementOptions.cs")),"GetEmailMessageForStatement(StatementCur,patient,isExcludeTransfers:checkExcludeTxfr.Checked)");
			StringAssert.Contains(File.ReadAllText(Path.Combine(root,"OpenPmsDental","Forms","FormSheetFillEdit.cs")),"GetEmailMessageForStatement(StatementCur,patient,isExcludeTransfers:IsExcludeTransfers)");
		}
		#endregion The e-mail of a statement that covers only part of the account

		///<summary>The windows that draw a statement: the balances first, then the save, then the data set without a second aging.</summary>
		[TestMethod]
		public void Windows_AgeAndFillBeforeTheySave_AndDoNotAgeAgain() {
			string window=File.ReadAllText(TestDb.FindRepoFile(Path.Combine("OpenPmsDental","Forms","FormStatementOptions.cs")));
			foreach(string method in new[] { "private void butPrintSheets()","private bool CreatePdfForSheet()","private void butPreviewSheets()","private void butSave_Click(" }) {
				int idx=window.IndexOf(method,StringComparison.Ordinal);
				Assert.IsTrue(idx>=0,method);
				int idxFill=window.IndexOf("SetBalancesAged();",idx,StringComparison.Ordinal);
				Assert.IsTrue(idxFill>idx && idxFill<window.IndexOf("SaveToDb()",idx,StringComparison.Ordinal),method);
			}
			Assert.IsFalse(window.Contains(".BalTotal",StringComparison.Ordinal),"One place fills the balances: Statements.AgeAndSetBalances.");
			string module=File.ReadAllText(TestDb.FindRepoFile(Path.Combine("OpenPmsDental","Main Modules","ControlAccount.cs")));
			int idxPrint=module.IndexOf("private void PrintStatement(Statement statement,bool isSinceBalZero=false)",StringComparison.Ordinal);
			int idxFillModule=module.IndexOf("Statements.AgeAndSetBalances(statement);",idxPrint,StringComparison.Ordinal);
			Assert.IsTrue(idxFillModule>idxPrint && idxFillModule<module.IndexOf("Statements.Insert(statement);",idxPrint,StringComparison.Ordinal));
			foreach(string source in new[] { window,module }) {
				foreach(string line in source.Split('\n').Where(x => x.Contains("AccountModules.GetAccount(",StringComparison.Ordinal) || x.Contains("AccountModules.GetSuperFamAccount(",StringComparison.Ordinal))) {
					if(!line.TrimStart().StartsWith("//",StringComparison.Ordinal) && line.Contains("dataSet",StringComparison.OrdinalIgnoreCase)) {
						StringAssert.Contains(line.Replace(" ",""),"isComputeAging:false");
					}
				}
			}
		}
	}
}
