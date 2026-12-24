// BUGS-IMAGES 13 and 16 (docs/specs/api-images-forms.md, section 9): the Audit Trail of an eForm saved for another patient, and a field cut in the
// eForm designer, on a scratch database. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;

namespace EFormTests {
	[TestClass]
	public class EFormMoveAndCutDbTests {
		private static readonly string DB_NAME=TestDb.ScratchName("bugsimages");
		private static string? _skipReason;

		[ClassInitialize]
		public static void ClassInitialize(TestContext testContext) {
			_skipReason=TestDb.GetSkipReason();
			if(_skipReason!=null) {
				return;
			}
			TestDb.CreateFresh25_3(DB_NAME);
			Security.CurUser=Userods.GetFirstOrDefault(x => true)??new Userod() { UserNum=1,UserName="Admin" };
		}

		[ClassCleanup]
		public static void ClassCleanup() {
			if(_skipReason==null) {
				TestDb.Drop(DB_NAME);
			}
		}

		[TestInitialize]
		public void TestInitialize() {
			if(_skipReason!=null) {
				Assert.Inconclusive(_skipReason);
			}
			TestDb.Connect(DB_NAME);
		}

		private static List<string> GetLogs(long patNum) {
			return OpenPmsDentalBusiness.Crud.SecurityLogCrud.SelectMany("SELECT * FROM securitylog WHERE PatNum="+patNum+" ORDER BY SecurityLogNum").Select(x => x.LogText).ToList();
		}

		[TestMethod]
		public void MovedEForm_IsLoggedInBothCharts_AndOneThatStaysIsNot() {
			EForm eForm=new EForm { PatNum=901,Description="Synthetic registration",DateTimeShown=DateTime.Now };
			EForms.Insert(eForm);
			EForms.MakeMovedLogEntries(eForm,901);
			Assert.AreEqual(0,GetLogs(901).Count);
			eForm.PatNum=902;
			EForms.Update(eForm);
			EForms.MakeMovedLogEntries(eForm,901);
			Assert.AreEqual("eForm #"+eForm.EFormNum+" moved to patient #902",GetLogs(901).Single());
			Assert.AreEqual("eForm #"+eForm.EFormNum+" moved from patient #901",GetLogs(902).Single());
		}

		///<summary>Images 50: a layout the check-in's forms rules name cannot be deleted, as a sheet's cannot; the rule then named a layout that is gone.</summary>
		[TestMethod]
		public void ALayoutNamedByAFormsRule_IsNotDeleted() {
			EFormDef eFormDef=new EFormDef { Description="Synthetic history" };
			EFormDefs.Insert(eFormDef);
			EClipboardSheetDef eClipboardSheetDef=new EClipboardSheetDef { EFormDefNum=eFormDef.EFormDefNum,MinAge=-1,MaxAge=-1,IgnoreSheetDefNums="",SheetDefNumsConsidered="" };
			eClipboardSheetDef.EClipboardSheetDefNum=OpenPmsDentalBusiness.Crud.EClipboardSheetDefCrud.Insert(eClipboardSheetDef);
			string message="";
			try {
				EFormDefs.Delete(eFormDef.EFormDefNum);
			}
			catch(ApplicationException ex) {
				message=ex.Message;
			}
			StringAssert.Contains(message,"Not allowed to delete.");
			Assert.IsNotNull(OpenPmsDentalBusiness.Crud.EFormDefCrud.SelectOne(eFormDef.EFormDefNum));
			OpenPmsDentalBusiness.Crud.EClipboardSheetDefCrud.Delete(eClipboardSheetDef.EClipboardSheetDefNum);
			EFormDefs.Delete(eFormDef.EFormDefNum);
			Assert.IsNull(OpenPmsDentalBusiness.Crud.EFormDefCrud.SelectOne(eFormDef.EFormDefNum),"Without the rule it is.");
		}

		private static EFormField InsertFieldDef(bool isNew) {
			EFormFieldDef eFormFieldDef=new EFormFieldDef { EFormDefNum=77,ValueLabel="Phone" };
			EFormFieldDefs.Insert(eFormFieldDef);
			LanguagePats.Insert(new LanguagePat { EFormFieldDefNum=eFormFieldDef.EFormFieldDefNum,Language="spa",Translation="Tel\u00e9fono",PrefName="" });
			return new EFormField { EFormFieldDefNum=eFormFieldDef.EFormFieldDefNum,IsNew=isNew };
		}

		private static bool Exists(EFormField eFormField) {
			return OpenPmsDentalBusiness.Crud.EFormFieldDefCrud.SelectOne(eFormField.EFormFieldDefNum)!=null;
		}

		///<summary>MA-ROUTE-FORMS, bug 61: whether the patient or another computer saved the form meanwhile. The window's question is in BPROCTests/EFormWindowsDbTests.</summary>
		[TestMethod]
		public void AFormSavedElsewhereMeanwhile_IsKnownToHaveChanged() {
			EForm eForm=new EForm { PatNum=901,Description="History",DateTEdited=new DateTime(2026,3,4,9,0,0),DateTimeShown=new DateTime(2026,3,4,9,0,0),IsNew=true };
			Assert.IsFalse(EForms.IsChangedSinceRead(eForm),"a new one");
			EForms.Insert(eForm);
			eForm.IsNew=false;
			Assert.IsFalse(EForms.IsChangedSinceRead(eForm));
			EForm eFormTheirs=EForms.GetEForm(eForm.EFormNum);
			eFormTheirs.DateTEdited=eForm.DateTEdited.AddMinutes(1);
			EForms.Update(eFormTheirs);
			Assert.IsTrue(EForms.IsChangedSinceRead(eForm));
		}

		///<summary>Bug 16: a cut field was in the list again after Save.</summary>
		[TestMethod]
		public void CutField_IsDeletedBySave_AndItsTranslationsGoWithThePaste() {
			EFormField eFormFieldOld=InsertFieldDef(isNew:false);
			EFormField eFormFieldNew=InsertFieldDef(isNew:true);
			List<long> listEFormFieldDefNumsToDelete=new List<long>();
			List<LanguagePat> listLanguagePats=LanguagePats.GetForEFormFieldDef(eFormFieldNew.EFormFieldDefNum);//taken at the cut
			EFormFieldDefs.DeleteOrMark(eFormFieldOld,listEFormFieldDefNumsToDelete);
			EFormFieldDefs.DeleteOrMark(eFormFieldNew,listEFormFieldDefNumsToDelete);
			Assert.AreEqual(eFormFieldOld.EFormFieldDefNum,listEFormFieldDefNumsToDelete.Single(),"Deleted by Save; Cancel keeps it.");
			Assert.IsTrue(Exists(eFormFieldOld));
			Assert.IsFalse(Exists(eFormFieldNew),"Added and cut in the same session: gone at once.");
			LanguagePats.InsertCopiesForEFormFieldDef(listLanguagePats,555);
			Assert.AreEqual("Tel\u00e9fono",LanguagePats.GetForEFormFieldDef(555).Single().Translation);
			Assert.AreEqual(0,LanguagePats.GetForEFormFieldDef(0).Count,"Never the translations of preferences.");
		}
	}
}
