// How an eForm's answer to an allergy or a problem is read (EFormYesNo): by the field's own choices, then by X, Y and N. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;

namespace EFormTests {
	[TestClass]
	public class EFormYesNoTests {
		private static EFormField Radio(string vis,string db,string value,string english="") {
			return new EFormField { FieldType=EnumEFormFieldType.RadioButtons,DbLink="allergy:Latex",PickListVis=vis,PickListDb=db,PickListVisEnglish=english,ValueString=value };
		}

		[TestMethod]
		[DataRow("Yes|No","Y|N","Y")]
		[DataRow("","","Y")]
		[DataRow("|","Y|N","Y")]
		[DataRow("Yes|No","Yes|No","Yes")]
		[DataRow("No|Yes","N|Y","Y")]
		[DataRow("Yes|No","|","Yes")]
		[DataRow("Yes|No",""," YES ")]
		[DataRow("Yes|No","1|0","1")]
		[DataRow("No|Yes","1|2","2")]
		[DataRow("Ja|Nein","Y|N","Y")]
		[DataRow("Ja|Nein","Yes|No","Yes")]
		[DataRow("Ja|Nein","J|N","J","Yes|No")]
		public void AYes(string vis,string db,string value,string english="") {
			Assert.AreEqual(EnumEFormYesNo.Yes,EFormYesNo.Read(Radio(vis,db,value,english)));
			Assert.AreEqual(true,EFormImport.GetYesNo(Radio(vis,db,value,english)));
		}

		[TestMethod]
		[DataRow("Yes|No","Y|N","N")]
		[DataRow("","","N")]
		[DataRow("Yes|No","Yes|No","No")]
		[DataRow("No|Yes","N|Y","N")]
		[DataRow("Yes|No","|","No")]
		[DataRow("Yes|No","1|0","0")]
		[DataRow("No|Yes","1|2","1")]
		[DataRow("Ja|Nein","Y|N","N")]
		[DataRow("Ja|Nein","J|X1","X1","Yes|No")]
		public void ANo(string vis,string db,string value,string english="") {
			Assert.AreEqual(EnumEFormYesNo.No,EFormYesNo.Read(Radio(vis,db,value,english)));
			Assert.AreEqual(false,EFormImport.GetYesNo(Radio(vis,db,value,english)));
		}

		///<summary>Neither: staff read the patient's own words.</summary>
		[TestMethod]
		[DataRow("Ja|Nein","","Ja","Ja")]
		[DataRow("Ja|Nein","1|0","1","Ja")]
		[DataRow("Ja|Nein","Y|N","J","J")]
		[DataRow("Yes|No|Not sure","","Not sure","Not sure")]
		[DataRow("Yes|No|Not sure","Y|N|U","U","Not sure")]
		[DataRow("No|Yes","Y|N","Y","No, stored as Y")]
		[DataRow("No|Yes","Y|N","N","Yes, stored as N")]
		[DataRow("|Yes|No","|Y|N","Y","Yes / No, stored as Y")]//a web form that leaves out the choice without a text counts one place less
		[DataRow("Yes|No","Y|N","7","7")]
		[DataRow("Ja|Nein","Y|N","Y","Ja, stored as Y","Yes|No|Not sure","Yes")]//an English list of another length doesn't count: a Yes by its Y
		public void Unclear_StandsInThePatientsWords(string vis,string db,string value,string words,string english="",string read="Unclear") {
			EFormField eFormField=Radio(vis,db,value,english);
			Assert.AreEqual(read,EFormYesNo.Read(eFormField).ToString());
			Assert.AreEqual(words,EFormYesNo.GetWords(eFormField));
			Assert.AreEqual(read=="Unclear",EFormYesNo.IsUnclear(eFormField));
			if(read=="Unclear") {
				Assert.IsNull(EFormImport.GetYesNo(eFormField));
			}
		}

		[TestMethod]
		public void ACheckBox_AndNoAnswer_AsBefore() {
			EFormField Box(string value,string dbLink="allergy:Latex") => new EFormField { FieldType=EnumEFormFieldType.CheckBox,DbLink=dbLink,ValueString=value };
			Assert.AreEqual(EnumEFormYesNo.Yes,EFormYesNo.Read(Box("X")));
			Assert.AreEqual(EnumEFormYesNo.No,EFormYesNo.Read(Box("")));
			Assert.AreEqual(EnumEFormYesNo.Nothing,EFormYesNo.Read(Radio("Yes|No","Y|N","")));
			Assert.AreEqual(EnumEFormYesNo.Nothing,EFormYesNo.Read(Radio("Yes|No","Y|N"," ")));
			Assert.IsNull(EFormImport.GetYesNo(Radio("Yes|No","Y|N","")));
			Assert.IsFalse(EFormYesNo.IsUnclear(Radio("Yes|No","Y|N","")));
			//None: a check mark, or nothing.
			Assert.IsTrue(EFormYesNo.IsNone(Box("X","allergiesNone")) && !EFormYesNo.IsUnclear(Box("X","allergiesNone")));
			Assert.IsFalse(EFormYesNo.IsNone(Box("","problemsNone")) || EFormYesNo.IsUnclear(Box("","problemsNone")));
			Assert.IsTrue(!EFormYesNo.IsNone(Box("Ja","problemsNone")) && EFormYesNo.IsUnclear(Box("Ja","problemsNone")));
			Assert.IsFalse(EFormYesNo.IsUnclear(Box("Ja","City")),"No question of this kind.");
		}

		///<summary>A choice that is not stored as Y never stood at Yes by what the chart has, so that it is empty says nothing.</summary>
		[TestMethod]
		[DataRow("","",true)]
		[DataRow("Yes|No","Y|N",true)]
		[DataRow("Y|N","",true)]
		[DataRow("Yes|No","",false)]
		[DataRow("Yes|No","1|0",false)]
		public void OnlyAChoiceStoredAsY_ShowsTheYesOfTheChart(string vis,string db,bool expected) {
			Assert.AreEqual(expected,EFormYesNo.CanShowYesOfChart(Radio(vis,db,"")));
		}
	}
}
