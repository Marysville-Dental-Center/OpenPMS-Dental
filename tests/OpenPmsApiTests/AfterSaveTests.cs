// MA-ROUTE-FORMS (docs/port-notes/MA-ROUTE-FORMS.md, "What follows a save"): a form is saved, and what comes after it fails: the copy for the Imaging module, and the answers that import by themselves. Synthetic
// data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.PatientsArea;
using B=OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class AfterSaveTests {
		private const long USER=7;
		private readonly List<string> _listShown=new List<string>();
		private B.Userod? _userodBefore;

		[TestInitialize]
		public void TestInitialize() {
			_userodBefore=B.Security.CurUser;
			B.Security.CurUser=new B.Userod { UserNum=USER,UserName="Example" };
		}

		[TestCleanup]
		public void TestCleanup() {
			B.Security.CurUser=_userodBefore;
		}

		private static ApiException Refused(string text="Not now.") {
			return new ApiException("createDocument",503,"unavailable","",text);
		}

		[TestMethod]
		public void ACopyThatFails_SaysThatTheRecordIsSaved_AndIsMadeAgain() {
			int countTries=0;
			void Copy() {
				countTries++;
				if(countTries==1) {
					throw Refused();
				}
				if(countTries==2) {
					throw new IOException("The disk is full.");
				}
			}
			bool Ask(string text,bool answer) {
				_listShown.Add(text);
				return answer;
			}
			Assert.IsTrue(ImageCopyL.TrySave("The sheet is saved, but its copy is not.",Copy,x => Ask(x,true)));
			Assert.AreEqual(3,countTries);
			Assert.IsTrue(_listShown.All(x => x.StartsWith("The sheet is saved, but its copy is not.",StringComparison.Ordinal) && x.EndsWith("Make the copy again now?",StringComparison.Ordinal)));
			StringAssert.Contains(_listShown[0],"Not now.");
			StringAssert.Contains(_listShown[1],"The disk is full.");
			countTries=0;
			Assert.IsFalse(ImageCopyL.TrySave("",Copy,x => Ask(x,false)));
			Assert.AreEqual(1,countTries,"No ends it.");
		}

		private static B.EForm MakeEForm() {
			return new B.EForm { EFormNum=51,PatNum=11,Description="History",DateTimeShown=new DateTime(2026,3,2,9,30,0),DateTEdited=new DateTime(2026,3,2,9,31,0),
				ListEFormFields=new List<B.EFormField> { new B.EFormField { ValueLabel="Phone",ValueString="5555550100",AutoImport=true,DbLink="WirelessPhone" } } };
		}

		[TestMethod]
		public async Task AnswersThatCouldNotBeImported_AreImportedLater_AsTheyWereSaved() {
			B.EForm eForm=MakeEForm();
			bool isAway=true;
			List<string> listImported=new List<string>();
			List<string> Import(B.EForm eFormToImport) {
				if(isAway) {
					throw Refused();
				}
				listImported.Add(eFormToImport.EFormNum+" "+eFormToImport.ListEFormFields.Single().ValueString);
				return new List<string>();
			}
			EFormImportLater eFormImportLater=new EFormImportLater(eForm,USER,Import,_listShown.Add,MakeEForm,() => 1);
			Assert.IsFalse(eFormImportLater.TryNow());
			StringAssert.StartsWith(_listShown.Single(),"The form is saved, but not all of its answers are in the patient's chart yet.");
			eForm.ListEFormFields[0].ValueString="changed in the window since, and not saved";
			Assert.IsFalse(await eFormImportLater.TryAgainAsync());
			isAway=false;
			Assert.IsTrue(await eFormImportLater.TryAgainAsync());
			Assert.AreEqual("51 5555550100",listImported.Single());
			Assert.AreEqual(1,_listShown.Count,"Nothing more to say.");
		}

		private static SystemCapabilities? MakeCapabilities(string? feature) {
			if(feature==null) {
				return null;
			}
			SystemCapabilities systemCapabilities=new SystemCapabilities();
			systemCapabilities.Parts.Add(new SystemPart { Name="eforms",Enabled=true });
			systemCapabilities.Parts[0].Resources.Add(new SystemPartResourcesItem { Path="/eforms",Since="1.0",Features=feature=="" ? null : new List<string> { feature } });
			return systemCapabilities;
		}

		///<summary>Where the server takes the answers over (the feature ImportsUnasked), the program asks once what waits, and imports nothing. Where the server does it for the asking, it is asked until it
		///answers. Where nothing is known of the server, the program does it itself.</summary>
		[TestMethod]
		[DataRow("ImportsUnasked",true,false)]
		[DataRow("ImportsByItself",true,true)]
		[DataRow("Something",false,true)]
		[DataRow("",false,true)]
		[DataRow(null,false,true)]
		public void AfterASave_TheServerImports_OrTheProgram(string? feature,bool isServerAsked,bool isToldWhenAway) {
			bool isAway=false;
			List<string> listBy=new List<string>();
			Func<B.EForm,List<string>> By(string who) => x => {
				listBy.Add(who);
				return isAway ? throw Refused() : new List<string> { "Not imported: HmPhone" };
			};
			EFormImportLater Make() => new EFormImportLater(MakeEForm(),USER,By("program"),_listShown.Add,MakeEForm,() => 1,() => MakeCapabilities(feature),By("server"));
			EFormImportLater.AfterSave(MakeEForm(),USER,Make);
			Assert.AreEqual(isServerAsked ? "server" : "program",listBy.Single());
			StringAssert.Contains(_listShown.Single(),"Not imported: HmPhone","What waits is said in each way.");
			_listShown.Clear();
			isAway=true;
			EFormImportLater.AfterSave(MakeEForm(),USER,Make);
			Assert.AreEqual(2,listBy.Count);
			Assert.AreEqual(isToldWhenAway ? 1 : 0,_listShown.Count,"The server that does it unasked does it all the same.");
		}

		///<summary>The server is updated or put back while the program is open: each try goes by what it says now, so that the answers are taken over by one of the two, and by one only.</summary>
		[TestMethod]
		public async Task TheServerChangesWhileTheProgramIsOpen_EachTryAsksWhoImports() {
			string? feature="ImportsUnasked";
			bool isSilent=false;
			bool isRefusing=true;
			List<string> listBy=new List<string>();
			EFormImportLater Make() => new EFormImportLater(MakeEForm(),USER,x => {
				listBy.Add("program");
				return new List<string>();
			},_listShown.Add,MakeEForm,() => 1,() => isSilent ? throw Refused() : MakeCapabilities(feature),x => {
				listBy.Add("server");
				return isRefusing ? throw new ApiException("importPatientForm",400,"validation_failed","","The body has an unknown member.") : new List<string>();
			});
			//Put back to an earlier one between the question and the import: it refuses, which is said, and the next try finds out that the program has to do it.
			EFormImportLater eFormImportLater=Make();
			Assert.IsFalse(eFormImportLater.TryNow());
			StringAssert.StartsWith(_listShown.Single(),"The form is saved, but not all of its answers are in the patient's chart yet.");
			feature=null;
			Assert.IsTrue(await eFormImportLater.TryAgainAsync());
			Assert.AreEqual("server,program",string.Join(",",listBy));
			//Updated since the first try of the program, which found no answer.
			listBy.Clear();
			isRefusing=false;
			isSilent=true;
			eFormImportLater=Make();
			Assert.IsFalse(eFormImportLater.TryNow());
			Assert.AreEqual(0,listBy.Count,"Nobody knows who does it: nothing is imported.");
			isSilent=false;
			feature="ImportsUnasked";
			Assert.IsTrue(await eFormImportLater.TryAgainAsync());
			Assert.AreEqual("server",string.Join(",",listBy));
		}

		///<summary>What waits, in the words of the program's own import. What the practice did not set to import by itself is not said, and a reason that this version does not know is said all the same.</summary>
		[TestMethod]
		public void WhatWaits_IsSaidInTheProgramsWords() {
			List<B.EFormField> listFields=new List<B.EFormField> { new B.EFormField { EFormFieldNum=1,DbLink="HmPhone" },new B.EFormField { EFormFieldNum=2,DbLink="Address" },new B.EFormField { EFormFieldNum=3,DbLink="City" },
				new B.EFormField { EFormFieldNum=4,DbLink="allergiesNone" },new B.EFormField { EFormFieldNum=5,DbLink="problemsOther" },new B.EFormField { EFormFieldNum=6,DbLink="Email" } };
			PatientFormWaiting Wait(long num,string reason,string name="",long allergyNum=0,long diseaseNum=0) {
				return new PatientFormWaiting { EFormFieldNum=num,Reason=reason,Name=name,AllergyNum=allergyNum,DiseaseNum=diseaseNum };
			}
			List<string> listTexts=B.EFormImport.GetTextsOfWaits(new List<PatientFormWaiting> { Wait(1,"would_overwrite"),Wait(2,"would_overwrite"),Wait(3,"belongs_together"),Wait(4,"none_while_active","Latex",allergyNum:7),
				Wait(4,"none_while_active","Penicillin",allergyNum:8),Wait(5,"not_on_form","Asthma",diseaseNum:9),Wait(5,"not_in_list","Example problem"),Wait(6,"email_on_other_chart"),Wait(1,"by_hand"),Wait(6,"a_later_reason"),
				Wait(4,"newer_in_chart","Walnut",allergyNum:10) },listFields);
			Assert.AreEqual(@"Patient information not imported: to be compared with the chart: HmPhone, Address, City
Problem not imported (the list has no such name): Example problem
E-mail address not imported (it is already on another patient's chart)
Not imported: Email (a later reason)
Allergies left in the chart (the form says that the patient does not have them): Latex; Penicillin
Problems left in the chart (the patient removed them from the form): Asthma
Allergies not imported (changed in the chart after the form was filled out): Walnut".Replace("\r",""),string.Join("\n",listTexts));
			Assert.AreEqual(0,B.EFormImport.GetTextsOfWaits(new List<PatientFormWaiting> { Wait(1,"by_hand") },listFields).Count);
			//An answer that the server could not read as a Yes or a No is said, in the patient's words; one that it could is what the practice did not set to import by itself.
			listFields.Add(new B.EFormField { EFormFieldNum=8,FieldType=B.EnumEFormFieldType.RadioButtons,DbLink="allergy:Latex",PickListVis="Ja|Nein",PickListDb="1|0",ValueString="1" });
			listFields.Add(new B.EFormField { EFormFieldNum=9,FieldType=B.EnumEFormFieldType.RadioButtons,DbLink="problem:Asthma",PickListVis="No|Yes",PickListDb="Y|N",ValueString="Y" });
			listFields.Add(new B.EFormField { EFormFieldNum=10,FieldType=B.EnumEFormFieldType.RadioButtons,DbLink="problem:Gout",PickListVis="Yes|No",PickListDb="1|0",ValueString="1" });
			List<string> listUnclear=B.EFormImport.GetTextsOfWaits(new List<PatientFormWaiting> { Wait(8,"by_hand","Latex"),Wait(9,"by_hand","Asthma"),Wait(10,"by_hand","Gout") },listFields);
			CollectionAssert.AreEqual(new[] { "Allergy not imported, to be decided: Latex (the form says: Ja)","Problem not imported, to be decided: Asthma (the form says: No, stored as Y)" },listUnclear);
			Assert.AreEqual("The form's answer to these is neither a clear Yes nor a clear No:\r\n"+string.Join("\r\n",listUnclear)+"\r\nAsk the patient, then use Import on the form to decide.",B.EFormImport.GetNotImportedMessage(listUnclear));
			//Of a medication the server does not tell whether the patient took it off the form or never saw it there: neither is said.
			listFields.Add(new B.EFormField { EFormFieldNum=7,FieldType=B.EnumEFormFieldType.MedicationList });
			string textMedication=B.EFormImport.GetTextsOfWaits(new List<PatientFormWaiting> { Wait(7,"not_on_form","Example Relief") },listFields).Single();
			Assert.AreEqual("Medications left in the chart (they are not on the form): Example Relief",textMedication);
			Assert.AreEqual(B.EFormImport.GetNotImportedMessage(new List<string> { "Medications left in the chart (the patient removed them from the form): Example Relief" }).Replace("the patient removed them from the form","they are not on the form"),
				B.EFormImport.GetNotImportedMessage(new List<string> { textMedication }),"The same advice.");
			StringAssert.EndsWith(B.EFormImport.GetNotImportedMessage(listTexts.FindAll(x => x.EndsWith("Walnut",StringComparison.Ordinal))),"Walnut\r\nCompare the two, then use Import on the form for what the chart is to have.");
		}

		///<summary>The import is several calls. Somebody else signs in between two tries, or the same user anew, or in the middle of one: it ends, every call in it is of the first sign-in, and the next user is told
		///nothing.</summary>
		[TestMethod]
		[DataRow("other user")]
		[DataRow("same user")]
		[DataRow("in between")]
		public async Task AfterTheSignIn_NothingIsImported(string when) {
			long generationSignIn=1;
			int countImports=0;
			long? generationOfCalls=null;
			List<string> Import(B.EForm eForm) {
				countImports++;
				generationOfCalls=GetGenerationOfCalls();
				if(when=="in between") {
					generationSignIn++;
					B.Security.CurUser=new B.Userod { UserNum=USER+1,UserName="Other" };
				}
				throw Refused();
			}
			EFormImportLater eFormImportLater=new EFormImportLater(MakeEForm(),USER,Import,_listShown.Add,MakeEForm,() => generationSignIn);
			if(when=="other user") {
				B.Security.CurUser=new B.Userod { UserNum=USER+1,UserName="Other" };
			}
			else if(when=="same user") {
				generationSignIn++;
			}
			Assert.IsTrue(await eFormImportLater.TryAgainAsync(),"The last one.");
			Assert.AreEqual(when=="in between" ? 1 : 0,countImports);
			if(when=="in between") {
				Assert.AreEqual(1L,generationOfCalls,"Each call of the import asks for the session of the sign-in in which the form was saved.");
			}
			Assert.AreEqual(0,_listShown.Count);
		}

		///<summary>What ApiConnection.GetSession goes by here (RunInSignIn).</summary>
		private static long? GetGenerationOfCalls() {
			return ((System.Threading.AsyncLocal<long?>)typeof(ApiConnection).GetField("_asyncLocalGenerationSignIn",System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.NonPublic)!.GetValue(null)!).Value;
		}

		///<summary>Ten minutes later an answer was corrected in the form, or the form was deleted: the old answers stay out of the chart, and staff read why.</summary>
		[TestMethod]
		[DataRow(false)]
		[DataRow(true)]
		public async Task AFormThatIsAnotherOneNow_IsNotImported_AndItIsSaid(bool isDeleted) {
			int countImports=0;
			B.EForm? Read() {
				if(isDeleted) {
					return null;
				}
				B.EForm eForm=MakeEForm();
				eForm.DateTEdited=eForm.DateTEdited.AddMinutes(10);
				return eForm;
			}
			EFormImportLater eFormImportLater=new EFormImportLater(MakeEForm(),USER,x => {
				countImports++;
				return new List<string>();
			},_listShown.Add,Read,() => 1);
			Assert.IsTrue(await eFormImportLater.TryAgainAsync());
			Assert.AreEqual(0,countImports);
			StringAssert.StartsWith(_listShown.Single(),isDeleted ? "This form was deleted," : "This form was changed after it was saved,");
			StringAssert.Contains(_listShown.Single(),"History, ");
		}

		[TestMethod]
		public async Task AfterHalfAnHour_StaffAreToldToImportTheForm() {
			EFormImportLater eFormImportLater=new EFormImportLater(MakeEForm(),USER,x => throw Refused(),_listShown.Add,MakeEForm,() => 1);
			for(int i=1;i<EFormImportLater.TRIES_MAX;i++) {
				Assert.IsFalse(await eFormImportLater.TryAgainAsync());
			}
			Assert.AreEqual(0,_listShown.Count);
			Assert.IsTrue(await eFormImportLater.TryAgainAsync());
			StringAssert.Contains(_listShown.Single(),"Use Import in Patient Forms: History, ");
		}
	}
}
