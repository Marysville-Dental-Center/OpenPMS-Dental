// MA-ROUTE-FORMS (docs/specs/api-images-forms.md, 4.5 and section 11): eForms through the OpenPMS API: the changed answers alone, signatures made by the program and by the
// API valid in the program, a signed form locked until somebody unlocks it, a save somebody else came before, a lost answer, delete, and the window itself.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Text.Json.Nodes;
using BPROCTests;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.ImagesArea;
using WpfControls.UI;
using B=OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class EFormsRouteTests {
		private FormsKit _kit=null!;

		[TestInitialize]
		public void TestInitialize() {
			_kit=new FormsKit();
			_kit.ServeEForms();
		}

		[TestCleanup]
		public void TestCleanup() {
			_kit.Dispose();
		}

		#region A form
		private static B.EFormField Field(B.EnumEFormFieldType fieldType,string label,string value,string dbLink="") {
			return new B.EFormField { FieldType=fieldType,ValueLabel=label,ValueString=value,DbLink=dbLink,PickListVis="",PickListDb="",ConditionalParent="",ConditionalValue="",
				ReportableName="",Width=300,FontScale=100 };
		}

		private static B.EForm NewEForm() {
			B.EForm eForm=new B.EForm { FormType=B.EnumEFormType.MedicalHistory,PatNum=11,DateTimeShown=new DateTime(2026,3,2,9,30,0),DateTEdited=new DateTime(2026,3,2,9,31,0),
				Description="History",MaxWidth=450,IsNew=true };
			eForm.ListEFormFields=new List<B.EFormField> { Field(B.EnumEFormFieldType.TextField,"Phone","5555550100","WirelessPhone"),
				Field(B.EnumEFormFieldType.TextField,"Notes","None"),Field(B.EnumEFormFieldType.CheckBox,"Agree",""),Field(B.EnumEFormFieldType.SigBox,"Sign","") };
			return eForm;
		}

		private B.EForm StoredEForm(bool isSigned=false) {
			B.EForm eForm=NewEForm();
			eForm.IsNew=false;
			eForm.EFormNum=51;
			if(isSigned) {
				eForm.ListEFormFields[3].ValueString=FormsKit.SealInTheProgram(B.EForms.GetSignatureKeyData(eForm.ListEFormFields));
			}
			eForm=_kit.StoreEForm(eForm);
			Assert.AreEqual(isSigned,_kit.IsEFormSignatureValid(51));
			return eForm;
		}

		private static FormBoxSave Drawn(B.EForm eForm) {
			return new FormBoxSave(eForm.ListEFormFields[3],keyText => FormSignatures.ToSent(new List<List<PointF>> { new List<PointF> { new PointF(20,20),new PointF(80,40) } },
				new SizeF(362,79)));
		}

		private static bool Save(EFormWindowSave eFormWindowSave,B.EForm eForm,EFormSaveOptions options,params FormBoxSave[] arrayBoxes) {
			Assert.IsFalse(eFormWindowSave.IsChangedElsewhere(eForm));
			return eFormWindowSave.Save(eForm,arrayBoxes.ToList(),options);
		}
		#endregion A form

		[TestMethod]
		public void ANewForm_IsOneCall_AllItsFieldsInOrder_AndSaysWhetherAnswersImport() {
			B.EForm eForm=NewEForm();
			eForm.ListEFormFields[0].AutoImport=true;
			List<B.EFormField> listEFormFields=eForm.ListEFormFields.ToList();
			Assert.IsTrue(Save(new EFormWindowSave(eForm),eForm,new EFormSaveOptions { IsUnlocked=true,IsMedicationNone=true },Drawn(eForm)));
			JsonObject body=_kit.GetBody();
			_kit.AssertRequests("POST /eforms/Save");
			Assert.IsTrue((bool)body["IsMedicationNone"]!);
			Assert.AreEqual(4,body["Fields"]!.AsArray().Count);
			Assert.AreEqual("Notes",(string?)body["Fields"]![1]!["ValueLabelEnglish"],"the English copy the program keeps");
			Assert.IsFalse(body["Fields"]![3]!.AsObject().ContainsKey("ValueString"));
			Assert.IsFalse(eForm.IsNew);
			CollectionAssert.AreEqual(listEFormFields,eForm.ListEFormFields,"the window's own objects");
			Assert.IsTrue(eForm.ListEFormFields.All(x => x.EFormFieldNum>0 && x.EFormNum==eForm.EFormNum));
			Assert.IsTrue(_kit.IsEFormSignatureValid(eForm.EFormNum));
		}

		[TestMethod]
		public void OnlyChangedAnswers_AreSent_ByTheirNumber() {
			B.EForm eForm=StoredEForm();
			eForm.ListEFormFields[1].ValueString="Latex";
			Assert.IsFalse(Save(new EFormWindowSave(eForm),eForm,new EFormSaveOptions { IsUnlocked=true }));
			FormsKit.AssertJson("{'EFormNum':51,'EForm':{},'Fields':[{'EFormFieldNum':"+eForm.ListEFormFields[1].EFormFieldNum+",'ValueString':'Latex'}]}",_kit.GetBody());
			_kit.AssertRequests("GET /eforms/51/Whole","POST /eforms/Save");
			Save(new EFormWindowSave(eForm),eForm,new EFormSaveOptions { IsUnlocked=true });
			_kit.AssertRequests("GET /eforms/51/Whole");
		}

		[TestMethod]
		public void SignedByTheProgram_DateAndPatientChange_AndItStaysValid() {
			B.EForm eForm=StoredEForm(isSigned:true);
			eForm.DateTimeShown=new DateTime(2026,3,3,8,0,0);
			eForm.PatNum=12;
			eForm.ListEFormFields[3].ValueString="0";//what an unreadable box would give: never sent
			Save(new EFormWindowSave(eForm),eForm,new EFormSaveOptions());
			Assert.IsFalse(_kit.GetBody().ContainsKey("Fields"));
			Assert.IsTrue(_kit.IsEFormSignatureValid(51));
			Assert.AreEqual(12,_kit.StoredEForm(51).PatNum);
		}

		[TestMethod]
		public void Signed_AChangedAnswer_IsRefusedUntilUnlocked_AndSignedAgainItIsValid() {
			B.EForm eForm=StoredEForm(isSigned:true);
			eForm.ListEFormFields[2].ValueString="X";
			Assert.AreEqual("signed",Assert.ThrowsExactly<ApiException>(() => Save(new EFormWindowSave(eForm),eForm,new EFormSaveOptions())).Code);
			Assert.IsTrue(_kit.IsEFormSignatureValid(51));
			Save(new EFormWindowSave(eForm),eForm,new EFormSaveOptions { IsUnlocked=true });
			Assert.IsTrue((bool)_kit.GetBody()["ClearSignatures"]!);
			Assert.IsFalse(_kit.IsEFormSignatureValid(51));
			Save(new EFormWindowSave(eForm),eForm,new EFormSaveOptions { IsUnlocked=true },Drawn(eForm));
			Assert.IsTrue(_kit.IsEFormSignatureValid(51));
		}

		///<summary>As a sheet: a window that was locked writes back neither the old answers nor takes the new signature off.</summary>
		[TestMethod]
		public void SignedAgainElsewhereSince_ALockedWindowsSave_KeepsTheirAnswersAndTheirSignature() {
			B.EForm eForm=StoredEForm(isSigned:true);
			B.EForm eFormTheirs=_kit.StoredEForm(51);
			eFormTheirs.DateTEdited=eForm.DateTEdited.AddMinutes(5);
			eFormTheirs.ListEFormFields[1].ValueString="Penicillin";
			eFormTheirs.ListEFormFields[3].ValueString=FormsKit.SealInTheProgram(B.EForms.GetSignatureKeyData(eFormTheirs.ListEFormFields));
			_kit.StoreEForm(eFormTheirs);
			eForm.Description="Renamed here";
			EFormWindowSave eFormWindowSave=new EFormWindowSave(eForm);
			Assert.IsTrue(eFormWindowSave.IsChangedElsewhere(eForm));
			eFormWindowSave.Overwrite();
			eFormWindowSave.Save(eForm,new List<FormBoxSave>(),new EFormSaveOptions { IsLocked=true });
			Assert.IsFalse(_kit.GetBody().ContainsKey("ClearSignatures"));
			Assert.AreEqual("Renamed here",_kit.StoredEForm(51).Description);
			Assert.AreEqual("Penicillin",_kit.StoredEForm(51).ListEFormFields[1].ValueString);
			Assert.IsTrue(_kit.IsEFormSignatureValid(51));
			Assert.AreEqual("Penicillin",eForm.ListEFormFields[1].ValueString,"The window shows what is stored.");
		}

		[TestMethod]
		public void FilledElsewhereSince_IsAsked_AndWrittenOverOnlyAfterYes() {
			B.EForm eForm=StoredEForm();
			B.EForm eFormTheirs=_kit.StoredEForm(51);
			eFormTheirs.DateTEdited=eForm.DateTEdited.AddMinutes(5);
			eFormTheirs.ListEFormFields[1].ValueString="Penicillin";
			_kit.StoreEForm(eFormTheirs);
			eForm.ListEFormFields[2].ValueString="X";
			EFormWindowSave eFormWindowSave=new EFormWindowSave(eForm);
			Assert.IsTrue(eFormWindowSave.IsChangedElsewhere(eForm));
			_kit.AssertRequests("GET /eforms/51/Whole");
			eFormWindowSave.Overwrite();
			eFormWindowSave.Save(eForm,new List<FormBoxSave>(),new EFormSaveOptions { IsUnlocked=true });
			Assert.AreEqual("None",_kit.StoredEForm(51).ListEFormFields[1].ValueString);
			Assert.AreEqual("X",_kit.StoredEForm(51).ListEFormFields[2].ValueString);
		}

		[TestMethod]
		public void DeletedElsewhere_IsSaidInTheProgramsWords_AndNothingIsSent() {
			B.EForm eForm=StoredEForm();
			_kit.Api.Documents.Remove(FormsKit.PathEForm(51));
			_kit.AssertSaysDeletedElsewhere("eForm",() => Save(new EFormWindowSave(eForm),eForm,new EFormSaveOptions()));
			_kit.AssertRequests("GET /eforms/51/Whole");
		}

		[TestMethod]
		public void ALostAnswer_MakesNoSecondForm_AndStillImportsOnce() {
			B.EForm eForm=NewEForm();
			eForm.ListEFormFields[0].AutoImport=true;
			EFormWindowSave eFormWindowSave=new EFormWindowSave(eForm);
			_kit.Api.CountAnswersToLose=2;
			Assert.ThrowsExactly<ApiUnavailableException>(() => Save(eFormWindowSave,eForm,new EFormSaveOptions { IsUnlocked=true },Drawn(eForm)));
			Assert.IsTrue(eForm.IsNew);
			eForm.ListEFormFields[1].ValueString="Latex";
			Assert.IsTrue(Save(eFormWindowSave,eForm,new EFormSaveOptions { IsUnlocked=true },Drawn(eForm)));
			Assert.AreEqual(1,_kit.Api.Documents.Count);
			Assert.AreEqual("Latex",_kit.StoredEForm(eForm.EFormNum).ListEFormFields[1].ValueString);
			Assert.IsTrue(_kit.IsEFormSignatureValid(eForm.EFormNum));
			eForm.Description="History 2";
			Assert.IsFalse(Save(eFormWindowSave,eForm,new EFormSaveOptions { IsUnlocked=true }));
		}

		[TestMethod]
		public void Delete_IsOneOperation_AndADirectWriterStops() {
			B.EForm eForm=StoredEForm(isSigned:true);
			B.EForms.Delete(51,11);
			_kit.AssertRequests("GET /eforms/51/Whole","DELETE /eforms/51");
			foreach(Action action in new Action[] { () => B.EForms.Insert(eForm),() => B.EForms.Update(eForm),() => B.EFormFields.Insert(eForm.ListEFormFields[0]),
				() => B.EFormFields.DeleteForForm(51),() => B.EFormPatFields.UpdateDbLinksForRename("New","Old") })
			{
				StringAssert.Contains(Assert.ThrowsExactly<InvalidOperationException>(action).Message,"OpenPMS API");
			}
			_kit.AssertRequests();
		}

		#region The window
		private static FrmEFormFillEdit Open(B.EForm eForm) {
			FrmEFormFillEdit frmEFormFillEdit=new FrmEFormFillEdit { EFormCur=eForm,Width=1000,Height=700 };
			WpfGalleryKit.RaiseLoad(frmEFormFillEdit);
			WpfGalleryKit.LayOut(frmEFormFillEdit);//a signature box has its size from the window
			return frmEFormFillEdit;
		}

		private static CtrlEFormFill Fill(FrmEFormFillEdit frmEFormFillEdit) {
			return WindowRig.Get<CtrlEFormFill>(frmEFormFillEdit,"ctrlEFormFill");
		}

		///<summary>The window makes a new form's date from the clock and shows it without seconds.</summary>
		[TestMethod]
		[DataRow(0)]
		[DataRow(37)]
		public void Window_ANewForm_Signed_IsSavedOverTheFinishedAnswers_AndValidWhenOpenedAgain(int seconds) {
			WpfGalleryKit.RunSta(() => {
				FrmEFormFillEdit frmEFormFillEdit=Open(NewEForm());
				FormsKit.Draw(Fill(frmEFormFillEdit).GetSignatureBoxes().Single().signatureBoxWrapper);
				WindowRig.Call(frmEFormFillEdit,"butSave_Click");
				Assert.AreEqual("",string.Join("|",_kit.ListShown));
				Assert.IsTrue(frmEFormFillEdit.IsDialogOK);
				_kit.AssertRequests("POST /eforms/Save");
				B.EForm eForm=_kit.StoredEForm(frmEFormFillEdit.EFormCur.EFormNum);
				Assert.AreEqual("(555)555-0100",eForm.ListEFormFields[0].ValueString);
				Assert.IsTrue(_kit.IsEFormSignatureValid(eForm.EFormNum));
				eForm.DateTimeShown=new DateTime(2026,3,4,10,15,seconds);//not the second at which the test runs
				eForm=_kit.StoreEForm(eForm);
				FrmEFormFillEdit frmEFormFillEditAgain=Open(eForm);
				Assert.IsTrue(Fill(frmEFormFillEditAgain).IsReadOnly);
				Assert.IsTrue(Fill(frmEFormFillEditAgain).GetSignatureBoxes().Single().signatureBoxWrapper.IsValid);
				WindowRig.Call(frmEFormFillEditAgain,"butSave_Click");
				//With seconds the window's date differs from the form's, so it reads the form; nothing else differs, so nothing is saved.
				_kit.AssertRequests(seconds==0 ? new string[0] : new[] { "GET /eforms/"+eForm.EFormNum+"/Whole" });
				Assert.IsTrue(_kit.IsEFormSignatureValid(eForm.EFormNum));
			});
		}

		[TestMethod]
		public void Window_ARefusal_KeepsEverything_AndSavePressedAgainSaves() {
			B.EForm eForm=StoredEForm();
			WpfGalleryKit.RunSta(() => {
				FrmEFormFillEdit frmEFormFillEdit=Open(eForm);
				WindowRig.Get<TextBox>(frmEFormFillEdit,"textDescription").Text="History, corrected";
				_kit.Api.RefusalNext=new FakeSetupListsApi.Refusal(403,"forbidden","Not authorized for eForm Edit");
				WindowRig.Call(frmEFormFillEdit,"butSave_Click");
				Assert.AreEqual(1,_kit.ListShown.Count);
				Assert.IsFalse(frmEFormFillEdit.IsDialogOK);
				WindowRig.Call(frmEFormFillEdit,"butSave_Click");
				Assert.IsTrue(frmEFormFillEdit.IsDialogOK);
				Assert.AreEqual("History, corrected",_kit.StoredEForm(51).Description);
			});
		}
		#endregion The window
	}
}
