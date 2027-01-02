// What a window has changed in memory without having saved it. A list gives an edit window its own object; Cancel, a save that is refused and a check that stops Save have to leave that object as it is
// stored. Otherwise the record, opened again, shows the change as if it were saved, and the next Save finds nothing to send, for it compares with that object. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.Json.Nodes;
using System.Windows.Forms;
using BPROCTests;
using DataConnectionBase;
using GroupNoteTests;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Rows;
using Crud=OpenPmsDentalBusiness.Crud;
using Screen=OpenPmsDentalBusiness.Screen;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class WindowsOwnCopyTests {
		private static readonly string _dbName=ScratchDb.NewName();
		private static string? _skipReason;

		#region The practice
		[ClassInitialize]
		public static void ClassInitialize(TestContext testContext) {
			_skipReason=ScratchDb.GetSkipReason();
			if(_skipReason!=null) {
				return;
			}
			if(!Prefs.DictIsNull()) {
				Prefs.ClearCache();
			}
			ScratchDb.Create(_dbName);
			foreach(string command in new[] {
				"INSERT INTO patient (PatNum,LName,FName,MiddleI,Preferred,Guarantor,PatStatus,AddrNote,FamFinUrgNote) VALUES (901,'Sampleton','Ann','','',901,0,'','')",
				"INSERT INTO sop (SopNum,SopCode,Description) VALUES (901,'1','Sample payer'),(902,'2','Another sample payer')",
				"INSERT INTO orthohardwarespec (OrthoHardwareSpecNum,OrthoHardwareType,Description,ItemColor,IsHidden,ItemOrder) VALUES (901,"+(int)EnumOrthoHardwareType.Bracket+",'Sample bracket',0,0,0)",
				"INSERT INTO equipment (EquipmentNum,Description,SerialNumber,ModelYear,DatePurchased,DateSold,PurchaseCost,MarketValue,Location,DateEntry,ProvNumCheckedOut,DateCheckedOut,DateExpectedBack,DispenseNote,Status) "
					+"VALUES (902,'Sample lamp','TAKEN','','2026-01-05','0001-01-01',0,0,'','2026-01-05',0,'0001-01-01','0001-01-01','','')",
			}) {
				DataCore.NonQ(command);
			}
		}

		[ClassCleanup]
		public static void ClassCleanup() {
			if(_skipReason==null) {
				ScratchDb.Drop(_dbName);
			}
			Prefs.ClearCache();//the other tests of this assembly have no database
			Security.CurUser=null;
		}

		[TestInitialize]
		public void TestInitialize() {
			if(_skipReason!=null) {
				Assert.Inconclusive(_skipReason);
			}
			ScratchDb.Connect(_dbName);
			Cache.Refresh(InvalidType.AllLocal);
		}

		[TestCleanup]
		public void TestCleanup() {
			ApiRouting.FuncIsReadRoutedOverride=null;
		}
		#endregion The practice

		#region The windows
		///<summary>Opens the window as its list does and acts in it. Questions are answered with OK or Yes.</summary>
		private static List<string> InWindow(ApiArea apiArea,Action<AreaKit> action) {
			return WindowRig.Run(() => {
				ScratchDb.Connect(_dbName);
				using AreaKit areaKit=new AreaKit(apiArea);
				ApiRouting.FuncIsReadRoutedOverride=x => false;//the scratch database has what the windows read
				action(areaKit);
			},x => {
				string text=string.Join(" ",x.Controls.Cast<Control>().Select(y => y.Text));
				if(!text.Contains("Are you sure you want to delete")) {
					return false;
				}
				x.GetType().GetMethod("Answer",BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic)!.Invoke(x,new object[] { DialogResult.OK });
				return true;
			});
		}

		private static T Open<T>(T form,string methodLoad) where T:Form {
			Assert.AreNotEqual(IntPtr.Zero,form.Handle);
			WindowRig.Call(form,methodLoad);
			return form;
		}

		private static void Type(Form form,string field,string text) {
			WindowRig.Get<Control>(form,field).Text=text;
		}

		///<summary>What was sent to change a row: one request, with these members.</summary>
		private static JsonObject TakeOneUpdate(AreaKit areaKit,params string[] arrayNames) {
			JsonObject body=areaKit.GetBody();
			Assert.AreEqual(1,areaKit.TakeRequests().Count(x => x.StartsWith("PUT ")));
			CollectionAssert.AreEquivalent(arrayNames,body.Select(x => x.Key).ToArray(),string.Join(",",body.Select(x => x.Key)));
			return body;
		}
		#endregion The windows

		[TestMethod]
		public void DecisionSupportTrigger_WithoutSave_StaysAsItWas_AndTheNextSaveIsSent() {
			InWindow(ApiArea.Clinical,areaKit => {
				EhrTrigger ehrTrigger=new EhrTrigger { EhrTriggerNum=901,Description="Sample trigger",ProblemSnomedList="",ProblemIcd9List="",ProblemIcd10List="",ProblemDefNumList="",MedicationNumList="",RxCuiList="",CvxList="",
					AllergyDefNumList="",DemographicsList="",LabLoincList="",VitalLoincList="",Instructions="",Bibliography="",Cardinality=MatchCardinality.One };
				areaKit.Rows.AddStored(ApiRowTables.Get<EhrTrigger>(),ClinicalKit.ToJson(ehrTrigger));
				void Choose(FormCdsTriggerEdit form) => WindowRig.Get<OpenPmsDental.UI.ComboBox>(form,"comboCardinality").SelectedIndex=(int)MatchCardinality.All;
				using(FormCdsTriggerEdit formCancelled=Open(new FormCdsTriggerEdit { EhrTriggerCur=ehrTrigger },"FormEhrTriggerEdit_Load")) {
					Choose(formCancelled);
					Assert.AreEqual(MatchCardinality.All,formCancelled.EhrTriggerCur.Cardinality);
				}
				Assert.AreEqual(MatchCardinality.One,ehrTrigger.Cardinality);
				areaKit.TakeRequests();
				using FormCdsTriggerEdit formCdsTriggerEdit=Open(new FormCdsTriggerEdit { EhrTriggerCur=ehrTrigger },"FormEhrTriggerEdit_Load");
				Choose(formCdsTriggerEdit);
				WindowRig.Call(formCdsTriggerEdit,"butSave_Click");
				Assert.AreEqual(DialogResult.OK,formCdsTriggerEdit.DialogResult);
				TakeOneUpdate(areaKit,"Cardinality");
			});
		}

		[TestMethod]
		public void SupplyOrder_WithoutSave_StaysWithoutAPerson() {
			InWindow(ApiArea.Supplies,areaKit => {
				SupplyOrder supplyOrder=new SupplyOrder { SupplyOrderNum=901,SupplierNum=1,DatePlaced=new DateTime(2500,1,1),Note="" };
				using FormSupplyOrderEdit formSupplyOrderEdit=Open(new FormSupplyOrderEdit { ListSuppliersAll=new List<Supplier>(),SupplyOrderCur=supplyOrder },"FormSupplyOrderEdit_Load");
				Assert.AreEqual(AreaKit.UserNumMe,formSupplyOrderEdit.SupplyOrderCur.UserNum,"The window offers who is signed in.");
				Assert.AreEqual(0,supplyOrder.UserNum);
				//Refused: the order is not there any more.
				Type(formSupplyOrderEdit,"textNote","Typed, not saved");
				WindowRig.Call(formSupplyOrderEdit,"butSave_Click");
				Assert.AreNotEqual(DialogResult.OK,formSupplyOrderEdit.DialogResult);
				Assert.AreEqual("",supplyOrder.Note);
				Assert.AreEqual(2500,supplyOrder.DatePlaced.Year);
			});
		}

		[TestMethod]
		public void Equipment_ASerialNumberThatIsTaken_ChangesNothing() {
			List<string> listMessages=InWindow(ApiArea.SetupLists,areaKit => {
				Equipment equipment=new Equipment { EquipmentNum=901,Description="Sample chair",SerialNumber="OWN",ModelYear="",DatePurchased=new DateTime(2026,1,5),Location="",DateEntry=new DateTime(2026,1,5),DispenseNote="",Status="" };
				areaKit.Rows.AddStored(ApiRowTables.Get<Equipment>(),ClinicalKit.ToJson(equipment));
				using(FormEquipmentEdit formCancelled=Open(new FormEquipmentEdit { EquipmentCur=equipment },"FormEquipmentEdit_Load")) {
					WindowRig.Call(formCancelled,"butGenerate_Click");
					Assert.AreNotEqual("OWN",WindowRig.Get<Control>(formCancelled,"textSerialNumber").Text);
					Type(formCancelled,"textLocation","Room 2");
					Type(formCancelled,"textSerialNumber","TAKEN");
					WindowRig.Call(formCancelled,"butSave_Click");
					Assert.AreNotEqual(DialogResult.OK,formCancelled.DialogResult);
				}
				Assert.AreEqual("OWN",equipment.SerialNumber);
				Assert.AreEqual("",equipment.Location);
				areaKit.TakeRequests();
				using FormEquipmentEdit formEquipmentEdit=Open(new FormEquipmentEdit { EquipmentCur=equipment },"FormEquipmentEdit_Load");
				Type(formEquipmentEdit,"textLocation","Room 2");
				WindowRig.Call(formEquipmentEdit,"butSave_Click");
				Assert.AreEqual(DialogResult.OK,formEquipmentEdit.DialogResult);
				TakeOneUpdate(areaKit,"Location");
			});
			Assert.AreEqual(1,listMessages.Count(x => x.Contains("already in use")),string.Join(" | ",listMessages));
		}

		///<summary>Not stored any more, so the save is refused.</summary>
		[TestMethod]
		public void Screening_ARefusal_LeavesTheGroupsListAsItIsStored() {
			InWindow(ApiArea.Images,areaKit => {
				Screen screen=new Screen { ScreenNum=901,ScreenGroupNum=81,Comments="",ScreenPatNum=71 };
				ScreenPat screenPat=new ScreenPat { ScreenPatNum=71,PatNum=901,ScreenGroupNum=81,PatScreenPerm=PatScreenPerm.Allowed };
				using FormScreenEdit formScreenEdit=Open(new FormScreenEdit { ScreenCur=screen,ScreenPatCur=screenPat,ScreenGroupCur=new ScreenGroup { ScreenGroupNum=81 } },"FormScreenEdit_Load");
				Type(formScreenEdit,"textComments","Typed, not saved");
				WindowRig.Call(formScreenEdit,"butSave_Click");
				Assert.AreNotEqual(DialogResult.OK,formScreenEdit.DialogResult);
				Assert.AreEqual("",screen.Comments);
				Assert.AreEqual(71,screen.ScreenPatNum);
			});
		}

		[TestMethod]
		public void Screening_ADeletionThatIsRefused_LeavesThePersonsPermission() {
			List<string> listMessages=InWindow(ApiArea.Images,areaKit => {
				Screen screen=new Screen { ScreenNum=901,ScreenGroupNum=81,Comments="",ScreenPatNum=71 };
				ScreenPat screenPat=new ScreenPat { ScreenPatNum=71,PatNum=901,ScreenGroupNum=81,PatScreenPerm=PatScreenPerm.Allowed };
				areaKit.Server.FuncRaw=x => new FakeRawAnswer { Status=403,ContentType="application/problem+json",Body=System.Text.Encoding.UTF8.GetBytes(new JsonObject { ["type"]="about:blank",["title"]="Not allowed.",
					["status"]=403,["code"]="permission-denied" }.ToJsonString()) };
				using FormScreenEdit formScreenEdit=Open(new FormScreenEdit { ScreenCur=screen,ScreenPatCur=screenPat,ScreenGroupCur=new ScreenGroup { ScreenGroupNum=81 } },"FormScreenEdit_Load");
				WindowRig.Call(formScreenEdit,"butDelete_Click");
				Assert.IsFalse(formScreenEdit.IsDeleted);
				Assert.AreEqual(PatScreenPerm.Allowed,screenPat.PatScreenPerm);
			});
			Assert.AreEqual(2,listMessages.Count,string.Join(" | ",listMessages));//the question, and why not
		}

		///<summary>A later server asks for a permission to delete a whole group, unless the one who made it deletes it on that day. The button stays as it is, and the refusal says why.</summary>
		[TestMethod]
		public void ScreeningGroup_ADeletionThatIsRefused_SaysWhichPermission_AndTheWindowStays() {
			List<string> listRequests=new List<string>();
			List<string> listMessages=InWindow(ApiArea.Images,areaKit => {
				areaKit.Server.FuncRaw=x => {
					listRequests.Add(x.Method);
					FakeRawAnswer fakeRawAnswer=x.Method=="GET" ? new FakeRawAnswer { Body=System.Text.Encoding.UTF8.GetBytes("{\"ScreenGroup\":{\"ScreenGroupNum\":81},\"Patients\":[]}") }
						: new FakeRawAnswer { Status=403,ContentType="application/problem+json",Body=System.Text.Encoding.UTF8.GetBytes(new JsonObject { ["type"]="about:blank",["title"]="Forbidden",["status"]=403,
							["code"]="forbidden",["Permissions"]=new JsonArray("Setup") }.ToJsonString()) };
					fakeRawAnswer.DictHeaders["ETag"]="\"g1\"";
					return fakeRawAnswer;
				};
				using FormScreenGroupEdit formScreenGroupEdit=new FormScreenGroupEdit(new ScreenGroup { ScreenGroupNum=81 });
				Assert.AreNotEqual(IntPtr.Zero,formScreenGroupEdit.Handle);
				WindowRig.Call(formScreenGroupEdit,"butDelete_Click");
				Assert.AreEqual(DialogResult.None,formScreenGroupEdit.DialogResult);
			});
			Assert.AreEqual("GET DELETE",string.Join(" ",listRequests),"Nothing else was tried.");
			Assert.AreEqual(2,listMessages.Count,string.Join(" | ",listMessages));//the question, and why not
			StringAssert.Contains(listMessages[1],"Not authorized for Setup");
		}

		[TestMethod]
		public void PayorType_ARefusal_LeavesTheListAsItIsStored() {
			InWindow(ApiArea.Patients,areaKit => {
				PayorType payorType=new PayorType { PayorTypeNum=901,PatNum=901,DateStart=new DateTime(2026,1,5),SopCode="1",Note="" };
				using FormPayorTypeEdit formPayorTypeEdit=Open(new FormPayorTypeEdit(payorType),"FormPayorTypeEdit_Load");
				Type(formPayorTypeEdit,"textNote","Typed, not saved");
				WindowRig.Get<OpenPmsDental.UI.ComboBox>(formPayorTypeEdit,"comboSopCode").SelectedIndex=1;
				WindowRig.Call(formPayorTypeEdit,"butSave_Click");
				Assert.AreNotEqual(DialogResult.OK,formPayorTypeEdit.DialogResult);
				Assert.AreEqual("",payorType.Note);
				Assert.AreEqual("1",payorType.SopCode);
			});
		}

		[TestMethod]
		public void Employee_SavedAfterTheNameWasMissing_IsSentWhole() {
			List<string> listMessages=InWindow(ApiArea.TimeClock,areaKit => {
				Employee employee=new Employee { EmployeeNum=901,LName="Example",FName="Bea",MiddleI="",ClockStatus="",PayrollID="",WirelessPhone="",EmailWork="",EmailPersonal="" };
				areaKit.Rows.AddStored(ApiRowTables.Get<Employee>(),ClinicalKit.ToJson(employee));
				using FormEmployeeEdit formEmployeeEdit=Open(new FormEmployeeEdit { EmployeeCur=employee },"FormEmployeeEdit_Load");
				areaKit.TakeRequests();
				Type(formEmployeeEdit,"textLName","");
				Type(formEmployeeEdit,"textFName","");
				Type(formEmployeeEdit,"textEmailWork","bea@example.com");
				WindowRig.Call(formEmployeeEdit,"butSave_Click");
				Assert.AreEqual("Example",employee.LName);
				Type(formEmployeeEdit,"textLName","Example");
				Type(formEmployeeEdit,"textFName","Bea");
				WindowRig.Call(formEmployeeEdit,"butSave_Click");
				Assert.AreEqual(DialogResult.OK,formEmployeeEdit.DialogResult);
				Assert.AreEqual("bea@example.com",(string?)TakeOneUpdate(areaKit,"EmailWork")["EmailWork"]);
			});
			Assert.AreEqual(1,listMessages.Count(x => x.Contains("Must include either first name or last name")),string.Join(" | ",listMessages));
		}

		[TestMethod]
		public void OrthoPrescription_SavedAfterTheHardwareWasMissing_KeepsItsDescription() {
			List<string> listMessages=InWindow(ApiArea.Clinical,areaKit => {
				OrthoRx orthoRx=new OrthoRx { OrthoRxNum=901,OrthoHardwareSpecNum=901,Description="Sample",ToothRange="6,11" };
				areaKit.Rows.AddStored(ApiRowTables.Get<OrthoRx>(),ClinicalKit.ToJson(orthoRx));
				using FormOrthoRxEdit formOrthoRxEdit=Open(new FormOrthoRxEdit { OrthoRxCur=orthoRx },"FormOrthoRxEdit_Load");
				areaKit.TakeRequests();
				OpenPmsDental.UI.ComboBox comboHardwareSpec=WindowRig.Get<OpenPmsDental.UI.ComboBox>(formOrthoRxEdit,"comboHardwareSpec");
				Type(formOrthoRxEdit,"textDescription","Sample, upper");
				comboHardwareSpec.SelectedIndex=0;//None
				WindowRig.Call(formOrthoRxEdit,"butSave_Click");
				Assert.AreEqual("Sample",orthoRx.Description);
				comboHardwareSpec.SetSelectedKey<OrthoHardwareSpec>(901,x => x.OrthoHardwareSpecNum);
				WindowRig.Call(formOrthoRxEdit,"butSave_Click");
				Assert.AreEqual(DialogResult.OK,formOrthoRxEdit.DialogResult);
				Assert.AreEqual("Sample, upper",(string?)TakeOneUpdate(areaKit,"Description")["Description"]);
			});
			Assert.AreEqual(1,listMessages.Count(x => x.Contains("select a hardware spec")),string.Join(" | ",listMessages));
		}

		[TestMethod]
		public void CheckBoxOfASheet_AValueClicked_IsKeptOnlyWithSave() {
			WindowRig.Run(() => {
				ScratchDb.Connect(_dbName);
				foreach(bool isSaved in new[] { false,true }) {
					SheetFieldDef sheetFieldDef=new SheetFieldDef { FieldType=SheetFieldType.CheckBox,FieldName="Gender",XPos=10,YPos=10,Width=50,Height=50,RadioButtonValue="Male",RadioButtonGroup="",UiLabelMobile="",
						UiLabelMobileRadioButton="",ReportableName="" };
					SheetDef sheetDef=new SheetDef { SheetType=SheetTypeEnum.PatientForm,Width=850,Height=1100,SheetFieldDefs=new List<SheetFieldDef> { sheetFieldDef } };
					using FormSheetFieldCheckBox formSheetFieldCheckBox=new FormSheetFieldCheckBox { SheetFieldDefCur=sheetFieldDef,SheetDefCur=sheetDef,Opacity=0,ShowInTaskbar=false };
					formSheetFieldCheckBox.Show();//what is saved depends on what is seen
					OpenPmsDental.UI.ListBox listRadio=WindowRig.Get<OpenPmsDental.UI.ListBox>(formSheetFieldCheckBox,"listRadio");
					int idxFemale=WindowRig.Get<List<string>>(formSheetFieldCheckBox,"_listRadioButtonVals").IndexOf("Female");
					Assert.IsTrue(idxFemale>=0);
					listRadio.SelectedIndex=idxFemale;
					WindowRig.Call(formSheetFieldCheckBox,"listRadio_Click");
					Assert.AreEqual("Male",sheetFieldDef.RadioButtonValue,"Without Save the sheet's own field is as it was.");
					if(isSaved) {
						WindowRig.Call(formSheetFieldCheckBox,"butSave_Click");
						Assert.AreEqual(DialogResult.OK,formSheetFieldCheckBox.DialogResult);
						Assert.AreEqual("Female",sheetFieldDef.RadioButtonValue);
					}
				}
			});
		}
	}
}
