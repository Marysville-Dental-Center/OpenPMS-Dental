// BUGS-IMAGES 13, 17 to 20, 30, 31 and 34 (docs/specs/api-images-forms.md, section 9): the Fill Sheet window on a scratch database, built in memory
// and never shown: a signed sheet stays as it was signed whatever is clicked on it while it is locked, also in the kiosk; what is changed on it is saved,
// or cancelled, as a whole. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Rows;
using UnitTestsCore;

namespace BPROCTests {
	[TestClass]
	public class SheetFillWindowDbTests {
		private const string ANSWER="First line\r\nsecond line";
		private Patient _patient=new Patient();

		[TestInitialize]
		public void TestInitialize() {
			ProcDb.Begin();
			_patient=PatientT.CreatePatient(suffix:"SheetWin",lName:"Sample",fName:"Jane");
		}

		#region A sheet
		private static SheetField Field(SheetFieldType sheetFieldType,string fieldName,string fieldValue,int y,int tabOrder=0) {
			return new SheetField { FieldType=sheetFieldType,FieldName=fieldName,FieldValue=fieldValue,XPos=20,YPos=y,Width=200,Height=40,FontName="Arial",FontSize=9,
				TabOrder=tabOrder,RadioButtonGroup="",RadioButtonValue="",ReportableName="",UiLabelMobile="",UiLabelMobileRadioButton="" };
		}

		///<summary>A sheet with an answer, a check box, a pen drawing and a patient image, and two signature boxes; the first signed when isSigned.</summary>
		private Sheet NewSheet(bool isSigned) {
			Sheet sheet=new Sheet { IsNew=true,PatNum=_patient.PatNum,DateTimeSheet=DateTime.Now,SheetType=SheetTypeEnum.PatientForm,Description="Consent",FontName="Arial",
				FontSize=9,Width=850,Height=1100,InternalNote="",Parameters=new List<SheetParameter>() };
			long sheetNum=Sheets.Insert(sheet);
			List<SheetField> listSheetFields=new List<SheetField> { Field(SheetFieldType.InputField,"misc",ANSWER,20,tabOrder:1),Field(SheetFieldType.CheckBox,"misc","",80),
				Field(SheetFieldType.Drawing,"","300,300;310,310",0),Field(SheetFieldType.PatImage,"0","",400),Field(SheetFieldType.SigBox,"sig1","",500),
				Field(SheetFieldType.SigBox,"sig2","",600) };
			foreach(SheetField sheetField in listSheetFields) {
				sheetField.SheetNum=sheetNum;
				SheetFields.Insert(sheetField);
			}
			if(isSigned) {
				Sheet sheetDb=Sheets.GetSheet(sheetNum);
				SignatureBox signatureBox=new SignatureBox();
				signatureBox.SetAutoKeyData(Sheets.GetSignatureKey(sheetDb));
				signatureBox.SetPointList(new List<PointF> { new PointF(5,5),new PointF(9,9) });
				SheetField sheetFieldSig=sheetDb.SheetFields.Single(x => x.FieldName=="sig1");
				sheetFieldSig.FieldValue="0"+signatureBox.GetSigString();
				sheetFieldSig.DateTimeSig=new DateTime(2026,3,2,10,30,0);
				SheetFields.Update(sheetFieldSig);
			}
			return Sheets.GetSheet(sheetNum);
		}

		///<summary>All of the sheet's answers and signatures, as stored.</summary>
		private static string Stored(long sheetNum) {
			return string.Join("|",SheetFields.GetListForSheet(sheetNum).OrderBy(x => x.SheetFieldNum).Select(x => x.SheetFieldNum+":"+x.FieldValue));
		}

		private static bool IsSignatureValid(long sheetNum,string fieldName="sig1") {
			Sheet sheet=Sheets.GetSheet(sheetNum);
			string value=sheet.SheetFields.Single(x => x.FieldName==fieldName).FieldValue;
			if(value.Length<2) {
				return false;
			}
			using SignatureBoxWrapper signatureBoxWrapper=new SignatureBoxWrapper();
			signatureBoxWrapper.FillSignature(false,Sheets.GetSignatureKey(sheet),value.Substring(1));
			return signatureBoxWrapper.IsValid && !signatureBoxWrapper.SigIsBlank;
		}
		#endregion A sheet

		#region The window
		///<summary>The window on the sheet as the database has it, loaded, then the action.</summary>
		private static List<string> Fill(long sheetNum,Action<FormSheetFillEdit> action,bool isInTerminal=false) {
			return WindowRig.Run(() => {
				using FormSheetFillEdit formSheetFillEdit=new FormSheetFillEdit { SheetCur=Sheets.GetSheet(sheetNum),IsInTerminal=isInTerminal };
				Assert.AreNotEqual(IntPtr.Zero,formSheetFillEdit.Handle);
				WindowRig.Call(formSheetFillEdit,"FormSheetFillEdit_Load");
				action(formSheetFillEdit);
			});
		}

		private static Control PanelMain(FormSheetFillEdit formSheetFillEdit) {
			return WindowRig.Get<Control>(formSheetFillEdit,"panelMain");
		}

		///<summary>What Visible was set to; Visible itself is false in a window that is never shown.</summary>
		private static bool IsSetVisible(Control control) {
			PropertyInfo? propertyInfo=typeof(Control).GetProperty("DesiredVisibility",BindingFlags.Instance|BindingFlags.NonPublic);
			Assert.IsNotNull(propertyInfo,"Control.DesiredVisibility (update this test if the framework changed it).");
			return (bool)propertyInfo!.GetValue(control)!;
		}

		private static void Mouse(FormSheetFillEdit formSheetFillEdit,string method,int x,int y) {
			LayoutManagerForms layoutManagerForms=(LayoutManagerForms)typeof(FormODBase).GetField("LayoutManager",BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public)!
				.GetValue(formSheetFillEdit)!;
			MethodInfo methodInfo=typeof(FormSheetFillEdit).GetMethod(method,BindingFlags.Instance|BindingFlags.NonPublic)!;
			methodInfo.Invoke(formSheetFillEdit,new object?[] { PanelMain(formSheetFillEdit),new MouseEventArgs(MouseButtons.Left,1,layoutManagerForms.Scale(x),
				layoutManagerForms.Scale(y),0) });
		}

		private static SignatureBoxWrapper Box(FormSheetFillEdit formSheetFillEdit,string fieldName) {
			return WindowRig.Get<List<SignatureBoxWrapper>>(formSheetFillEdit,"_listSignatureBoxWrappers").Single(x => ((SheetField)x.Tag!).FieldName==fieldName);
		}

		private static void Sign(FormSheetFillEdit formSheetFillEdit,string fieldName) {
			SignatureBoxWrapper signatureBoxWrapper=Box(formSheetFillEdit,fieldName);
			signatureBoxWrapper.ClearSignature();
			WindowRig.Get<SignatureBox>(signatureBoxWrapper,"signatureBox").SetPointList(new List<PointF> { new PointF(6,6),new PointF(8,8) });
		}

		///<summary>Clicks on the check box, then draws a line, then erases the drawing that is there.</summary>
		private static void ClickDrawAndErase(FormSheetFillEdit formSheetFillEdit) {
			Mouse(formSheetFillEdit,"panelMain_MouseDown",30,90);
			Mouse(formSheetFillEdit,"panelMain_MouseUp",30,90);
			Mouse(formSheetFillEdit,"panelMain_MouseDown",500,700);
			Mouse(formSheetFillEdit,"panelMain_MouseMove",510,710);
			Mouse(formSheetFillEdit,"panelMain_MouseUp",510,710);
			WindowRig.Get<OpenPmsDental.UI.CheckBox>(formSheetFillEdit,"checkErase").Checked=true;
			Mouse(formSheetFillEdit,"panelMain_MouseDown",292,292);
			Mouse(formSheetFillEdit,"panelMain_MouseMove",292,292);
			Mouse(formSheetFillEdit,"panelMain_MouseUp",292,292);
			WindowRig.Get<OpenPmsDental.UI.CheckBox>(formSheetFillEdit,"checkErase").Checked=false;
		}
		#endregion The window

		///<summary>Opening and saving a signed sheet, locked, changes nothing it was signed over. Bug 31: its first field was opened in a text box.</summary>
		[TestMethod]
		public void SignedSheet_OpenedAndSaved_IsAsItWasSigned() {
			Sheet sheet=NewSheet(isSigned:true);
			Assert.IsTrue(IsSignatureValid(sheet.SheetNum),"The test's own signature.");
			string stored=Stored(sheet.SheetNum);
			Fill(sheet.SheetNum,formSheetFillEdit => {
				Assert.IsFalse(PanelMain(formSheetFillEdit).Enabled);
				Assert.IsTrue(IsSetVisible(WindowRig.Get<Control>(formSheetFillEdit,"butUnlock")),"Outside the kiosk staff can unlock it.");
				Assert.AreEqual(0,PanelMain(formSheetFillEdit).Controls.OfType<ODtextBox>().Count());
				ClickDrawAndErase(formSheetFillEdit);
				WindowRig.Get<System.Windows.Forms.TextBox>(formSheetFillEdit,"textDescription").Text="Consent, renamed";
				WindowRig.Call(formSheetFillEdit,"butOK_Click");
			});
			Assert.AreEqual("Consent, renamed",Sheets.GetOne(sheet.SheetNum).Description,"It was saved.");
			Assert.AreEqual(stored,Stored(sheet.SheetNum));
			Assert.IsTrue(IsSignatureValid(sheet.SheetNum));
		}

		///<summary>The opening goes on without a picture that is not given: a signed sheet is locked, with both its boxes. At the kiosk the form doesn't open: a patient never signs what is not shown.</summary>
		[TestMethod]
		[DataRow(false)]
		[DataRow(true)]
		public void APictureThatIsNotRead_LeavesASignedSheetLocked_AndClosesItAtTheKiosk(bool isInTerminal) {
			Sheet sheet=NewSheet(isSigned:true);
			SheetField sheetFieldImage=sheet.SheetFields.Single(x => x.FieldType==SheetFieldType.PatImage);
			sheetFieldImage.FieldValue="12";
			SheetFields.Update(sheetFieldImage);
			string stored=Stored(sheet.SheetNum);
			List<string> listTold=new List<string>();
			Func<ApiArea,bool>? funcIsReadRouted=ApiRouting.FuncIsReadRoutedOverride;
			WindowRig.Run(() => {
				using FormSheetFillEdit formSheetFillEdit=new FormSheetFillEdit { SheetCur=Sheets.GetSheet(sheet.SheetNum),IsInTerminal=isInTerminal };
				Assert.AreNotEqual(IntPtr.Zero,formSheetFillEdit.Handle);
				SetupListsL.ActionShowOverride=listTold.Add;
				ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.Images;
				ApiRows.FuncGetSessionOverride=() => throw new ApiException("getDocument",503,"store_unavailable","","Not given.");
				try {
					WindowRig.Call(formSheetFillEdit,"FormSheetFillEdit_Load");
				}
				finally {
					ApiRows.FuncGetSessionOverride=null;
					ApiRouting.FuncIsReadRoutedOverride=funcIsReadRouted;
					SetupListsL.ActionShowOverride=null;
				}
				if(isInTerminal) {
					Assert.AreEqual(DialogResult.Cancel,formSheetFillEdit.DialogResult);
					return;
				}
				Assert.AreEqual(DialogResult.None,formSheetFillEdit.DialogResult);
				Assert.IsFalse(PanelMain(formSheetFillEdit).Enabled,"Locked.");
				Assert.AreEqual(2,WindowRig.Get<List<SignatureBoxWrapper>>(formSheetFillEdit,"_listSignatureBoxWrappers").Count);
			});
			Assert.AreEqual(isInTerminal ? "This form can't be shown right now. Please tell the front desk." : "A picture of this form could not be read.",string.Join(" | ",listTold));
			Assert.AreEqual(stored,Stored(sheet.SheetNum));
		}

		///<summary>Bug 18.</summary>
		[TestMethod]
		public void AddField_OnALockedSignedSheet_IsRefused_AndKeepsTheSignatures() {
			Sheet sheet=NewSheet(isSigned:true);
			List<string> listMessages=Fill(sheet.SheetNum,formSheetFillEdit => {
				WindowRig.Call(formSheetFillEdit,"butAddField_Click");
				Assert.IsFalse(Box(formSheetFillEdit,"sig1").GetSigChanged());
			});
			StringAssert.Contains(listMessages.Single(),"Unlock it first");
		}

		///<summary>Bug 19.</summary>
		[TestMethod]
		public void Kiosk_ASignedSheet_HasNoUnlock_CannotBeChanged_ButTheEmptyBoxCanBeSigned() {
			Sheet sheet=NewSheet(isSigned:true);
			string answers=string.Join("|",sheet.SheetFields.Where(x => x.FieldType!=SheetFieldType.SigBox).Select(x => x.FieldValue));
			Fill(sheet.SheetNum,formSheetFillEdit => {
				Assert.IsFalse(IsSetVisible(WindowRig.Get<Control>(formSheetFillEdit,"butUnlock")));
				ClickDrawAndErase(formSheetFillEdit);
				Assert.IsFalse(Box(formSheetFillEdit,"sig1").Enabled);
				Assert.IsTrue(Box(formSheetFillEdit,"sig2").Enabled);
				Sign(formSheetFillEdit,"sig2");
				WindowRig.Call(formSheetFillEdit,"butOK_Click");
			},isInTerminal:true);
			Sheet sheetNow=Sheets.GetSheet(sheet.SheetNum);
			Assert.AreEqual(answers,string.Join("|",sheetNow.SheetFields.Where(x => x.FieldType!=SheetFieldType.SigBox).Select(x => x.FieldValue)));
			Assert.IsTrue(IsSignatureValid(sheet.SheetNum,"sig1"),"The first signature.");
			Assert.IsTrue(IsSignatureValid(sheet.SheetNum,"sig2"),"The patient's.");
		}

		///<summary>Bug 30: after Unlock, erasing a pen drawing kept the signature, which then was saved invalid.</summary>
		[TestMethod]
		public void Unlocked_ErasingADrawing_ClearsTheSignature() {
			Sheet sheet=NewSheet(isSigned:true);
			Fill(sheet.SheetNum,formSheetFillEdit => {
				WindowRig.Call(formSheetFillEdit,"butUnlock_Click");
				WindowRig.Get<OpenPmsDental.UI.CheckBox>(formSheetFillEdit,"checkErase").Checked=true;
				Mouse(formSheetFillEdit,"panelMain_MouseDown",292,292);
				Mouse(formSheetFillEdit,"panelMain_MouseMove",292,292);
				Mouse(formSheetFillEdit,"panelMain_MouseUp",292,292);
				WindowRig.Call(formSheetFillEdit,"butOK_Click");
			});
			List<SheetField> listSheetFields=SheetFields.GetListForSheet(sheet.SheetNum);
			Assert.IsFalse(listSheetFields.Any(x => x.FieldType==SheetFieldType.Drawing));
			Assert.AreEqual("",listSheetFields.Single(x => x.FieldName=="sig1").FieldValue);
		}

		///<summary>Bug 13: the lines were written when the patient was picked, also when the sheet was then cancelled.</summary>
		[TestMethod]
		public void ChangePatient_IsLoggedWhenItIsSaved() {
			Patient patientOther=PatientT.CreatePatient(suffix:"SheetWin2",lName:"Sample",fName:"John");
			Sheet sheet=NewSheet(isSigned:true);
			Fill(sheet.SheetNum,formSheetFillEdit => formSheetFillEdit.SheetCur.PatNum=patientOther.PatNum);//picked, then closed
			Assert.AreEqual(0,GetMoveLogs(_patient.PatNum).Count);
			Fill(sheet.SheetNum,formSheetFillEdit => {
				formSheetFillEdit.SheetCur.PatNum=patientOther.PatNum;//what Change Patient does
				WindowRig.Call(formSheetFillEdit,"butOK_Click");
			});
			Assert.AreEqual(patientOther.PatNum,Sheets.GetOne(sheet.SheetNum).PatNum);
			Assert.AreEqual("Sheet #"+sheet.SheetNum+" moved to patient #"+patientOther.PatNum,GetMoveLogs(_patient.PatNum).Single());
			Assert.AreEqual("Sheet #"+sheet.SheetNum+" moved from patient #"+_patient.PatNum,GetMoveLogs(patientOther.PatNum).Single());
			Assert.IsTrue(IsSignatureValid(sheet.SheetNum));
		}

		private static List<string> GetMoveLogs(long patNum) {
			return OpenPmsDentalBusiness.Crud.SecurityLogCrud.SelectMany("SELECT * FROM securitylog WHERE PatNum="+patNum+" AND LogText LIKE '%moved %'").Select(x => x.LogText).ToList();
		}

		///<summary>Bug 17: a patient image taken off the sheet was deleted at once, and stayed deleted after Cancel.</summary>
		[TestMethod]
		public void PatientImage_IsSavedWithTheSheet() {
			Sheet sheet=NewSheet(isSigned:false);
			SheetField sheetFieldImage=sheet.SheetFields.Single(x => x.FieldType==SheetFieldType.PatImage);
			Fill(sheet.SheetNum,formSheetFillEdit => {
				//The patient image's window, opened by a double click, is closed by the rig as by its X: nothing changes.
				Mouse(formSheetFillEdit,"panelMain_MouseDoubleClick",40,410);
				SheetField sheetField=formSheetFillEdit.SheetCur.SheetFields.Single(x => x.FieldType==SheetFieldType.PatImage);
				SheetField sheetFieldEdited=sheetField.Copy();
				sheetFieldEdited.FieldValue="123456";
				sheetFieldEdited.XPos=99;
				SheetFields.CopyPatImage(sheetFieldEdited,sheetField);
			});
			Assert.AreEqual("",SheetFields.GetListForSheet(sheet.SheetNum).Single(x => x.SheetFieldNum==sheetFieldImage.SheetFieldNum).FieldValue,"The sheet was closed without saving.");
			string code=System.IO.File.ReadAllText(System.IO.Path.Combine(FindRoot(),"OpenPmsDental","Forms","FormSheetFillEdit.cs"));
			Assert.IsFalse(code.Contains("SheetFields.DeleteObject(") || code.Contains("SheetFields.Update("),"The window writes fields only through its save.");
		}

		private static string FindRoot() {
			string? folder=AppDomain.CurrentDomain.BaseDirectory;
			while(folder!=null && !System.IO.File.Exists(System.IO.Path.Combine(folder,"OpenDental.Local.slnf"))) {
				folder=System.IO.Path.GetDirectoryName(folder);
			}
			return folder!;
		}

		///<summary>Bug 20: To Kiosk, like Print, PDF and E-mail, wrote over another computer's changes without asking. The question is answered with its
		///X here, which is Cancel.</summary>
		[TestMethod]
		public void ToKiosk_AsksWhenAnotherComputerChangedTheSheet() {
			Sheet sheet=NewSheet(isSigned:false);
			List<string> listMessages=Fill(sheet.SheetNum,formSheetFillEdit => {
				DataCore.NonQ("UPDATE sheet SET Description='Changed elsewhere',DateTSheetEdited=NOW()+INTERVAL 1 MINUTE WHERE SheetNum="+sheet.SheetNum);
				WindowRig.Call(formSheetFillEdit,"butToKiosk_Click");
			});
			StringAssert.Contains(listMessages.Single(),"There have been changes to this sheet since it was loaded.");
			Sheet sheetNow=Sheets.GetOne(sheet.SheetNum);
			Assert.AreEqual("Changed elsewhere",sheetNow.Description);
			Assert.AreEqual(0,sheetNow.ShowInTerminal);
		}

		///<summary>Bug 101: To Kiosk and UnDelete are on for a user without Sheet Edit. They save nothing then, but the Audit Trail got the line of a changed sheet.</summary>
		[TestMethod]
		public void ToKioskAndUnDelete_WithoutPermission_SaveNothing_AndAreNotLogged() {
			Sheet sheet=NewSheet(isSigned:false);
			Sheet sheetDeleted=NewSheet(isSigned:false);
			Sheets.Delete(sheetDeleted.SheetNum);
			Userod userodBefore=Security.CurUser;
			try {
				Security.CurUser=UserodT.CreateUser(userGroupNumbers:new List<long> { UserGroupT.CreateUserGroup("Without Sheet Edit") });
				Fill(sheet.SheetNum,formSheetFillEdit => WindowRig.Call(formSheetFillEdit,"butToKiosk_Click"));
				Fill(sheetDeleted.SheetNum,formSheetFillEdit => WindowRig.Call(formSheetFillEdit,"butRestore_Click"));
			}
			finally {
				Security.CurUser=userodBefore;
			}
			Assert.AreEqual("0 True",Sheets.GetOne(sheet.SheetNum).ShowInTerminal+" "+Sheets.GetOne(sheetDeleted.SheetNum).IsDeleted);
			Assert.AreEqual(0,CountEditLogs());
			Fill(sheet.SheetNum,formSheetFillEdit => WindowRig.Call(formSheetFillEdit,"butToKiosk_Click"));
			Assert.AreEqual(1,Sheets.GetOne(sheet.SheetNum).ShowInTerminal);
			Assert.AreEqual(1,CountEditLogs());
			Fill(sheetDeleted.SheetNum,formSheetFillEdit => WindowRig.Call(formSheetFillEdit,"butRestore_Click"));
			Assert.IsFalse(Sheets.GetOne(sheetDeleted.SheetNum).IsDeleted);
			Assert.AreEqual(2,CountEditLogs());
		}

		private int CountEditLogs() {
			return OpenPmsDentalBusiness.Crud.SecurityLogCrud.SelectMany("SELECT * FROM securitylog WHERE PatNum="+_patient.PatNum+" AND PermType="+(int)EnumPermType.SheetEdit
				+" AND LogText LIKE 'Consent from %'").Count;
		}

		///<summary>MA-ROUTE-FORMS, bug 60: a sheet deleted on another computer came back with the save, without a word. The question is answered with its X here, which is Cancel.
		///Restoring a sheet that opened as deleted asks nothing.</summary>
		[TestMethod]
		public void ASheetDeletedElsewhere_IsAskedAbout_AndNotBroughtBackUnnoticed() {
			Sheet sheet=NewSheet(isSigned:false);
			List<string> listMessages=Fill(sheet.SheetNum,formSheetFillEdit => {
				Sheets.Delete(sheet.SheetNum);
				WindowRig.Call(formSheetFillEdit,"butOK_Click");
			});
			StringAssert.Contains(listMessages.Single(),"There have been changes to this sheet since it was loaded.");
			Assert.IsTrue(Sheets.GetOne(sheet.SheetNum).IsDeleted);
			listMessages=Fill(sheet.SheetNum,formSheetFillEdit => WindowRig.Call(formSheetFillEdit,"butRestore_Click"));
			Assert.AreEqual(0,listMessages.Count,string.Join("|",listMessages));
			Assert.IsFalse(Sheets.GetOne(sheet.SheetNum).IsDeleted);
		}
	}
}
