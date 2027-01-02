// Fills sheets and eForms from a list of cases and writes what the program's fillers (SheetFiller, EFormFiller) make of each into a file, for comparison with
// another implementation of the same fillers (docs/develop/testing.md, "The fillers' results"). Runs only when OPMS_FILL_CASES names the folder with patients.sql,
// layouts.sql and cases.json, and OPMS_FILL_RESULTS the folder for the results. Synthetic patients only, in a scratch database of its own.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Encodings.Web;
using System.Text.Json;
using CodeBase;
using ForkMigrationTests;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using MySqlConnector;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.ForkMigrations;

namespace SheetTests {
	[TestClass]
	public class FillCasesTests {
		public TestContext TestContext { get; set; }=null!;

		///<summary>One case: which layout, about what. The names are the ones of cases.json.</summary>
		private class FillCase {
			public string Case { get; set; }="";
			public string Kind { get; set; }="";
			public string? BuiltIn { get; set; }
			public long SheetDefNum { get; set; }
			public long EFormDefNum { get; set; }
			public long PatNum { get; set; }
			public long AptNum { get; set; }
			public long CarrierNum { get; set; }
			public long ReferralNum { get; set; }
			public long LabCaseNum { get; set; }
			public long MedLabNum { get; set; }
			public long ScreenGroupNum { get; set; }
			public long ProvNum { get; set; }
			public long ClinicNum { get; set; }
			public long FromSheetNum { get; set; }
			public List<long>? RxNums { get; set; }
			public List<long>? ProcNums { get; set; }
			public List<long>? TreatmentPlanProcNums { get; set; }
			public string? Text { get; set; }
			public Dictionary<string,string>? Preferences { get; set; }
			public string? Note { get; set; }
		}

		[TestMethod]
		public void WriteResultsOfTheFillers() {
			string? folderCases=Environment.GetEnvironmentVariable("OPMS_FILL_CASES");
			string? folderResults=Environment.GetEnvironmentVariable("OPMS_FILL_RESULTS");
			if(string.IsNullOrEmpty(folderCases) || string.IsNullOrEmpty(folderResults)) {
				Assert.Inconclusive("OPMS_FILL_CASES and OPMS_FILL_RESULTS are not set.");
			}
			SheetDb.Begin();//skipped without a database
			List<FillCase> listFillCases=JsonSerializer.Deserialize<List<FillCase>>(File.ReadAllText(Path.Combine(folderCases,"cases.json")),
				new JsonSerializerOptions { UnmappedMemberHandling=System.Text.Json.Serialization.JsonUnmappedMemberHandling.Disallow })!;
			string sql=File.ReadAllText(Path.Combine(folderCases,"patients.sql"))+"\n"+File.ReadAllText(Path.Combine(folderCases,"layouts.sql"));//one session: the dates hang on @day
			Directory.CreateDirectory(folderResults);
			CultureInfo cultureInfo=new CultureInfo("en-US",useUserOverride:false);//not what somebody set in Windows
			cultureInfo.DateTimeFormat.ShortDatePattern="MM/dd/yyyy";//as DateTimeOD.NormalizeApplicationShortDateFormat makes it
			CultureInfo cultureInfoBefore=CultureInfo.CurrentCulture;
			string dbName=TestDb.ScratchName("fill");
			List<string> listReport=new List<string>();
			try {
				TestDb.CreateFresh24_3(dbName);
				ForkMigrationRunner.Run();
				CultureInfo.CurrentCulture=cultureInfo;
				Load(dbName,sql);
				Dictionary<string,string> dictBefore=TestDb.ChecksumAllTables(dbName);
				foreach(FillCase fillCase in listFillCases) {
					DateTime day=DateTime.Today;
					foreach(KeyValuePair<string,string> pair in fillCase.Preferences??new Dictionary<string,string>()) {
						Prefs.UpdateRaw(pair.Key,pair.Value);
					}
					if(fillCase.Preferences!=null) {
						Cache.Refresh(InvalidType.Prefs);
					}
					Dictionary<string,string> dictBeforeFill=fillCase.Preferences==null ? dictBefore : TestDb.ChecksumAllTables(dbName);
					Clinics.SetClinicNum(fillCase.ClinicNum);
					Dictionary<string,object?> dictResult=new Dictionary<string,object?> {
						["Case"]=fillCase.Case,["Day"]=day.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture),["Culture"]=cultureInfo.Name,["LogFormat"]=OpenPmsDentalBusiness.Api.ApiLogFormats.Make(cultureInfo),
					};
					try {
						if(fillCase.Kind=="EForm") {
							dictResult["Fields"]=FillEForm(fillCase);
						}
						else {
							Sheet sheet=FillSheet(fillCase);
							dictResult["Fields"]=sheet.SheetFields.FindAll(x => x.FieldType!=SheetFieldType.Parameter).Select(x => new Dictionary<string,string> {
								["FieldName"]=x.FieldName??"",["FieldType"]=x.FieldType.ToString(),["RadioButtonValue"]=x.RadioButtonValue??"",["FieldValue"]=x.FieldValue??"" }).ToList();
							List<object> listGrids=GetGrids(sheet);
							if(listGrids.Count>0) {
								dictResult["Grids"]=listGrids;
							}
						}
					}
					catch(Exception ex) when(!(ex is AssertFailedException)) {
						dictResult.Remove("Fields");
						dictResult["Error"]=ex.GetType().Name+": "+ex.Message;
						listReport.Add(fillCase.Case+"\terror\t"+ex.GetType().Name+": "+ex.Message+"\t"+(ex.StackTrace??"").Split('\n')[0].Trim());
					}
					Assert.AreEqual(day,DateTime.Today,"Midnight came in between: run it again.");
					File.WriteAllText(Path.Combine(folderResults,fillCase.Case+".json"),JsonSerializer.Serialize(dictResult,new JsonSerializerOptions { WriteIndented=true,
						DefaultIgnoreCondition=System.Text.Json.Serialization.JsonIgnoreCondition.Never,Encoder=JavaScriptEncoder.UnsafeRelaxedJsonEscaping }));
					Dictionary<string,string> dictAfter=TestDb.ChecksumAllTables(dbName);
					List<string> listChanged=dictAfter.Keys.Where(x => !dictBeforeFill.TryGetValue(x,out string? sum) || sum!=dictAfter[x]).ToList();
					if(listChanged.Count>0) {
						listReport.Add(fillCase.Case+"\twrote\t"+string.Join(",",listChanged));
					}
					if(listChanged.Count>0 || fillCase.Preferences!=null) {//the next case starts from the same data
						Load(dbName,sql);
						dictBefore=TestDb.ChecksumAllTables(dbName);
					}
				}
			}
			finally {
				CultureInfo.CurrentCulture=cultureInfoBefore;
				Clinics.SetClinicNum(0);
				TestDb.Drop(dbName);
				SheetDb.Begin();
				SheetDb.RefreshCaches();
			}
			File.WriteAllLines(Path.Combine(folderResults,"report.tsv"),listReport);
			TestContext.WriteLine(listFillCases.Count+" cases; "+string.Join("\r\n",listReport));
		}

		private static void Load(string dbName,string sql) {
			using(MySqlConnection connection=TestDb.OpenServer()) {
				TestDb.Exec(connection,"USE `"+dbName+"`");
				TestDb.Exec(connection,sql);
			}
			Cache.Refresh(InvalidType.AllLocal);
			Security.CurUser=Userods.GetUser(1)??new Userod { UserNum=1 };
		}

		///<summary>As the program's windows make and fill a sheet of the kind.</summary>
		private static Sheet FillSheet(FillCase fillCase) {
			SheetDef sheetDef=fillCase.BuiltIn!=null ? SheetsInternal.GetSheetDef(Enum.Parse<SheetInternalType>(fillCase.BuiltIn)) : SheetDefs.GetSheetDef(fillCase.SheetDefNum);
			if(fillCase.FromSheetNum!=0) {//Patient Forms, Pre-Fill
				Sheet sheetFrom=Sheets.GetSheet(fillCase.FromSheetNum);
				if(fillCase.ProcNums!=null) {
					sheetFrom.Parameters.RemoveAll(x => x.ParamName=="ListProcNums");
					sheetFrom.Parameters.Add(new SheetParameter(false,"ListProcNums") { ParamValue=fillCase.ProcNums });
				}
				return Sheets.PreFillSheetFromPreviousAndDatabase(sheetDef,sheetFrom);
			}
			MedLab? medLab=null;
			List<RxPat>? listRxPats=fillCase.RxNums?.Select(RxPats.GetRx).ToList();
			long patNum=fillCase.PatNum;
			if(sheetDef.SheetType.In(SheetTypeEnum.LabelPatient,SheetTypeEnum.LabelCarrier,SheetTypeEnum.LabelReferral,SheetTypeEnum.LabelAppointment,SheetTypeEnum.Screening)) {
				patNum=0;//a label has no patient of its own; a screening gets it after it was made
			}
			else if(listRxPats!=null) {
				patNum=listRxPats[0].PatNum;
			}
			else if(fillCase.LabCaseNum!=0) {
				patNum=LabCases.GetOne(fillCase.LabCaseNum).PatNum;
			}
			else if(fillCase.MedLabNum!=0) {
				medLab=MedLabs.GetOne(fillCase.MedLabNum);
				patNum=medLab.PatNum;
			}
			else if(sheetDef.SheetType==SheetTypeEnum.RoutingSlip) {
				patNum=Appointments.GetOneApt(fillCase.AptNum).PatNum;
			}
			if(sheetDef.SheetType==SheetTypeEnum.RxMulti && sheetDef.Parameters.Count==0) {//SheetPrintingJob.PrintMultiRx
				sheetDef.Parameters.Add(new SheetParameter(true,"ListRxNums"));
				sheetDef.Parameters.Add(new SheetParameter(true,"ListRxSheet"));
			}
			Sheet sheet=SheetUtil.CreateSheet(sheetDef,patNum);
			void Set(string name,object value) {
				if(SheetParameter.GetParamByName(sheet.Parameters,name)!=null) {
					SheetParameter.SetParameter(sheet,name,value);
				}
			}
			switch(sheetDef.SheetType) {
				case SheetTypeEnum.RxMulti:
					Set("ListRxNums",listRxPats!);
					Set("ListRxSheet",Enumerable.Range(1,listRxPats!.Count).ToList());
					break;
				case SheetTypeEnum.Rx:
				case SheetTypeEnum.RxInstruction:
					Set("RxNum",listRxPats![0].RxNum);
					break;
				case SheetTypeEnum.LabSlip:
					Set("PatNum",patNum);
					Set("LabCaseNum",fillCase.LabCaseNum);
					break;
				case SheetTypeEnum.Screening:
					Set("ScreenGroupNum",fillCase.ScreenGroupNum);
					if(fillCase.PatNum!=0) {
						sheet.PatNum=fillCase.PatNum;
						Set("PatNum",fillCase.PatNum);
						Set("ProvNum",fillCase.ProvNum);
					}
					break;
				default:
					Set("PatNum",fillCase.PatNum);
					Set("CarrierNum",fillCase.CarrierNum);
					Set("ReferralNum",fillCase.ReferralNum);
					if(fillCase.AptNum!=0) {
						Set("AptNum",fillCase.AptNum);
					}
					break;
			}
			if(fillCase.Text!=null) {//LabelSingle.PrintTexts
				sheet.Parameters.Add(new SheetParameter(false,"text") { ParamValue=fillCase.Text });
			}
			if(sheetDef.SheetFieldDefs.Any(x => x.FieldType==SheetFieldType.Grid && x.FieldName=="ReferralLetterProceduresCompleted")) {//Refer in the main window
				Set("CompletedProcs",Procedures.GetCompletedForDateRange(sheet.DateTimeSheet,sheet.DateTimeSheet,listPatNums:new List<long> { patNum },includeNote:true,includeGroupNote:true));
			}
			if(fillCase.ProcNums!=null) {
				Set("ListProcNums",fillCase.ProcNums);
			}
			StaticTextData? staticTextData=fillCase.TreatmentPlanProcNums==null ? null : StaticTextData.GetForChosenProcs(fillCase.TreatmentPlanProcNums);
			string error=SheetFiller.FillFields(sheet,medLab:medLab,staticTextData:staticTextData,refAttachProvNum:sheetDef.SheetType==SheetTypeEnum.ReferralSlip ? fillCase.ProvNum : 0);
			if(error!="") {
				throw new ApplicationException(error);
			}
			return sheet;
		}

		///<summary>The rows of the sheet's grids of procedures, as the drawing reads them.</summary>
		private static List<object> GetGrids(Sheet sheet) {
			List<object> listGrids=new List<object>();
			foreach(SheetField sheetField in sheet.SheetFields.FindAll(x => x.FieldType==SheetFieldType.Grid && x.FieldName.In("ProcsWithFee","ProcsNoFee","ReferralLetterProceduresCompleted"))) {
				DataTable table=OpenPmsDentalBusiness.SheetFramework.SheetDataTableUtil.GetDataTableForGridType(sheet,null,sheetField.FieldName,null,null);
				listGrids.Add(new Dictionary<string,object> { ["FieldName"]=sheetField.FieldName,["Rows"]=table.Rows.Cast<DataRow>()
					.Select(x => table.Columns.Cast<DataColumn>().ToDictionary(y => y.ColumnName,y => x[y].ToString()??"")).ToList() });
			}
			return listGrids;
		}

		///<summary>As Patient Forms, Add eForm.</summary>
		private static List<Dictionary<string,string>> FillEForm(FillCase fillCase) {
			EFormDef eFormDef;
			if(fillCase.BuiltIn!=null) {
				eFormDef=EFormInternal.GetEFormDef(Enum.Parse<EnumEFormInternalType>(fillCase.BuiltIn));
			}
			else {
				eFormDef=EFormDefs.GetDeepCopy().Single(x => x.EFormDefNum==fillCase.EFormDefNum);
				eFormDef.ListEFormFieldDefs=EFormFieldDefs.GetDeepCopy().FindAll(x => x.EFormDefNum==fillCase.EFormDefNum);
			}
			EForm eForm=EForms.CreateEFormFromEFormDef(eFormDef,fillCase.PatNum,EnumEFormStatus.None);
			EFormFiller.TranslateAndFill(eForm,Patients.GetPat(fillCase.PatNum).Language);
			return eForm.ListEFormFields.Select(x => new Dictionary<string,string> {
				["DbLink"]=x.DbLink??"",["FieldType"]=x.FieldType.ToString(),["ValueLabel"]=x.ValueLabel??"",["ValueString"]=x.ValueString??"" }).ToList();
		}
	}
}
