// A mistyped number or date in a box is refused before anything is saved, printed or made from it. It counted as 0 or 01/01/0001, or the program ended. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using UnitTestsCore;

namespace BPROCTests {
	[TestClass]
	public class TypedBoxesDbTests {
		private const string FIX="Please fix data entry errors first.";

		[TestInitialize]
		public void TestInitialize() {
			ProcDb.Begin();
		}

		private static void Type(object window,string name,string text) {
			WindowRig.Get<Control>(window,name).Text=text;
		}

		///<summary>Opens the window unseen, and expects each of these messages, in this order, and no other window.</summary>
		private static void AssertRefused(Func<Form> funcMake,string methodLoad,Action<Form> action,params string[] arrayMessages) {
			List<string> listMessages=WindowRig.Run(() => {
				using Form form=funcMake();
				Assert.AreNotEqual(IntPtr.Zero,form.Handle);
				if(methodLoad!="") {
					WindowRig.Call(form,methodLoad);
				}
				action(form);
				Assert.AreEqual(DialogResult.None,form.DialogResult);
			});
			AssertMessages(listMessages,arrayMessages);
		}

		private static void AssertMessages(List<string> listMessages,params string[] arrayMessages) {
			string messages=string.Join(" | ",listMessages);
			Assert.AreEqual(arrayMessages.Length,listMessages.Count,messages);
			for(int i=0;i<arrayMessages.Length;i++) {
				StringAssert.Contains(listMessages[i],arrayMessages[i],messages);
			}
		}

		[TestMethod]
		public void RecallSetup_MaximumOfAutomaticReminders() {
			string valueBefore=PrefC.GetString(PrefName.RecallMaxNumberAutoReminders);
			AssertRefused(() => new FormRecallSetup(),"FormRecallSetup_Load",form => {
				Type(form,"textMaxAutoReminders","3x");
				WindowRig.Call(form,"butSave_Click");
			},FIX);
			Assert.AreEqual(valueBefore,PrefC.GetString(PrefName.RecallMaxNumberAutoReminders));
		}

		[TestMethod]
		public void BillingOptions_DaysOfPendingInsurance() {
			string valueBefore=PrefC.GetString(PrefName.BillingDaysExcludeInsPending);
			AssertRefused(() => new FormBillingOptions(),"FormBillingOptions_Load",form => {
				Type(form,"textDaysInsPendingExclude","3o");
				WindowRig.Call(form,"butSaveDefault_Click");
				WindowRig.Call(form,"butCreate_Click");
			},FIX,FIX);
			Assert.AreEqual(valueBefore,PrefC.GetString(PrefName.BillingDaysExcludeInsPending));
		}

		///<summary>The estimate was made from a fee of 0.00.</summary>
		[TestMethod]
		public void EditProcedure_AddEstimate_WithAMistypedFee() {
			Patient patient=PatientT.CreatePatient(suffix:"Typed",lName:"Sample",fName:"Jane");
			Procedure procedure=ProcedureT.CreateProcedure(patient,"Z7935",ProcStat.TP,"",50,provNum:PrefC.GetLong(PrefName.PracticeDefaultProv));
			AssertRefused(() => new FormProcEdit(Procedures.GetOneProc(procedure.ProcNum,true),Patients.GetPat(patient.PatNum),Patients.GetFamily(patient.PatNum)),"FormProcInfo_Load",form => {
				Type(form,"textProcFee","1O0");
				WindowRig.Call(form,"butAddEstimate_Click");
			},"Please enter a valid amount.");
		}

		[TestMethod]
		public void Reconcile_IsNotPrinted_WithAMistypedDateOrBalance() {
			foreach((string name,string text) in new[] { ("textDate","13/45/2026"),("textStart","1O0.00"),("textEnd","1O0.00") }) {
				AssertRefused(() => new FormReconcileEdit(new Reconcile { DateReconcile=DateTime.Today }),"",form => {
					Type(form,"textDate",DateTime.Today.ToShortDateString());
					Type(form,"textStart","0.00");
					Type(form,"textEnd","0.00");
					Type(form,name,text);
					WindowRig.Call(form,"butPrint_Click");
				},FIX);
			}
		}

		[TestMethod]
		public void Equipment_IsNotPrinted_WithAMistypedDate() {
			AssertRefused(() => new FormEquipment(),"FormEquipment_Load",form => {
				Type(form,"textDateStart","13/45/2026");
				WindowRig.Call(form,"butPrint_Click");
			},"Invalid date.");
		}

		///<summary>The list on the screen takes a mistyped number for blank while somebody types.</summary>
		[TestMethod]
		public void OutstandingInsuranceClaims_AreNotPrintedOrExported_WithMistypedDays() {
			AssertRefused(() => new FormRpOutstandingIns(),"FormRpOutIns_Load",form => {
				WindowRig.Get<OpenPmsDental.UI.TabControl>(form,"tabControlDate").SelectedTab=WindowRig.Get<OpenPmsDental.UI.TabPage>(form,"tabDaysOld");
				Type(form,"textDaysOldMin","3o");
				WindowRig.Call(form,"butPrint_Click");
				WindowRig.Call(form,"butExport_Click");
			},FIX,FIX);
		}

		///<summary>Another course chosen, or an evaluation closed, with a mistyped or blank date or a mistyped provider number in the box: the program ended. Refresh says what is wrong.</summary>
		[TestMethod]
		public void Evaluations_KeepTheirList_WhileABoxIsMistyped() {
			foreach((string name,string text,string message) in new[] { ("textDateStart","13/45/2026",FIX),("textDateStart","","Please enter a date."),
				("textProvNum","12a","Please enter a valid provider number.") })
			{
				AssertRefused(() => new FormEvaluations(),"FormEvaluations_Load",form => {
					Type(form,name,text);
					WindowRig.Call(form,"comboCourse_SelectionChangeCommitted");
					WindowRig.Call(form,"butRefresh_Click");
				},message);
			}
		}

		[TestMethod]
		public void SheetComboBox_TabOrder() {
			SheetFieldDef sheetFieldDef=new SheetFieldDef { FieldType=SheetFieldType.ComboBox,FieldName="",FieldValue=";A|B",XPos=10,YPos=10,Width=100,Height=20,TabOrder=7,ReportableName="",UiLabelMobile="" };
			AssertRefused(() => new FormSheetFieldComboBox { SheetDefCur=new SheetDef { SheetType=SheetTypeEnum.PatientForm,Width=850,Height=1100,PageCount=1 },SheetFieldDefCur=sheetFieldDef },"FormSheetFieldComboBox_Load",form => {
				Type(form,"textTabOrder","1o");
				WindowRig.Call(form,"butSave_Click");
			},FIX);
			Assert.AreEqual(7,sheetFieldDef.TabOrder);
		}

		///<summary>Blank was saved as a treatment of 0 months.</summary>
		[TestMethod]
		public void Account_MonthsOfOrthoTreatment() {
			AssertMessages(WindowRig.Run(() => {
				using ControlAccount controlAccount=new ControlAccount();
				foreach(string text in new[] { "","2o","300" }) {
					Type(controlAccount,"textAutoOrthoMonthsTreat",text);
					WindowRig.Call(controlAccount,"butAutoOrthoEditMonthsTreat_Click");
				}
			}),Enumerable.Repeat("Please enter a number between 0 and 255.",3).ToArray());
		}

		[TestMethod]
		public void Child_Birthdate() {
			Child child=new Child { FName="Sam",LName="Sample",BirthDate=new DateTime(2023,5,1),Notes="",BadgeId="" };
			AssertMessages(WindowRig.Run(() => {
				FrmChildEdit frmChildEdit=new FrmChildEdit { ChildCur=child };
				WindowRig.Get<WpfControls.UI.TextBox>(frmChildEdit,"textFirstName").Text=child.FName;//its Load reads tables that no practice's database has
				WindowRig.Get<WpfControls.UI.TextVDate>(frmChildEdit,"textBirthdate").Text="13/45/2023";
				WindowRig.Call(frmChildEdit,"butSave_Click");
				Assert.IsFalse(frmChildEdit.IsDialogOK);
			}),"Please enter a valid date.");
			Assert.AreEqual(new DateTime(2023,5,1),child.BirthDate);
		}

		[TestMethod]
		public void Paragraph_LeftMargin() {
			AssertMessages(WindowRig.Run(() => {
				FrmParagraph frmParagraph=new FrmParagraph { TextIndent=5,LeftMargin=10 };
				WindowRig.Call(frmParagraph,"Frm_Load");
				WpfControls.UI.TextVInt textVIntLeftMargin=WindowRig.Get<WpfControls.UI.TextVInt>(frmParagraph,"textVIntLeftMargin");
				textVIntLeftMargin.Text="2o";
				WindowRig.Call(frmParagraph,"butSave_Click");
				Assert.IsFalse(frmParagraph.IsDialogOK);
				Assert.AreEqual(10,frmParagraph.LeftMargin);
				textVIntLeftMargin.Text="20";
				WindowRig.Call(frmParagraph,"butSave_Click");
				Assert.AreEqual((5,20),(frmParagraph.TextIndent,frmParagraph.LeftMargin));
			}),"Please fix errors first.");
		}

		///<summary>The three widths. The one for the label counts only while the label is on the left, the least width only while the width is a percentage: else the box is hidden, and nobody could correct it.</summary>
		[TestMethod]
		public void EFormRadioButtons_Widths() {
			foreach((string name,bool isLabelLeft,bool isPercentage,bool isRefused) in new[] { ("textVIntWidth",false,false,true),("textVIntWidthLabel",true,false,true),("textVIntMinWidth",false,true,true),
				("textVIntWidthLabel",false,false,false),("textVIntMinWidth",false,false,false) })
			{
				EFormField eFormField=new EFormField { FieldType=EnumEFormFieldType.RadioButtons,ValueLabel="Color",DbLink="",PickListVis="Red|Blue",PickListDb="Red|Blue",ConditionalParent="",ConditionalValue="",
					ReportableName="Before",FontScale=100,SpaceBelow=-1,SpaceToRight=-1,Width=50,WidthLabel=40,MinWidth=30,IsWidthPercentage=isPercentage,
					LabelAlign=isLabelLeft ? EnumEFormLabelAlign.LeftLeft : EnumEFormLabelAlign.TopLeft };
				string what=name+" "+isLabelLeft+" "+isPercentage;
				List<string> listMessages=WindowRig.Run(() => {
					FrmEFormRadioButtonsEdit frmEFormRadioButtonsEdit=new FrmEFormRadioButtonsEdit { EFormFieldCur=eFormField,ListEFormFields=new List<EFormField> { eFormField },
						EFormDefCur=new EFormDef { SpaceBelowEachField=-1,SpaceToRightEachField=-1 } };
					WindowRig.Call(frmEFormRadioButtonsEdit,"FrmEFormsRadioButtonsEdit_Load");
					WindowRig.Get<WpfControls.UI.TextVInt>(frmEFormRadioButtonsEdit,name).Text="6o";
					WindowRig.Get<WpfControls.UI.TextBox>(frmEFormRadioButtonsEdit,"textReportableName").Text="After";
					WindowRig.Call(frmEFormRadioButtonsEdit,"butSave_Click");
				});
				Assert.AreEqual(isRefused ? 1 : 0,listMessages.Count,what+": "+string.Join(" | ",listMessages));
				Assert.AreEqual((isRefused ? "Before" : "After",50),(eFormField.ReportableName,eFormField.Width),what);
			}
		}
	}
}
