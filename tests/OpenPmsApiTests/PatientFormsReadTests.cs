// READS-FORMS (docs/port-notes/READS-FORMS.md): Patient Forms read from a scratch database and from the stand-in of the API: the same rows, status and buttons; what another computer changes; no answer; a form
// that somebody else deleted; and a whole sheet and eForm column by column. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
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
using static OpenPmsApi.Tests.ListWindowRig;
using Crud=OpenPmsDentalBusiness.Crud;
using Document=OpenPmsDentalBusiness.Document;
using EForm=OpenPmsDentalBusiness.EForm;
using EFormField=OpenPmsDentalBusiness.EFormField;
using Patient=OpenPmsDentalBusiness.Patient;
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

		private sealed class Rig:ListWindowRig {
			public Rig(bool isApi):base(_dbName,ApiArea.Images,isApi) {
				if(!isApi) {
					return;
				}
				Practice.DictLists[PathForms]=_ => MakeForms();
				Practice.DictLists[PATIENTS]=x => ListsPractice.MakePage(x,new List<JsonObject> { ApiRowValues.ToJson(ApiRowTables.Get<Patient>(),Patients.GetPat(_patient.PatNum)) });
				Practice.DictLists["/api/v1/sheets/"+_sheetNum+"/Whole"]=_ => MakeSheet(_sheetNum);
				Practice.DictLists["/api/v1/eforms/"+_eFormNum+"/Whole"]=_ => MakeEForm(_eFormNum);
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
			_patient=new Patient { LName="Sample",FName="Alex",MiddleI="Q",PatStatus=PatientStatus.Patient,Language="" };
			_patient.PatNum=Crud.PatientCrud.Insert(_patient);
			_patient.Guarantor=_patient.PatNum;
			Crud.PatientCrud.Update(_patient);
			_sheetNum=AddSheet(SheetTypeEnum.PatientForm,"Registration",_dateTime,showInTerminal:2,isWebForm:true,dateTimeSubmitted:_dateTime.AddHours(1));
			Crud.SheetFieldCrud.Insert(new SheetField { SheetNum=_sheetNum,FieldType=SheetFieldType.InputField,FieldName="LName",FieldValue="Sample",Width=100,Height=20,XPos=5,YPos=6,FontName="Segoe UI",FontSize=9 });
			Crud.SheetFieldCrud.Insert(new SheetField { SheetNum=_sheetNum,FieldType=SheetFieldType.Parameter,FieldName="PatNum",FieldValue=_patient.PatNum.ToString() });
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

		private static JsonObject MakeSheet(long sheetNum) {
			Sheet sheet=Crud.SheetCrud.SelectOne(sheetNum);
			return new JsonObject { ["Sheet"]=FormsKit.ToJson(sheet),["Signatures"]=new JsonArray(),
				["Fields"]=ScreenPractice.ToArray(Crud.SheetFieldCrud.SelectMany("SELECT * FROM sheetfield WHERE SheetNum="+sheetNum+" ORDER BY SheetFieldNum").Select(x => FormsKit.ToJson(x))) };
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

		private static string Describe(TableBase row) {
			return row.GetType().Name+": "+string.Join(", ",row.GetType().GetFields(BindingFlags.Public|BindingFlags.Instance).Where(x => x.FieldType.IsValueType || x.FieldType==typeof(string)).OrderBy(x => x.Name,StringComparer.Ordinal)
				.Select(x => x.Name+"="+x.GetValue(row)));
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
