// BUGS-SETUP: the bugs of docs/specs/api-setup-lists-1.md (section 9) that are fixed in the program, on this run's scratch database (ScratchDb) with
// made-up rows. Windows are built in memory and never shown; only paths without a message box are driven.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using UnitTestsCore;

namespace ODOPTSTests {
	///<summary>What the SetupList tests share: a private member of a window, an STA thread for it, one value from the database.</summary>
	internal static class SetupBugKit {
		///<summary>WinForms controls are created on a single-threaded apartment thread, as the program does.</summary>
		public static void RunSta(Action action) {
			Exception? exception=null;
			Thread thread=new Thread(() => {
				try {
					ScratchDb.SetCulture();
					action();
				}
				catch(Exception ex) {
					exception=ex;
				}
			});
			thread.SetApartmentState(ApartmentState.STA);
			thread.Start();
			Assert.IsTrue(thread.Join(TimeSpan.FromMinutes(2)),"The window did not come back: it may be showing a message.");
			if(exception!=null) {
				throw new AssertFailedException("Failed on the STA thread: "+exception,exception);
			}
		}

		public static T Get<T>(object obj,string fieldName) {
			return (T)obj.GetType().GetField(fieldName,BindingFlags.NonPublic|BindingFlags.Public|BindingFlags.Instance)!.GetValue(obj)!;
		}

		public static void Call(object obj,string methodName) {
			MethodInfo methodInfo=obj.GetType().GetMethod(methodName,BindingFlags.NonPublic|BindingFlags.Instance)!;
			object?[] arrayArgs=new object?[methodInfo.GetParameters().Length];
			methodInfo.Invoke(obj,arrayArgs);
		}

		public static string Scalar(string command) {
			return DataCore.GetScalar(command);
		}

		public static string NewName(string start) {
			return start+Guid.NewGuid().ToString("N").Substring(0,8);
		}
	}

	[TestClass]
	public class SetupListBugTests {
		[TestInitialize]
		public void TestInitialize() {
			ScratchDb.Begin();
		}

		#region Auto notes (1, 12, 22)
		[TestMethod]
		public void AutoNoteDelete_FindsTheFieldsOfThatNoteOnly() {
			long sheetDefNum=SheetDefT.CreateSheetDef(SheetTypeEnum.Consent,SetupBugKit.NewName("Sheet ")).SheetDefNum;
			long InsertField(string fieldValue) {
				return SheetFieldDefs.Insert(new SheetFieldDef { SheetDefNum=sheetDefNum,FieldType=SheetFieldType.InputField,FieldName="AutoNote: x",FieldValue=fieldValue,
					FontName="Arial",ReportableName="",RadioButtonValue="",RadioButtonGroup="",UiLabelMobile="",UiLabelMobileRadioButton="",Language="" });
			}
			long numOne=InsertField("AutoNoteNum:1");
			long numTwelve=InsertField("AutoNoteNum:12");
			try {
				SheetFieldDefs.RefreshCache();
				CollectionAssert.AreEqual(new[] { numOne },SheetFieldDefs.GetForAutoNote(1).Select(x => x.SheetFieldDefNum).ToArray(),
					"Deleting note 1 deletes these fields: not the one of note 12.");
				CollectionAssert.AreEqual(new[] { numTwelve },SheetFieldDefs.GetForAutoNote(12).Select(x => x.SheetFieldDefNum).ToArray());
			}
			finally {
				DataCore.NonQ("DELETE FROM sheetfielddef WHERE SheetDefNum="+POut.Long(sheetDefNum));
				DataCore.NonQ("DELETE FROM sheetdef WHERE SheetDefNum="+POut.Long(sheetDefNum));
				SheetFieldDefs.RefreshCache();
			}
		}

		[TestMethod]
		public void AutoNoteNumberOfAFieldValue_IsReadWholeOrNotAtAll() {
			Assert.AreEqual(268L,AutoNotes.GetNumFromFieldValue("AutoNoteNum:268"));
			foreach(string value in new[] { "","AutoNoteNum:","AutoNoteNum:12a","see AutoNoteNum:12","AutoNoteNum:-1" }) {
				Assert.AreEqual(0L,AutoNotes.GetNumFromFieldValue(value),value);
			}
			Assert.AreEqual(0L,AutoNotes.GetNumFromFieldValue(null));
		}

		[TestMethod]
		public void AutoNoteMovedToACategory_KeepsTheTextSavedMeanwhile() {
			AutoNote autoNote=new AutoNote { AutoNoteName=SetupBugKit.NewName("Note "),MainText="old text" };
			AutoNotes.Insert(autoNote);
			DataCore.NonQ("UPDATE autonote SET MainText='new text' WHERE AutoNoteNum="+POut.Long(autoNote.AutoNoteNum));//another computer
			AutoNotes.UpdateCategory(autoNote.AutoNoteNum,77);
			AutoNote autoNoteDb=AutoNotes.GetAutoNoteForApi(autoNote.AutoNoteNum);
			AutoNotes.Delete(autoNote.AutoNoteNum);
			Assert.AreEqual(77L,autoNoteDb.Category);
			Assert.AreEqual("new text",autoNoteDb.MainText);
		}

		///<summary>Import with another file ended the program.</summary>
		[TestMethod]
		[DataRow("not JSON at all")]
		[DataRow("")]
		[DataRow("[1,2]")]
		[DataRow("{\"Something\":\"else\"}")]
		[DataRow("{\"AutoNotes\":[null],\"AutoNoteControls\":[]}")]
		public void AutoNotesImport_AnotherFile_IsNoAutoNotes(string json) {
			Assert.IsNull(AutoNotes.ReadFromJson(json));
		}

		[TestMethod]
		public void AutoNotesImport_WhatExportWrote_IsReadAsItWas() {
			TransferableAutoNotes transferableAutoNotes=new TransferableAutoNotes(new List<SerializableAutoNote> { new SerializableAutoNote(new AutoNote { AutoNoteName="Exam",MainText="Synthetic" }) },
				new List<SerializableAutoNoteControl>());
			TransferableAutoNotes transferableAutoNotesRead=AutoNotes.ReadFromJson(Newtonsoft.Json.JsonConvert.SerializeObject(transferableAutoNotes))!;
			Assert.AreEqual("Exam: Synthetic",transferableAutoNotesRead.AutoNotes.Single().AutoNoteName+": "+transferableAutoNotesRead.AutoNotes[0].MainText);
			Assert.AreEqual(0,transferableAutoNotesRead.AutoNoteControls.Count);
		}

		[TestMethod]
		public void AutoNotePrompt_GoesWhereTheCursorIs() {
			Assert.AreEqual("Used X.",FormAutoNoteEdit.InsertAt("Used .",5,"X"),"before the last character");
			Assert.AreEqual("Used .X",FormAutoNoteEdit.InsertAt("Used .",6,"X"));
			Assert.AreEqual("XUsed .",FormAutoNoteEdit.InsertAt("Used .",0,"X"));
			Assert.AreEqual("X",FormAutoNoteEdit.InsertAt("",3,"X"),"the text was emptied meanwhile");
		}

		[TestMethod]
		public void AutoNoteCategory_GoesUnderOneWhoseNameStartsWithItsOwn_NotUnderItself() {
			TreeNode treeNodeExam=new TreeNode("Exam");
			TreeNode treeNodeExam2=new TreeNode("Exam 2");
			TreeNode treeNodeInside=new TreeNode("Child");
			treeNodeExam.Nodes.Add(treeNodeInside);
			Assert.IsFalse(FormAutoNotes.IsSameOrInside(treeNodeExam2,treeNodeExam));
			Assert.IsTrue(FormAutoNotes.IsSameOrInside(treeNodeExam,treeNodeExam));
			Assert.IsTrue(FormAutoNotes.IsSameOrInside(treeNodeInside,treeNodeExam));
			Assert.IsFalse(FormAutoNotes.IsSameOrInside(null!,treeNodeExam),"The root level.");
		}
		#endregion Auto notes

		#region Definitions (18, 19, 24)
		[TestMethod]
		public void ImageCategoriesMerged_EverythingThatFilesImagesGoesToTheOther() {
			long defNumFrom=DefT.CreateDefinition(DefCat.ImageCats,SetupBugKit.NewName("From ")).DefNum;
			long defNumTo=DefT.CreateDefinition(DefCat.ImageCats,SetupBugKit.NewName("To ")).DefNum;
			LetterMerge letterMerge=new LetterMerge { Description="Synthetic letter",TemplateName="a.docx",DataFileName="a.txt",Category=5,ImageFolder=defNumFrom };
			LetterMerges.Insert(letterMerge);
			MountDef mountDef=new MountDef { Description="Synthetic mount",DefaultCat=defNumFrom };
			MountDefs.Insert(mountDef);
			SheetDef sheetDef=SheetDefT.CreateSheetDef(SheetTypeEnum.Consent,SetupBugKit.NewName("Sheet "));
			DataCore.NonQ("UPDATE sheetdef SET AutoCheckSaveImageDocCategory="+POut.Long(defNumFrom)+" WHERE SheetDefNum="+POut.Long(sheetDef.SheetDefNum));
			string prefOld=ScratchDb.GetPrefRaw("ImageCategoryDefault");
			ScratchDb.SetPrefRaw("ImageCategoryDefault",POut.Long(defNumFrom));
			try {
				Defs.MergeImageCatDefNums(defNumFrom,defNumTo);
				string to=POut.Long(defNumTo);
				Assert.AreEqual(to,SetupBugKit.Scalar("SELECT ImageFolder FROM lettermerge WHERE LetterMergeNum="+POut.Long(letterMerge.LetterMergeNum)));
				Assert.AreEqual("5",SetupBugKit.Scalar("SELECT Category FROM lettermerge WHERE LetterMergeNum="+POut.Long(letterMerge.LetterMergeNum)));
				Assert.AreEqual(to,SetupBugKit.Scalar("SELECT DefaultCat FROM mountdef WHERE MountDefNum="+POut.Long(mountDef.MountDefNum)));
				Assert.AreEqual(to,SetupBugKit.Scalar("SELECT AutoCheckSaveImageDocCategory FROM sheetdef WHERE SheetDefNum="+POut.Long(sheetDef.SheetDefNum)));
				Assert.AreEqual(to,ScratchDb.GetPrefRaw("ImageCategoryDefault"));
			}
			finally {
				ScratchDb.SetPrefRaw("ImageCategoryDefault",prefOld??"0");
				DataCore.NonQ("DELETE FROM lettermerge WHERE LetterMergeNum="+POut.Long(letterMerge.LetterMergeNum));
				DataCore.NonQ("DELETE FROM mountdef WHERE MountDefNum="+POut.Long(mountDef.MountDefNum));
				DataCore.NonQ("DELETE FROM sheetdef WHERE SheetDefNum="+POut.Long(sheetDef.SheetDefNum));
				DataCore.NonQ("DELETE FROM definition WHERE DefNum IN("+POut.Long(defNumFrom)+","+POut.Long(defNumTo)+")");
				Defs.RefreshCache();
			}
		}

		[TestMethod]
		public void FoldersShownForClaims_FollowTheMerge() {
			Assert.IsFalse(ClaimAttachImageCats.ReplaceFolder(41,42),"No folder is chosen: every folder shows.");
			try {
				Assert.IsTrue(ClaimAttachImageCats.SaveShown(41,true));
				Assert.IsTrue(ClaimAttachImageCats.ReplaceFolder(41,42));
				CollectionAssert.AreEqual(new[] { 42L },ClaimAttachImageCats.GetDefNums().ToArray());
			}
			finally {
				DataCore.NonQ("DELETE FROM forksetting WHERE SettingKey='"+ClaimAttachImageCats.KEY_NAME+"'");
				Cache.Refresh(InvalidType.Prefs);
			}
		}

		[TestMethod]
		public void ClaimTrackingStatusInTheHistoryOfAClaim_IsNotDeleted() {
			Def def=DefT.CreateDefinition(DefCat.ClaimCustomTracking,SetupBugKit.NewName("Status "),"0");
			DataCore.NonQ("INSERT INTO claimtracking (ClaimNum,TrackingType,UserNum,Note,TrackingDefNum,TrackingErrorDefNum) VALUES (1,'StatusHistory',1,'',"
				+POut.Long(def.DefNum)+",0)");
			try {
				Assert.ThrowsExactly<ApplicationException>(() => Defs.Delete(def));
				Assert.AreEqual("1",SetupBugKit.Scalar("SELECT COUNT(*) FROM definition WHERE DefNum="+POut.Long(def.DefNum)));
			}
			finally {
				DataCore.NonQ("DELETE FROM claimtracking WHERE TrackingDefNum="+POut.Long(def.DefNum));
			}
			Defs.Delete(def);//no longer used
			Assert.AreEqual("0",SetupBugKit.Scalar("SELECT COUNT(*) FROM definition WHERE DefNum="+POut.Long(def.DefNum)));
			Defs.RefreshCache();
		}

		[TestMethod]
		public void InsurancePaymentTypeOfTheEraPreferences_IsNotDeleted() {
			Def def=DefT.CreateDefinition(DefCat.InsurancePaymentType,SetupBugKit.NewName("Type "));
			string prefOld=ScratchDb.GetPrefRaw("EraAchPaymentType");
			ScratchDb.SetPrefRaw("EraAchPaymentType",POut.Long(def.DefNum));
			try {
				Assert.ThrowsExactly<ApplicationException>(() => Defs.Delete(def));
			}
			finally {
				ScratchDb.SetPrefRaw("EraAchPaymentType",prefOld??"0");
			}
			Defs.Delete(def);
			Defs.RefreshCache();
		}

		[TestMethod]
		public void UnearnedTypeForTreatmentPlansHidden_ThePreferenceMovesToAnotherShownOne() {
			Def defHide=DefT.CreateDefinition(DefCat.PaySplitUnearnedType,SetupBugKit.NewName("Hide "),"X");
			Def defPlain=DefT.CreateDefinition(DefCat.PaySplitUnearnedType,SetupBugKit.NewName("Plain "));
			Def defMarked=DefT.CreateDefinition(DefCat.PaySplitUnearnedType,SetupBugKit.NewName("Marked "),"X");
			string prefOld=ScratchDb.GetPrefRaw("TpUnearnedType");
			try {
				ScratchDb.SetPrefRaw("TpUnearnedType",POut.Long(defPlain.DefNum));
				DefL.MoveTpUnearnedType(defHide,new List<Def> { defHide,defPlain,defMarked });
				Assert.AreEqual(POut.Long(defPlain.DefNum),ScratchDb.GetPrefRaw("TpUnearnedType"),"Another type is the preference: it stays.");
				ScratchDb.SetPrefRaw("TpUnearnedType",POut.Long(defHide.DefNum));
				DefL.MoveTpUnearnedType(defHide,new List<Def> { defHide,defPlain,defMarked });
				Assert.AreEqual(POut.Long(defMarked.DefNum),ScratchDb.GetPrefRaw("TpUnearnedType"),"One marked X first.");
				Assert.AreEqual(defPlain.DefNum,Defs.GetTpUnearnedTypeAfterHiding(defHide.DefNum,new List<Def> { defHide,defPlain }));
				Assert.AreEqual(0L,Defs.GetTpUnearnedTypeAfterHiding(defHide.DefNum,new List<Def> { defHide }));
			}
			finally {
				ScratchDb.SetPrefRaw("TpUnearnedType",prefOld??"0");
				DataCore.NonQ("DELETE FROM definition WHERE DefNum IN("+string.Join(",",new[] { defHide,defPlain,defMarked }.Select(x => POut.Long(x.DefNum)))+")");
				Defs.RefreshCache();
			}
		}
		#endregion Definitions

		#region Counties, custom words (8, 9, 25)
		[TestMethod]
		public void CountyName_CaseCanBeCorrected_BlankAndTakenAreRefused() {
			County county=new County { CountyName=SetupBugKit.NewName("smith"),CountyCode="" };
			County countyOther=new County { CountyName=SetupBugKit.NewName("jones"),CountyCode="" };
			Counties.Insert(county);
			Counties.Insert(countyOther);
			try {
				Assert.AreEqual("",Counties.GetNameProblem(county.CountyName.ToUpper(),county.CountyNum));
				StringAssert.Contains(Counties.GetNameProblem(county.CountyName.ToUpper(),0),"already exists");
				StringAssert.Contains(Counties.GetNameProblem(countyOther.CountyName,county.CountyNum),"already exists");
				StringAssert.Contains(Counties.GetNameProblem(" ",0),"enter a county name");
			}
			finally {
				DataCore.NonQ("DELETE FROM county WHERE CountyNum IN("+POut.Long(county.CountyNum)+","+POut.Long(countyOther.CountyNum)+")");
			}
		}

		///<summary>Also a name of spaces only, which the column compares as no name.</summary>
		[DataTestMethod]
		[DataRow("")]
		[DataRow("  ")]
		public void CountyWithoutANameRenamed_PatientsWithoutACountyStayWithoutOne(string nameOld) {
			long patNum=PatientT.CreatePatient(SetupBugKit.NewName("C")).PatNum;
			County county=new County { CountyName=nameOld,CountyCode="" };
			Counties.Insert(county);
			Assert.AreEqual("",Counties.UsedBy(nameOld),"So it can be deleted: the patients without a county do not use it.");
			county.CountyNameOld=nameOld;
			county.CountyName=SetupBugKit.NewName("Marion ");
			Counties.Update(county,county);
			string countyPat=SetupBugKit.Scalar("SELECT County FROM patient WHERE PatNum="+POut.Long(patNum));
			string countyDb=SetupBugKit.Scalar("SELECT CountyName FROM county WHERE CountyNum="+POut.Long(county.CountyNum));
			DataCore.NonQ("DELETE FROM county WHERE CountyNum="+POut.Long(county.CountyNum));
			DataCore.NonQ("UPDATE patient SET County='' WHERE County='"+POut.String(county.CountyName)+"'");
			Assert.AreEqual(county.CountyName,countyDb);
			Assert.AreEqual("",countyPat);
		}

		[TestMethod]
		public void CustomWord_OnlyPunctuationIsNoWord() {
			Assert.AreEqual("",DictCustoms.CleanWord("?!."));
			Assert.AreEqual("",DictCustoms.CleanWord(" - ' "));
			Assert.AreEqual("O'Neil-Smith",DictCustoms.CleanWord(" O'Neil-Smith. "));
		}
		#endregion Counties, custom words

		#region Automation (13)
		[TestMethod]
		public void AutomationWithItsConditions_IsSavedAtOnce() {
			Automation automation=new Automation { Description="Synthetic",Autotrigger=EnumAutomationTrigger.ClaimCreate,ProcCodes="",AutoAction=AutomationAction.PopUp,
				MessageContent="hello" };
			AutomationCondition conditionKept=new AutomationCondition { CompareField=AutoCondField.Age,Comparison=AutoCondComparison.GreaterThan,CompareString="18" };
			AutomationCondition conditionDeleted=new AutomationCondition { CompareField=AutoCondField.Gender,Comparison=AutoCondComparison.Equals,CompareString="F" };
			Automations.SaveWithConditions(automation,true,new List<AutomationCondition> { conditionKept,conditionDeleted },new List<AutomationCondition>());
			List<AutomationCondition> listOld=AutomationConditions.GetListByAutomationNum(automation.AutomationNum);
			Assert.AreEqual(2,listOld.Count);
			List<AutomationCondition> listNew=listOld.Select(x => x.Clone()).ToList();
			listNew.RemoveAll(x => x.CompareField==AutoCondField.Gender);
			listNew[0].CompareString="21";
			listNew.Add(new AutomationCondition { CompareField=AutoCondField.BillingType,Comparison=AutoCondComparison.Equals,CompareString="Standard" });
			Automations.SaveWithConditions(automation,false,listNew,listOld);
			List<AutomationCondition> listDb=AutomationConditions.GetListByAutomationNum(automation.AutomationNum);
			AutomationConditions.DeleteByAutomationNum(automation.AutomationNum);
			Automations.Delete(automation);
			CollectionAssert.AreEquivalent(new[] { "Age 21","BillingType Standard" },listDb.Select(x => x.CompareField+" "+x.CompareString).ToArray());
			Assert.AreEqual(listOld.Find(x => x.CompareField==AutoCondField.Age)!.AutomationConditionNum,
				listDb.Find(x => x.CompareField==AutoCondField.Age)!.AutomationConditionNum,"The kept condition keeps its row.");
		}

		[TestMethod]
		public void AutomationConditionWindow_SaveChangesTheConditionAndWritesNothing() {
			AutomationCondition automationCondition=new AutomationCondition { AutomationNum=1234567,CompareField=AutoCondField.Age,Comparison=AutoCondComparison.GreaterThan,
				CompareString="18" };
			AutomationConditions.Insert(automationCondition);
			try {
				SetupBugKit.RunSta(() => {
					using FormAutomationConditionEdit formAutomationConditionEdit=new FormAutomationConditionEdit();
					formAutomationConditionEdit.AutomationConditionCur=automationCondition;
					SetupBugKit.Call(formAutomationConditionEdit,"FormAutomationConditionEdit_Load");
					SetupBugKit.Get<Control>(formAutomationConditionEdit,"textCompareString").Text="65";
					SetupBugKit.Call(formAutomationConditionEdit,"butSave_Click");
					Assert.AreEqual(DialogResult.OK,formAutomationConditionEdit.DialogResult);
				});
				Assert.AreEqual("65",automationCondition.CompareString);
				Assert.AreEqual("18",AutomationConditions.GetListByAutomationNum(1234567).Single().CompareString,
					"Cancel in Edit Automation must leave the stored condition as it was.");
			}
			finally {
				AutomationConditions.DeleteByAutomationNum(1234567);
			}
		}
		#endregion Automation

		#region Patient fields (14)
		[TestMethod]
		public void PatientFieldRenamed_ItsSuperFamilyColumnFollows() {
			string nameOld=SetupBugKit.NewName("Field ");
			string nameNew=SetupBugKit.NewName("Renamed ");
			DisplayField displayField=new DisplayField("",100,DisplayFieldCategory.SuperFamilyGridCols) { Description=nameOld };
			DisplayFields.Insert(displayField);
			DisplayField displayFieldOther=new DisplayField("",100,DisplayFieldCategory.OrthoChart) { Description=nameOld };
			DisplayFields.Insert(displayFieldOther);
			bool isRenamed=DisplayFields.RenamePatField(nameNew,nameOld);
			bool isRenamedAgain=DisplayFields.RenamePatField(nameNew,nameOld);
			string descript=SetupBugKit.Scalar("SELECT Description FROM displayfield WHERE DisplayFieldNum="+POut.Long(displayField.DisplayFieldNum));
			string descriptOther=SetupBugKit.Scalar("SELECT Description FROM displayfield WHERE DisplayFieldNum="+POut.Long(displayFieldOther.DisplayFieldNum));
			DisplayFields.Delete(displayField.DisplayFieldNum);
			DisplayFields.Delete(displayFieldOther.DisplayFieldNum);
			Assert.IsTrue(isRenamed);
			Assert.IsFalse(isRenamedAgain);
			Assert.AreEqual(nameNew,descript);
			Assert.AreEqual(nameOld,descriptOther);
		}

		///<summary>The whole rename, through the window's Save.</summary>
		[TestMethod]
		public void PatientFieldWindow_Rename_WritesTheSuperFamilyColumn() {
			string nameOld=SetupBugKit.NewName("Field ");
			string nameNew=SetupBugKit.NewName("Renamed ");
			PatFieldDef patFieldDef=new PatFieldDef { FieldName=nameOld,FieldType=PatFieldType.Text,PickList="" };
			PatFieldDefs.Insert(patFieldDef);
			PatFieldDefs.RefreshCache();
			DisplayField displayField=new DisplayField("",100,DisplayFieldCategory.SuperFamilyGridCols) { Description=nameOld };
			DisplayFields.Insert(displayField);
			DisplayFields.RefreshCache();
			try {
				SetupBugKit.RunSta(() => {
					using FormPatFieldDefEdit formPatFieldDefEdit=new FormPatFieldDefEdit();
					formPatFieldDefEdit.PatFieldDefCur=patFieldDef;
					SetupBugKit.Call(formPatFieldDefEdit,"FormPatFieldDefEdit_Load");
					SetupBugKit.Get<Control>(formPatFieldDefEdit,"textName").Text=nameNew;
					SetupBugKit.Call(formPatFieldDefEdit,"butSave_Click");
				});
				Assert.AreEqual(nameNew,SetupBugKit.Scalar("SELECT FieldName FROM patfielddef WHERE PatFieldDefNum="+POut.Long(patFieldDef.PatFieldDefNum)));
				Assert.AreEqual(nameNew,SetupBugKit.Scalar("SELECT Description FROM displayfield WHERE DisplayFieldNum="+POut.Long(displayField.DisplayFieldNum)));
			}
			finally {
				DisplayFields.Delete(displayField.DisplayFieldNum);
				DisplayFields.RefreshCache();
				PatFieldDefs.Delete(patFieldDef);
				PatFieldDefs.RefreshCache();
			}
		}
		#endregion Patient fields

		#region Quick paste (15, 16)
		[TestMethod]
		public void QuickPasteSaved_NewCategoryAndNotesGetTheirKeysAndTheOrderShown() {
			List<QuickPasteCat> listCatsOld=QuickPasteCats.GetDeepCopy();
			List<QuickPasteNote> listNotesOld=QuickPasteNotes.GetDeepCopy();
			string name=SetupBugKit.NewName("Cat ");
			List<QuickPasteCat> listCats=listCatsOld.Select(x => x.Copy()).ToList();
			listCats.Insert(0,new QuickPasteCat { QuickPasteCatNum=-1,Description=name,DefaultForTypes="" });
			List<QuickPasteNote> listNotes=listNotesOld.Select(x => x.Copy()).ToList();
			listNotes.Insert(0,new QuickPasteNote { QuickPasteCatNum=-1,Note="first",Abbreviation="" });
			listNotes.Add(new QuickPasteNote { QuickPasteCatNum=-1,Note="last",Abbreviation="" });
			try {
				Assert.IsTrue(QuickPasteCats.SaveWithNotes(listCats,listCatsOld,listNotes,listNotesOld));
				string quickPasteCatNum=SetupBugKit.Scalar("SELECT QuickPasteCatNum FROM quickpastecat WHERE Description='"+POut.String(name)+"'");
				Assert.AreEqual("0",SetupBugKit.Scalar("SELECT ItemOrder FROM quickpastecat WHERE QuickPasteCatNum="+quickPasteCatNum));
				DataTable table=DataCore.GetTable("SELECT Note,ItemOrder FROM quickpastenote WHERE QuickPasteCatNum="+quickPasteCatNum+" ORDER BY ItemOrder");
				Assert.AreEqual(2,table.Rows.Count);
				Assert.AreEqual("first 0",table.Rows[0]["Note"]+" "+table.Rows[0]["ItemOrder"]);
				Assert.AreEqual("last "+(listNotes.Count-1),table.Rows[1]["Note"]+" "+table.Rows[1]["ItemOrder"],"A new note keeps its place, not 0.");
				QuickPasteCats.RefreshCache();
				QuickPasteNotes.RefreshCache();
				Assert.IsFalse(QuickPasteCats.SaveWithNotes(QuickPasteCats.GetDeepCopy(),QuickPasteCats.GetDeepCopy(),QuickPasteNotes.GetDeepCopy(),QuickPasteNotes.GetDeepCopy()),
					"Saved again unchanged: nothing is written.");
			}
			finally {
				QuickPasteCats.RefreshCache();
				QuickPasteNotes.RefreshCache();
				QuickPasteCats.SaveWithNotes(listCatsOld,QuickPasteCats.GetDeepCopy(),listNotesOld,QuickPasteNotes.GetDeepCopy());
				QuickPasteCats.RefreshCache();
				QuickPasteNotes.RefreshCache();
			}
		}
		#endregion Quick paste

		#region Required fields (17)
		[TestMethod]
		public void RequiredFieldConditions_ARefusedSecondValueGivesNothingToSave() {
			List<RequiredFieldCondition> Get(string value1,int operator1,string value2,int operator2,int relationship,out string problem,
				RequiredFieldName requiredFieldName=RequiredFieldName.Birthdate)
			{
				return RequiredFieldConditions.GetRangeConditions(3,requiredFieldName,value1,operator1,value2,operator2,relationship,out problem);
			}
			string message;
			Assert.AreEqual(0,Get("18",0,"6x",1,0,out message).Count);
			Assert.AreEqual("Please enter a valid integer.",message);
			Assert.AreEqual(0,Get("18",0,"65",-1,0,out message).Count);
			StringAssert.Contains(message,"operator");
			Assert.AreEqual(0,Get("18",0,"65",1,-1,out message).Count);
			StringAssert.Contains(message,"'And' or 'Or'");
			Assert.AreEqual(0,Get("",0,"",-1,-1,out message).Count);
			StringAssert.Contains(message,"condition value");
			Assert.AreEqual(0,Get("1/1/2020",0,"soon",1,0,out message,RequiredFieldName.AdmitDate).Count);
			Assert.AreEqual("Please enter a valid date.",message);
			List<RequiredFieldCondition> listTwo=Get("18",2,"65",1,1,out message);
			Assert.AreEqual("",message);
			CollectionAssert.AreEqual(new[] { "GreaterThanOrEqual 18 Or","LessThan 65 Or" },listTwo.Select(x => x.Operator+" "+x.ConditionValue+" "+x.ConditionRelationship).ToArray());
			RequiredFieldCondition conditionOne=Get("18",0,"",-1,-1,out message).Single();
			Assert.AreEqual("GreaterThan 18 None",conditionOne.Operator+" "+conditionOne.ConditionValue+" "+conditionOne.ConditionRelationship);
		}

		///<summary>The window's Save replaces the stored rows with the new ones.</summary>
		[TestMethod]
		public void RequiredFieldConditions_ReplaceSwapsTheRows() {
			RequiredFieldCondition conditionOld=new RequiredFieldCondition { RequiredFieldNum=987654,ConditionType=RequiredFieldName.Birthdate,ConditionValue="18" };
			RequiredFieldConditions.Insert(conditionOld);
			RequiredFieldConditions.Replace(new List<long> { conditionOld.RequiredFieldConditionNum },
				RequiredFieldConditions.GetRangeConditions(987654,RequiredFieldName.Birthdate,"21",0,"65",1,0,out string _));
			DataTable table=DataCore.GetTable("SELECT ConditionValue FROM requiredfieldcondition WHERE RequiredFieldNum=987654 ORDER BY ConditionValue");
			DataCore.NonQ("DELETE FROM requiredfieldcondition WHERE RequiredFieldNum=987654");
			CollectionAssert.AreEqual(new[] { "21","65" },table.Rows.Cast<DataRow>().Select(x => x[0].ToString()).ToArray());
		}
		#endregion Required fields

		#region Orthodontic chart
		///<summary>Setup of the orthodontic chart: the tabs' columns were read before the lists were read again, the columns after it. One that another computer had just added was on no tab here, and Save took it
		///off its tab.</summary>
		[TestMethod]
		public void OrthoColumns_OneAddedOnAnotherComputer_IsOnItsTab() {
			OrthoChartTab orthoChartTab=new OrthoChartTab { TabName=SetupBugKit.NewName("Tab "),ItemOrder=-1 };//the first one, which the window shows
			OpenPmsDentalBusiness.Crud.OrthoChartTabCrud.Insert(orthoChartTab);
			OrthoChartTabs.RefreshCache();
			OrthoChartTabLinks.RefreshCache();
			DisplayFields.RefreshCache();
			DisplayField displayField=new DisplayField("",100,DisplayFieldCategory.OrthoChart) { Description=SetupBugKit.NewName("Column "),PickList="" };
			try {
				DisplayFields.Insert(displayField);
				OpenPmsDentalBusiness.Crud.OrthoChartTabLinkCrud.Insert(new OrthoChartTabLink { OrthoChartTabNum=orthoChartTab.OrthoChartTabNum,DisplayFieldNum=displayField.DisplayFieldNum });
				SetupBugKit.RunSta(() => {
					using FormDisplayFieldsOrthoChart form=new FormDisplayFieldsOrthoChart();
					SetupBugKit.Call(form,"FormDisplayFields_Load");
					Assert.AreEqual(displayField.Description,SetupBugKit.Get<OpenPmsDental.UI.GridOD>(form,"gridMain").ListGridRows.Single().Cells[0].Text);
				});
			}
			finally {
				DataCore.NonQ("DELETE FROM orthocharttablink WHERE OrthoChartTabNum="+POut.Long(orthoChartTab.OrthoChartTabNum));
				DataCore.NonQ("DELETE FROM orthocharttab WHERE OrthoChartTabNum="+POut.Long(orthoChartTab.OrthoChartTabNum));
				DataCore.NonQ("DELETE FROM displayfield WHERE DisplayFieldNum="+POut.Long(displayField.DisplayFieldNum));
				OrthoChartTabs.RefreshCache();
				OrthoChartTabLinks.RefreshCache();
				DisplayFields.RefreshCache();
			}
		}
		#endregion Orthodontic chart

		#region Computers, equipment (20, 21)
		[TestMethod]
		public void RemoteDesktopClient_CopiesThePrintersWhole() {
			long computerNumHost=Computers.Insert(new Computer { CompName=SetupBugKit.NewName("HOST") });
			long computerNumClient=Computers.Insert(new Computer { CompName=SetupBugKit.NewName("CLIENT") });
			string nameHost=SetupBugKit.Scalar("SELECT CompName FROM computer WHERE ComputerNum="+POut.Long(computerNumHost));
			DataCore.NonQ("INSERT INTO printer (ComputerNum,PrintSit,PrinterName,DisplayPrompt,FileExtension,IsVirtualPrinter) VALUES ("+POut.Long(computerNumHost)
				+",0,'Synthetic PDF',1,'.pdf',1)");
			Computers.CopyPrinterRowsForComputer(computerNumClient,nameHost);
			DataTable table=DataCore.GetTable("SELECT * FROM printer WHERE ComputerNum="+POut.Long(computerNumClient));
			DataCore.NonQ("DELETE FROM printer WHERE ComputerNum IN("+POut.Long(computerNumHost)+","+POut.Long(computerNumClient)+")");
			DataCore.NonQ("DELETE FROM computer WHERE ComputerNum IN("+POut.Long(computerNumHost)+","+POut.Long(computerNumClient)+")");
			Assert.AreEqual(1,table.Rows.Count);
			Assert.AreEqual("Synthetic PDF .pdf 1",table.Rows[0]["PrinterName"]+" "+table.Rows[0]["FileExtension"]+" "+POut.Bool(PIn.Bool(table.Rows[0]["IsVirtualPrinter"].ToString())));
		}

		[TestMethod]
		public void EquipmentWindow_DeleteOfAnUnsavedPieceJustCloses() {
			SetupBugKit.RunSta(() => {
				using FormEquipmentEdit formEquipmentEdit=new FormEquipmentEdit();
				formEquipmentEdit.IsNew=true;
				formEquipmentEdit.EquipmentCur=new Equipment { DateEntry=DateTime.Today };
				SetupBugKit.Call(formEquipmentEdit,"butDelete_Click");
				Assert.AreEqual(DialogResult.Cancel,formEquipmentEdit.DialogResult);
			});
		}
		#endregion Computers, equipment
	}
}
