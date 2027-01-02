// PARITY-WEB (docs/specs/parity-web.md, section 11): the earlier texts of a commlog, read from the server, and without them a window that is as usable as ever. The gallery is opt-in:
// OPMS_PARITY_WEB_GALLERY names the folder. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json.Nodes;
using CodeBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Rows;
using B=OpenPmsDentalBusiness;
using Task=System.Threading.Tasks.Task;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class CommlogHistoryTests {
		private const BindingFlags FLAGS=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
		private TasksKit _kit=null!;

		[TestInitialize]
		public void TestInitialize() {
			_kit=new TasksKit();
			//Else the window asks a database for them, and a message box that nobody closes says that there is none, unless another class has filled them before
			TasksKit.FillDefs(new B.Def { DefNum=1,Category=B.DefCat.CommLogTypes,ItemName="Misc" });
			B.UserGroups.FillCacheFromTable(B.Crud.UserGroupCrud.ListToTable(new List<B.UserGroup> { new B.UserGroup { UserGroupNum=3,Description="Front desk" } },"UserGroup"));
			ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.Patients || x==ApiArea.TasksCommlog;
			_kit.Api.Documents["/patients/6"]=ApiRowValues.ToJson(ApiRowTables.Get<B.Patient>(),new B.Patient { PatNum=6,LName="Sampleton",FName="Alex",Birthdate=new DateTime(1980,3,4) });
		}

		[TestCleanup]
		public void TestCleanup() {
			ApiRouting.FuncIsReadRoutedOverride=null;
			_kit.Dispose();
		}

		private static B.Commlog NewStored() {
			return new B.Commlog { CommlogNum=12,PatNum=6,UserNum=TasksKit.UserNumMe,CommDateTime=new DateTime(2026,12,28,9,5,0),DateTEntry=new DateTime(2026,12,28,9,5,0),
				Mode_=B.CommItemMode.Phone,SentOrReceived=B.CommSentOrReceived.Received,Note="Will call back on Friday, after the visit at the specialist." };
		}

		private void ServeHistory(params string[] arrayLeftOut) {
			B.CommlogHist Hist(long num,int hour,string note) => new B.CommlogHist { CommlogHistNum=num,CommlogNum=12,PatNum=6,UserNum=TasksKit.UserNumMe,CommDateTime=new DateTime(2026,12,28,9,5,0),
				DateTEntry=new DateTime(2026,12,28,hour,30,0),Mode_=B.CommItemMode.Phone,SentOrReceived=B.CommSentOrReceived.Received,Note=note,Signature="" };
			_kit.Api.Documents["/commloghists"]=new JsonObject { ["Items"]=new JsonArray(new[] { Hist(1,10,"Will call back."),Hist(2,14,"Will call back on Thursday.") }
				.Select(x => (JsonNode)ApiRowValues.ToJson(ApiRowTables.Get<B.CommlogHist>(),x)).ToArray()),["Next"]=null };
			foreach(JsonNode? jsonNode in _kit.Api.Documents["/commloghists"]["Items"]!.AsArray()) {
				arrayLeftOut.ToList().ForEach(x => Assert.IsTrue(jsonNode!.AsObject().Remove(x),x));
			}
		}

		private static T Get<T>(object owner,string name) {
			return (T)owner.GetType().GetField(name,FLAGS)!.GetValue(owner)!;
		}

		private static void Close(FrmCommItem frmCommItem) {//so that it no longer listens for the program closing
			typeof(FrmCommItem).GetMethod("FrmCommItem_FormClosing",FLAGS)!.Invoke(frmCommItem,new object?[] { null,new System.ComponentModel.CancelEventArgs() });
		}

		private string[] GetAsked() {
			return _kit.Server.GetRequests().Where(x => x.PathAndQuery.Contains("/commloghists")).Select(x => x.PathAndQuery).ToArray();
		}

		private static async Task WaitAsync(Func<bool> func) {
			for(int i=0;i<400 && !func();i++) {
				await Task.Delay(20);
			}
		}

		[TestMethod]
		[Timeout(120000)]
		public void History_IsReadOfTheOneEntry_TheNewestFirst() {
			ServeHistory();
			ApiSendAsyncTests.RunInWindow(async form => {
				FrmCommItem frmCommItem=new FrmCommItem(NewStored());
				WpfGalleryKit.RaiseLoad(frmCommItem);
				await WaitAsync(() => Get<WpfControls.UI.Button>(frmCommItem,"butCommlogHist").Visible);
				Assert.IsTrue(Get<WpfControls.UI.Button>(frmCommItem,"butCommlogHist").Visible,string.Join(" | ",_kit.ListLog));
				Assert.AreEqual("2,1",string.Join(",",Get<List<B.CommlogHist>>(frmCommItem,"_listCommlogHists").Select(x => x.CommlogHistNum)));
				string asked=GetAsked().Single();
				StringAssert.Contains(asked,"CommlogNum=12");
				Close(frmCommItem);
			});
		}

		///<summary>Server 1.0.0 says what made the version, always WrapUp; a server may leave it out.</summary>
		[TestMethod]
		[Timeout(120000)]
		[DataRow(false)]
		[DataRow(true)]
		public void History_WithAndWithoutItsSource_HasItsButton(bool isSourceTold) {
			ServeHistory(isSourceTold ? Array.Empty<string>() : new[] { nameof(B.CommlogHist.HistSource) });
			ApiSendAsyncTests.RunInWindow(async form => {
				FrmCommItem frmCommItem=new FrmCommItem(NewStored());
				WpfGalleryKit.RaiseLoad(frmCommItem);
				await WaitAsync(() => Get<WpfControls.UI.Button>(frmCommItem,"butCommlogHist").Visible);
				Assert.IsTrue(Get<WpfControls.UI.Button>(frmCommItem,"butCommlogHist").Visible,string.Join(" | ",_kit.ListLog));
				List<B.CommlogHist> listCommlogHists=Get<List<B.CommlogHist>>(frmCommItem,"_listCommlogHists");
				Assert.AreEqual("2 WrapUp,1 WrapUp",string.Join(",",listCommlogHists.Select(x => x.CommlogHistNum+" "+x.HistSource)));
				Assert.AreEqual("Will call back on Thursday.",listCommlogHists[0].Note);
				Close(frmCommItem);
			});
		}

		///<summary>The window only leaves the button out: the log says which operation's answer, and for which member.</summary>
		[TestMethod]
		public void AnAnswerThatCannotBeUsed_IsInTheLog_WithItsOperationAndMember() {
			ServeHistory(nameof(B.CommlogHist.CommType));
			Assert.AreEqual("invalid_answer",Assert.Throws<ApiException>(() => B.CommlogHists.GetAllForCommlog(12)).Code);
			StringAssert.Contains(CrashReport.GetText(new InvalidOperationException("Sample"),"Test",false,DateTime.Now),"listCommlogHists: the answer cannot be used, for this member: CommType");
		}

		[TestMethod]
		[Timeout(120000)]
		public void History_ShowsWhenWhoAndTheText_AndAnEarlierEntryReadsOnly() {
			List<B.CommlogHist> listCommlogHists=new List<B.CommlogHist> { new B.CommlogHist { CommlogHistNum=2,CommlogNum=12,PatNum=6,UserNum=TasksKit.UserNumMe,CommDateTime=new DateTime(2026,12,28,9,5,0),
				DateTEntry=new DateTime(2026,12,28,14,30,0),Note="Will call back on Thursday.",Signature="" } };
			ApiSendAsyncTests.RunInWindow(form => {
				FrmCommItemHistory frmCommItemHistory=new FrmCommItemHistory(listCommlogHists);
				WpfGalleryKit.RaiseLoad(frmCommItemHistory);
				DateTime dateTime=listCommlogHists[0].DateTEntry;
				Assert.AreEqual(dateTime.ToShortDateString()+"  "+dateTime.ToShortTimeString()+"|Example",
					string.Join("|",Get<WpfControls.UI.Grid>(frmCommItemHistory,"gridCommlogHist").ListGridRows.Single().Cells.Select(x => x.Text)));
				Assert.AreEqual("Will call back on Thursday.",Get<WpfControls.UI.TextBox>(frmCommItemHistory,"textNote").Text,"the newest shows at once");
				FrmCommItem frmCommItem=new FrmCommItem(B.CommlogHist.ConvertToCommlog(listCommlogHists[0])) { IsHistoric=true };
				WpfGalleryKit.RaiseLoad(frmCommItem);
				Assert.IsFalse(Get<WpfControls.UI.Button>(frmCommItem,"butSave").Visible || frmCommItem.SaveAndClose(),"the earlier text was saved over today's");
				Assert.IsFalse(Get<WpfControls.UI.Button>(frmCommItem,"butDelete").Visible || frmCommItem.HasUnsavedChanges());
				Assert.AreEqual(0,_kit.Server.GetRequests().Count(x => x.Method!="GET"));
				Assert.AreEqual(0,GetAsked().Length,"an earlier entry has no history of its own");
				Close(frmCommItem);
				return Task.CompletedTask;
			});
		}

		///<summary>A server that hasn't got it, or nobody answers.</summary>
		[TestMethod]
		[Timeout(120000)]
		public void History_NotServed_NoButton_AndTheEntryIsAsUsable() {
			ApiSendAsyncTests.RunInWindow(async form => {
				FrmCommItem frmCommItem=new FrmCommItem(NewStored());
				WpfGalleryKit.RaiseLoad(frmCommItem);
				await WaitAsync(() => GetAsked().Length>0);
				await Task.Delay(1500);//its answer, and what the window makes of it
				Assert.IsTrue(GetAsked().Length>0);
				Assert.IsFalse(Get<WpfControls.UI.Button>(frmCommItem,"butCommlogHist").Visible);
				Assert.IsTrue(Get<WpfControls.UI.Button>(frmCommItem,"butSave").IsEnabled);
				Assert.AreEqual(0,_kit.ListShown.Count,"nobody is told of it");
				Close(frmCommItem);
			});
		}

		///<summary>The history's own window. The commlog's window has the button where it always had it, and drawing it off the screen never comes to an end.</summary>
		[TestMethod]
		[Timeout(120000)]
		public void Gallery_CommlogHistory_At100And150() {
			string? folder=Environment.GetEnvironmentVariable("OPMS_PARITY_WEB_GALLERY");
			if(string.IsNullOrEmpty(folder)) {
				Assert.Inconclusive("Opt-in: OPMS_PARITY_WEB_GALLERY names the folder.");
			}
			Directory.CreateDirectory(folder!);
			ServeHistory();
			TasksKit.FillDefs(new B.Def { DefNum=1,Category=B.DefCat.CommLogTypes,ItemName="Misc" });
			WpfGalleryKit.RunSta(() => {
				if(!WpfGalleryKit.RendersWpf()) {
					throw new AssertInconclusiveException("WPF draws nothing in this process: run the gallery alone.");
				}
				List<B.CommlogHist> listCommlogHists=B.CommlogHists.GetAllForCommlog(12);
				foreach(float scale in new[] { 1f,1.5f }) {
					string End(string name) => Path.Combine(folder!,name+"-"+(scale==1f ? "100" : "150")+".png");
					FrmCommItemHistory frmCommItemHistory=new FrmCommItemHistory(listCommlogHists);
					WpfGalleryKit.RaiseLoad(frmCommItemHistory);
					WpfGalleryKit.Render(frmCommItemHistory,End("new-commlog-history"),scale);
				}
			});
		}
	}
}
