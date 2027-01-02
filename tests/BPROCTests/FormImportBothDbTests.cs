// An eForm that says both None and an allergy or problem (docs/specs/api-chart-clinical.md, section 9, bug 125): the entry counts, None stops nothing, and staff are told to ask. Tools and
// database: FormImportStopsDbTests.cs. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;

namespace BPROCTests {
	public partial class FormImportStopsDbTests {
		private const string ASK="(the form says both: ask the patient)";

		private static List<string> GetNotes(GridOD gridOD) {
			return gridOD.ListGridRows.Where(x => x.Cells[3].Text==ASK).Select(x => x.Cells[2].Text+" | "+x.Cells[4].Text).ToList();
		}

		///<summary>The window: a checked box, a Yes or a typed name beside None. What the patient has and the form names stays as it is; the rest is offered, without a tick.</summary>
		[TestMethod]
		[DataRow("X",false)]
		[DataRow("Y",false)]
		[DataRow("typed",false)]
		[DataRow("typed",true)]
		public void EForm_NoneBesideAnEntry_TicksNoStop_AndSaysSo(string entry,bool isFilledElsewhere) {
			(string allergyNamed,string allergyKept)=(Unique("Latex"),Unique("Pollen"));
			(string problemNamed,string problemKept)=(Unique("Asthma"),Unique("Diabetes, type 2"));
			Allergy allergy=NewAllergy(allergyNamed);
			Allergy allergyOther=NewAllergy(allergyKept);
			Disease disease=NewProblem(problemKept);
			EFormField Entry(string linkOne,string linkOther,string name) => entry=="typed" ? Typed(linkOther,name)
				: Field(linkOne+name,entry,entry=="X" ? EnumEFormFieldType.CheckBox : EnumEFormFieldType.RadioButtons);
			EForm eForm=NewEForm(Field("allergiesNone","X"),Entry("allergy:","allergiesOther",allergyNamed),Field("problemsNone","X"),Entry("problem:","problemsOther",problemNamed));
			eForm.Status=isFilledElsewhere ? EnumEFormStatus.Filled : EnumEFormStatus.None;
			CollectionAssert.AreEqual(new[] { "Add "+problemNamed },Import(eForm,action:(form,grid) => {
				CollectionAssert.AreEqual(new[] { "None, and an allergy | ","None, and a problem | " },GetNotes(grid));
				Assert.AreEqual(allergyNamed+" |  |  | ",GetRow(grid,allergyNamed));
				if(entry=="typed" && !isFilledElsewhere) {//the patient saw it there and took it off
					Assert.AreEqual(allergyKept+" | (removed) | (tick to mark inactive) | ",GetRow(grid,allergyKept));
				}
				else {
					Assert.AreEqual(allergyKept+" | None | (tick to mark inactive) | ",GetRow(grid,allergyKept));
				}
				Assert.AreEqual(problemKept+" | None | (tick to mark inactive) | ",GetRow(grid,problemKept));
				Click(form,grid,x => x.Cells[3].Text==ASK);//only a note: no question, and no error
				WindowRig.CallWith(form,"gridMain_CellDoubleClick",new ODGridClickEventArgs(3,grid.ListGridRows.ToList().FindIndex(x => x.Cells[3].Text==ASK),MouseButtons.Left));
				CollectionAssert.AreEqual(new[] { "None, and an allergy | ","None, and a problem | " },GetNotes(grid));
			}));
			Assert.IsTrue(IsActive(allergy) && IsActive(allergyOther) && IsActive(disease));
			Import(eForm,action:(form,grid) => Click(form,grid,x => x.Cells[1].Text==allergyKept));
			Assert.IsFalse(IsActive(allergyOther),"Staff asked, and ticked it.");
			Assert.IsTrue(IsActive(allergy));
		}

		///<summary>None beside empty boxes, a No and an empty typed box is no contradiction: it stops all, as before.</summary>
		[TestMethod]
		public void EForm_NoneBesideNoEntry_StopsAll_WithoutANote() {
			Allergy allergy=NewAllergy(Unique("Pollen"));
			Disease disease=NewProblem(Unique("Gout"));
			CollectionAssert.AreEquivalent(new[] { "Stop "+allergy.AllergyNum,"Stop "+disease.DiseaseNum },Import(NewEForm(Field("allergiesNone","X"),Field("allergy:"+Unique("Latex"),""),
				Typed("allergiesOther"," , "),Field("problemsNone","X"),Field("problem:"+Unique("Asthma"),"N",EnumEFormFieldType.RadioButtons)),
				action:(form,grid) => Assert.AreEqual(0,GetNotes(grid).Count)));
		}

		///<summary>By itself: nothing is set inactive, the entry is added, and the user who saved the form and the Audit Trail are told. A name in a field that was hidden from the patient is no
		///entry: then staff are told what None would stop.</summary>
		[TestMethod]
		[DataRow(false)]
		[DataRow(true)]
		public void EForm_ByItself_NoneBesideAnEntry_StopsNothing_AndSaysSo(bool isEntryHidden) {
			Allergy allergy=NewAllergy(Unique("Pollen"));
			Disease disease=NewProblem(Unique("Gout"));
			string typed=Unique("Vertigo");
			EForm eForm=NewEForm(Field("allergiesNone","X"),Field("allergy:"+Unique("Latex"),"X"),Field("problemsNone","X"),Typed("problemsOther",typed),Field("",""));
			eForm.ListEFormFields.ForEach(x => x.AutoImport=true);
			if(isEntryHidden) {
				eForm.ListEFormFields[4].ValueLabel="Do you want to tell us more?";
				foreach(int index in new[] { 1,3 }) {
					eForm.ListEFormFields[index].ConditionalParent="Do you want to tell us more?";
					eForm.ListEFormFields[index].ConditionalValue="X";
				}
			}
			List<string> listChanges=EFormImport.ImportAutoFields(eForm,out List<string> listNotImported);
			Assert.IsTrue(IsActive(allergy) && IsActive(disease));
			Assert.AreEqual(isEntryHidden ? 0 : 2,listChanges.Count);
			if(isEntryHidden) {
				CollectionAssert.AreEqual(new[] { "Allergies left in the chart (the form says that the patient does not have them): "+AllergyDefs.GetDescription(allergy.AllergyDefNum),
					"Problems left in the chart (the form says that the patient does not have them): "+DiseaseDefs.GetName(disease.DiseaseDefNum) },listNotImported);
				return;
			}
			string allergyName=AllergyDefs.GetDescription(allergy.AllergyDefNum);
			List<string> listLines=new List<string> { "Allergies: the form says both None and an allergy. Left in the chart: "+allergyName,
				"Problems: the form says both None and a problem. Left in the chart: "+DiseaseDefs.GetName(disease.DiseaseDefNum) };
			CollectionAssert.IsSubsetOf(listLines,listNotImported);
			string message=EFormImport.GetNotImportedMessage(listNotImported);
			StringAssert.Contains(message,string.Join("\r\n",listLines));
			StringAssert.EndsWith(message,"Ask the patient, then use Import on the form to stop the ones that no longer apply.");
			StringAssert.Contains(DataCore.GetTable("SELECT LogText FROM securitylog WHERE PatNum="+_patNum+" AND PermType="+(int)EnumPermType.EFormImport).Rows[0][0].ToString(),listLines[0]);
		}
	}
}
