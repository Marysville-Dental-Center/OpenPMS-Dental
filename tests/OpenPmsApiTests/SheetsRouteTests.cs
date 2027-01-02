// MA-ROUTE-FORMS (docs/specs/api-images-forms.md, 4.4 and section 11): sheets through the OpenPMS API: Fill Sheet's save with its fields and signatures, one signed before
// by the program or by the API, what may change while it is signed, a save somebody else came before, a lost answer, the kiosk, batch letters, delete, and that
// nothing touches the database.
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
using OpenPmsDental.UI;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.AppointmentsArea;
using OpenPmsDentalBusiness.Api.Clinical;
using OpenPmsDentalBusiness.Api.ImagesArea;
using OpenPmsDentalBusiness.Api.PatientsArea;
using OpenPmsDentalBusiness.Api.Rows;
using B=OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class SheetsRouteTests {
		private const string ANSWER="Line one\r\nLine two ";
		private FormsKit _kit=null!;

		[TestInitialize]
		public void TestInitialize() {
			_kit=new FormsKit();
			_kit.ServeSheets();
		}

		[TestCleanup]
		public void TestCleanup() {
			_kit.Dispose();
		}

		#region Found again by what it was made from
		///<summary>Saved new, then changed as its window does when it is opened again.</summary>
		private B.Sheet SaveMadeFrom(B.SheetTypeEnum sheetType,params B.SheetParameter[] arrayParameters) {
			B.Sheet sheet=NewSheet(sheetType);
			sheet.Parameters=arrayParameters.Prepend(new B.SheetParameter(true,"PatNum") { ParamValue=11L }).ToList();
			Save(new SheetWindowSave(sheet),sheet,new SheetSaveOptions { IsUnlocked=true });
			sheet=_kit.StoredSheet(sheet.SheetNum);
			SheetWindowSave sheetWindowSave=new SheetWindowSave(sheet);
			sheet.InternalNote="Sample note";
			Save(sheetWindowSave,sheet,new SheetSaveOptions { IsUnlocked=true });
			Assert.AreEqual("Sample note",_kit.StoredSheet(sheet.SheetNum).InternalNote);
			return sheet;
		}

		private static B.SheetParameter MadeFrom(string name,object value) {
			return new B.SheetParameter(true,name) { ParamValue=value };
		}

		private long? Find(B.SheetTypeEnum sheetType,string parameter,long value) {
			List<long> listSheetNums=_kit.FindSheets(sheetType,11,parameter,value);
			return listSheetNums.Count==0 ? (long?)null : listSheetNums[0];
		}

		///<summary>Edit Lab Case, Slip a second time: the slip that is there, with its note, not another new one.</summary>
		[TestMethod]
		public void ALabSlip_IsFoundByItsLabCase() {
			B.Sheet sheet=SaveMadeFrom(B.SheetTypeEnum.LabSlip,MadeFrom("LabCaseNum",44L));
			JsonObject jsonObjectCase=ApiRowValues.ToJson(ApiRowTables.Get<B.LabCase>(),new B.LabCase { LabCaseNum=44,PatNum=11,LaboratoryNum=2,Instructions="",InvoiceNum="" });
			jsonObjectCase["Products"]=new JsonArray();
			jsonObjectCase["ETag"]="\"1\"";
			LabCaseWindow GetWindow() {
				_kit.Api.Documents["/labcases/44/Edit"]=new JsonObject { ["LabCase"]=jsonObjectCase.DeepClone(),["LabSlipSheetNum"]=Find(B.SheetTypeEnum.LabSlip,"LabCaseNum",44) };
				return LabCaseReads.GetWindow(44)!;
			}
			Assert.AreEqual(sheet.SheetNum,GetWindow().LabSlipSheetNum);
			Assert.IsNull(Find(B.SheetTypeEnum.LabSlip,"LabCaseNum",45),"Another lab case has none.");
			_kit.Api.Documents[FormsKit.PathSheet(sheet.SheetNum)]["Sheet"]!["IsDeleted"]=true;
			Assert.AreEqual(0,GetWindow().LabSlipSheetNum);
		}

		[TestMethod]
		public void ThePaperOfAPrescription_IsFoundByIt() {
			B.Sheet sheet=SaveMadeFrom(B.SheetTypeEnum.Rx,MadeFrom("RxNum",901L));
			JsonObject jsonObject=new JsonObject { ["PatNum"]=11,["RxPat"]=ApiRowValues.ToJson(ApiRowTables.Get<B.RxPat>(),new B.RxPat { RxNum=901,PatNum=11 }),["RowETag"]="\"r\"",
				["SheetNum"]=Find(B.SheetTypeEnum.Rx,"RxNum",901),["PatientClinicNum"]=null,["PriProv"]=1,["Procedures"]=new JsonArray(),["Covers"]=new JsonObject { ["PatNums"]=new JsonArray(11) } };
			Assert.AreEqual(sheet.SheetNum,new RxPatEditData(new RxPatEditQuestion(901,11),jsonObject).SheetNum);
		}

		[TestMethod]
		public void AReferralSlip_IsFoundByItsSource() {
			B.Sheet sheet=SaveMadeFrom(B.SheetTypeEnum.ReferralSlip,MadeFrom("ReferralNum",7L));
			SaveMadeFrom(B.SheetTypeEnum.ReferralSlip,MadeFrom("ReferralNum",8L));
			JsonObject jsonObject=new JsonObject { ["RefAttaches"]=new JsonArray(),["Procedures"]=new JsonArray(),["PriProv"]=1,["LastVisitProvNum"]=null,
				["Slips"]=new JsonArray(new[] { 7L,8L }.SelectMany(x => _kit.FindSheets(B.SheetTypeEnum.ReferralSlip,11,"ReferralNum",x).Select(y => (JsonNode?)new JsonObject { ["SheetNum"]=y,["ReferralNum"]=x,
					["DateTimeSheet"]=_kit.Api.Documents[FormsKit.PathSheet(y)]["Sheet"]!["DateTimeSheet"]!.DeepClone() })).ToArray()) };
			B.Sheet sheetSlip=PatientReferralsParts.FromAnswer(11,jsonObject).GetSlips(7).Single();
			Assert.AreEqual((sheet.SheetNum,sheet.DateTimeSheet),(sheetSlip.SheetNum,sheetSlip.DateTimeSheet));
		}

		///<summary>Consents and letters are opened from the lists by their own number. What they were made from is still theirs then: the procedures and the source.</summary>
		[TestMethod]
		public void AConsentAndALetter_StillHaveWhatTheyWereMadeFrom() {
			foreach(B.SheetTypeEnum sheetType in new[] { B.SheetTypeEnum.Consent,B.SheetTypeEnum.ReferralLetter,B.SheetTypeEnum.PatientLetter }) {
				B.Sheet sheet=_kit.StoredSheet(SaveMadeFrom(sheetType,MadeFrom("ListProcNums",new List<long> { 3,4 }),MadeFrom("ReferralNum",7L)).SheetNum);
				sheet.SheetDefNum=5;
				SheetFill sheetFill=FormFills.MakeQuestion(sheet);
				CollectionAssert.AreEqual(new List<long> { 3,4 },sheetFill.ProcNums,sheetType.ToString());
				Assert.AreEqual(7L,sheetFill.ReferralNum);
				Assert.AreEqual(1,sheet.SheetFields.Count(x => x.FieldName=="ListProcNums"));
			}
		}
		#endregion Found again by what it was made from

		#region A sheet
		private static B.SheetField Field(B.SheetFieldType sheetFieldType,string name,string value,int y,int tabOrder=0) {
			return new B.SheetField { FieldType=sheetFieldType,FieldName=name,FieldValue=value,FontName="Arial",FontSize=9,XPos=20,YPos=y,Width=300,Height=50,TabOrder=tabOrder,
				RadioButtonValue="",RadioButtonGroup="",ReportableName="",UiLabelMobile="",UiLabelMobileRadioButton="" };
		}

		private static B.Sheet NewSheet(B.SheetTypeEnum sheetType=B.SheetTypeEnum.Consent) {
			B.Sheet sheet=new B.Sheet { SheetType=sheetType,PatNum=11,DateTimeSheet=new DateTime(2026,3,2,9,30,0),FontName="Arial",FontSize=9,Width=850,Height=1100,
				Description="Consent",InternalNote="",DateTSheetEdited=new DateTime(2026,3,2,9,31,0),IsNew=true };
			sheet.SheetFields=new List<B.SheetField> { Field(B.SheetFieldType.InputField,"misc",ANSWER,20,tabOrder:1),Field(B.SheetFieldType.CheckBox,"misc","",80),
				Field(B.SheetFieldType.Drawing,"","300,300;310,310",0),Field(B.SheetFieldType.PatImage,"0","",400),Field(B.SheetFieldType.SigBox,"sig1","",500),
				Field(B.SheetFieldType.SigBox,"sig2","",600) };
			sheet.Parameters=new List<B.SheetParameter> { new B.SheetParameter(true,"PatNum") { ParamValue=11L },new B.SheetParameter(false,"AptNum") { ParamValue=44L } };
			return sheet;
		}

		///<summary>A stored sheet of 7 fields, the first one its parameter; signed by the program's own code in sig1.</summary>
		private B.Sheet StoredSheet(bool isSigned=false,long sheetNum=31) {
			B.Sheet sheet=NewSheet();
			sheet.IsNew=false;
			sheet.SheetNum=sheetNum;
			sheet.SheetFields.Insert(0,Field(B.SheetFieldType.Parameter,"AptNum","44",0));
			sheet=_kit.StoreSheet(sheet);
			if(isSigned) {
				Get(sheet,"sig1").FieldValue=FormsKit.SealInTheProgram(B.Sheets.GetSignatureKey(sheet));
				sheet=_kit.StoreSheet(sheet);
				Assert.IsTrue(_kit.IsSheetSignatureValid(sheetNum,"sig1"));
			}
			return sheet;
		}

		private static B.SheetField Get(B.Sheet sheet,string fieldName) {
			return sheet.SheetFields.Single(x => x.FieldName==fieldName);
		}

		private static B.SheetField GetCheckBox(B.Sheet sheet) {
			return sheet.SheetFields.Single(x => x.FieldType==B.SheetFieldType.CheckBox);
		}

		private static FormBoxSave Drawn(B.Sheet sheet,string fieldName) {
			return new FormBoxSave(Get(sheet,fieldName),keyText => FormSignatures.ToSent(new List<List<PointF>> { new List<PointF> { new PointF(20,20),new PointF(80,40) } },
				new SizeF(300,50)));
		}

		private static bool Save(SheetWindowSave sheetWindowSave,B.Sheet sheet,SheetSaveOptions options,params FormBoxSave[] arrayBoxes) {
			bool isChangedElsewhere=sheetWindowSave.IsChangedElsewhere(sheet);
			sheetWindowSave.Save(sheet,arrayBoxes.ToList(),options);
			return isChangedElsewhere;
		}
		#endregion A sheet

		#region New
		[TestMethod]
		public void ANewSheet_IsOneCall_ParametersFirst_SignedOverWhatIsStored() {
			B.Sheet sheet=NewSheet();
			Save(new SheetWindowSave(sheet),sheet,new SheetSaveOptions { IsUnlocked=true },Drawn(sheet,"sig1"));
			JsonArray jsonArrayFields=_kit.GetBody()["Fields"]!.AsArray();
			_kit.AssertRequests("POST /sheets/Save");
			CollectionAssert.AreEqual(new[] { "Parameter","InputField","CheckBox","Drawing","PatImage","SigBox","SigBox" },
				jsonArrayFields.Select(x => (string)x!["FieldType"]!).ToArray());
			FormsKit.AssertJson("{'Strokes':[[[20,20],[80,40]]],'BoxWidth':300,'BoxHeight':50}",jsonArrayFields[5]!["Signature"]);
			Assert.IsFalse(jsonArrayFields[5]!.AsObject().ContainsKey("FieldValue"));
			Assert.IsFalse(sheet.IsNew);
			Assert.AreEqual(sheet.SheetNum,sheet.SheetFields[0].SheetNum);
			Assert.AreEqual("AptNum",sheet.Parameters.Single().ParamName);
			Assert.AreEqual(ANSWER,_kit.StoredSheet(sheet.SheetNum).SheetFields[1].FieldValue,"line ends and spaces as typed");
			Assert.IsTrue(_kit.IsSheetSignatureValid(sheet.SheetNum,"sig1"));
			Assert.IsFalse(_kit.IsSheetSignatureValid(sheet.SheetNum,"sig2"));
		}

		[TestMethod]
		public void APadsSignature_IsMadeOverTheValuesAsTheApiWillHaveThem_NewAndLater() {
			B.Sheet sheet=NewSheet();
			string keyTextSigned="";
			FormBoxSave Pad(string fieldName) {
				return new FormBoxSave(Get(sheet,fieldName),keyText => {
					keyTextSigned=keyText;
					return new JsonObject { ["Device"]=new JsonObject { ["Signature"]="ABCDEF",["KeySha256"]=FormSignatures.GetKeySha256(keyText) } };
				});
			}
			SheetWindowSave sheetWindowSave=new SheetWindowSave(sheet);
			Save(sheetWindowSave,sheet,new SheetSaveOptions { IsUnlocked=true },Pad("sig1"));//the fake refuses another key, as the API does
			Assert.AreEqual(B.Sheets.GetSignatureKey(_kit.StoredSheet(sheet.SheetNum)),keyTextSigned);
			sheet.SheetFields.RemoveAll(x => x.FieldType==B.SheetFieldType.Drawing);
			sheet.SheetFields.Insert(0,Field(B.SheetFieldType.Drawing,"","1,1;2,2",0));
			GetCheckBox(sheet).FieldValue="X";
			Save(sheetWindowSave,sheet,new SheetSaveOptions { IsUnlocked=true },Pad("sig1"),Pad("sig2"));
			Assert.AreEqual("44"+ANSWER+"X1,1;2,2",keyTextSigned);
			Assert.AreEqual("1ABCDEF",Get(_kit.StoredSheet(sheet.SheetNum),"sig2").FieldValue);
		}

		///<summary>SIGNED-TEXTS: an emoji is not kept, so the signature is made over what is; the fake refuses another key, as the API does.</summary>
		[TestMethod]
		public void AnAnswerWithASignThatIsNotKept_IsSignedAsItIsStored_NewAndLater() {
			B.Sheet sheet=NewSheet();
			FormBoxSave Pad(string fieldName) {
				return new FormBoxSave(Get(sheet,fieldName),keyText => new JsonObject { ["Device"]=new JsonObject { ["Signature"]="ABCDEF",["KeySha256"]=FormSignatures.GetKeySha256(keyText) } });
			}
			B.SheetField GetAnswer() => sheet.SheetFields.Single(x => x.FieldType==B.SheetFieldType.InputField);
			GetAnswer().FieldValue="Yes \u2714 \uD83D\uDE00";
			SheetWindowSave sheetWindowSave=new SheetWindowSave(sheet);
			Save(sheetWindowSave,sheet,new SheetSaveOptions { IsUnlocked=true },Pad("sig1"));
			Assert.AreEqual("Yes \u2714 \uFFFD",_kit.StoredSheet(sheet.SheetNum).SheetFields.Single(x => x.FieldType==B.SheetFieldType.InputField).FieldValue);
			GetAnswer().FieldValue="No \u2716 \uD83E\uDEE0";
			Save(sheetWindowSave,sheet,new SheetSaveOptions { IsUnlocked=true },Pad("sig1"),Pad("sig2"));
			Assert.AreEqual("1ABCDEF",Get(_kit.StoredSheet(sheet.SheetNum),"sig2").FieldValue);
		}

		[TestMethod]
		public void ALostAnswer_MakesNoSecondSheet_AndWhatWasTypedSinceIsSaved() {
			B.Sheet sheet=NewSheet();
			SheetWindowSave sheetWindowSave=new SheetWindowSave(sheet);
			_kit.Api.CountAnswersToLose=2;//the transport sends it a second time by itself
			Assert.ThrowsExactly<ApiUnavailableException>(() => Save(sheetWindowSave,sheet,new SheetSaveOptions { IsUnlocked=true },Drawn(sheet,"sig1")));
			Assert.IsTrue(sheet.IsNew);
			GetCheckBox(sheet).FieldValue="X";
			Assert.IsFalse(Save(sheetWindowSave,sheet,new SheetSaveOptions { IsUnlocked=true },Drawn(sheet,"sig1")),"its own save is nobody else's");
			Assert.AreEqual(1,_kit.Api.Documents.Count);
			Assert.AreEqual(7,_kit.StoredSheet(sheet.SheetNum).SheetFields.Count);
			Assert.AreEqual("X",GetCheckBox(_kit.StoredSheet(sheet.SheetNum)).FieldValue);
			Assert.IsTrue(_kit.IsSheetSignatureValid(sheet.SheetNum,"sig1"),"made again over the changed answers");
		}

		[TestMethod]
		public void ALostAnswer_SavedAgainUnchanged_WritesNothingMore() {
			B.Sheet sheet=NewSheet();
			SheetWindowSave sheetWindowSave=new SheetWindowSave(sheet);
			_kit.Api.CountAnswersToLose=2;
			Assert.ThrowsExactly<ApiUnavailableException>(() => Save(sheetWindowSave,sheet,new SheetSaveOptions { IsUnlocked=true },Drawn(sheet,"sig1")));
			_kit.TakeRequests();
			Save(sheetWindowSave,sheet,new SheetSaveOptions { IsUnlocked=true },Drawn(sheet,"sig1"));
			_kit.AssertRequests("POST /sheets/Save");
			Assert.AreEqual(7,sheet.SheetFields.Count);
		}
		#endregion New

		#region Changed
		[TestMethod]
		public void AChange_SendsEveryNumber_AndOnlyWhatDiffers() {
			B.Sheet sheet=StoredSheet();
			SheetWindowSave sheetWindowSave=new SheetWindowSave(sheet);
			GetCheckBox(sheet).FieldValue="X";
			sheet.Description="Consent for surgery";
			Assert.IsFalse(Save(sheetWindowSave,sheet,new SheetSaveOptions { IsUnlocked=true }));
			JsonObject body=_kit.GetBody();
			_kit.AssertRequests("GET /sheets/31/Whole","POST /sheets/Save");
			FormsKit.AssertJson("{'Description':'Consent for surgery'}",body["Sheet"]);
			Assert.AreEqual(7,body["Fields"]!.AsArray().Count);
			Assert.AreEqual(1,body["Fields"]!.AsArray().Count(x => x!.AsObject().Count==2));
			Assert.IsFalse(body.ContainsKey("ClearSignatures"));
		}

		[TestMethod]
		public void NothingChanged_NothingIsSent() {
			B.Sheet sheet=StoredSheet(isSigned:true);
			SheetWindowSave sheetWindowSave=new SheetWindowSave(sheet);
			Assert.IsFalse(sheetWindowSave.IsChangedElsewhere(sheet));
			Assert.IsFalse(sheetWindowSave.Save(sheet,new List<FormBoxSave>(),new SheetSaveOptions()));
			_kit.AssertRequests("GET /sheets/31/Whole");
			Assert.IsTrue(_kit.IsSheetSignatureValid(31,"sig1"));
			//The program's line of OK is only for a save of its own: the API has none of what nobody changed, and writes that of a change itself.
			string source=ApiAreaTests.ReadSource("OpenPmsDental","Forms","FormSheetFillEdit.cs");
			int index=source.IndexOf("private void ValidateSaveAndExit()",StringComparison.Ordinal);
			string method=source.Substring(index,source.IndexOf("private bool OkToSaveBecauseNoOtherEdits()",StringComparison.Ordinal)-index);
			StringAssert.Contains(method,"if(butOK.Enabled && !ImagesCalls.IsOn()) {");
			Assert.AreEqual(2,method.Split("MakeLogEntry").Length);
		}

		[TestMethod]
		public void SignedByTheProgram_WhatIsNotPartOfIt_Changes_AndItStaysValid() {
			B.Sheet sheet=StoredSheet(isSigned:true);
			SheetWindowSave sheetWindowSave=new SheetWindowSave(sheet);
			sheet.Description="Another name";
			sheet.InternalNote="A note";
			sheet.PatNum=12;
			sheet.DateTimeSheet=new DateTime(2026,3,3,8,0,0);
			sheet.SheetFields.ForEach(x => x.FontSize-=0.5f);
			Save(sheetWindowSave,sheet,new SheetSaveOptions());
			Assert.IsFalse(_kit.GetBody().ContainsKey("ClearSignatures"));
			Assert.AreEqual(12,_kit.StoredSheet(31).PatNum);
			Assert.IsTrue(_kit.IsSheetSignatureValid(31,"sig1"));
		}

		[TestMethod]
		public void SignedByTheProgram_AnotherBoxSignedLater_BothAreValid() {
			B.Sheet sheet=StoredSheet(isSigned:true);
			Save(new SheetWindowSave(sheet),sheet,new SheetSaveOptions { IsInKiosk=true },Drawn(sheet,"sig2"));
			Assert.IsTrue(_kit.IsSheetSignatureValid(31,"sig1"));
			Assert.IsTrue(_kit.IsSheetSignatureValid(31,"sig2"));
		}

		[TestMethod]
		public void Signed_AChangedAnswer_IsRefusedUntilUnlocked_ThenItsSignatureGoes() {
			B.Sheet sheet=StoredSheet(isSigned:true);
			GetCheckBox(sheet).FieldValue="X";
			ApiException ex=Assert.ThrowsExactly<ApiException>(() => Save(new SheetWindowSave(sheet),sheet,new SheetSaveOptions()));
			Assert.AreEqual("signed",ex.Code);
			Assert.IsTrue(_kit.IsSheetSignatureValid(31,"sig1"));
			ex=Assert.ThrowsExactly<ApiException>(() => Save(new SheetWindowSave(sheet),sheet,new SheetSaveOptions { IsUnlocked=true,IsInKiosk=true }));
			Assert.AreEqual("signed",ex.Code,"never in the kiosk");
			Save(new SheetWindowSave(sheet),sheet,new SheetSaveOptions { IsUnlocked=true });
			Assert.AreEqual("",Get(_kit.StoredSheet(31),"sig1").FieldValue);
		}

		[TestMethod]
		public void ALockedText_WrittenBackWithOtherLineEnds_IsNoChange() {
			B.Sheet sheet=StoredSheet();
			sheet.SheetFields.Single(x => x.FieldValue==ANSWER).IsLocked=true;
			sheet=_kit.StoreSheet(sheet);
			SheetWindowSave sheetWindowSave=new SheetWindowSave(sheet);
			sheet.SheetFields.Single(x => x.FieldValue==ANSWER).FieldValue=ANSWER.Replace("\r\n","\n");
			sheet.InternalNote="Read";
			Save(sheetWindowSave,sheet,new SheetSaveOptions { IsUnlocked=true });
			Assert.AreEqual(ANSWER,_kit.StoredSheet(31).SheetFields[1].FieldValue);
		}

		///<summary>An old sheet can have no fields. An empty list of them is refused, so none is sent.</summary>
		[TestMethod]
		public void AnOldSheetWithoutFields_IsSaved() {
			B.Sheet sheet=NewSheet();
			sheet.IsNew=false;
			sheet.SheetNum=31;
			sheet.Parameters.Clear();
			sheet.SheetFields.Clear();
			sheet=_kit.StoreSheet(sheet);
			SheetWindowSave sheetWindowSave=new SheetWindowSave(sheet);
			sheet.Description="Looked at again";
			Save(sheetWindowSave,sheet,new SheetSaveOptions());
			Assert.IsFalse(_kit.GetBody().ContainsKey("Fields"));
			Assert.AreEqual("Looked at again",_kit.StoredSheet(31).Description);
			_kit.TakeRequests();
			Save(sheetWindowSave,sheet,new SheetSaveOptions());
			_kit.AssertRequests("GET /sheets/31/Whole");//nothing changed: nothing is sent
		}

		///<summary>The clinic of an old sheet can be below 0: the API answers it as none, and it is no change of this window.</summary>
		[TestMethod]
		public void AnOldSheetWithAClinicBelowZero_IsSaved() {
			B.Sheet sheet=StoredSheet();
			sheet.ClinicNum=-1;
			SheetWindowSave sheetWindowSave=new SheetWindowSave(sheet);
			sheet.Description="Looked at again";
			Save(sheetWindowSave,sheet,new SheetSaveOptions());
			Assert.IsFalse(_kit.GetBody()["Sheet"]!.AsObject().ContainsKey(nameof(B.Sheet.ClinicNum)));
			Assert.AreEqual("Looked at again",_kit.StoredSheet(31).Description);
		}

		///<summary>A sheet that is deleted keeps its row, and the user is asked; this one is gone with its patient's records.</summary>
		[TestMethod]
		public void OneThatIsGone_IsSaidInTheProgramsWords_AndNothingIsSent() {
			B.Sheet sheet=StoredSheet();
			_kit.Api.Documents.Remove(FormsKit.PathSheet(31));
			_kit.AssertSaysDeletedElsewhere("sheet",() => Save(new SheetWindowSave(sheet),sheet,new SheetSaveOptions()));
			_kit.AssertRequests("GET /sheets/31/Whole");
		}

		[TestMethod]
		public void SavedElsewhereSince_IsAsked_AndWrittenOverOnlyAfterYes() {
			B.Sheet sheet=StoredSheet();
			B.Sheet sheetTheirs=_kit.StoredSheet(31);
			sheetTheirs.DateTSheetEdited=sheet.DateTSheetEdited.AddMinutes(5);
			Get(sheetTheirs,"sig1").FieldValue=FormsKit.SealInTheProgram(B.Sheets.GetSignatureKey(sheetTheirs));
			_kit.StoreSheet(sheetTheirs);
			GetCheckBox(sheet).FieldValue="X";
			SheetWindowSave sheetWindowSave=new SheetWindowSave(sheet);
			Assert.IsTrue(sheetWindowSave.IsChangedElsewhere(sheet));
			_kit.AssertRequests("GET /sheets/31/Whole");
			sheetWindowSave.Overwrite();
			sheetWindowSave.Save(sheet,new List<FormBoxSave>(),new SheetSaveOptions { IsUnlocked=true });
			Assert.AreEqual("X",GetCheckBox(_kit.StoredSheet(31)).FieldValue);
			Assert.AreEqual("",Get(_kit.StoredSheet(31),"sig1").FieldValue,"never kept over other values");
		}

		///<summary>Open here, signed and locked; unlocked, changed and signed again on another computer. A yes here writes what this window could change, and takes neither their answers nor their signature.</summary>
		[TestMethod]
		public void SignedAgainElsewhereSince_ALockedWindowsSave_KeepsTheirAnswersAndTheirSignature() {
			B.Sheet sheet=StoredSheet(isSigned:true);
			B.Sheet sheetTheirs=_kit.StoredSheet(31);
			sheetTheirs.DateTSheetEdited=sheet.DateTSheetEdited.AddMinutes(5);
			GetCheckBox(sheetTheirs).FieldValue="X";
			sheetTheirs.SheetFields.RemoveAll(x => x.FieldType==B.SheetFieldType.Drawing);
			Get(sheetTheirs,"sig1").FieldValue=FormsKit.SealInTheProgram(B.Sheets.GetSignatureKey(sheetTheirs));
			_kit.StoreSheet(sheetTheirs);
			SheetWindowSave sheetWindowSave=new SheetWindowSave(sheet);
			sheet.Description="Renamed here";
			Assert.IsTrue(sheetWindowSave.IsChangedElsewhere(sheet));
			sheetWindowSave.Overwrite();
			sheetWindowSave.Save(sheet,new List<FormBoxSave>(),new SheetSaveOptions { IsLocked=true });
			Assert.IsFalse(_kit.GetBody().ContainsKey("ClearSignatures"));
			B.Sheet sheetStored=_kit.StoredSheet(31);
			Assert.AreEqual("Renamed here",sheetStored.Description);
			Assert.AreEqual("X",GetCheckBox(sheetStored).FieldValue);
			Assert.IsFalse(sheetStored.SheetFields.Any(x => x.FieldType==B.SheetFieldType.Drawing),"What they erased does not come back.");
			Assert.IsTrue(_kit.IsSheetSignatureValid(31,"sig1"));
			Assert.AreEqual("X",GetCheckBox(sheet).FieldValue,"The window shows what is stored.");
		}

		[TestMethod]
		public void SavedElsewhereBetweenTheReadAndTheSave_IsRefused_AndTheNextSaveAsks() {
			B.Sheet sheet=StoredSheet();
			SheetWindowSave sheetWindowSave=new SheetWindowSave(sheet);
			sheet.Description="Mine";
			_kit.Api.ActionBeforeWrite=() => {
				B.Sheet sheetTheirs=_kit.StoredSheet(31);
				sheetTheirs.Description="Theirs";
				sheetTheirs.DateTSheetEdited=sheet.DateTSheetEdited.AddMinutes(5);
				_kit.StoreSheet(sheetTheirs);
			};
			Assert.ThrowsExactly<ApiPreconditionFailedException>(() => Save(sheetWindowSave,sheet,new SheetSaveOptions { IsUnlocked=true }));
			Assert.AreEqual("Theirs",_kit.StoredSheet(31).Description);
			Assert.IsTrue(sheetWindowSave.IsChangedElsewhere(sheet));
		}

		///<summary>A yes writes the answers of this window. The note, the name, the date, the patient and the place in the kiosk's queue were not changed here, so theirs stay.</summary>
		[TestMethod]
		public void SavedElsewhereSince_AYesKeepsWhatNobodyChangedHere() {
			B.Sheet sheet=StoredSheet();
			sheet.ShowInTerminal=2;
			sheet=_kit.StoreSheet(sheet);
			SheetWindowSave sheetWindowSave=new SheetWindowSave(sheet);
			B.Sheet sheetTheirs=_kit.StoredSheet(31);
			sheetTheirs.DateTSheetEdited=sheet.DateTSheetEdited.AddMinutes(5);
			sheetTheirs.InternalNote="Their note";
			sheetTheirs.Description="Their name";
			sheetTheirs.DateTimeSheet=new DateTime(2026,3,1,8,0,0);
			sheetTheirs.PatNum=12;
			sheetTheirs.ShowInTerminal=0;
			_kit.StoreSheet(sheetTheirs);
			GetCheckBox(sheet).FieldValue="X";
			Assert.IsTrue(sheetWindowSave.IsChangedElsewhere(sheet));
			sheetWindowSave.Overwrite();
			sheetWindowSave.Save(sheet,new List<FormBoxSave>(),new SheetSaveOptions { IsUnlocked=true });
			Assert.AreEqual(0,_kit.GetBody()["Sheet"]!.AsObject().Count);
			B.Sheet sheetStored=_kit.StoredSheet(31);
			Assert.AreEqual(("Their note","Their name",new DateTime(2026,3,1,8,0,0),12L,(byte)0),
				(sheetStored.InternalNote,sheetStored.Description,sheetStored.DateTimeSheet,sheetStored.PatNum,sheetStored.ShowInTerminal));
			Assert.AreEqual("X",GetCheckBox(sheetStored).FieldValue);
			Assert.AreEqual("Their note",sheet.InternalNote,"The window goes on with what is stored.");
			sheet.InternalNote="Mine";//now it is changed here
			Assert.IsFalse(Save(sheetWindowSave,sheet,new SheetSaveOptions { IsUnlocked=true }));
			FormsKit.AssertJson("{'InternalNote':'Mine'}",_kit.GetBody()["Sheet"]);
		}

		///<summary>What was stored although its answer was lost is this window's own: typed back to what it was before, it is a change again.</summary>
		[TestMethod]
		public void ALostAnswer_ThenTypedBack_IsStoredAsTyped() {
			B.Sheet sheet=StoredSheet();
			SheetWindowSave sheetWindowSave=new SheetWindowSave(sheet);
			string description=sheet.Description;
			sheet.Description="Typed first";
			_kit.Api.CountAnswersToLose=2;
			Assert.ThrowsExactly<ApiUnavailableException>(() => Save(sheetWindowSave,sheet,new SheetSaveOptions { IsUnlocked=true }));
			Assert.AreEqual("Typed first",_kit.StoredSheet(31).Description);
			sheet.Description=description;
			Assert.IsFalse(Save(sheetWindowSave,sheet,new SheetSaveOptions { IsUnlocked=true }));
			Assert.AreEqual(description,_kit.StoredSheet(31).Description);
		}

		///<summary>The save that is finished after its lost answer brings the sheet as it is stored. What that save did not send is not this window's: the old note and the old place in the queue don't go out with the next one.</summary>
		[TestMethod]
		public void ALostAnswer_ThenSavedAgain_KeepsWhatNobodyChangedHere() {
			B.Sheet sheet=StoredSheet();
			sheet.ShowInTerminal=3;
			sheet=_kit.StoreSheet(sheet);
			SheetWindowSave sheetWindowSave=new SheetWindowSave(sheet);
			B.Sheet sheetTheirs=_kit.StoredSheet(31);
			sheetTheirs.DateTSheetEdited=sheet.DateTSheetEdited.AddMinutes(5);
			sheetTheirs.InternalNote="Their note";
			sheetTheirs.ShowInTerminal=0;
			_kit.StoreSheet(sheetTheirs);
			GetCheckBox(sheet).FieldValue="X";
			Assert.IsTrue(sheetWindowSave.IsChangedElsewhere(sheet));
			sheetWindowSave.Overwrite();
			_kit.Api.CountAnswersToLose=2;
			Assert.ThrowsExactly<ApiUnavailableException>(() => sheetWindowSave.Save(sheet,new List<FormBoxSave>(),new SheetSaveOptions { IsUnlocked=true }));
			Assert.AreEqual("X",GetCheckBox(_kit.StoredSheet(31)).FieldValue);
			Assert.IsFalse(Save(sheetWindowSave,sheet,new SheetSaveOptions { IsUnlocked=true }));
			B.Sheet sheetStored=_kit.StoredSheet(31);
			Assert.AreEqual(("Their note",(byte)0),(sheetStored.InternalNote,sheetStored.ShowInTerminal));
			Assert.AreEqual("Their note",sheet.InternalNote,"The window goes on with what is stored.");
		}

		///<summary>A new sheet sent to the kiosk, its answer lost, then only saved: it keeps the place that the API gave it.</summary>
		[TestMethod]
		public void ALostAnswerOfANewSheetForTheKiosk_ThenSaved_StaysInTheQueue() {
			B.Sheet sheet=NewSheet();
			SheetWindowSave sheetWindowSave=new SheetWindowSave(sheet);
			_kit.Api.CountAnswersToLose=2;
			Assert.ThrowsExactly<ApiUnavailableException>(() => Save(sheetWindowSave,sheet,new SheetSaveOptions { IsUnlocked=true,IsToKiosk=true }));
			Save(sheetWindowSave,sheet,new SheetSaveOptions { IsUnlocked=true });
			Assert.AreEqual((byte)4,_kit.StoredSheet(sheet.SheetNum).ShowInTerminal);
			Assert.AreEqual((byte)4,sheet.ShowInTerminal);
		}

		[TestMethod]
		public void DeletedElsewhereSince_IsAsked_AndAYesRestoresIt() {
			B.Sheet sheet=StoredSheet();
			SheetWindowSave sheetWindowSave=new SheetWindowSave(sheet);
			_kit.Api.Documents[FormsKit.PathSheet(31)]["Sheet"]!["IsDeleted"]=true;
			Assert.IsTrue(sheetWindowSave.IsChangedElsewhere(sheet));
			sheetWindowSave.Overwrite();
			sheetWindowSave.Save(sheet,new List<FormBoxSave>(),new SheetSaveOptions { IsUnlocked=true });
			FormsKit.AssertJson("{'IsDeleted':false}",_kit.GetBody()["Sheet"]);
			Assert.IsFalse(_kit.StoredSheet(31).IsDeleted);
		}

		[TestMethod]
		public void ToPrint_AndToTheKiosk_MayLeaveOutWhatIsRequired() {
			B.Sheet sheet=StoredSheet();
			SheetWindowSave sheetWindowSave=new SheetWindowSave(sheet);
			sheet.InternalNote="x";
			Save(sheetWindowSave,sheet,new SheetSaveOptions { IsUnlocked=true,IsRequiredSkipped=true });
			Assert.IsTrue((bool)_kit.GetBody()["RequiredSkipped"]!);
			Save(sheetWindowSave,sheet,new SheetSaveOptions { IsUnlocked=true,IsRequiredSkipped=true,IsToKiosk=true });
			Assert.IsTrue((bool)_kit.GetBody()["ToKiosk"]!);
			Assert.AreEqual(4,sheet.ShowInTerminal,"the number the API gave it");
		}
		#endregion Changed

		#region Change User
		[TestMethod]
		public void WhoSignedWithChangeUser_IsNamedAtTheBox_AndSoIsTheOther() {
			B.Sheet sheet=StoredSheet();
			using ApiSigners apiSigners=new ApiSigners();
			apiSigners.Change(2,9,isDomainAuthenticated:true);
			FormBoxSave box1=Drawn(sheet,"sig1");
			FormBoxSave box2=Drawn(sheet,"sig2");
			box2.IsSignerChanged=true;
			box2.IsSignerByDomain=true;
			box2.Signer=apiSigners.Get(2);
			_kit.Server.ClearRequests();
			Save(new SheetWindowSave(sheet),sheet,new SheetSaveOptions { IsUnlocked=true },box1,box2);
			JsonArray jsonArrayFields=_kit.GetBody()["Fields"]!.AsArray();
			Assert.AreEqual(7,(long)jsonArrayFields[5]!["Signature"]!["SignerUserNum"]!);
			Assert.AreEqual(9,(long)jsonArrayFields[6]!["Signature"]!["SignerUserNum"]!);
			Assert.IsTrue((bool)jsonArrayFields[6]!["Signature"]!["SignerByDomain"]!);
			StringAssert.StartsWith(_kit.Server.GetRequests().Last().GetHeader("Openpms-Signer"),"Bearer ");
		}
		#endregion Change User

		#region Without the window
		[TestMethod]
		public void SheetsForTheKiosk_GoTogether_WithTheirParameters_AndTheApiQueuesThem() {
			List<B.Sheet> listSheets=new List<B.Sheet> { NewSheet(),NewSheet() };
			SheetSaves.CreateMany(listSheets,isToKiosk:true,hasParameters:true);
			JsonArray jsonArraySheets=_kit.GetBody()["Sheets"]!.AsArray();
			_kit.AssertRequests("POST /sheets/SaveNew");
			Assert.AreEqual(2,jsonArraySheets.Count);
			Assert.IsTrue((bool)jsonArraySheets[0]!["ToKiosk"]!);
			Assert.IsFalse(jsonArraySheets[0]!["Sheet"]!.AsObject().ContainsKey("ShowInTerminal"));
			Assert.AreEqual("Parameter",(string?)jsonArraySheets[0]!["Fields"]![0]!["FieldType"]);
			Assert.IsTrue(listSheets.All(x => x.SheetNum>0 && !x.IsNew));
		}

		///<summary>Patient Forms: the same forms were chosen once more after no answer came, and stood in the kiosk twice.</summary>
		[TestMethod]
		[DataRow(true,2)]
		[DataRow(false,4)]
		public void FormsSentToTheKioskAgain_AfterALostAnswer_AreThereOnce_WhenTheyAreTheSame(bool isSame,int count) {
			List<string> listAsked=new List<string>();
			KioskSends kioskSends=new KioskSends(text => {
				listAsked.Add(text);
				return isSame;
			});
			//Made anew with each click, as the window does, at another time.
			List<B.Sheet> Make(int minute,string description="Health questions") {
				List<B.Sheet> listSheets=new List<B.Sheet> { NewSheet(),NewSheet() };
				listSheets.ForEach(x => x.DateTimeSheet=x.DateTimeSheet.AddMinutes(minute));
				(listSheets[0].SheetDefNum,listSheets[1].SheetDefNum,listSheets[1].Description)=(5,6,description);
				return listSheets;
			}
			_kit.Api.CountAnswersToLose=2;//the transport sends it a second time by itself
			kioskSends.Send(Make(0));
			Assert.AreEqual((0,1,2),(listAsked.Count,_kit.ListShown.Count,_kit.Api.Documents.Count));
			kioskSends.Send(Enumerable.Reverse(Make(1)).ToList());
			Assert.AreEqual((1,1,count),(listAsked.Count,_kit.ListShown.Count,_kit.Api.Documents.Count));
			StringAssert.Contains(listAsked[0],"Health questions");
			kioskSends.Send(Make(2));
			Assert.AreEqual((1,count+2),(listAsked.Count,_kit.Api.Documents.Count),"Answered: the next ones are others, without a question.");
			_kit.Api.CountAnswersToLose=2;
			kioskSends.Send(Make(3));
			kioskSends.Send(Make(4,"Consent for pictures"));
			Assert.AreEqual((1,count+6),(listAsked.Count,_kit.Api.Documents.Count),"Other forms are no question.");
		}

		[TestMethod]
		public void BatchLetters_AreKept_InLotsOfTwoHundred_AndThoseThatAreSavedAreNotSentAgain() {
			List<B.Sheet> listSheets=Enumerable.Range(0,201).Select(x => NewSheet(B.SheetTypeEnum.PatientLetter)).ToList();
			B.Sheets.SaveNewSheetList(listSheets);
			_kit.AssertRequests("POST /sheets/SaveNew","POST /sheets/SaveNew");
			B.Sheets.SaveNewSheetList(listSheets);
			_kit.AssertRequests();
		}

		[TestMethod]
		public void Delete_ReadsAndDeletes_AndOneThatIsGoneIsNoError() {
			StoredSheet(isSigned:true);
			B.Sheets.Delete(31);
			_kit.AssertRequests("GET /sheets/31/Whole","DELETE /sheets/31");
			Assert.IsTrue(_kit.StoredSheet(31).IsDeleted);
			B.Sheets.Delete(32);
			_kit.AssertRequests("GET /sheets/32/Whole");
		}

		[TestMethod]
		public void TheKiosksQueue_IsCleared_AndAPdfIsLogged() {
			B.Sheets.ClearFromTerminal(11);
			FormsKit.AssertJson("{'PatNum':11}",_kit.GetBody());
			_kit.AssertRequests("POST /sheets/ClearKiosk");
			SheetSaves.LogOutput(StoredSheet());
			FormsKit.AssertJson("{'Kind':'PdfCreated','SheetNum':31}",_kit.GetBody());
			B.Sheet sheet=NewSheet(B.SheetTypeEnum.Statement);
			SheetSaves.LogOutput(sheet,isKioskCopyFailed:true);
			FormsKit.AssertJson("{'Kind':'KioskCopyFailed','PatNum':11,'Description':'Consent','DateTimeSheet':'"+FormsKit.ToText(sheet.DateTimeSheet)+"'}",_kit.GetBody());
		}

		[TestMethod]
		public void ADirectWriter_StopsWhileTheAreaIsOn() {
			B.Sheet sheet=NewSheet();
			foreach(Action action in new Action[] { () => B.Sheets.Insert(sheet),() => B.Sheets.Update(sheet),() => B.Sheets.SaveNewSheet(sheet),() => B.Sheets.SaveParameters(sheet),
				() => B.SheetFields.Insert(sheet.SheetFields[0]),() => B.SheetFields.Update(sheet.SheetFields[0]),() => B.SheetFields.DeleteObject(1),
				() => B.SheetFields.Sync(sheet.SheetFields,31,false) })
			{
				StringAssert.Contains(Assert.ThrowsExactly<InvalidOperationException>(action).Message,"OpenPMS API");
			}
			_kit.AssertRequests();
		}
		#endregion Without the window

		#region The window
		private static FormSheetFillEdit Open(B.Sheet sheet,bool isInTerminal=false) {
			FormSheetFillEdit formSheetFillEdit=new FormSheetFillEdit { SheetCur=sheet,IsInTerminal=isInTerminal };
			Assert.AreNotEqual(IntPtr.Zero,formSheetFillEdit.Handle);
			WindowRig.Call(formSheetFillEdit,"FormSheetFillEdit_Load");
			return formSheetFillEdit;
		}

		private static void AssertMayEdit(FormSheetFillEdit formSheetFillEdit) {
			string reason="";
			B.Security.IsAuthorized(B.EnumPermType.SheetEdit,formSheetFillEdit.SheetCur.DateTimeSheet,actionNotAuthorized:x => reason=x);
			Assert.IsTrue(WindowRig.Get<System.Windows.Forms.Control>(formSheetFillEdit,"butOK").Enabled,"The test's user may edit: "+reason);
		}

		private static SignatureBoxWrapper Box(FormSheetFillEdit formSheetFillEdit,string fieldName) {
			return WindowRig.Get<List<SignatureBoxWrapper>>(formSheetFillEdit,"_listSignatureBoxWrappers").Single(x => ((B.SheetField)x.Tag!).FieldName==fieldName);
		}

		[TestMethod]
		public void Window_ANewSheet_SignedAndSaved_IsValidWhenOpenedAgain() {
			long sheetNum=0;
			List<string> listMessages=WindowRig.Run(() => {
				using FormSheetFillEdit formSheetFillEdit=Open(NewSheet());
				FormsKit.Draw(Box(formSheetFillEdit,"sig1"));
				WindowRig.Call(formSheetFillEdit,"butOK_Click");
				sheetNum=formSheetFillEdit.SheetCur.SheetNum;
				Assert.AreEqual(System.Windows.Forms.DialogResult.OK,formSheetFillEdit.DialogResult);
			});
			Assert.AreEqual("",string.Join("|",listMessages.Concat(_kit.ListShown)));
			_kit.AssertRequests("POST /sheets/Save");
			WindowRig.Run(() => {
				Assert.IsTrue(_kit.IsSheetSignatureValid(sheetNum,"sig1"));
				using FormSheetFillEdit formSheetFillEdit=Open(_kit.StoredSheet(sheetNum));
				Assert.IsTrue(Box(formSheetFillEdit,"sig1").IsValid);
				Assert.IsFalse(WindowRig.Get<System.Windows.Forms.Control>(formSheetFillEdit,"panelMain").Enabled,"signed: it opens locked");
				WindowRig.Get<System.Windows.Forms.Control>(formSheetFillEdit,"textNote").Text="Read";
				WindowRig.Call(formSheetFillEdit,"butOK_Click");
				Assert.IsTrue(_kit.IsSheetSignatureValid(sheetNum,"sig1"));
			});
		}

		[TestMethod]
		public void Window_SignedByTheProgram_UnlockedAndChanged_LosesItsSignature_SignedAgainItIsValid() {
			StoredSheet(isSigned:true);
			WindowRig.Run(() => {
				using FormSheetFillEdit formSheetFillEdit=Open(_kit.StoredSheet(31));
				AssertMayEdit(formSheetFillEdit);
				WindowRig.Call(formSheetFillEdit,"butUnlock_Click");
				GetCheckBox(formSheetFillEdit.SheetCur).FieldValue="X";
				WindowRig.Call(formSheetFillEdit,"ClearSigs");
				FormsKit.Draw(Box(formSheetFillEdit,"sig2"));
				WindowRig.Call(formSheetFillEdit,"butOK_Click");
				Assert.AreEqual("",string.Join("|",_kit.ListShown));
				Assert.IsTrue(_kit.IsSheetSignatureValid(31,"sig2"));
				Assert.AreEqual("",Get(_kit.StoredSheet(31),"sig1").FieldValue);
			});
		}

		[TestMethod]
		public void Window_ARefusal_IsShown_AndTheWindowKeepsTheAnswersAndTheSignature() {
			StoredSheet();
			WindowRig.Run(() => {
				using FormSheetFillEdit formSheetFillEdit=Open(_kit.StoredSheet(31));
				FormsKit.Draw(Box(formSheetFillEdit,"sig1"));
				_kit.Api.RefusalNext=new FakeSetupListsApi.Refusal(403,"forbidden","Not authorized for Sheet Edit");
				WindowRig.Call(formSheetFillEdit,"butOK_Click");
				Assert.AreEqual(1,_kit.ListShown.Count);
				Assert.AreNotEqual(System.Windows.Forms.DialogResult.OK,formSheetFillEdit.DialogResult);
				Assert.IsTrue(Box(formSheetFillEdit,"sig1").GetSigChanged());
				WindowRig.Call(formSheetFillEdit,"butOK_Click");
				Assert.AreEqual(System.Windows.Forms.DialogResult.OK,formSheetFillEdit.DialogResult);
				Assert.IsTrue(_kit.IsSheetSignatureValid(31,"sig1"));
			});
		}

		///<summary>An exam sheet's Save leaves the window open. A note written elsewhere, and a queue that was cleared, stay at this save and at the next one: the boxes show what is stored.</summary>
		[TestMethod]
		public void Window_AnExamSheetSavedTwice_KeepsTheNoteAndTheQueueOfOthers() {
			B.Sheet sheet=NewSheet(B.SheetTypeEnum.ExamSheet);
			sheet.IsNew=false;
			sheet.SheetNum=31;
			sheet.ShowInTerminal=2;
			_kit.StoreSheet(sheet);
			WindowRig.Run(() => {
				using FormSheetFillEdit formSheetFillEdit=Open(_kit.StoredSheet(31));
				AssertMayEdit(formSheetFillEdit);
				B.Sheet sheetTheirs=_kit.StoredSheet(31);//the time of the last edit as it was, so nobody is asked
				sheetTheirs.InternalNote="Their note";
				sheetTheirs.ShowInTerminal=0;
				_kit.StoreSheet(sheetTheirs);
				foreach(string value in new[] { "X","" }) {
					GetCheckBox(formSheetFillEdit.SheetCur).FieldValue=value;
					WindowRig.Call(formSheetFillEdit,"butSave_Click");
					B.Sheet sheetStored=_kit.StoredSheet(31);
					Assert.AreEqual(value,GetCheckBox(sheetStored).FieldValue);
					Assert.AreEqual(("Their note",(byte)0),(sheetStored.InternalNote,sheetStored.ShowInTerminal));
					Assert.AreEqual("Their note",WindowRig.Get<System.Windows.Forms.Control>(formSheetFillEdit,"textNote").Text);
					Assert.AreEqual("",WindowRig.Get<System.Windows.Forms.Control>(formSheetFillEdit,"textShowInTerminal").Text);
				}
				Assert.AreEqual("",string.Join("|",_kit.ListShown));
			});
		}

		///<summary>MA-ROUTE-IMAGES: the PDF of a referral letter whose save was refused goes as a cancelled one, so nobody needs Image Delete for it.</summary>
		[TestMethod]
		public void Window_ThePdfOfALetterThatWasRefused_IsCancelled() {
			_kit.Api.Documents["/documents/81"]=FormsKit.ToJson(new B.Document { DocNum=81,PatNum=11,DateCreated=new DateTime(2026,3,4,9,30,0) });
			_kit.Api.Serve(ApiOperations.DeleteDocument,call => null,call => "/documents/81");
			WindowRig.Run(() => {
				using FormSheetFillEdit formSheetFillEdit=new FormSheetFillEdit { SheetCur=NewSheet(B.SheetTypeEnum.ReferralLetter) };
				WindowRig.Set(formSheetFillEdit,"_documentLetter",new B.Document { DocNum=81,PatNum=11 });
				WindowRig.Call(formSheetFillEdit,"DeleteLetterPdf");
			});
			_kit.AssertRequests("GET /documents/81","DELETE /documents/81?Reason=Cancelled");
		}

		///<summary>Email of a referral slip or letter: the referral's address, else none, with the reason. The patient's stood there when the referral had none.</summary>
		[TestMethod]
		[DataRow(B.SheetTypeEnum.ReferralLetter,5L,"office@example.com","")]
		[DataRow(B.SheetTypeEnum.ReferralSlip,5L,"office@example.com","")]
		[DataRow(B.SheetTypeEnum.ReferralLetter,6L,"","has no e-mail address in Referrals")]
		[DataRow(B.SheetTypeEnum.ReferralSlip,6L,"","has no e-mail address in Referrals")]
		[DataRow(B.SheetTypeEnum.ReferralLetter,7L,"","was not found")]
		[DataRow(B.SheetTypeEnum.ReferralSlip,0L,"","was not found")]
		[DataRow(B.SheetTypeEnum.ReferralLetter,-1L,"","was not found")]//as an old sheet can be, without the number
		[DataRow(B.SheetTypeEnum.PatientLetter,-1L,"pat@example.com","")]
		public void Window_EmailOfAReferralsSheet_IsNeverForThePatient(B.SheetTypeEnum sheetType,long referralNum,string address,string said) {
			B.Referrals.FillCacheFromTable(B.Crud.ReferralCrud.ListToTable(new List<B.Referral> { new B.Referral { ReferralNum=5,LName="Example",FName="Drew",EMail="office@example.com" },
				new B.Referral { ReferralNum=6,LName="Sample",FName="Robin",EMail="" } },"Referral"));
			try {
				WindowRig.Run(() => {
					B.Sheet sheet=NewSheet(sheetType);
					if(referralNum>=0) {
						sheet.Parameters.Add(new B.SheetParameter(true,"ReferralNum") { ParamValue=referralNum });
					}
					using FormSheetFillEdit formSheetFillEdit=new FormSheetFillEdit { SheetCur=sheet };
					B.Patient patient=new B.Patient { PatNum=11,LName="Sample",FName="Pat",Email="pat@example.com" };
					System.Reflection.MethodInfo methodInfo=typeof(FormSheetFillEdit).GetMethod("GetAddressForEmail",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!;
					Assert.AreEqual(address,methodInfo.Invoke(formSheetFillEdit,new object[] { patient }));
				});
			}
			finally {
				B.Referrals.ClearCache();
			}
			Assert.AreEqual(said=="" ? 0 : 1,_kit.ListShown.Count,string.Join("|",_kit.ListShown));
			if(said!="") {
				StringAssert.Contains(_kit.ListShown[0],said);
			}
		}
		#endregion The window
	}
}
