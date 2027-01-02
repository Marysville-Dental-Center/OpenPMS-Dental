// An eForm with two fields for typed problems, as the built-in Medical History: "What type?", which shows only for tobacco, and "Please list other problems". The import read the first alone. Tools and database:
// FormImportStopsDbTests.cs. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;

namespace BPROCTests {
	public partial class FormImportStopsDbTests {
		private EForm NewMedicalHistory(string tobacco) {
			EForm eForm=EForms.CreateEFormFromEFormDef(EFormInternal.GetEFormDef(EnumEFormInternalType.MedicalHist),_patNum,EnumEFormStatus.None);
			EFormFiller.FillFields(eForm);
			eForm.DateTimeShown=DateTime.Now.AddMinutes(1);
			eForm.ListEFormFields.Single(x => x.ValueLabel=="Is the patient currently using tobacco products?").ValueString=tobacco;
			eForm.ListEFormFields.Single(x => x.ValueLabel=="Other Problem").ValueString="X";//the list of other problems shows with it
			return eForm;
		}

		private static EFormField GetTypedField(EForm eForm,string label) {
			return eForm.ListEFormFields.Single(x => x.DbLink=="problemsOther" && x.ValueLabel==label);
		}

		///<summary>What the patient typed in either has its row, and goes in by itself too. A field that was hidden from the patient says nothing.</summary>
		[TestMethod]
		[DataRow("Y")]
		[DataRow("N")]
		public void EForm_BuiltInMedicalHistory_BothTypedFieldsCount(string tobacco) {
			(string problem,string type,string known)=(Unique("Quorvaxia"),Unique("Cigars"),Unique("Gout"));
			NewProblem(known);
			EForm eForm=NewMedicalHistory(tobacco);
			EFormField eFormFieldType=GetTypedField(eForm,"What type?");
			EFormField eFormFieldOther=GetTypedField(eForm,"Please list other problems");
			Assert.AreEqual(known,eFormFieldOther.ValueString);
			eFormFieldOther.ValueString=problem;//in the place of what the chart has
			eFormFieldType.ValueString=tobacco=="Y" ? type : known;
			List<string> listAdds=tobacco=="Y" ? new List<string> { type,problem } : new List<string> { problem };
			Import(eForm,action:(form,grid) => {
				foreach(string name in listAdds) {
					Assert.AreEqual(" | "+name+" | (add as Other) | X",string.Join(" | ",grid.ListGridRows.Single(x => x.Cells[2].Text==name).Cells.Skip(1).Take(4).Select(x => x.Text)));
				}
				Assert.AreEqual(known+" | (removed) | (tick to mark inactive) | ",GetRow(grid,known));
			},isImported:false);
			eForm.ListEFormFields.ForEach(x => x.AutoImport=x.DbLink=="problemsOther");
			EFormImport.ImportAutoFields(eForm,out List<string> listNotImported);
			List<string> listWords=Diseases.Refresh(_patNum,showActiveOnly:true).Select(x => x.PatNote).Where(x => x!="").ToList();
			CollectionAssert.AreEquivalent(listAdds,listWords,string.Join("\r\n",listNotImported));
			Assert.IsTrue(listNotImported.Contains("Problems left in the chart (the patient removed them from the form): "+known),string.Join("\r\n",listNotImported));
		}

		///<summary>The same of typed allergies, in the order of the form and each once.</summary>
		[TestMethod]
		public void EForm_TwoFieldsOfTypedAllergies_BothCount() {
			(string name1,string name2)=(Unique("Kiwi"),Unique("Latex"));
			EForm eForm=NewEForm(Typed("allergiesOther",name1),Typed("allergiesOther",name2+", "+name1));
			CollectionAssert.AreEqual(new[] { "Add "+name1,"Add "+name2 },Import(eForm,isImported:false));
			eForm.ListEFormFields.ForEach(x => x.AutoImport=true);
			EFormImport.ImportAutoFields(eForm,out List<string> _);
			CollectionAssert.AreEquivalent(new[] { name1,name2 },Allergies.GetAll(_patNum,showInactive:false).Select(x => x.Reaction).ToList());
		}

		///<summary>Two medication lists: what stands on the second is no less an answer. What is on both, as both were filled from the chart, counts once.</summary>
		[TestMethod]
		public void EForm_TwoMedicationLists_BothCount() {
			(string known,string first,string second)=(Unique("Text A"),Unique("Text B"),Unique("Text C"));
			NewMed(known,"10 mg");
			EForm eForm=NewMedForm(null,(known,"10 mg"),(first,""));
			eForm.ListEFormFields.AddRange(NewMedForm(null,(known,"10 mg"),(second,"")).ListEFormFields);
			CollectionAssert.AreEqual(new[] { "Add "+first,"Add "+second },Import(eForm,isImported:false));
		}

		///<summary>The chart's problem was filled into the hidden field too. A patient who erased it from the list and checked None was refused, by a field that they could not see.</summary>
		[TestMethod]
		public void EForm_AHiddenField_DoesNotContradictNone() {
			string known=Unique("Gout");
			NewProblem(known);
			EForm eForm=NewEForm(Field("",""),Typed("problemsOther",known),Typed("problemsOther",""),Field("problemsNone","X"));
			(eForm.ListEFormFields[0].ValueLabel,eForm.ListEFormFields[3].ValueLabel)=("Anything else?","None");
			(eForm.ListEFormFields[1].ConditionalParent,eForm.ListEFormFields[1].ConditionalValue)=("Anything else?","X");
			EFormFields.SetIsHiddenConditFlags(eForm.ListEFormFields);
			Assert.AreEqual("",EForms.Validate(eForm,maskedSSNOld:null).ErrorMsg);
			Import(eForm,action:(form,grid) => {
				Assert.AreEqual(0,GetNotes(grid).Count);
				Assert.AreEqual(known+" | None | (mark inactive) | X",GetRow(grid,known));
			},isImported:false);
			eForm.ListEFormFields[2].ValueString=known;
			StringAssert.StartsWith(EForms.Validate(eForm,maskedSSNOld:null).ErrorMsg,"You cannot have 'None' checked");
		}
	}
}
