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
