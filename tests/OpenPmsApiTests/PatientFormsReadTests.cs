// READS-FORMS (docs/port-notes/READS-FORMS.md): Patient Forms read from a scratch database and from the stand-in of the API: the same rows, status and buttons; what another computer changes; no answer; a form
// that somebody else deleted; and a whole sheet and eForm column by column. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json.Nodes;
using System.Windows.Forms;
using BPROCTests;
using DataConnectionBase;
using GroupNoteTests;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.ImagesArea;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.SheetFramework;
using static OpenPmsApi.Tests.ListWindowRig;
using Appointment=OpenPmsDentalBusiness.Appointment;
using Crud=OpenPmsDentalBusiness.Crud;
using Document=OpenPmsDentalBusiness.Document;
using EForm=OpenPmsDentalBusiness.EForm;
using EFormField=OpenPmsDentalBusiness.EFormField;
using LabCase=OpenPmsDentalBusiness.LabCase;
using Laboratory=OpenPmsDentalBusiness.Laboratory;
using Patient=OpenPmsDentalBusiness.Patient;
using Procedure=OpenPmsDentalBusiness.Procedure;
using ProcedureCode=OpenPmsDentalBusiness.ProcedureCode;
using Sheet=OpenPmsDentalBusiness.Sheet;
using SheetField=OpenPmsDentalBusiness.SheetField;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class PatientFormsReadTests {
		private const string PATIENTS="/api/v1/patients";
		private static readonly string _dbName=ScratchDb.NewName();
		private static readonly DateTime _dateTime=new DateTime(2026,3,4,9,30,0);
		private static string? _skipReason;
		private static string _folderTemp="";
		private static Patient _patient=null!;
		private static long _defNumForms;
		private static long _sheetNum;
		private static long _eFormNum;
		private static long _sheetNumSlip;
		private static long _labCaseNum;

		private sealed class Rig:ListWindowRig {
			public Rig(bool isApi):base(_dbName,ApiArea.Images,isApi) {
				if(!isApi) {
					return;
				}
				Practice.DictLists[PathForms]=_ => MakeForms();
				Practice.DictLists[PathForms.Replace("/Forms","/RecordsForSheet")]=x => MakeRecords(x["Parts"]);
				Practice.DictLists[PathForms.Replace("/Forms","/LetterToothChart")]=x => MakeLetterToothChart(x["SheetDefNum"]);
				Practice.DictLists[PATIENTS]=x => ListsPractice.MakePage(x,new List<JsonObject> { ApiRowValues.ToJson(ApiRowTables.Get<Patient>(),Patients.GetPat(_patient.PatNum)) });
				Practice.DictLists["/api/v1/sheets/"+_sheetNum+"/Whole"]=_ => MakeSheet(_sheetNum);
				Practice.DictLists["/api/v1/eforms/"+_eFormNum+"/Whole"]=_ => MakeEForm(_eFormNum);
				Practice.DictLists["/api/v1/sheets/"+_sheetNumSlip+"/Whole"]=_ => MakeSheet(_sheetNumSlip);
				Practice.DictLists["/api/v1/labcases/"+_labCaseNum]=_ => ApiRowValues.ToJson(ApiRowTables.Get<LabCase>(),LabCases.GetOne(_labCaseNum));
				Practice.DictLists["/api/v1/laboratories"]=x => ListsPractice.MakePage(x,Crud.LaboratoryCrud.SelectMany("SELECT * FROM laboratory").Select(y => ApiRowValues.ToJson(ApiRowTables.Get<Laboratory>(),y)).ToList());
			}
		}

		private static string PathForms => "/api/v1/patients/"+_patient.PatNum+"/Forms";

		#region The practice
		[ClassInitialize]
		public static void ClassInitialize(TestContext testContext) {
			_skipReason=ScratchDb.GetSkipReason();
			if(_skipReason!=null) {
				return;
			}
			if(!Prefs.DictIsNull()) {
				Prefs.ClearCache();//the tests without a database may have filled it with a few values
			}
			_folderTemp=Directory.CreateTempSubdirectory("OpmsPatForms").FullName;
			LocalWindowSizes.PathOverride=Path.Combine(_folderTemp,"WindowSizes.txt");//not this computer's own
			ScratchDb.Create(_dbName);
			Prefs.UpdateBoolNoCache(PrefName.PatientFormsShowConsent,true);
			_defNumForms=Crud.DefCrud.Insert(new Def { Category=DefCat.ImageCats,ItemName="Scanned forms",ItemValue="F",ItemOrder=90 });
			long defNumOther=Crud.DefCrud.Insert(new Def { Category=DefCat.ImageCats,ItemName="Other",ItemValue="",ItemOrder=91 });
			Cache.Refresh(InvalidType.AllLocal);
			_patient=new Patient { LName="Sample",FName="Alex",MiddleI="Q",PatStatus=PatientStatus.Patient,Language="",Email="alex@example.com" };
			_patient.PatNum=Crud.PatientCrud.Insert(_patient);
			_patient.Guarantor=_patient.PatNum;
			Crud.PatientCrud.Update(_patient);
			_sheetNum=AddSheet(SheetTypeEnum.PatientForm,"Registration",_dateTime,showInTerminal:2,isWebForm:true,dateTimeSubmitted:_dateTime.AddHours(1));
			Crud.SheetFieldCrud.Insert(new SheetField { SheetNum=_sheetNum,FieldType=SheetFieldType.InputField,FieldName="LName",FieldValue="Sample",Width=100,Height=20,XPos=5,YPos=6,FontName="Segoe UI",FontSize=9 });
			Crud.SheetFieldCrud.Insert(new SheetField { SheetNum=_sheetNum,FieldType=SheetFieldType.Parameter,FieldName="PatNum",FieldValue=_patient.PatNum.ToString() });
			//A lab slip with its laboratory, and both grids of chosen procedures; it is of a kind that Patient Forms does not list
			long laboratoryNum=Crud.LaboratoryCrud.Insert(new Laboratory { Description="Sample Lab",Email="lab@example.com" });
			_labCaseNum=Crud.LabCaseCrud.Insert(new LabCase { PatNum=_patient.PatNum,LaboratoryNum=laboratoryNum });
			long codeNum=Crud.ProcedureCodeCrud.Insert(new ProcedureCode { ProcCode="D9998",Descript="Sample work" });
			Cache.Refresh(InvalidType.AllLocal);
			long[] arrayProcNums=new[] { "3","" }.Select(x => Crud.ProcedureCrud.Insert(new Procedure { PatNum=_patient.PatNum,CodeNum=codeNum,ToothNum=x,Surf=x=="" ? "" : "MOD",ProcFee=x=="" ? 12.5 : 1250,ProcDate=_dateTime.Date })).ToArray();
			_sheetNumSlip=AddSheet(SheetTypeEnum.LabSlip,"Lab Slip",_dateTime);
			foreach((string name,string value) in new[] { ("PatNum",_patient.PatNum.ToString()),("LabCaseNum",_labCaseNum.ToString()),("ListProcNums",string.Join(",",arrayProcNums)) }) {
				Crud.SheetFieldCrud.Insert(new SheetField { SheetNum=_sheetNumSlip,FieldType=SheetFieldType.Parameter,FieldName=name,FieldValue=value });
			}
			foreach(string grid in new[] { "ProcsWithFee","ProcsNoFee" }) {
				Crud.SheetFieldCrud.Insert(new SheetField { SheetNum=_sheetNumSlip,FieldType=SheetFieldType.Grid,FieldName=grid,Width=500,Height=100,XPos=5,YPos=50 });
			}
			long sheetNumHistory=AddSheet(SheetTypeEnum.MedicalHistory,"Medical History",_dateTime);
			AddLog(EnumPermType.SheetEdit,sheetNumHistory,PatientFormsList.GetImportLogTextSheet(sheetNumHistory,"Medical History"));
			AddSheet(SheetTypeEnum.Consent,"Consent",_dateTime.Date);
			AddSheet(SheetTypeEnum.ExamSheet,"Not in this list",_dateTime);
			long sheetNumDeleted=AddSheet(SheetTypeEnum.PatientForm,"Deleted",_dateTime);
			DataCore.NonQ("UPDATE sheet SET IsDeleted=1 WHERE SheetNum="+sheetNumDeleted);
			_eFormNum=AddEForm("Health questions",EnumEFormStatus.Filled,_dateTime.AddDays(1));
			Crud.EFormFieldCrud.Insert(new EFormField { EFormNum=_eFormNum,PatNum=_patient.PatNum,FieldType=EnumEFormFieldType.TextField,ValueLabel="Name",ValueString="Alex",ItemOrder=0 });
			AddLog(EnumPermType.EFormImport,_eFormNum,PatientFormsList.GetImportLogTextEForm(_eFormNum,"Health questions"));
			AddEForm("New questions",EnumEFormStatus.None,DateTime.MinValue);
			AddEForm("Waiting questions",EnumEFormStatus.ShowInEClipboard,DateTime.MinValue);
			Crud.DocumentCrud.Insert(new Document { PatNum=_patient.PatNum,DocCategory=_defNumForms,Description="Scanned",FileName="Scanned.pdf",DateCreated=_dateTime });
			Crud.DocumentCrud.Insert(new Document { PatNum=_patient.PatNum,DocCategory=defNumOther,Description="Not a form",FileName="Other.pdf",DateCreated=_dateTime });
		}

		private static long AddSheet(SheetTypeEnum sheetType,string description,DateTime dateTime,byte showInTerminal=0,bool isWebForm=false,DateTime dateTimeSubmitted=default) {
			return Crud.SheetCrud.Insert(new Sheet { SheetType=sheetType,PatNum=_patient.PatNum,Description=description,DateTimeSheet=dateTime,FontName="Segoe UI",FontSize=9,Width=850,Height=1100,InternalNote="",
				ShowInTerminal=showInTerminal,IsWebForm=isWebForm,DateTSheetEdited=dateTime.AddMinutes(5),DateTimeSubmitted=dateTimeSubmitted });
		}

		private static long AddEForm(string description,EnumEFormStatus eFormStatus,DateTime dateTimeSubmitted) {
			return Crud.EFormCrud.Insert(new EForm { PatNum=_patient.PatNum,Description=description,DateTimeShown=_dateTime,DateTEdited=_dateTime.AddMinutes(1),Status=eFormStatus,DateTimeSubmitted=dateTimeSubmitted });
		}

		private static void AddLog(EnumPermType permType,long fKey,string text) {
			Crud.SecurityLogCrud.Insert(new SecurityLog { PermType=permType,UserNum=1,PatNum=_patient.PatNum,FKey=fKey,LogText=text,CompName="WORKSTATION-1",LogDateTime=_dateTime });
		}

		[ClassCleanup]
		public static void ClassCleanup() {
			if(_skipReason==null) {
				ScratchDb.Drop(_dbName);
				LocalWindowSizes.PathOverride=null;
				Directory.Delete(_folderTemp,recursive:true);
			}
			Prefs.ClearCache();//the other tests of this assembly have no database
			Security.CurUser=null;
		}

		[TestInitialize]
		public void TestInitialize() {
			if(_skipReason!=null) {
				Assert.Inconclusive(_skipReason);
			}
		}

		private static string? ToText(DateTime dateTime) => dateTime.Year<1880 ? null : PracticeClock.ToApiText(dateTime);

		///<summary>As the specification describes getPatientForms: facts, a yes-or-no only when it is yes; here in no order that the window could rely on.</summary>
		private static JsonObject MakeForms() {
			List<JsonObject> listRows=new List<JsonObject>();
			void Add(DateTime dateTime,DateTime dateTEdited,string description,Action<JsonObject> actionMore) {
				JsonObject jsonObject=new JsonObject { ["DateTime"]=ToText(dateTime),["DateTEdited"]=ToText(dateTEdited),["Description"]=description };
				actionMore(jsonObject);
				listRows.Add(jsonObject);
			}
			bool IsLogged(EnumPermType permType,long fKey) => DataCore.GetTable("SELECT 1 FROM securitylog WHERE PermType="+(int)permType+" AND FKey="+fKey).Rows.Count>0;
			foreach(EForm eForm in Crud.EFormCrud.SelectMany("SELECT * FROM eform WHERE PatNum="+_patient.PatNum)) {
				Add(eForm.DateTimeShown,eForm.DateTEdited,eForm.Description,x => {
					x["EFormNum"]=eForm.EFormNum;
					x["Status"]=eForm.Status.ToString();
					x["DateTimeSubmitted"]=ToText(eForm.DateTimeSubmitted);
					if(IsLogged(EnumPermType.EFormImport,eForm.EFormNum)) {
						x["IsImported"]=true;
					}
				});
			}
			foreach(Document document in Crud.DocumentCrud.SelectMany("SELECT * FROM document WHERE DocCategory="+_defNumForms+" AND PatNum="+_patient.PatNum)) {
				Add(document.DateCreated,document.DateTStamp,document.Description,x => {
					x["DocNum"]=document.DocNum;
					x["DocCategory"]=document.DocCategory;
				});
			}
			foreach(Sheet sheet in Crud.SheetCrud.SelectMany("SELECT * FROM sheet WHERE IsDeleted=0 AND SheetType IN ("+(int)SheetTypeEnum.PatientForm+","+(int)SheetTypeEnum.MedicalHistory+","+(int)SheetTypeEnum.Consent+") AND PatNum="+_patient.PatNum+" ORDER BY SheetNum DESC")) {
				Add(sheet.DateTimeSheet,sheet.DateTSheetEdited,sheet.Description,x => {
					x["SheetNum"]=sheet.SheetNum;
					x["SheetType"]=sheet.SheetType.ToString();
					x["ShowInTerminal"]=(int)sheet.ShowInTerminal;
					x["DateTimeSubmitted"]=ToText(sheet.DateTimeSubmitted);
					if(sheet.IsWebForm) {
						x["IsWebForm"]=true;
					}
					if(IsLogged(EnumPermType.SheetEdit,sheet.SheetNum)) {
						x["IsImported"]=true;
					}
				});
			}
			return new JsonObject { ["PatNum"]=_patient.PatNum,["Covers"]=new JsonObject { ["PatNums"]=new JsonArray(_patient.PatNum) },["Forms"]=ScreenPractice.ToArray(listRows) };
		}

		private static JsonObject MakeLetterToothChart(string sheetDefNum) {
			Assert.AreEqual("77",sheetDefNum);
			return new JsonObject { ["PatNum"]=_patient.PatNum,["Date"]=DateTime.Today.ToString("yyyy-MM-dd"),["Covers"]=new JsonObject { ["PatNums"]=new JsonArray(_patient.PatNum) },
				["Procedures"]=ScreenPractice.ToArray(Procedures.GetCompletedForDateRange(DateTime.Today,DateTime.Today,listPatNums:new List<long> { _patient.PatNum },includeGroupNote:true).OrderBy(x => x.ProcNum).Select(x => new JsonObject {
					["ProcNum"]=x.ProcNum,["CodeNum"]=x.CodeNum,["ProcStatus"]=x.ProcStatus.ToString(),["ToothNum"]=x.ToothNum,["ToothRange"]=x.ToothRange,["Surf"]=x.Surf,["IsLingualClassV"]=false,
					["ProvNum"]=x.ProvNum==0 ? null : JsonValue.Create(x.ProvNum),["HideGraphics"]=x.HideGraphics })),
				["ToothInitials"]=ScreenPractice.ToArray(ToothInitials.GetPatientData(_patient.PatNum).Select(x => new JsonObject { ["ToothInitialNum"]=x.ToothInitialNum,["ToothNum"]=x.ToothNum,["InitialType"]=x.InitialType.ToString(),
					["Movement"]=(decimal)x.Movement,["DrawingSegment"]=x.DrawingSegment,["ColorDraw"]=x.ColorDraw.ToArgb(),["DrawText"]=x.DrawText })),
				["OrthoHardwares"]=ScreenPractice.ToArray(OrthoHardwares.GetPatientData(_patient.PatNum).Select(x => new JsonObject { ["OrthoHardwareNum"]=x.OrthoHardwareNum,["OrthoHardwareSpecNum"]=x.OrthoHardwareSpecNum,
					["OrthoHardwareType"]=x.OrthoHardwareType.ToString(),["ToothRange"]=x.ToothRange })) };
		}

		///<summary>By date, then by number, as the service gives them.</summary>
		private static JsonObject MakeRecords(string part) {
			JsonObject records=new JsonObject { ["PatNum"]=_patient.PatNum,["Covers"]=new JsonObject { ["PatNums"]=new JsonArray(_patient.PatNum) } };
			if(part=="Procedures") {
				records["Procedures"]=ScreenPractice.ToArray(Crud.ProcedureCrud.SelectMany("SELECT * FROM procedurelog WHERE PatNum="+_patient.PatNum+" AND ProcStatus!=6 ORDER BY ProcDate,ProcNum").Select(x => new JsonObject {
					["ProcNum"]=x.ProcNum,["ProcDate"]=x.ProcDate.ToString("yyyy-MM-dd"),["ProcStatus"]=x.ProcStatus.ToString(),["IsInProcess"]=false,["CodeNum"]=x.CodeNum,["ProcCode"]="D9998",["Description"]="Sample work",
					["ToothNum"]=x.ToothNum,["Surf"]=x.Surf,["IsLingualClassV"]=false,["ProcFee"]=x.ProcFee }));
				return records;
			}
			records["Appointments"]=ScreenPractice.ToArray(Crud.AppointmentCrud.SelectMany("SELECT * FROM appointment WHERE PatNum="+_patient.PatNum).Select(x => new JsonObject { ["AptNum"]=x.AptNum,["AptStatus"]=x.AptStatus.ToString(),
				["AptDateTime"]=PracticeClock.ToApiText(x.AptDateTime),["NextAptNum"]=null,["ProvNum"]=null,["ClinicNum"]=null,["Minutes"]=30,["ProcDescript"]="",["Note"]="" }));
			return records;
		}

		private static JsonObject MakeSheet(long sheetNum) {
			Sheet sheet=Crud.SheetCrud.SelectOne(sheetNum);
			List<SheetField> listSheetFields=Crud.SheetFieldCrud.SelectMany("SELECT * FROM sheetfield WHERE SheetNum="+sheetNum+" ORDER BY SheetFieldNum");
			JsonObject whole=new JsonObject { ["Sheet"]=FormsKit.ToJson(sheet),["Signatures"]=new JsonArray(),["Fields"]=ScreenPractice.ToArray(listSheetFields.Select(x => FormsKit.ToJson(x))) };
			List<string> listGrids=listSheetFields.Where(x => x.FieldType==SheetFieldType.Grid).Select(x => x.FieldName).ToList();
			if(listGrids.Count>0) {
				List<Procedure> listProcedures=Crud.ProcedureCrud.SelectMany("SELECT * FROM procedurelog WHERE ProcNum IN ("+listSheetFields.Single(x => x.FieldName=="ListProcNums").FieldValue+") ORDER BY ProcNum");
				whole["Grids"]=ScreenPractice.ToArray(listGrids.Select(x => new JsonObject { ["FieldName"]=x,["Rows"]=ScreenPractice.ToArray(listProcedures.Select(y => {
					JsonObject row=new JsonObject { ["ProcNum"]=y.ProcNum,["ProcDate"]=y.ProcDate.ToString("yyyy-MM-dd"),["ProcCode"]="D9998",["Descript"]="Sample work",["ToothNum"]=y.ToothNum,["Surf"]=y.Surf };
					if(x=="ProcsWithFee") {
						row["ProcFee"]=y.ProcFee;
					}
					return row;
				})) }));
			}
			if(sheet.SheetType==SheetTypeEnum.LabSlip) {
				whole["LaboratoryEmail"]="lab@example.com";
			}
			return whole;
		}

		private static JsonObject MakeEForm(long eFormNum) {
			EForm eForm=Crud.EFormCrud.SelectOne(eFormNum);
			return new JsonObject { ["EForm"]=FormsKit.ToJson(eForm),["Signatures"]=new JsonArray(),["IsAutoImportDue"]=false,
				["Fields"]=ScreenPractice.ToArray(Crud.EFormFieldCrud.SelectMany("SELECT * FROM eformfield WHERE EFormNum="+eFormNum+" ORDER BY ItemOrder").Select(x => FormsKit.ToJson(x))) };
		}
		#endregion The practice

		private static FormPatientForms MakeWindow() => new FormPatientForms { PatNum=_patient.PatNum };

		private static GridOD GetGrid(FormPatientForms formPatientForms) => WindowRig.Get<GridOD>(formPatientForms,"gridMain");

		private static void WaitRows(FormPatientForms formPatientForms,int count) {
			WaitUntil(() => GetGrid(formPatientForms).ListGridRows.Count==count,count+" forms");
			Pump();
		}

		private static string GetButtons(FormPatientForms formPatientForms) {
			return string.Join(" | ",WindowRig.Get<ToolBarOD>(formPatientForms,"toolBarMain").Buttons.Cast<ODToolBarButton>().Where(x => x.Text!="").Select(x => x.Text+(x.Enabled ? "" : " (off: "+x.ToolTipText+")")));
		}

		private static void Choose(FormPatientForms formPatientForms,string radioButton) {
			new[] { "radioShowBoth","radioShowSheets","radioShowEForms","radioSortByDateTime","radioSortByDescDateT" }.Where(x => x.StartsWith(radioButton.Substring(0,9),StringComparison.Ordinal)).ToList()
				.ForEach(x => WindowRig.Get<RadioButton>(formPatientForms,x).Checked=x==radioButton);
			Invoke(formPatientForms,"FillGrid",false);
		}

		private static void Invoke(FormPatientForms formPatientForms,string method,params object[] arrayArgs) {
			typeof(FormPatientForms).GetMethod(method,BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(formPatientForms,arrayArgs);
		}

		///<summary>Every way to show and to sort them, and the buttons for each row.</summary>
		[TestMethod]
		public void TheList_IsTheSame_FromTheDatabase_AndFromTheApi() {
			List<string>[] arrayLines=new List<string>[2];
			for(int i=0;i<2;i++) {
				using Rig rig=new Rig(i==1);
				List<string> listLines=arrayLines[i]=new List<string>();
				List<string> listShown=InWindow(MakeWindow,"FormPatientForms_Load",form => {
					WaitRows(form,7);
					if(i==1) {
						CollectionAssert.AreEquivalent(new[] { PathForms.Substring("/api/v1".Length),"/patients" },rig.TakeAsked().Split('\n').Select(x => x.Split('?')[0]).ToArray());
					}
					listLines.Add(form.Text);
					listLines.Add("nothing selected: "+GetButtons(form));
					GridOD grid=GetGrid(form);
					foreach(string sort in new[] { "radioSortByDateTime","radioSortByDescDateT" }) {
						Choose(form,sort);
						foreach(string show in new[] { "radioShowSheets","radioShowEForms","radioShowBoth" }) {
							Choose(form,show);
							listLines.Add(sort+", "+show);
							listLines.AddRange(GetRows(grid));
						}
					}
					for(int row=0;row<grid.ListGridRows.Count;row++) {
						grid.SetAll(false);
						grid.SetSelected(row,true);
						WindowRig.Call(form,"UpdateToolBar");
						listLines.Add(grid.ListGridRows[row].Cells[3].Text+": "+GetButtons(form));
					}
					if(i==1) {
						Assert.AreEqual("",rig.TakeAsked(),"What is shown is sorted and filtered here.");
					}
				});
				CollectionAssert.AreEqual(Array.Empty<string>(),listShown);
			}
			CollectionAssert.AreEqual(arrayLines[0],arrayLines[1],"Database:\n"+string.Join("\n",arrayLines[0])+"\nAPI:\n"+string.Join("\n",arrayLines[1]));
			string text=string.Join("\n",arrayLines[1]);
			foreach(string part in new[] { "Patient Forms for Alex Q Sample","Kiosk, Submitted online","Imported","Waiting for patient","Scanned forms" }) {
				StringAssert.Contains(text,part);
			}
		}

		[TestMethod]
		public void WhatAnotherComputerChanges_ShowsByItself_WithTheSameRowSelected() {
			using Rig rig=new Rig(isApi:true);
			long sheetNumNew=0;
			try {
				InWindow(MakeWindow,"FormPatientForms_Load",form => {
					WaitRows(form,7);
					GridOD grid=GetGrid(form);
					int row=grid.ListGridRows.FindIndex(x => x.Cells[3].Text=="Health questions");
					grid.SetSelected(row,true);
					sheetNumNew=AddSheet(SheetTypeEnum.PatientForm,"A new one",_dateTime.AddDays(-3));
					rig.Happens("sheet.created",_patient.PatNum);
					WaitRows(form,8);
					Assert.AreEqual("Health questions",grid.ListGridRows[grid.GetSelectedIndex()].Cells[3].Text);
				});
			}
			finally {
				DataCore.NonQ("DELETE FROM sheet WHERE SheetNum="+sheetNumNew);
			}
		}

		[TestMethod]
		public void WithoutAnAnswer_ItSaysSo_AndTheFormsComeAsSoonAsThereIsOne() {
			using Rig rig=new Rig(isApi:true);
			rig.Practice.IsDown=true;
			InWindow(MakeWindow,"FormPatientForms_Load",form => {
				ScreenNoticePanel screenNoticePanel=WindowRig.Get<ScreenNoticePanel>(WindowRig.Get<object>(form,"_apiList"),"_screenNoticePanel");
				WaitUntil(() => screenNoticePanel.Text.Contains("The list cannot be shown now."),"the reason");
				Assert.AreEqual(0,GetGrid(form).ListGridRows.Count);
				StringAssert.Contains(GetButtons(form),"Import (off");
				rig.Practice.IsDown=false;
				WaitRows(form,7);
			});
		}

		///<summary>Column by column.</summary>
		[TestMethod]
		public void AWholeSheet_AndEForm_AreTheSame() {
			string[] arrayTexts=new string[2];
			for(int i=0;i<2;i++) {
				using Rig rig=new Rig(i==1);
				Sheet? sheet=null;
				EForm? eForm=null;
				CollectionAssert.AreEqual(Array.Empty<string>(),WindowRig.Run(() => {
					Assert.IsTrue(FormOpenL.TryGetSheet(_sheetNum,out sheet));
					Assert.IsTrue(FormOpenL.TryGetEForm(_eFormNum,out eForm));
				}));
				if(i==1) {
					Assert.AreEqual("/sheets/"+_sheetNum+"/Whole\n/eforms/"+_eFormNum+"/Whole",rig.TakeAsked());
				}
				Assert.AreEqual(_patient.PatNum.ToString(),sheet!.Parameters.Single().ParamValue.ToString());
				arrayTexts[i]=string.Join("\n",new TableBase[] { sheet }.Concat(sheet.SheetFields).Append(eForm!).Concat(eForm!.ListEFormFields).Select(Describe));
			}
			Assert.AreEqual(arrayTexts[0],arrayTexts[1]);
		}

		///<summary>What Fill Sheet draws and sends of a lab slip: both grids, and the addresses that E-mail starts with.</summary>
		[TestMethod]
		public void ALabSlip_HasTheSameGrids_AndGoesToTheSameAddress() {
			string[] arrayTexts=new string[2];
			for(int i=0;i<2;i++) {
				using Rig rig=new Rig(i==1);
				CollectionAssert.AreEqual(Array.Empty<string>(),WindowRig.Run(() => {
					Assert.IsTrue(FormOpenL.TryGetSheet(_sheetNumSlip,out Sheet? sheet));
					arrayTexts[i]=string.Join("\n",new[] { "ProcsWithFee","ProcsNoFee" }.Select(x => SheetDataTableUtil.GetDataTableForGridType(sheet,null,x,null,null)).Select(x => string.Join("|",x.Columns.Cast<DataColumn>().Select(y => y.ColumnName))
						+"\n"+string.Join("\n",x.Rows.Cast<DataRow>().Select(y => string.Join("|",y.ItemArray)))));
					using FormSheetFillEdit formSheetFillEdit=new FormSheetFillEdit { SheetCur=sheet };
					object? Call(string method) => typeof(FormSheetFillEdit).GetMethod(method,BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(formSheetFillEdit,null);
					Patient patient=(Patient)Call("GetPatientOfSheet")!;
					arrayTexts[i]+="\n"+patient.GetNameLF()+", "+patient.Email+", "+Call("GetLabEmail");
				}));
			}
			Assert.AreEqual(arrayTexts[0],arrayTexts[1]);
			foreach(string part in new[] { "D9998|Sample work|3|MOD|$1,250.00","Sample, Alex Q, alex@example.com, lab@example.com" }) {
				StringAssert.Contains(arrayTexts[1],part);
			}
		}

		///<summary>An e-mail can be written without a right to the patient's or the lab case's own fields: it then starts without an address.</summary>
		[TestMethod]
		public void WithoutTheRight_TheEmailStartsWithoutAnAddress() {
			using Rig rig=new Rig(isApi:true);
			WindowRig.Run(() => {
				Assert.IsTrue(FormOpenL.TryGetSheet(_sheetNumSlip,out Sheet? sheet));
				rig.Practice.CodeRefusal="permission_required";
				using FormSheetFillEdit formSheetFillEdit=new FormSheetFillEdit { SheetCur=sheet };
				Patient patient=(Patient)typeof(FormSheetFillEdit).GetMethod("GetPatientOfSheet",BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(formSheetFillEdit,null)!;
				Assert.AreEqual((_patient.PatNum,""),(patient.PatNum,patient.Email));
				Assert.AreEqual("lab@example.com",typeof(FormSheetFillEdit).GetMethod("GetLabEmail",BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(formSheetFillEdit,null),"It came with the slip.");
				sheet.LaboratoryEmail=null!;//a new one
				Assert.AreEqual("",typeof(FormSheetFillEdit).GetMethod("GetLabEmail",BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(formSheetFillEdit,null));
			});
		}

		private static string Describe(TableBase row) {
			return row.GetType().Name+": "+string.Join(", ",row.GetType().GetFields(BindingFlags.Public|BindingFlags.Instance).Where(x => x.FieldType.IsValueType || x.FieldType==typeof(string)).OrderBy(x => x.Name,StringComparer.Ordinal)
				.Select(x => x.Name+"="+x.GetValue(row)));
		}

		///<summary>Exam Sheets: the list by date, for all types and for one, and the page of the one that is chosen. A questionnaire with its answers.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void ExamSheets_AndAQuestionnaire_AreTheSame() {
			List<long> listSheetNums=new List<long> { AddSheet(SheetTypeEnum.ExamSheet,"Second exam",_dateTime.AddDays(1)),AddSheet(SheetTypeEnum.ExamSheet,"First exam",_dateTime) };
			listSheetNums.ForEach(x => Crud.SheetFieldCrud.Insert(new SheetField { SheetNum=x,FieldType=SheetFieldType.StaticText,FieldName="",FieldValue="Sample exam",Width=300,Height=40,XPos=50,YPos=60,
				FontName="Segoe UI",FontSize=20 }));
			long formPatNum=Crud.FormPatCrud.Insert(new OpenPmsDentalBusiness.FormPat { PatNum=_patient.PatNum,FormDateTime=_dateTime });
			foreach((string question,int order) in new[] { ("Second question",2),("First question",1) }) {
				Crud.QuestionCrud.Insert(new OpenPmsDentalBusiness.Question { PatNum=_patient.PatNum,FormPatNum=formPatNum,ItemOrder=order,Description=question,Answer="Sample answer" });
			}
			try {
				string[] arrayTexts=new string[2];
				for(int i=0;i<2;i++) {
					using Rig rig=new Rig(i==1);
					if(i==1) {
						ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.Images || x==ApiArea.Clinical;
						//All three: the first in the list, whose page is shown, is the practice's own, of the same moment as "First exam".
						Crud.SheetCrud.SelectMany("SELECT * FROM sheet WHERE PatNum="+_patient.PatNum+" AND SheetType="+(int)SheetTypeEnum.ExamSheet).ForEach(x => rig.Practice.DictLists["/api/v1/sheets/"+x.SheetNum+"/Whole"]=_ => MakeSheet(x.SheetNum));
					}
					CollectionAssert.AreEqual(Array.Empty<string>(),InWindow(() => {
						System.Threading.SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext());
						return new FormExamSheets { PatNum=_patient.PatNum };
					},"FormExamSheets_Load",form => {
						GridOD grid=WindowRig.Get<GridOD>(form,"gridMain");
						WaitUntil(() => grid.ListGridRows.Count==3,"the sheets");
						arrayTexts[i]=form.Text+"\n"+string.Join("\n",GetRows(grid));
						if(isApiOn()) {
							WaitUntil(() => typeof(FormExamSheets).GetField("_bitmapPreview",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(form)!=null,"the page");
						}
					}));
					OpenPmsDentalBusiness.FormPat formPat=FormPats.GetOne(formPatNum);
					arrayTexts[i]+="\n"+formPat.FormDateTime+" "+string.Join(",",formPat.QuestionList.Select(x => x.Description+"="+x.Answer));
					bool isApiOn() => i==1;
				}
				Assert.AreEqual(arrayTexts[0],arrayTexts[1]);
				StringAssert.Contains(arrayTexts[1],"First exam");
				StringAssert.Contains(arrayTexts[1],"Not in this list","The practice's own, which Patient Forms has not: it is an exam sheet too.");
				StringAssert.Contains(arrayTexts[1],"First question=Sample answer,Second question=Sample answer");
			}
			finally {
				DataCore.NonQ("DELETE FROM sheetfield WHERE SheetNum IN ("+string.Join(",",listSheetNums)+")");
				DataCore.NonQ("DELETE FROM sheet WHERE SheetNum IN ("+string.Join(",",listSheetNums)+")");
				DataCore.NonQ("DELETE FROM question WHERE FormPatNum="+formPatNum);
				DataCore.NonQ("DELETE FROM formpat WHERE FormPatNum="+formPatNum);
			}
		}

		private static FormSheetProcSelect MakeProcSelect() {
			System.Threading.SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext());//what an await comes back to, as inside the program's own message loop; the thread ends with the test
			return new FormSheetProcSelect { PatNum=_patient.PatNum };
		}

		///<summary>The procedures to choose from for a consent form.</summary>
		[TestMethod]
		public void TheProceduresToChooseFrom_AreTheSame_AndTheirNumbersCome() {
			string[] arrayTexts=new string[2];
			for(int i=0;i<2;i++) {
				using Rig rig=new Rig(i==1);
				CollectionAssert.AreEqual(Array.Empty<string>(),InWindow(() => MakeProcSelect(),"FormSheetProcSelect_Load",form => {
					GridOD grid=WindowRig.Get<GridOD>(form,"gridProcs");
					WaitUntil(() => grid.ListGridRows.Count==2,"the procedures");
					arrayTexts[i]=string.Join("\n",GetRows(grid));
					grid.SetAll(true);
					WindowRig.CallWith(form,"butOK_Click",EventArgs.Empty);
					arrayTexts[i]+="\n"+string.Join(",",form.ListProcNumsSelected);
				}));
				if(i==1) {
					Assert.AreEqual("/patients/"+_patient.PatNum+"/RecordsForSheet?Parts=Procedures",rig.TakeAsked());
				}
			}
			Assert.AreEqual(arrayTexts[0],arrayTexts[1]);
			StringAssert.Contains(arrayTexts[1],"|3|MOD|Sample work|");
		}

		///<summary>A layout that names the appointment: with one there is nothing to choose, with none it stays empty, and without an answer no form is made.</summary>
		[TestMethod]
		public void TheAppointmentThatALetterNames_IsTheOnlyOne() {
			SheetDef MakeLayout() => new SheetDef(SheetTypeEnum.PatientLetter) { SheetType=SheetTypeEnum.PatientLetter,Description="Letter",FontName="Segoe UI",FontSize=9,Width=850,Height=1100,Parameters=SheetParameter.GetForType(SheetTypeEnum.PatientLetter),
				SheetFieldDefs=new List<SheetFieldDef> { new SheetFieldDef { FieldType=SheetFieldType.StaticText,FieldName="",FieldValue="On [apptDateMonthSpelled]",Language="" } } };
			bool Set(out object? aptNum) {
				SheetDef sheetDef=MakeLayout();//the sheet takes its parameters over from it
				Sheet sheet=SheetUtil.CreateSheet(sheetDef,_patient.PatNum);
				bool isChosen=(bool)typeof(FormSheetProcSelect).Assembly.GetType("OpenPmsDental.SheetUtilL")!.GetMethod("SetApptProcParamsForSheet")!.Invoke(null,new object[] { sheet,sheetDef,_patient.PatNum })!;
				aptNum=SheetParameter.GetParamByName(sheet.Parameters,"AptNum")?.ParamValue;
				return isChosen;
			}
			for(int i=0;i<2;i++) {
				using Rig rig=new Rig(i==1);
				long aptNumNew=0;
				try {
					WindowRig.Run(() => {
						Assert.IsTrue(Set(out object? aptNum));
						Assert.AreEqual(0L,aptNum);
						aptNumNew=Crud.AppointmentCrud.Insert(new Appointment { PatNum=_patient.PatNum,AptDateTime=_dateTime,AptStatus=ApptStatus.Scheduled,Pattern="/XX/" });
						Assert.IsTrue(Set(out aptNum));
						Assert.AreEqual(aptNumNew,aptNum);
						if(i==1) {
							rig.Practice.IsDown=true;
							Assert.IsFalse(Set(out aptNum));
							Assert.IsNull(aptNum);
						}
					});
				}
				finally {
					DataCore.NonQ("DELETE FROM appointment WHERE AptNum="+aptNumNew);
				}
			}
		}

		///<summary>What the chart of a referral letter is drawn from, and the work of the day, which through the API comes with the filling.</summary>
		[TestMethod]
		public void TheChartOfAReferralLetter_IsDrawnFromTheSame() {
			SheetDef MakeLayout() => new SheetDef(SheetTypeEnum.ReferralLetter) { SheetDefNum=77,SheetType=SheetTypeEnum.ReferralLetter,Description="Referral",FontName="Segoe UI",FontSize=9,Width=850,Height=1100,
				Parameters=SheetParameter.GetForType(SheetTypeEnum.ReferralLetter),SheetFieldDefs=new List<SheetFieldDef> { new SheetFieldDef { FieldType=SheetFieldType.Special,FieldName="toothChart",FieldValue="",Language="" },
				new SheetFieldDef { FieldType=SheetFieldType.Grid,FieldName="ReferralLetterProceduresCompleted",FieldValue="",Language="" } } };
			string[] arrayTexts=new string[2];
			long procNum=0;
			long toothInitialNum=0;
			using System.Drawing.Bitmap bitmap=new System.Drawing.Bitmap(1,1);
			try {
				using(Rig rig=new Rig(isApi:false)) {
					procNum=Crud.ProcedureCrud.Insert(new Procedure { PatNum=_patient.PatNum,CodeNum=Crud.ProcedureCodeCrud.SelectOne("SELECT * FROM procedurecode WHERE ProcCode='D9998'").CodeNum,ToothNum="8",Surf="MI",ToothRange="",
						ProcStatus=ProcStat.C,ProcDate=DateTime.Today,ProvNum=1 });
					toothInitialNum=Crud.ToothInitialCrud.Insert(new ToothInitial { PatNum=_patient.PatNum,ToothNum="17",InitialType=ToothInitialType.Missing,DrawingSegment="",DrawText="" });
				}
				for(int i=0;i<2;i++) {
					using Rig rig=new Rig(i==1);
					SheetDef sheetDef=MakeLayout();
					Sheet sheet=SheetUtil.CreateSheet(sheetDef,_patient.PatNum);
					LetterToothCharts.SetParameters(sheet,sheetDef,_patient.PatNum,DateTime.Today,LetterToothCharts.Read(sheetDef,_patient.PatNum),(listProcedures,facts) => {
						Assert.AreEqual(i==1,facts!=null);
						arrayTexts[i]=string.Join("\n",listProcedures.Select(x => x.ProcNum+"|"+x.CodeNum+"|"+x.ProcStatus+"|"+x.ToothNum+"|"+x.Surf+"|"+x.ProcDate+"|"+x.ProvNum))+"\n"
							+string.Join("\n",(facts?.ListToothInitials??ToothInitials.GetPatientData(_patient.PatNum)).Select(x => x.ToothNum+"|"+x.InitialType+"|"+x.Movement+"|"+x.ColorDraw.ToArgb()+"|"+x.PatNum));
						return bitmap;
					});
					Assert.AreSame(bitmap,SheetParameter.GetParamByName(sheet.Parameters,"toothChartImg").ParamValue);
					Assert.AreEqual(i==0,SheetParameter.GetParamByName(sheet.Parameters,"CompletedProcs").ParamValue!=null,"the rows of the grid");
				}
				Assert.AreEqual(arrayTexts[0],arrayTexts[1]);
				StringAssert.Contains(arrayTexts[1],"|C|8|MI|");
				StringAssert.Contains(arrayTexts[1],"17|Missing|");
			}
			finally {
				DataCore.NonQ("DELETE FROM procedurelog WHERE ProcNum="+procNum);
				DataCore.NonQ("DELETE FROM toothinitial WHERE ToothInitialNum="+toothInitialNum);
			}
		}

		///<summary>The window stopped with an error when it opened, copied or imported such a form.</summary>
		[TestMethod]
		public void AFormThatSomebodyElseDeleted_IsSaid_AndLeavesTheList() {
			foreach(bool isApi in new[] { false,true }) {
				foreach(string method in new[] { "gridMain_CellDoubleClick","butPreFill_Click","butCopy_Click","butImport_Click" }) {
					using Rig rig=new Rig(isApi);
					long sheetNum=AddSheet(SheetTypeEnum.PatientForm,"Soon gone",_dateTime.AddDays(-5));
					List<string> listShown=InWindow(MakeWindow,"FormPatientForms_Load",form => {
						WaitRows(form,8);
						GridOD grid=GetGrid(form);
						int row=grid.ListGridRows.FindIndex(x => x.Cells[3].Text=="Soon gone");
						grid.SetSelected(row,true);
						DataCore.NonQ("DELETE FROM sheet WHERE SheetNum="+sheetNum);
						Invoke(form,method,form,method=="gridMain_CellDoubleClick" ? (object)new ODGridClickEventArgs(0,row,MouseButtons.Left) : EventArgs.Empty);
						WaitRows(form,7);
					});
					Assert.AreEqual(1,listShown.Count,method+", API "+isApi+": "+string.Join(" / ",listShown));
					StringAssert.Contains(listShown[0],"This form was deleted by someone else.",method+", API "+isApi);
				}
			}
		}
	}
}
