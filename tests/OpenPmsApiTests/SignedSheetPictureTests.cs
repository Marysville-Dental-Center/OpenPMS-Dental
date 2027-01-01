// HALF-FILLED (docs/port-notes/TYPED-TEXT.md): a signed sheet whose picture cannot be read opens locked as ever, and Save keeps its
// signature. Through the window's own Load and Save, against the kit that keeps sheets as the OpenPMS API does. Synthetic data only, no database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.Json.Nodes;
using System.Windows.Forms;
using BPROCTests;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness.Api;
using B=OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class SignedSheetPictureTests {
		private const BindingFlags FLAGS=BindingFlags.Instance|BindingFlags.NonPublic;
		private const long SHEET_NUM=31;
		private FormsKit _kit=null!;
		private Func<ApiArea,bool>? _funcIsReadRoutedWas;

		///<summary>Who opens the sheet.</summary>
		public enum Who {
			Staff,
			///<summary>From a list that shows it read-only.</summary>
			ReadOnly,
			///<summary>Without the permission Sheet Edit.</summary>
			NoRight,
		}

		[TestInitialize]
		public void TestInitialize() {
			_kit=new FormsKit();
			_kit.ServeSheets();
			_funcIsReadRoutedWas=ApiRouting.FuncIsReadRoutedOverride;
			ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.Images;
			_kit.Server.FuncRaw=x => new[] { "/api/v1/practicefiles","/api/v1/documents","/api/v1/mounts" }.Any(y => x.PathAndQuery.StartsWith(y,StringComparison.Ordinal))
				? new FakeRawAnswer { Status=503,ContentType="application/problem+json",
					Body=System.Text.Encoding.UTF8.GetBytes("{\"type\":\"about:blank\",\"title\":\"Not given\",\"status\":503,\"code\":\"store_unavailable\"}") }
				: null;
		}

		[TestCleanup]
		public void TestCleanup() {
			ApiRouting.FuncIsReadRoutedOverride=_funcIsReadRoutedWas;
			_kit.Dispose();
		}

		private static B.SheetField Field(B.SheetFieldType sheetFieldType,string name,string value,int y) {
			return new B.SheetField { FieldType=sheetFieldType,FieldName=name,FieldValue=value,FontName="Arial",FontSize=9,XPos=20,YPos=y,Width=200,Height=40,
				RadioButtonValue="",RadioButtonGroup="",ReportableName="",UiLabelMobile="",UiLabelMobileRadioButton="" };
		}

		///<summary>A consent with the practice's logo or an image of the patient, signed.</summary>
		private void StoreSigned(bool isLogo) {
			B.Sheet sheet=new B.Sheet { SheetNum=SHEET_NUM,SheetType=B.SheetTypeEnum.Consent,PatNum=11,DateTimeSheet=new DateTime(2026,3,2,9,30,0),FontName="Arial",FontSize=9,Width=850,Height=1100,
				Description="Consent",InternalNote="",DateTSheetEdited=new DateTime(2026,3,2,9,31,0),Parameters=new List<B.SheetParameter>() };
			sheet.SheetFields=new List<B.SheetField> { Field(B.SheetFieldType.InputField,"misc","None",20),Field(B.SheetFieldType.CheckBox,"misc","",80),
				isLogo ? Field(B.SheetFieldType.Image,"logo.png","",400) : Field(B.SheetFieldType.PatImage,"0","12",400),Field(B.SheetFieldType.SigBox,"sig1","",500) };
			sheet=_kit.StoreSheet(sheet);
			sheet.SheetFields.Single(x => x.FieldName=="sig1").FieldValue=FormsKit.SealInTheProgram(B.Sheets.GetSignatureKey(sheet));
			_kit.StoreSheet(sheet);
			Assert.IsTrue(_kit.IsSheetSignatureValid(SHEET_NUM,"sig1"),"The test's own signature.");
		}

		///<summary>Opens the stored sheet through its Load, then the action.</summary>
		private void Open(Who who,Action<FormSheetFillEdit> action) {
			if(who==Who.NoRight) {
				B.GroupPermissions.FillCacheFromTable(B.Crud.GroupPermissionCrud.ListToTable(new List<B.GroupPermission>(),"GroupPermission"));
			}
			CodeBase.ODBuild.IsUnitTest=false;//the box that says that a right is missing is closed by the rig; the kit sets it back
			WindowRig.Run(() => {
				using FormSheetFillEdit formSheetFillEdit=new FormSheetFillEdit { SheetCur=_kit.StoredSheet(SHEET_NUM),IsReadOnly=who==Who.ReadOnly };
				Assert.AreNotEqual(IntPtr.Zero,formSheetFillEdit.Handle);
				WindowRig.Call(formSheetFillEdit,"FormSheetFillEdit_Load");
				Assert.AreEqual(DialogResult.None,formSheetFillEdit.DialogResult);
				action(formSheetFillEdit);
			});
		}

		private static bool IsLocked(FormSheetFillEdit formSheetFillEdit) {
			return (bool)typeof(FormSheetFillEdit).GetMethod("IsLocked",FLAGS)!.Invoke(formSheetFillEdit,null)!;
		}

		///<summary>What Visible was set to; Visible itself is false in a window that is never shown.</summary>
		private static bool IsSetVisible(FormSheetFillEdit formSheetFillEdit,string name) {
			return (bool)typeof(Control).GetProperty("DesiredVisibility",FLAGS)!.GetValue(WindowRig.Get<Control>(formSheetFillEdit,name))!;
		}

		///<summary>Another answer, as if a click had got through to the check box.</summary>
		private static void ChangeAnswer(FormSheetFillEdit formSheetFillEdit) {
			formSheetFillEdit.SheetCur.SheetFields.Single(x => x.FieldType==B.SheetFieldType.CheckBox).FieldValue="X";
		}

		private List<JsonObject> GetSaves() {
			return _kit.Server.GetRequests().Where(x => x.Method=="POST" && x.PathAndQuery.EndsWith("/sheets/Save",StringComparison.Ordinal)).Select(x => JsonNode.Parse(x.Body)!.AsObject()).ToList();
		}

		private string StoredAnswer() {
			return _kit.StoredSheet(SHEET_NUM).SheetFields.Single(x => x.FieldType==B.SheetFieldType.CheckBox).FieldValue;
		}

		///<summary>It is locked as ever, and no save of it takes the signature off, even when an answer is another one.</summary>
		[TestMethod]
		[Timeout(180000)]
		[DataRow(true,Who.Staff)]
		[DataRow(false,Who.Staff)]
		[DataRow(true,Who.ReadOnly)]
		[DataRow(false,Who.ReadOnly)]
		[DataRow(true,Who.NoRight)]
		[DataRow(false,Who.NoRight)]
		public void ASignedSheet_WithoutItsPicture_IsLocked_AndNoSaveTakesTheSignature(bool isLogo,Who who) {
			StoreSigned(isLogo);
			Open(who,formSheetFillEdit => {
				Assert.IsTrue(IsLocked(formSheetFillEdit));
				Assert.AreEqual(who!=Who.NoRight,IsSetVisible(formSheetFillEdit,"butUnlock"),"Unlock.");
				Assert.AreEqual(who==Who.Staff,WindowRig.Get<Control>(formSheetFillEdit,"butOK").Enabled,"Save.");
				ChangeAnswer(formSheetFillEdit);
				WindowRig.Call(formSheetFillEdit,"butOK_Click");
			});
			List<JsonObject> listSaves=GetSaves();
			Assert.HasCount(who==Who.Staff ? 1 : 0,listSaves);
			Assert.IsFalse(listSaves.Any(x => x.ContainsKey("ClearSignatures")));
			Assert.IsTrue(_kit.IsSheetSignatureValid(SHEET_NUM,"sig1"));
			Assert.AreEqual("",StoredAnswer(),"Refused as signed.");
			Assert.IsTrue(_kit.ListShown.Contains("A picture of this form could not be read."),string.Join(" | ",_kit.ListShown));
		}

		///<summary>The second lock: answers that are enabled although nobody pressed Unlock. The save is refused in the API's words, and nothing is stored.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void EnabledWithoutUnlock_AChangedAnswer_IsRefused() {
			StoreSigned(isLogo:true);
			Open(Who.Staff,formSheetFillEdit => {
				WindowRig.Get<Control>(formSheetFillEdit,"panelMain").Enabled=true;
				ChangeAnswer(formSheetFillEdit);
				WindowRig.Call(formSheetFillEdit,"butOK_Click");
				Assert.AreEqual(DialogResult.None,formSheetFillEdit.DialogResult,"It stays open.");
			});
			Assert.IsFalse(GetSaves().Single().ContainsKey("ClearSignatures"));
			Assert.IsTrue(_kit.IsSheetSignatureValid(SHEET_NUM,"sig1"));
			Assert.AreEqual("",StoredAnswer());
			Assert.IsTrue(_kit.ListShown.Any(x => x.Contains("Unlock it first",StringComparison.Ordinal)),string.Join(" | ",_kit.ListShown));
		}

		///<summary>What is no part of what was signed can be saved while it is locked.</summary>
		[TestMethod]
		[Timeout(180000)]
		[DataRow(true)]
		[DataRow(false)]
		public void ItsDescription_IsSaved_AndItStaysSigned_WithItsPicture(bool isLogo) {
			StoreSigned(isLogo);
			Open(Who.Staff,formSheetFillEdit => {
				WindowRig.Get<Control>(formSheetFillEdit,"textDescription").Text="Consent, renamed";
				WindowRig.Call(formSheetFillEdit,"butOK_Click");
			});
			Assert.IsFalse(GetSaves().Single().ContainsKey("ClearSignatures"));
			B.Sheet sheet=_kit.StoredSheet(SHEET_NUM);
			Assert.AreEqual("Consent, renamed",sheet.Description);
			Assert.IsTrue(_kit.IsSheetSignatureValid(SHEET_NUM,"sig1"));
			Assert.AreEqual(isLogo ? "logo.png|" : "0|12",string.Join(",",sheet.SheetFields.Where(x => x.FieldType==B.SheetFieldType.Image || x.FieldType==B.SheetFieldType.PatImage)
				.Select(x => x.FieldName+"|"+x.FieldValue)));
		}

		///<summary>The other way round: after Unlock the signature goes with a changed answer, also without the picture. So the tests above would see it.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void AfterUnlock_AChangedAnswer_TakesTheSignature() {
			StoreSigned(isLogo:true);
			Open(Who.Staff,formSheetFillEdit => {
				WindowRig.Call(formSheetFillEdit,"butUnlock_Click");
				Assert.IsFalse(IsLocked(formSheetFillEdit));
				ChangeAnswer(formSheetFillEdit);
				WindowRig.Call(formSheetFillEdit,"butOK_Click");
			});
			Assert.IsTrue((bool)GetSaves().Single()["ClearSignatures"]!);
			Assert.AreEqual("",_kit.StoredSheet(SHEET_NUM).SheetFields.Single(x => x.FieldName=="sig1").FieldValue);
			Assert.AreEqual("X",StoredAnswer());
		}
	}
}
