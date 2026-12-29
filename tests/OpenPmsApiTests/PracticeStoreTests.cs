// READS-FILES (docs/specs/api-practice-files.md): the state of the server's file store at the start of the program, and the folder of the letter templates in Data Paths. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.ImagesArea;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class PracticeStoreTests {
		private AreaKit _kit=null!;
		private FakePracticeFiles _files=null!;

		[TestInitialize]
		public void TestInitialize() {
			_kit=new AreaKit(ApiArea.Images);
			_files=new FakePracticeFiles();
			_kit.Server.FuncRaw=_files.Answer;
			ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.Images;
		}

		[TestCleanup]
		public void TestCleanup() {
			ApiRouting.FuncIsReadRoutedOverride=null;
			_kit.Dispose();
		}

		[TestMethod]
		public void State_IsWhatTheServerLastSaw() {
			_files.IsAvailable=true;
			Assert.AreEqual(PracticeStoreState.Answers,PracticeStore.GetState());
			_files.IsAvailable=false;
			Assert.AreEqual(PracticeStoreState.Away,PracticeStore.GetState());
			Assert.AreNotEqual("",PracticeStore.GetMessageAtStart(PracticeStoreState.Away));
		}

		///<summary>Just after the server's start it hasn't looked yet. The program neither closes nor says that the store is away.</summary>
		[TestMethod]
		public void State_LeftOut_IsNotKnown_NeverAway() {
			_files.IsAvailable=null;
			PracticeStoreState practiceStoreState=PracticeStore.GetState();
			Assert.AreEqual(PracticeStoreState.Unknown,practiceStoreState);
			Assert.AreEqual("",PracticeStore.GetMessageAtStart(practiceStoreState));
		}

		[TestMethod]
		public void State_ServerTakesNoFiles_ThisComputerNeedsTheFolder() {
			_files.AcceptsFiles=false;
			_files.IsAvailable=false;
			Assert.AreEqual(PracticeStoreState.NotServed,PracticeStore.GetState());
			_files.AcceptsFiles=null;
			Assert.AreEqual(PracticeStoreState.NotServed,PracticeStore.GetState(),"an older version doesn't say");
			_files.AcceptsFiles=true;
			_files.StatusStore=403;
			Assert.AreEqual(PracticeStoreState.NotServed,PracticeStore.GetState(),"an older version doesn't tell this user");
			_files.StatusStore=500;
			Assert.AreEqual(PracticeStoreState.Unknown,PracticeStore.GetState());
		}

		[TestMethod]
		public void State_NotReadThroughTheApi_AsksNobody() {
			ApiRouting.FuncIsReadRoutedOverride=x => false;
			_files.StatusStore=500;
			Assert.AreEqual(PracticeStoreState.NotServed,PracticeStore.GetState());
			Assert.IsTrue(PracticeStore.AreLetterTemplatesServed());
			Assert.AreEqual(0,_files.ListCalls.Count);
		}

		[TestMethod]
		[DataRow("folder_not_served")]
		[DataRow("store_not_folder")]
		public void LetterTemplates_OutsideTheStore_IsSaid_AndAskedAgainAtOnce(string code) {
			_files.Refused=("LetterTemplates",code);
			Assert.IsFalse(PracticeStore.AreLetterTemplatesServed());
			_files.Refused=("","");
			Assert.IsTrue(PracticeStore.AreLetterTemplatesServed(),"the path was changed a moment later");
			_files.Broken=(500,"internal");
			Assert.IsTrue(PracticeStore.AreLetterTemplatesServed(),"not known: nothing is said");
		}
	}
}
