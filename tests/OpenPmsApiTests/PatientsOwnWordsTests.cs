// Whether the note of a problem under "Other" is the patient's, asked of the OpenPMS API (OpenPmsDentalBusiness/EForms/PatientsOwnWords.cs). Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;
using B=OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class PatientsOwnWordsTests {
		private const long PATNUM=5;
		private FormsKit _kit=null!;

		[TestInitialize]
		public void TestInitialize() {
			_kit=new FormsKit();
			ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.Images;
			_kit.StoreEForm(MakeEForm(31,"Blue plum, Sleepy knee"));
			_kit.StoreEForm(MakeEForm(32,"Internal remark"));
			_kit.StoreSheet(new B.Sheet { SheetNum=41,PatNum=PATNUM,SheetType=B.SheetTypeEnum.MedicalHistory,Description="Synthetic",SheetFields=new List<B.SheetField> {
				new B.SheetField { FieldType=B.SheetFieldType.CheckBox,FieldName="problem:Stiff elbow",FieldValue="X",RadioButtonValue="Y" },
				new B.SheetField { FieldType=B.SheetFieldType.CheckBox,FieldName="problem:Numb chin",FieldValue="X",RadioButtonValue="N" } } });
			JsonObject MakeRow(string key,long num,int day,string name,string value) => new JsonObject { [key]=num,["DateTime"]="2026-03-0"+day+"T10:00:00-08:00",["DateTEdited"]="2026-03-0"+day+"T10:00:00-08:00",["Description"]="Synthetic",[name]=value };
			_kit.Api.Serve(ApiOperations.GetPatientForms,call => new JsonObject { ["PatNum"]=PATNUM,["Covers"]=new JsonObject { ["PatNums"]=new JsonArray(PATNUM) },["Forms"]=new JsonArray(MakeRow("SheetNum",41,1,"SheetType","MedicalHistory"),
				MakeRow("SheetNum",42,2,"SheetType","ExamSheet"),MakeRow("EFormNum",31,3,"Status","Filled"),MakeRow("EFormNum",32,4,"Status","ShowInEClipboard")) });
			_kit.TakeRequests();
		}

		[TestCleanup]
		public void TestCleanup() {
			ApiRouting.FuncIsReadRoutedOverride=null;
			_kit.Dispose();
		}

		private static B.EForm MakeEForm(long eFormNum,string typed) {
			return new B.EForm { EFormNum=eFormNum,PatNum=PATNUM,Description="Synthetic",ListEFormFields=new List<B.EFormField> { new B.EFormField { PatNum=PATNUM,FieldType=B.EnumEFormFieldType.TextField,DbLink="problemsOther",
				ValueLabel="",ValueString=typed } } };
		}

		///<summary>The newest form first, each once, and no further than the words; the exam sheet and the form that waits for the patient not at all.</summary>
		[TestMethod]
		public void TheFormsAreRead_OnlyAsFarAsNeeded() {
			B.PatientsOwnWords patientsOwnWords=new B.PatientsOwnWords(PATNUM);
			Assert.IsFalse(patientsOwnWords.IsProblem(" "));
			Assert.AreEqual(0,_kit.TakeRequests().Count,"Nothing is asked about no words.");
			Assert.IsTrue(patientsOwnWords.IsProblem("sleepy knee "));
			CollectionAssert.AreEqual(new[] { "GET /patients/5/Forms","GET /eforms/31/Whole" },_kit.TakeRequests());
			Assert.AreEqual("Other (Stiff elbow)",patientsOwnWords.GetProblemName("Other","Stiff elbow"));
			CollectionAssert.AreEqual(new[] { "GET /sheets/41/Whole" },_kit.TakeRequests());
			Assert.AreEqual("Other",patientsOwnWords.GetProblemName("Other","Internal remark"));
			Assert.AreEqual("Other",patientsOwnWords.GetProblemName("Other","Numb chin"),"Answered with No.");
			Assert.AreEqual("Gout",patientsOwnWords.GetProblemName("Gout","Sleepy knee"));
			Assert.AreEqual(0,_kit.TakeRequests().Count);
		}

		///<summary>A question that got no answer is no "No": whoever makes the letter is told, and asks again.</summary>
		[TestMethod]
		public void WithoutAnAnswer_ItThrows_AndAsksAgain() {
			JsonObject document=_kit.Api.Documents[FormsKit.PathEForm(31)];
			_kit.Api.Documents[FormsKit.PathEForm(31)]=new JsonObject();
			B.PatientsOwnWords patientsOwnWords=new B.PatientsOwnWords(PATNUM);
			Assert.ThrowsExactly<ApiException>(() => patientsOwnWords.IsProblem("Sleepy knee"));
			_kit.Api.Documents[FormsKit.PathEForm(31)]=document;
			Assert.IsTrue(patientsOwnWords.IsProblem("Sleepy knee"));
		}
	}
}
