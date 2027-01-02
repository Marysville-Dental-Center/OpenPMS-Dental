// What a patient types under the other allergies or problems though the form has a check box or a question of that name. It was left to that one, also when it was empty or said No: then nobody heard of it. Tools and
// database: FormImportStopsDbTests.cs. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;

namespace BPROCTests {
	public partial class FormImportStopsDbTests {
		private const string SAYS_BOTH="(the form says: No, and also names it under the others)";

		///<summary>The built-in Medical History, which has boxes for Penicillin and Asthma and none for Psoriasis: each typed name has one row and goes in by itself, whatever its box and the question about tobacco say.</summary>
		[TestMethod]
		[DataRow(false,"N")]
		[DataRow(false,"Y")]
		[DataRow(true,"N")]
		public void EForm_BuiltInMedicalHistory_ATypedNameCountsBesideItsBox(bool isBoxTicked,string tobacco) {
			GetAllergyDefNum("Penicillin");
			GetDiseaseDefNum("Asthma");
			EForm eForm=NewMedicalHistory(tobacco);
			EFormField GetField(string link) => eForm.ListEFormFields.Single(x => x.DbLink==link);
			GetField("allergiesNone").ValueString="";
			GetField("problemsNone").ValueString="";
			GetField("allergy:Other").ValueString="X";//the list of other allergies shows with it
			GetField("allergiesOther").ValueString="penicillin";
			GetTypedField(eForm,"Please list other problems").ValueString="asthma, Psoriasis";
			GetTypedField(eForm,"What type?").ValueString=tobacco=="Y" ? "Cigars" : "";
			foreach(string link in new[] { "allergy:Penicillin","problem:Asthma" }) {
				Assert.AreEqual("",GetField(link).ValueString);
				GetField(link).ValueString=isBoxTicked ? "X" : "";
			}
			List<string> listExpected=new List<string> { "penicillin","asthma","psoriasis" };
			if(tobacco=="Y") {
				listExpected.AddRange(new[] { "cigars","tobacco use" });
			}
			List<string> listAdds=Import(eForm,isImported:false).Where(x => x!="Add Other").Select(x => x.ToLowerInvariant()).ToList();
			CollectionAssert.AreEquivalent(listExpected.ConvertAll(x => "add "+x),listAdds,string.Join(", ",listAdds));
			eForm.ListEFormFields.ForEach(x => x.AutoImport=x.DbLink.StartsWith("allerg",StringComparison.Ordinal) || x.DbLink.StartsWith("problem",StringComparison.Ordinal));
			EFormImport.ImportAutoFields(eForm,out List<string> listNotImported);
			List<string> listChart=Allergies.GetAll(_patNum,showInactive:false).Select(x => AllergyDefs.GetDescription(x.AllergyDefNum)+x.Reaction)
				.Concat(Diseases.Refresh(_patNum,showActiveOnly:true).Select(x => DiseaseDefs.GetName(x.DiseaseDefNum)+x.PatNote)).Select(x => x.ToLowerInvariant().Replace("other","")).ToList();
			CollectionAssert.AreEquivalent(listExpected,listChart,string.Join("\r\n",listNotImported));
		}

		///<summary>A question of its own: with a Yes one row, without an answer the typed name as any other, and with a No the form says both. Then nothing is added by itself, and staff decide.</summary>
		[TestMethod]
		[DataRow("Y","(add) | X")]
		[DataRow("","(add) | X")]
		[DataRow("N",SAYS_BOTH+" | ")]
		public void EForm_ATypedName_BesideItsOwnQuestion(string answer,string expected) {
			(string allergy,string problem)=(Unique("Latex"),Unique("Asthma"));
			GetAllergyDefNum(allergy);
			GetDiseaseDefNum(problem);
			EForm eForm=NewEForm(Typed("allergiesOther",allergy.ToUpperInvariant()),Radio("allergy:"+allergy,"Yes|No","Y|N",answer),Typed("problemsOther",problem),Radio("problem:"+problem,"Yes|No","Y|N",answer));
			Import(eForm,action:(form,grid) => {
				foreach(string name in new[] { allergy,problem }) {
					Assert.AreEqual(expected,string.Join("; ",grid.ListGridRows.Where(x => x.Cells[2].Text.Equals(name,StringComparison.OrdinalIgnoreCase)).Select(x => x.Cells[3].Text+" | "+x.Cells[4].Text)));
				}
				Assert.AreEqual(answer=="N",(bool)typeof(FormSheetImport).GetMethod("HasUndecided",MEMBER)!.Invoke(form,null)!);
			},isImported:false);
			eForm.ListEFormFields.ForEach(x => x.AutoImport=true);
			EFormImport.ImportAutoFields(eForm,out List<string> listNotImported);
			Assert.AreEqual((answer!="N",answer!="N"),(HasAllergy(allergy),HasProblem(problem)));
			CollectionAssert.AreEqual(answer!="N" ? new string[0] : new[] { "Allergy not imported, to be decided: "+allergy+" "+SAYS_BOTH,"Problem not imported, to be decided: "+problem+" "+SAYS_BOTH },listNotImported,
				string.Join("\r\n",listNotImported));
		}

		///<summary>The chart has it, the patient says No and writes it down all the same: the No alone had its row ticked to make the entry inactive. Now it is a row for staff, and an empty box beside the typed name stops nothing either.</summary>
		[TestMethod]
		[DataRow("N",EnumEFormFieldType.RadioButtons)]
		[DataRow("",EnumEFormFieldType.CheckBox)]
		public void EForm_WhatTheChartHas_IsNotStopped_WhenThePatientTypedIt(string answer,EnumEFormFieldType enumEFormFieldType) {
			(string nameAllergy,string nameProblem)=(Unique("Latex"),Unique("Asthma"));
			Allergy allergy=NewAllergy(nameAllergy);
			Disease disease=NewProblem(nameProblem);
			EForm eForm=NewEForm(Typed("allergiesOther",nameAllergy.ToLowerInvariant()),Field("allergy:"+nameAllergy,answer,enumEFormFieldType),Typed("problemsOther",nameProblem),Field("problem:"+nameProblem,answer,enumEFormFieldType));
			string expected=answer=="N" ? " | "+SAYS_BOTH+" | (tick to mark inactive) | " : " |  |  | ";
			CollectionAssert.AreEqual(new string[0],Import(eForm,action:(form,grid) => {
				Assert.AreEqual(nameAllergy+expected,GetRow(grid,nameAllergy));
				Assert.AreEqual(nameProblem+expected,GetRow(grid,nameProblem));
			},isImported:false));
			eForm.ListEFormFields.ForEach(x => x.AutoImport=true);
			EFormImport.ImportAutoFields(eForm,out List<string> listNotImported);
			Assert.AreEqual(answer=="N" ? 2 : 0,listNotImported.Count,string.Join("\r\n",listNotImported));
			Assert.IsTrue(listNotImported.TrueForAll(x => x.EndsWith(SAYS_BOTH,StringComparison.Ordinal)),string.Join("\r\n",listNotImported));
			Assert.IsTrue(IsActive(allergy) && IsActive(disease));
		}

		///<summary>None beside a typed name: the form says both, None stops nothing that was typed, and a name that the chart lacks has its row though its own box is empty.</summary>
		[TestMethod]
		public void EForm_None_BesideATypedNameWithAnEmptyBox_IsAContradiction() {
			(string known,string typed,string other)=(Unique("Latex"),Unique("Penicillin"),Unique("Pollen"));
			NewAllergy(known);
			NewAllergy(other);
			GetAllergyDefNum(typed);
			EForm eForm=NewEForm(Field("allergiesNone","X"),Field("allergy:"+known,""),Field("allergy:"+typed,""),Typed("allergiesOther",known+", "+typed));
			CollectionAssert.AreEqual(new[] { "Add "+typed },Import(eForm,action:(form,grid) => {
				CollectionAssert.AreEqual(new[] { "None, and an allergy | " },GetNotes(grid));
				Assert.AreEqual(known+" |  |  | ",GetRow(grid,known));
				Assert.AreEqual(other+" | (removed) | (tick to mark inactive) | ",GetRow(grid,other));
			},isImported:false));
		}
	}
}
