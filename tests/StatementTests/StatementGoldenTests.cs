// SP-STMT (docs/specs/scheduled-processes-api.md, section 4; the service's design docs/statements-area.md, sections 3 and 4): reference output of
// the program's statement code for the OpenPMS API's own statement engine to compare against. For a few synthetic families (a single
// guarantor, a family of two, a credit balance, an invoice) it exports AccountModules.GetStatementDataSet as JSON and the statement drawn from
// the default sheet layout as a PDF, into tests/StatementTests/Golden, where the service reads them at the program commit it pins. The files are
// written again with OPMS_WRITE_STATEMENT_GOLDEN=1; otherwise the test checks that the program still makes the same tables, columns and rows.
// Synthetic data only: fictional names, 555-01xx phones, example.com addresses, fixed dates.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Threading;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;

namespace StatementTests {
	[TestClass]
	public class StatementGoldenTests {
		private static readonly string DB_NAME=TestDb.ScratchName("golden");
		private static string _skipReason;
		///<summary>The day the reference statements are made, so the files do not change with the calendar.</summary>
		private static readonly DateTime _dateStatement=new DateTime(2026,6,30);

		[ClassInitialize]
		public static void ClassInitialize(TestContext testContext) {
			//The direct statement code against a scratch database (the program itself routes statements through the OpenPMS API).
			OpenPmsDentalBusiness.Api.ApiRouting.FuncIsRoutedOverride=x => false;
			_skipReason=TestDb.GetSkipReason();
			if(_skipReason!=null) {
				return;
			}
			TestDb.DropStaleScratchDatabases();
			TestDb.CreateMigrated(DB_NAME);
			//The practice on the statements: fictional, with a 555-01xx phone (the seed's own values are not).
			Prefs.UpdateString(PrefName.PracticeTitle,"Example Dental Practice");
			Prefs.UpdateString(PrefName.PracticeAddress,"200 Example Way");
			Prefs.UpdateString(PrefName.PracticeCity,"Exampleton");
			Prefs.UpdateString(PrefName.PracticeST,"OR");
			Prefs.UpdateString(PrefName.PracticeZip,"97000");
			Prefs.UpdateString(PrefName.PracticePhone,"5035550100");
			Cache.Refresh(InvalidType.Prefs);
			PdfSharpSetup.Init();
		}

		[ClassCleanup]
		public static void ClassCleanup() {
			if(_skipReason!=null || Environment.GetEnvironmentVariable("STATEMENT_KEEP_DB")=="1") {
				return;
			}
			try {
				TestDb.Drop(DB_NAME);
			}
			catch(Exception) {
				//A later run drops it once it is stale.
			}
		}

		[TestInitialize]
		public void TestInitialize() {
			if(_skipReason!=null) {
				Assert.Inconclusive(_skipReason);
			}
			Thread.CurrentThread.CurrentCulture=new CultureInfo("en-US");
			Thread.CurrentThread.CurrentUICulture=new CultureInfo("en-US");
			TestDb.Connect(DB_NAME);
			Security.CurUser=Security.CurUser??new Userod();
		}

		#region Families
		private static Patient InsertPatient(string lName,string fName,long guarantor,DateTime birthdate,long patNum=0) {
			Patient patient=new Patient();
			patient.PatNum=patNum;
			patient.LName=lName;
			patient.FName=fName;
			patient.PatStatus=PatientStatus.Patient;
			patient.Address="100 Example Way";
			patient.City="Exampleton";
			patient.State="OR";
			patient.Zip="97000";
			patient.HmPhone="(503)555-0142";
			patient.Email=fName.ToLowerInvariant()+"."+lName.ToLowerInvariant()+"@example.com";
			patient.BillingType=PrefC.GetLong(PrefName.PracticeDefaultBillType);
			patient.Birthdate=birthdate;
			patient.PatNum=OpenPmsDentalBusiness.Crud.PatientCrud.Insert(patient,patNum!=0);
			Patient patientOld=patient.Copy();
			patient.Guarantor=guarantor==0 ? patient.PatNum : guarantor;
			OpenPmsDentalBusiness.Crud.PatientCrud.Update(patient,patientOld);
			return patient;
		}

		private static void InsertAdjustment(long patNum,double amount,DateTime date,long statementNum=0) {
			Adjustment adjustment=new Adjustment();
			adjustment.PatNum=patNum;
			adjustment.AdjAmt=amount;
			adjustment.AdjDate=date;
			adjustment.ProcDate=date;
			adjustment.DateEntry=date;
			adjustment.AdjType=Defs.GetDefsForCategory(DefCat.AdjTypes,true).First().DefNum;
			adjustment.AdjNote="Synthetic charge";
			adjustment.StatementNum=statementNum;
			OpenPmsDentalBusiness.Crud.AdjustmentCrud.Insert(adjustment);
		}

		private static void InsertPayment(long patNum,double amount,DateTime date) {
			Payment payment=new Payment();
			payment.PatNum=patNum;
			payment.PayAmt=amount;
			payment.PayDate=date;
			payment.DateEntry=date;
			payment.PayType=Defs.GetDefsForCategory(DefCat.PaymentTypes,true).First().DefNum;
			payment.PayNote="Synthetic payment";
			payment.PayNum=OpenPmsDentalBusiness.Crud.PaymentCrud.Insert(payment);
			PaySplit paySplit=new PaySplit();
			paySplit.PayNum=payment.PayNum;
			paySplit.PatNum=patNum;
			paySplit.SplitAmt=amount;
			paySplit.DatePay=date;
			paySplit.DateEntry=date;
			OpenPmsDentalBusiness.Crud.PaySplitCrud.Insert(paySplit);
		}

		private static Statement InsertStatement(long patNum,bool isInvoice,bool isIntermingled,string note,string noteBold,long statementNum=0) {
			Statement statement=new Statement();
			statement.StatementNum=statementNum;
			statement.PatNum=patNum;
			statement.DateSent=_dateStatement;
			statement.DateRangeFrom=DateTime.MinValue;
			statement.DateRangeTo=_dateStatement;
			statement.Mode_=StatementMode.Mail;
			statement.IsInvoice=isInvoice;
			statement.HidePayment=isInvoice;
			statement.SinglePatient=isInvoice;
			statement.Intermingled=isIntermingled;
			statement.StatementType=StmtType.NotSet;
			statement.Note=note;
			statement.NoteBold=noteBold;
			statement.IsBalValid=true;
			if(statementNum==0) {
				Statements.Insert(statement);
			}
			else {
				OpenPmsDentalBusiness.Crud.StatementCrud.Insert(statement,true);//the same number in every run
			}
			return statement;
		}

		///<summary>The reference families, each with the statement to export, by file name.</summary>
		private static List<(string name,Statement statement)> MakeFamilies() {
			List<(string,Statement)> listFamilies=new List<(string,Statement)>();
			Patient patientSingle=InsertPatient("Goldenfield","Avery",0,new DateTime(1975,3,14));
			InsertAdjustment(patientSingle.PatNum,120,new DateTime(2026,1,10));
			InsertAdjustment(patientSingle.PatNum,80.5,new DateTime(2026,2,14));
			InsertPayment(patientSingle.PatNum,50,new DateTime(2026,3,1));
			Ledgers.ComputeAging(patientSingle.PatNum,_dateStatement);
			listFamilies.Add(("single-guarantor",InsertStatement(patientSingle.PatNum,false,false,"Thank you for your visit.","")));
			Patient patientParent=InsertPatient("Brightwater","Jordan",0,new DateTime(1980,7,2));
			Patient patientChild=InsertPatient("Brightwater","Riley",patientParent.PatNum,new DateTime(2014,9,20));
			InsertAdjustment(patientParent.PatNum,95,new DateTime(2026,4,3));
			InsertAdjustment(patientChild.PatNum,60,new DateTime(2026,4,3));
			InsertAdjustment(patientChild.PatNum,40,new DateTime(2026,5,12));
			InsertPayment(patientParent.PatNum,30,new DateTime(2026,5,20));
			Ledgers.ComputeAging(patientParent.PatNum,_dateStatement);
			listFamilies.Add(("family-intermingled",InsertStatement(patientParent.PatNum,false,true,"","Please pay by the end of the month.")));
			Patient patientCredit=InsertPatient("Copperline","Morgan",0,new DateTime(1968,11,30));
			InsertAdjustment(patientCredit.PatNum,40,new DateTime(2026,2,2));
			InsertPayment(patientCredit.PatNum,100,new DateTime(2026,2,9));
			Ledgers.ComputeAging(patientCredit.PatNum,_dateStatement);
			listFamilies.Add(("credit-balance",InsertStatement(patientCredit.PatNum,false,false,"","")));
			Patient patientInvoice=InsertPatient("Duneport","Casey",0,new DateTime(1990,1,25));
			Statement statementInvoice=InsertStatement(patientInvoice.PatNum,true,false,"Invoice note","");
			InsertAdjustment(patientInvoice.PatNum,75,new DateTime(2026,6,30),statementInvoice.StatementNum);
			Ledgers.ComputeAging(patientInvoice.PatNum,_dateStatement);
			listFamilies.Add(("invoice",statementInvoice));
			return listFamilies;
		}
		#endregion Families

		#region CSV
		private static void SetTotals(Statement statement) {
			Ledgers.ComputeAging(Patients.GetPat(statement.PatNum).Guarantor,_dateStatement);
			Patient patientGuarantor=Patients.GetPat(Patients.GetPat(statement.PatNum).Guarantor);
			statement.BalTotal=patientGuarantor.BalTotal;
			statement.InsEst=patientGuarantor.InsEst;
			Statements.Update(statement);
		}

		private static long InsertProcedure(long patNum,string procCode,double fee,DateTime date) {
			return OpenPmsDentalBusiness.Crud.ProcedureCrud.Insert(new Procedure { PatNum=patNum,ProcDate=date,DateEntryC=date,DateComplete=date,ProcStatus=ProcStat.C,ProcFee=fee,UnitQty=1,CodeNum=ProcedureCodes.GetCodeNum(procCode),
				ProvNum=PrefC.GetLong(PrefName.PracticeDefaultProv) });
		}

		///<summary>A claim that was sent, with an estimate for the procedure.</summary>
		private static void InsertClaim(long patNum,long subscriber,long procNum,double fee,double insPayEst,DateTime date) {
			long carrierNum=OpenPmsDentalBusiness.Crud.CarrierCrud.Insert(new Carrier { CarrierName="Example Dental Insurance" });
			long planNum=OpenPmsDentalBusiness.Crud.InsPlanCrud.Insert(new InsPlan { CarrierNum=carrierNum,PlanType="" });
			long insSubNum=OpenPmsDentalBusiness.Crud.InsSubCrud.Insert(new InsSub { PlanNum=planNum,Subscriber=subscriber,SubscriberID="X100" });
			OpenPmsDentalBusiness.Crud.PatPlanCrud.Insert(new PatPlan { PatNum=patNum,InsSubNum=insSubNum,Ordinal=1 });
			long claimNum=OpenPmsDentalBusiness.Crud.ClaimCrud.Insert(new Claim { PatNum=patNum,PlanNum=planNum,InsSubNum=insSubNum,DateService=date,DateSent=date,ClaimStatus="S",ClaimType="P",ClaimFee=fee,InsPayEst=insPayEst,
				ProvTreat=PrefC.GetLong(PrefName.PracticeDefaultProv),ProvBill=PrefC.GetLong(PrefName.PracticeDefaultProv) });
			OpenPmsDentalBusiness.Crud.ClaimProcCrud.Insert(new ClaimProc { PatNum=patNum,ProcNum=procNum,ClaimNum=claimNum,PlanNum=planNum,InsSubNum=insSubNum,Status=ClaimProcStatus.NotReceived,FeeBilled=fee,InsPayEst=insPayEst,
				ProcDate=date,DateCP=date,WriteOffEst=-1,WriteOffEstOverride=-1,ProvNum=PrefC.GetLong(PrefName.PracticeDefaultProv) });
		}

		///<summary>The statements of the CSV files, by file name: a plain one, one of a family with an insurance estimate, notes and a payment plan, and one whose texts have what a CSV file has to take care of.</summary>
		private static List<(string name,Statement statement)> MakeCsvStatements() {
			Prefs.UpdateBoolNoCache(PrefName.StatementShowNotes,true);
			Prefs.UpdateBoolNoCache(PrefName.StatementShowAdjNotes,true);
			Cache.Refresh(InvalidType.Prefs);
			List<(string,Statement)> listStatements=new List<(string,Statement)>();
			Patient patient=InsertPatient("Larkmoor","Avery",0,new DateTime(1975,3,14),5001);
			InsertProcedure(patient.PatNum,"D1110",120,new DateTime(2026,1,10));
			InsertPayment(patient.PatNum,50.25,new DateTime(2026,3,1));
			listStatements.Add(("csv-plain",InsertStatement(patient.PatNum,false,false,"","",8001)));
			Patient patientParent=InsertPatient("Willowbank","Jordan",0,new DateTime(1980,7,2),5002);
			Patient patientChild=InsertPatient("Willowbank","Riley",patientParent.PatNum,new DateTime(2014,9,20),5003);
			long procNum=InsertProcedure(patientChild.PatNum,"D2740",900,new DateTime(2026,4,3));
			InsertClaim(patientChild.PatNum,patientParent.PatNum,procNum,900,500,new DateTime(2026,4,3));
			InsertProcedure(patientParent.PatNum,"D1110",120,new DateTime(2026,4,3));
			InsertAdjustment(patientParent.PatNum,-20,new DateTime(2026,4,10));
			InsertPayment(patientParent.PatNum,100,new DateTime(2026,5,20));
			long payPlanNum=OpenPmsDentalBusiness.Crud.PayPlanCrud.Insert(new PayPlan { PatNum=patientParent.PatNum,Guarantor=patientParent.PatNum,PayPlanDate=new DateTime(2026,4,15),CompletedAmt=300,Note="Sample plan" });
			for(int i=0;i<3;i++) {
				OpenPmsDentalBusiness.Crud.PayPlanChargeCrud.Insert(new PayPlanCharge { PayPlanNum=payPlanNum,PatNum=patientParent.PatNum,Guarantor=patientParent.PatNum,ChargeDate=new DateTime(2026,5+i,1),Principal=100,
					ChargeType=PayPlanChargeType.Debit,ProvNum=PrefC.GetLong(PrefName.PracticeDefaultProv) });
			}
			OpenPmsDentalBusiness.Crud.PayPlanChargeCrud.Insert(new PayPlanCharge { PayPlanNum=payPlanNum,PatNum=patientParent.PatNum,Guarantor=patientParent.PatNum,ChargeDate=new DateTime(2026,4,15),Principal=300,
				ChargeType=PayPlanChargeType.Credit,ProvNum=PrefC.GetLong(PrefName.PracticeDefaultProv) });
			listStatements.Add(("csv-family",InsertStatement(patientParent.PatNum,false,true,"Thank you.","Please pay by the end of the month.",8002)));
			Patient patientTexts=InsertPatient("O'Example, Jr.","Zo\u00eb \"Zee\"",0,new DateTime(1990,1,25),5004);
			InsertProcedure(patientTexts.PatNum,"D1110",120,new DateTime(2026,2,2));
			OpenPmsDentalBusiness.Crud.AdjustmentCrud.Insert(new Adjustment { PatNum=patientTexts.PatNum,AdjAmt=-12.5,AdjDate=new DateTime(2026,2,3),ProcDate=new DateTime(2026,2,3),DateEntry=new DateTime(2026,2,3),
				AdjType=Defs.GetDefsForCategory(DefCat.AdjTypes,true).First().DefNum,AdjNote="Courtesy, \"family\" rate\r\nas agreed; caf\u00e9 gift card" });
			listStatements.Add(("csv-texts",InsertStatement(patientTexts.PatNum,false,false,"","",8003)));
			listStatements.ForEach(x => SetTotals(x.Item2));
			return listStatements;
		}

		///<summary>What a CSV file is made of: the statement's own values and, of each row of its main table, the columns that go into the file, with the patient's name.</summary>
		private static string ToCsvSource(Statement statement,DataTable dataTable) {
			return JsonSerializer.Serialize(new {
				Statement=new { statement.StatementNum,DateSent=statement.DateSent.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture),statement.BalTotal,statement.InsEst,statement.IsInvoice },
				Rows=dataTable.Rows.Cast<DataRow>().Select(x => new { date=x["date"].ToString(),PatNum=x["PatNum"].ToString(),PatientName=Patients.GetNameFL(PIn.Long(x["PatNum"].ToString())),ProcCode=x["ProcCode"].ToString(),
					description=x["description"].ToString(),charges=x["charges"].ToString(),credits=x["credits"].ToString(),balance=x["balance"].ToString() }).ToList()
			},new JsonSerializerOptions { WriteIndented=true });
		}

		///<summary>The files of Export as CSV, byte for byte, with what they are made of: the OpenPMS API makes the same file.</summary>
		[TestMethod]
		public void Golden_CsvFiles_ForTheService() {
			string folder=GetGoldenFolder();
			bool isWrite=Environment.GetEnvironmentVariable("OPMS_WRITE_STATEMENT_GOLDEN")=="1";
			foreach((string name,Statement statement) in MakeCsvStatements()) {
				DataTable dataTable=OpenPmsDentalBusiness.SheetFramework.SheetDataTableUtil.GetTable_StatementMain(AccountModules.GetStatementDataSet(statement,isComputeAging:false),statement);
				string source=ToCsvSource(statement,dataTable).Replace("\r\n","\n")+"\n";
				string csv=Statements.MakeCsv(statement,dataTable);
				if(isWrite) {
					File.WriteAllText(Path.Combine(folder,name+".json"),source,new UTF8Encoding(false));
					File.WriteAllText(Path.Combine(folder,name+".csv"),csv,new UTF8Encoding(false));
					continue;
				}
				Assert.AreEqual(File.ReadAllText(Path.Combine(folder,name+".json")).Replace("\r\n","\n"),source,name);
				Assert.AreEqual(File.ReadAllText(Path.Combine(folder,name+".csv")),csv,name);
			}
		}
		///<summary>What binary numbers leave over of a sum that comes to nothing is no amount.</summary>
		[TestMethod]
		public void CsvFile_AmountsAreToTheCent() {
			DataTable dataTable=new DataTable();
			string csv=Statements.MakeCsv(new Statement { StatementNum=8004,DateSent=_dateStatement,BalTotal=-0.80+0.10+0.70,InsEst=0 },dataTable);
			StringAssert.Contains(csv,",\"0\",\"0\",\"0\",\r\n");
			csv=Statements.MakeCsv(new Statement { StatementNum=8004,DateSent=_dateStatement,BalTotal=0.3,InsEst=0.1+0.2 },dataTable);
			StringAssert.Contains(csv,",\"0.3\",\"0.3\",\"0\",\r\n");
			csv=Statements.MakeCsv(new Statement { StatementNum=8004,DateSent=_dateStatement,BalTotal=-0.001,InsEst=12.5 },dataTable);
			StringAssert.Contains(csv,",\"0\",\"12.5\",\"-12.5\",\r\n");
		}

		///<summary>With the box that leaves income transfers out of the document, they are not in the file either: it has the document's rows.</summary>
		[TestMethod]
		public void CsvFile_LeavesTransfersOut_AsTheDocumentDoes() {
			Patient patient=InsertPatient("Transferton","Avery",0,new DateTime(1975,3,14));
			InsertAdjustment(patient.PatNum,120,new DateTime(2026,1,10));
			InsertPayment(patient.PatNum,50,new DateTime(2026,3,1));
			long payNum=OpenPmsDentalBusiness.Crud.PaymentCrud.Insert(new Payment { PatNum=patient.PatNum,PayAmt=0,PayType=0,PayDate=new DateTime(2026,3,2),DateEntry=new DateTime(2026,3,2) });
			foreach(double amount in new[] { 30.0,-30.0 }) {
				OpenPmsDentalBusiness.Crud.PaySplitCrud.Insert(new PaySplit { PayNum=payNum,PatNum=patient.PatNum,SplitAmt=amount,DatePay=new DateTime(2026,3,2),DateEntry=new DateTime(2026,3,2),
					ProvNum=PrefC.GetLong(PrefName.PracticeDefaultProv) });
			}
			Statement statement=InsertStatement(patient.PatNum,false,false,"","");
			string GetCsv(bool isExcludeTransfers) {
				DataSet dataSet=AccountModules.GetStatementDataSet(statement,isComputeAging:false,doExcludeTxfrs:isExcludeTransfers);
				return Statements.MakeCsv(statement,OpenPmsDentalBusiness.SheetFramework.SheetDataTableUtil.GetTable_StatementMain(dataSet,statement));
			}
			StringAssert.Contains(GetCsv(isExcludeTransfers:false),"\"Txfr\"");
			Assert.IsFalse(GetCsv(isExcludeTransfers:true).Contains("\"Txfr\""));
			StringAssert.Contains(GetCsv(isExcludeTransfers:true),"\"50.00\"");
			string folder=Path.GetDirectoryName(TestDb.FindRepoFile(Path.Combine("OpenPmsDental","Forms","FormStatementOptions.cs")));
			StringAssert.Contains(File.ReadAllText(Path.Combine(folder,"FormStatementOptions.cs")),"SaveStatementAsCSV(StatementCur,checkExcludeTxfr.Checked)");
			StringAssert.Contains(File.ReadAllText(Path.Combine(folder,"FormSheetFillEdit.cs")),"SaveStatementAsCSV(StatementCur,IsExcludeTransfers)");
		}
		#endregion CSV

		#region Export
		///<summary>The data set as JSON: each table by name with its columns and rows, every value as invariant text (dates yyyy-MM-dd HH:mm:ss).
		///</summary>
		public static string ToJson(DataSet dataSet) {
			using MemoryStream memoryStream=new MemoryStream();
			using(Utf8JsonWriter utf8JsonWriter=new Utf8JsonWriter(memoryStream,new JsonWriterOptions { Indented=true })) {
				utf8JsonWriter.WriteStartObject();
				utf8JsonWriter.WriteString("source","OpenPmsDentalBusiness.AccountModules.GetStatementDataSet");
				utf8JsonWriter.WriteStartArray("tables");
				foreach(DataTable dataTable in dataSet.Tables.Cast<DataTable>().OrderBy(x => x.TableName,StringComparer.Ordinal)) {
					utf8JsonWriter.WriteStartObject();
					utf8JsonWriter.WriteString("name",dataTable.TableName);
					utf8JsonWriter.WriteStartArray("columns");
					foreach(DataColumn dataColumn in dataTable.Columns) {
						utf8JsonWriter.WriteStringValue(dataColumn.ColumnName);
					}
					utf8JsonWriter.WriteEndArray();
					utf8JsonWriter.WriteStartArray("rows");
					foreach(DataRow dataRow in dataTable.Rows) {
						utf8JsonWriter.WriteStartObject();
						foreach(DataColumn dataColumn in dataTable.Columns) {
							object value=dataRow[dataColumn];
							if(value==null || value==DBNull.Value) {
								utf8JsonWriter.WriteNull(dataColumn.ColumnName);
							}
							else {
								utf8JsonWriter.WriteString(dataColumn.ColumnName,ToInvariant(value));
							}
						}
						utf8JsonWriter.WriteEndObject();
					}
					utf8JsonWriter.WriteEndArray();
					utf8JsonWriter.WriteEndObject();
				}
				utf8JsonWriter.WriteEndArray();
				utf8JsonWriter.WriteEndObject();
			}
			return Encoding.UTF8.GetString(memoryStream.ToArray());
		}

		private static string ToInvariant(object value) {
			if(value is DateTime dateTime) {
				return dateTime.ToString("yyyy-MM-dd HH:mm:ss",CultureInfo.InvariantCulture);
			}
			if(value is double valueDouble) {
				return valueDouble.ToString("R",CultureInfo.InvariantCulture);
			}
			return Convert.ToString(value,CultureInfo.InvariantCulture)??"";
		}

		///<summary>The statement drawn from its sheet layout (the default one in a database without custom layouts) and saved as a PDF, as the Account
		///module's statements are (SheetDrawingJob.CreatePdf). Called by reflection, so this test project needs no PDF library reference.</summary>
		private static void SavePdf(Statement statement,DataSet dataSet,string path) {
			SheetDef sheetDef=SheetUtil.GetStatementSheetDef(statement);
			Sheet sheet=SheetUtil.CreateSheet(sheetDef,statement.PatNum,statement.HidePayment);
			sheet.Parameters.Add(new SheetParameter(true,"Statement") { ParamValue=statement });
			SheetFiller.FillFields(sheet,dataSet,statement);
			SheetUtil.CalculateHeights(sheet,dataSet,statement);
			MethodInfo methodInfoCreate=typeof(SheetDrawingJob).GetMethod("CreatePdf");
			object pdfDocument=methodInfoCreate.Invoke(new SheetDrawingJob(),new object[] { sheet,statement,null,dataSet,null,null });
			MethodInfo methodInfoSave=pdfDocument.GetType().GetMethod("Save",new[] { typeof(string) });
			methodInfoSave.Invoke(pdfDocument,new object[] { path });
			((IDisposable)pdfDocument).Dispose();
		}

		private static string GetGoldenFolder() {
			string marker=TestDb.FindRepoFile(Path.Combine("tests","StatementTests","StatementTests.csproj"));
			return Path.Combine(Path.GetDirectoryName(marker),"Golden");
		}

		///<summary>The tables and their columns and row counts: what the program's statement code makes, without the values. The account's table is named by its patient, whose number depends on the tests before.</summary>
		private static string GetShape(string json) {
			using JsonDocument jsonDocument=JsonDocument.Parse(json);
			StringBuilder stringBuilder=new StringBuilder();
			foreach(JsonElement jsonElementTable in jsonDocument.RootElement.GetProperty("tables").EnumerateArray()) {
				stringBuilder.Append(jsonElementTable.GetProperty("name").GetString().TrimEnd("0123456789".ToCharArray())).Append(": ")
					.Append(string.Join(",",jsonElementTable.GetProperty("columns").EnumerateArray().Select(x => x.GetString())))
					.Append(" (").Append(jsonElementTable.GetProperty("rows").GetArrayLength()).Append(" rows)\n");
			}
			return stringBuilder.ToString();
		}
		#endregion Export

		[TestMethod]
		public void Golden_StatementDataSetsAndPdfs_ForTheService() {
			string folder=GetGoldenFolder();
			bool isWrite=Environment.GetEnvironmentVariable("OPMS_WRITE_STATEMENT_GOLDEN")=="1";
			if(isWrite) {
				Directory.CreateDirectory(folder);
			}
			foreach((string name,Statement statement) in MakeFamilies()) {
				DataSet dataSet=AccountModules.GetStatementDataSet(statement,isComputeAging:false);
				string json=ToJson(dataSet);
				string pathJson=Path.Combine(folder,name+".json");
				if(isWrite) {
					File.WriteAllText(pathJson,json.Replace("\r\n","\n")+"\n",new UTF8Encoding(false));
					SavePdf(statement,dataSet,Path.Combine(folder,name+".pdf"));
					continue;
				}
				Assert.IsTrue(File.Exists(pathJson),"Missing "+pathJson+": write the files with OPMS_WRITE_STATEMENT_GOLDEN=1.");
				Assert.IsTrue(File.Exists(Path.Combine(folder,name+".pdf")),name+".pdf");
				Assert.AreEqual(GetShape(File.ReadAllText(pathJson)),GetShape(json),
					name+": the program's statement data set changed shape; write the files again with OPMS_WRITE_STATEMENT_GOLDEN=1 and tell the service.");
			}
		}
	}
}
