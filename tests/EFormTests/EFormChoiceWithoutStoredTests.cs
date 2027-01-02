// A choice of an eForm's question that the practice gave no stored value ("Not sure" beside Yes and No): it is stored as its visible word, so that it is not taken for no answer. And None beside a radio button's Yes, which a
// save refuses as it does beside a ticked box. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;

namespace EFormTests {
	[TestClass]
	public class EFormChoiceWithoutStoredTests {
		private static EFormField Radio(string dbLink,string vis,string db,string value,string english="") {
			return new EFormField { FieldType=EnumEFormFieldType.RadioButtons,DbLink=dbLink,ValueLabel="Question",PickListVis=vis,PickListDb=db,PickListVisEnglish=english,ValueString=value };
		}

		private static string GetChosen(EFormField eFormField) {
			return string.Join(",",Enumerable.Range(0,eFormField.PickListVis.Split('|').Length).Where(x => EFormFields.IsRadioChosen(eFormField,x)));
		}

		[TestMethod]
		[DataRow("allergy:Latex","Yes|No|Not sure","Y|N|","Y,N,Not sure")]
		[DataRow("allergy:Latex","Ja|Nein|Unsicher","Y|N|","Y,N,Unsicher")]
		[DataRow("Position","Single|Married|Separated","Single|Married|","Single,Married,Separated")]
		[DataRow("allergy:Latex","Yes|No|Not sure","","Yes,No,Not sure")]//fewer stored values than choices: it ended with an error
		[DataRow("","Yes|No","|","Yes,No")]
		[DataRow("allergy:Latex","||","Y|N|","Y,N,")]
		public void EachChoice_StoresWhatItSays_AndIsShownAgain(string dbLink,string vis,string db,string expected) {
			string[] arrayStored=expected.Split(',');
			for(int i=0;i<arrayStored.Length;i++) {
				EFormField eFormField=Radio(dbLink,vis,db,"");
				Assert.AreEqual("",GetChosen(eFormField),"Nobody has answered.");
				eFormField.ValueString=EFormFields.GetRadioStored(eFormField,i);
				Assert.AreEqual(arrayStored[i],eFormField.ValueString);
				Assert.AreEqual(arrayStored[i]=="" ? "" : i.ToString(),GetChosen(eFormField));
			}
		}

		///<summary>Two choices for one stored value are both shown, as before; a stored value comes before the same word of a choice that has none.</summary>
		[TestMethod]
		public void AStoredValue_ComesBeforeAWord() {
			Assert.AreEqual("2,3",GetChosen(Radio("Gender","Male|Female|Nonbinary|Other","Male|Female|Other|Other","Other")));
			Assert.AreEqual("0",GetChosen(Radio("allergy:Latex","Yes|N|No","N||Y","N")));
		}

		[TestMethod]
		public void OnlyALinkedChoiceWithoutAStoredValue_IsOne() {
			Assert.IsTrue(EFormFields.IsChoiceWithoutStored(Radio("Position","Single|Separated","Single|","Separated")));
			Assert.IsFalse(EFormFields.IsChoiceWithoutStored(Radio("Position","Single|Separated","Single|","Single")));
			Assert.IsFalse(EFormFields.IsChoiceWithoutStored(Radio("Position","Single|Separated","Single|","")));
			Assert.IsFalse(EFormFields.IsChoiceWithoutStored(Radio("Position","Single|Separated","Single|","Bogus")));
			Assert.IsFalse(EFormFields.IsChoiceWithoutStored(Radio("","Yes|No","|","No")));
		}

		///<summary>A question that shows with that choice shows, in any language. A form of an earlier version stored nothing for it, and shows its follow-ups as before.</summary>
		[TestMethod]
		[DataRow("Yes|No|Not sure","","Not sure")]
		[DataRow("Ja|Nein|Unsicher","Yes|No|Not sure","Unsicher")]
		[DataRow("Yes|No|Not sure","","")]
		public void AFollowUp_ShowsWithTheChoice(string vis,string english,string value) {
			Assert.AreEqual("Not sure",EFormFields.GetValParent(Radio("allergy:Latex",vis,"Y|N|",value,english)));
		}

		///<summary>It is neither a Yes nor a No: staff decide. Stored as nothing it was no answer, and nobody heard of it.</summary>
		[TestMethod]
		public void NotSure_WaitsForStaff() {
			EFormField eFormField=Radio("allergy:Latex","Yes|No|Not sure","Y|N|","N");
			eFormField.ValueString=EFormFields.GetRadioStored(eFormField,2);
			Assert.AreEqual(EnumEFormYesNo.Unclear,EFormYesNo.Read(eFormField));
			Assert.AreEqual("Not sure",EFormYesNo.GetWords(eFormField));
			eFormField.ValueString=EFormFields.GetRadioStored(eFormField,1);
			Assert.AreEqual(EnumEFormYesNo.No,EFormYesNo.Read(eFormField));
		}

		[TestMethod]
		[DataRow("allergiesNone","allergy:Latex","an allergy checked or written in.")]
		[DataRow("problemsNone","problem:Asthma","a problem checked or written in.")]
		public void None_BesideAYes_IsRefused_AsBesideATickedBox(string linkNone,string linkOne,string error) {
			EFormField eFormFieldNone=new EFormField { FieldType=EnumEFormFieldType.CheckBox,DbLink=linkNone,ValueLabel="None",ValueString="X" };
			string GetError(EFormField eFormField) {
				return EForms.Validate(new EForm { ListEFormFields=new System.Collections.Generic.List<EFormField> { eFormFieldNone,eFormField } },maskedSSNOld:null).ErrorMsg;
			}
			string refused="You cannot have 'None' checked and "+error;
			Assert.AreEqual(refused,GetError(new EFormField { FieldType=EnumEFormFieldType.CheckBox,DbLink=linkOne,ValueString="X" }));
			Assert.AreEqual(refused,GetError(Radio(linkOne,"Yes|No","Y|N","Y")));
			Assert.AreEqual(refused,GetError(Radio(linkOne,"Yes|No","1|0","1")));
			foreach(string value in new[] { "N","" }) {
				Assert.AreEqual("",GetError(Radio(linkOne,"Yes|No","Y|N",value)),value);
			}
			EFormField eFormFieldHidden=Radio(linkOne,"Yes|No","Y|N","Y");
			eFormFieldHidden.IsHiddenCondit=true;
			Assert.AreEqual("",GetError(eFormFieldHidden),"Nobody could take away what is not shown.");
		}
	}
}
