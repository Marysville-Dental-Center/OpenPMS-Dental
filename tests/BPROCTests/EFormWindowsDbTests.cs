// MA-ROUTE-FORMS, bugs 61 and 62 (docs/specs/api-images-forms.md, section 9): Fill eForm and the eForm designer on a scratch database, built in memory and never shown: a form
// that somebody else saved meanwhile is not written over without a question, and a form with two page breaks in a row is not saved. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using UnitTestsCore;

namespace BPROCTests {
	[TestClass]
	public class EFormWindowsDbTests {
		private Patient _patient=new Patient();

		[TestInitialize]
		public void TestInitialize() {
			ProcDb.Begin();
			_patient=PatientT.CreatePatient(suffix:"EFormWin",lName:"Sample",fName:"Jane");
		}

		///<summary>Raises the window's Load, as FrmODBase's frame does when it opens.</summary>
		private static void Load(System.Windows.FrameworkElement frm) {
			Type? type=frm.GetType();
			FieldInfo? fieldInfo=null;
			while(type!=null && fieldInfo==null) {
				fieldInfo=type.GetField("Load",BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.DeclaredOnly);
				type=type.BaseType;
			}
			((EventHandler)fieldInfo!.GetValue(frm)!).Invoke(frm,EventArgs.Empty);
		}

		private EForm StoredEForm() {
			EForm eForm=new EForm { FormType=EnumEFormType.PatientForm,PatNum=_patient.PatNum,DateTimeShown=new DateTime(2026,3,2,9,30,0),DateTEdited=new DateTime(2026,3,2,9,31,0),
				Description="History",MaxWidth=450 };
			EForms.Insert(eForm);
			EFormFields.Insert(new EFormField { EFormNum=eForm.EFormNum,PatNum=_patient.PatNum,FieldType=EnumEFormFieldType.TextField,ValueLabel="Notes",ValueString="None",DbLink="",
				PickListVis="",PickListDb="",ConditionalParent="",ConditionalValue="",ReportableName="",Width=300,FontScale=100 });
			return EForms.GetEForm(eForm.EFormNum);
		}

		///<summary>Fill eForm on the form as the database has it; before runs while it is open; then the description is changed and Save pressed. Returns the messages shown.</summary>
		private static List<string> FillAndSave(long eFormNum,Action before,out bool isClosed) {
			bool isDialogOK=false;
			List<string> listMessages=WindowRig.Run(() => {
				FrmEFormFillEdit frmEFormFillEdit=new FrmEFormFillEdit { EFormCur=EForms.GetEForm(eFormNum),Width=1000,Height=700 };
				Load(frmEFormFillEdit);
				before();
				WindowRig.Get<WpfControls.UI.TextBox>(frmEFormFillEdit,"textDescription").Text="Mine";
				WindowRig.Call(frmEFormFillEdit,"butSave_Click");
				isDialogOK=frmEFormFillEdit.IsDialogOK;
			});
			isClosed=isDialogOK;
			return listMessages;
		}

		///<summary>Bug 61: it was written over without a word. The question is answered with its X here, which is Cancel.</summary>
		[TestMethod]
		public void AnEFormSavedElsewhereMeanwhile_IsAskedAbout_AndNotWrittenOver() {
			EForm eForm=StoredEForm();
			List<string> listMessages=FillAndSave(eForm.EFormNum,() => {
				EForm eFormTheirs=EForms.GetEForm(eForm.EFormNum);
				eFormTheirs.Description="Theirs";
				eFormTheirs.DateTEdited=eForm.DateTEdited.AddMinutes(1);
				EForms.Update(eFormTheirs);
			},out bool isClosed);
			Assert.AreEqual("Theirs",EForms.GetEForm(eForm.EFormNum).Description);
			StringAssert.Contains(listMessages.Single(),"There have been changes to this form since it was loaded.");
			Assert.IsFalse(isClosed);
			//Nobody else saved it: no question.
			eForm=StoredEForm();
			Assert.AreEqual(0,FillAndSave(eForm.EFormNum,() => { },out isClosed).Count);
			Assert.IsTrue(isClosed);
			Assert.AreEqual("Mine",EForms.GetEForm(eForm.EFormNum).Description);
		}

		///<summary>Bug 62: the designer said that it cannot be, and saved the form all the same (its parent does, once it is closed with OK).</summary>
		[TestMethod]
		public void TwoPageBreaksInARow_StopTheDesignersSave() {
			(int countBreaks,bool isClosed) Save(int countBreaks,List<string> listMessages) {
				EFormDef eFormDef=new EFormDef { Description="Example",MaxWidth=450,ListEFormFieldDefs=new List<EFormFieldDef>() };
				eFormDef.ListEFormFieldDefs.Add(MakeFieldDef(1,EnumEFormFieldType.TextField));
				for(int i=0;i<countBreaks;i++) {
					eFormDef.ListEFormFieldDefs.Add(MakeFieldDef(2+i,EnumEFormFieldType.PageBreak));
				}
				eFormDef.ListEFormFieldDefs.Add(MakeFieldDef(9,EnumEFormFieldType.TextField));
				bool isDialogOK=false;
				listMessages.AddRange(WindowRig.Run(() => {
					FrmEFormDefEdit frmEFormDefEdit=new FrmEFormDefEdit { EFormDefCur=eFormDef,Width=1000,Height=700 };
					Load(frmEFormDefEdit);
					WindowRig.Call(frmEFormDefEdit,"butSave_Click");
					isDialogOK=frmEFormDefEdit.IsDialogOK;
				}));
				return (countBreaks,isDialogOK);
			}
			List<string> listMessagesShown=new List<string>();
			Assert.AreEqual((1,true),Save(1,listMessagesShown));
			Assert.AreEqual(0,listMessagesShown.Count,string.Join("|",listMessagesShown));
			Assert.AreEqual((2,false),Save(2,listMessagesShown));
			StringAssert.Contains(listMessagesShown.Single(),"Cannot have two page breaks back to back.");
		}

		private static EFormFieldDef MakeFieldDef(long eFormFieldDefNum,EnumEFormFieldType fieldType) {
			return new EFormFieldDef { EFormFieldDefNum=eFormFieldDefNum,FieldType=fieldType,ValueLabel=fieldType==EnumEFormFieldType.TextField ? "Notes" : "",DbLink="",PickListVis="",
				PickListDb="",ConditionalParent="",ConditionalValue="",ReportableName="",ItemOrder=(int)eFormFieldDefNum,FontScale=100 };
		}
	}
}
