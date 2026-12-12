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
		private static Patient InsertPatient(string lName,string fName,long guarantor,DateTime birthdate) {
			Patient patient=new Patient();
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
			patient.PatNum=OpenPmsDentalBusiness.Crud.PatientCrud.Insert(patient);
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

		private static Statement InsertStatement(long patNum,bool isInvoice,bool isIntermingled,string note,string noteBold) {
			Statement statement=new Statement();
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
			Statements.Insert(statement);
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

		///<summary>The tables and their columns and row counts: what the program's statement code makes, without the values.</summary>
		private static string GetShape(string json) {
			using JsonDocument jsonDocument=JsonDocument.Parse(json);
			StringBuilder stringBuilder=new StringBuilder();
			foreach(JsonElement jsonElementTable in jsonDocument.RootElement.GetProperty("tables").EnumerateArray()) {
				stringBuilder.Append(jsonElementTable.GetProperty("name").GetString()).Append(": ")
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
