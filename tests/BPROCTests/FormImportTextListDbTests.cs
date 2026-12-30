// A medication list that is stored as plain text instead of JSON, as old copies of forms that were filled outside the program are (docs/specs/api-chart-clinical.md, section 9, bug 124): one
// typed entry, which stops nothing. Tools and database: FormImportStopsDbTests.cs. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;

namespace BPROCTests {
	public partial class FormImportStopsDbTests {
		private EForm NewTextForm(string text,EFormMedListLayout? eFormMedListLayout=null) {
			EForm eForm=NewMedForm(eFormMedListLayout);
			eForm.ListEFormFields[0].ValueString=text;
			return eForm;
		}

		///<summary>What was typed is added; what the patient has already is not, and nothing the text does not name is stopped or marked.</summary>
		[TestMethod]
		[DataRow(false)]
		[DataRow(true)]
		public void EForm_AMedicationListOfText_IsOneTypedEntry_AndStopsNothing(bool isFilledElsewhere) {
			MedicationPat medicationPat=NewMed(Unique("Chart"));
			string text=Unique("Dorvexamin 10 mg")+", Tamberlite";
			EForm eForm=NewTextForm(text);
			eForm.Status=isFilledElsewhere ? EnumEFormStatus.Filled : EnumEFormStatus.None;
			CollectionAssert.AreEqual(new[] { "Add "+text },Import(eForm,action:(form,grid) => {
				Assert.AreEqual(medicationPat.MedDescript+" |  |  | ",GetRow(grid,medicationPat.MedDescript));
				Assert.AreEqual(1,grid.ListGridRows.Count(x => x.Cells[2].Text==text && x.Cells[3].Text=="(add)" && x.Cells[4].Text=="X"));
			}));
			CollectionAssert.AreEquivalent(new[] { medicationPat.MedDescript,text },MedicationPats.Refresh(_patNum,includeDiscontinued:false).Select(x => x.MedDescript).ToList());
			Assert.AreEqual(0,Import(NewTextForm(" "+medicationPat.MedDescript.ToUpper()+"\r\n")).Count,"The patient has it.");
		}

		///<summary>Text longer than the name of a medication can be: the database cut it off without a word.</summary>
		[TestMethod]
		public void EForm_AMedicationListOfLongText_IsKeptWholeInTheNote() {
			string text=string.Join("\n",Enumerable.Range(1,20).Select(x => "Synthetic medication "+x));
			Import(NewTextForm(text));
			MedicationPat medicationPat=MedicationPats.Refresh(_patNum,includeDiscontinued:false).Single();
			string line=text.Replace("\n",", ");
			Assert.AreEqual(line.Substring(0,252)+"...",medicationPat.MedDescript);
			Assert.AreEqual(line,medicationPat.PatNote);
		}

		///<summary>By itself: no error, and the message names none of the chart's medications, as the text may have them. A list says it of those that are not on it.</summary>
		[TestMethod]
		public void EForm_ByItself_AMedicationListOfText_SaysNothingOfTheOthers() {
			MedicationPat medicationPat=NewMed(Unique("Chart"));
			EFormMedListLayout eFormMedListLayout=new EFormMedListLayout { PrefillCol1=false };
			string GetText(EForm eForm) => string.Join("\r\n",(System.Collections.Generic.List<string>)typeof(EFormImport).GetMethod("GetMedsLeftTexts",MEMBER)!.Invoke(null,new object[] { eForm,_patNum,new System.Collections.Generic.Dictionary<string,int>() })!);
			Assert.AreEqual("",GetText(NewTextForm(Unique("Typed"),eFormMedListLayout)));
			StringAssert.EndsWith(GetText(NewTextForm("[]",eFormMedListLayout)),": "+medicationPat.MedDescript);
		}

		[TestMethod]
		public void EForm_AMedicationListOfText_IsAnAnswerToARequiredField() {
			foreach((string text,string error) in new[] { ("Dorvexamin",""),("","Medication List is a required field"),("[]","Medication List is a required field") }) {
				EForm eForm=NewTextForm(text);
				eForm.ListEFormFields[0].IsRequired=true;
				Assert.AreEqual(error,EForms.ValidateRequired(eForm,isMedNoneChecked:false).ErrorMsg,text);
			}
		}

		[TestMethod]
		[DataRow(null,"",false)]
		[DataRow(" ","",false)]
		[DataRow("null","",false)]
		[DataRow("[]","",true)]
		[DataRow("[null,{\"MedName\":\"A\"}]","A",true)]
		[DataRow("[Dorvexamin] 5 mg","[Dorvexamin] 5 mg",false)]
		[DataRow("5","5",false)]
		[DataRow("{\"MedName\":\"A\"}","{\"MedName\":\"A\"}",false)]
		[DataRow("A 5 mg\r\n\r\n B\n","A 5 mg, B",false)]
		public void MedicationList_WhateverIsStored_IsRead(string? stored,string names,bool isList) {
			Assert.AreEqual(names,string.Join("|",EFormMedList.Read(stored).Select(x => x.MedName)));
			Assert.AreEqual(isList,EFormMedList.IsList(stored));
		}
	}
}
