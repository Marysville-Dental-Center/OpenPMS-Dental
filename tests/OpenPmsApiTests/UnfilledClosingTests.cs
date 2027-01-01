// HALF-FILLED (docs/port-notes/TYPED-TEXT.md): windows whose closing failed when their Load had stopped early, or that asked the server again as they closed. A closing that fails keeps the window
// open, and nothing behind it can be reached. No database. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using CodeBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness.Api;
using WindowRig=BPROCTests.WindowRig;
using B=OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class UnfilledClosingTests {
		private TasksKit _kit=null!;
		private readonly List<string> _listTold=new List<string>();

		[TestInitialize]
		public void TestInitialize() {
			ListsStandIn.KeepCaches();
			_kit=new TasksKit();
			ODBuild.IsUnitTest=false;//a message is shown, and answered with No; TasksKit puts it back
			ListsStandIn listsStandIn=new ListsStandIn();
			listsStandIn.Add(nameof(B.Providers),false,"providers.*");
			listsStandIn.Add(nameof(B.UserOdPrefs),true,"userodprefs.*");
			listsStandIn.FuncAnswer=x => throw new ApiException("getReferenceData",503,"","","The database cannot be reached");
			ApiLists.ListsOverride=new ListsInMemory(listsStandIn,() => null);
			ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.ReferenceData;
			PatientNoteL.ActionShowOverride=_listTold.Add;
			foreach(string name in listsStandIn.Kinds.Keys) {
				ListsStandIn.GetClass(name).GetMethod("ClearCache",BindingFlags.Static|BindingFlags.Public)!.Invoke(null,null);
			}
		}

		[TestCleanup]
		public void TestCleanup() {
			PatientNoteL.ActionShowOverride=null;
			ApiRouting.FuncIsReadRoutedOverride=null;
			ApiLists.ListsOverride=null;
			_kit.Dispose();
			ListsStandIn.RestoreCaches();
		}

		///<summary>Calls the window's handler. True when it lets the window close.</summary>
		private static bool IsClosing(Form form,string method) {
			FormClosingEventArgs formClosingEventArgs=new FormClosingEventArgs(CloseReason.UserClosing,false);
			WindowRig.CallWith(form,method,formClosingEventArgs);
			return !formClosingEventArgs.Cancel;
		}

		private void AssertNothingStored() {
			Assert.AreEqual("",string.Join(" | ",_kit.Server.GetRequests().Where(x => x.Method!="GET").Select(x => x.Method+" "+x.PathAndQuery)));
		}

		///<summary>Its Load makes the copy that Cancel goes back to after it has asked which patients were merged.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void AStoredSplit_WhoseLoadStoppedEarly_CanBeLeft_AndStaysAsItWas() {
			B.PaySplit paySplit=new B.PaySplit { SplitNum=3,PatNum=5,SplitAmt=50,ProcNum=11 };
			List<string> listMessages=WindowRig.Run(() => {
				using FormPaySplitEdit formPaySplitEdit=new FormPaySplitEdit(new B.Family(new List<B.Patient> { new B.Patient { PatNum=5 } })) {
					PaySplitCur=paySplit,ListPaySplits=new List<B.PaySplit> { paySplit } };
				Assert.IsTrue(IsClosing(formPaySplitEdit,"FormPaySplitEdit_FormClosing"));
				Assert.AreSame(paySplit,formPaySplitEdit.PaySplitCur);
			});
			Assert.AreEqual("",string.Join(" | ",listMessages));
			Assert.AreEqual(50,paySplit.SplitAmt);
			Assert.AreEqual(11,paySplit.ProcNum);
		}

		///<summary>Its Load stopped before it had the priorities.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void ANewTask_WhoseLoadStoppedEarly_CanBeLeft_AndIsNotStored() {
			List<string> listMessages=WindowRig.Run(() => {
				using FormTaskEdit formTaskEdit=new FormTaskEdit(new B.Task { IsNew=true,UserNum=TasksKit.UserNumMe }) { IsNew=true };
				Assert.IsTrue(IsClosing(formTaskEdit,"FormTaskEdit_FormClosing"));
			});
			Assert.AreEqual("",string.Join(" | ",listMessages));
			AssertNothingStored();
		}

		///<summary>As it closes it warns of providers with equal abbreviations: without the list of providers it can't, and it closes.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void ProviderSetup_WithoutItsProviders_Closes() {
			B.Prefs.UpdateValueForKey(new B.Pref { PrefName=nameof(B.PrefName.EasyHideDentalSchools),ValueString="1" });
			List<string> listMessages=WindowRig.Run(() => {
				using FormProviderSetup formProviderSetup=new FormProviderSetup();
				CancelEventArgs cancelEventArgs=new CancelEventArgs();
				WindowRig.CallWith(formProviderSetup,"FormProviderSelect_Closing",cancelEventArgs);
				Assert.IsFalse(cancelEventArgs.Cancel);
			});
			Assert.AreEqual("",string.Join(" | ",listMessages));
			AssertNothingStored();
		}
	}
}
