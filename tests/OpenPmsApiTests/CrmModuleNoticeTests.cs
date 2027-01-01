// NO-API-QUESTION (docs/specs/no-api-question.md, section 2; owner, 2026-12-31: "Everything should be consistent"): the CRM module itself, never shown, against the fake API: the notice until the first list is there, a first
// list that gets no answer, and a refresh that keeps the list; and the columns of its lists (section 3). Fictional people, 555-01xx numbers.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows.Threading;
using CodeBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Comm;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class CrmModuleNoticeTests {
		private const int WIDTH_SORT_ARROW=14;
		private static readonly DateTimeOffset _now=new DateTimeOffset(2026,11,29,10,0,0,TimeSpan.FromHours(-8));

		private static CrmUi MakeUi(Func<ApiSession> funcSession,bool isPreview=false) {
			CrmPermissions crmPermissions=new CrmPermissions(ApiOperations.All.Select(x => x.OperationId),x => true);
			CrmUi crmUi=new CrmUi(CrmSession.ForTests(crmPermissions,TimeZoneInfo.Utc,7,funcSession));
			crmUi.IsPreview=isPreview;
			crmUi.FuncUserName=x => "";
			crmUi.FuncPatientName=x => x==501 ? "Robin Sample" : "";
			return crmUi;
		}

		private static void RunWithDispatcher(Action action) {
			WpfGalleryKit.RunSta(() => {
				SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(Dispatcher.CurrentDispatcher));
				action();
			});
		}

		private static void WaitFor(Func<bool> funcIsThere,string message) {
			DateTime dateTimeEnd=DateTime.UtcNow.AddSeconds(20);
			while(!funcIsThere()) {
				Assert.IsTrue(DateTime.UtcNow<dateTimeEnd,message);
				DispatcherFrame dispatcherFrame=new DispatcherFrame();
				Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle,new Action(() => dispatcherFrame.Continue=false));
				Dispatcher.PushFrame(dispatcherFrame);
				Thread.Sleep(5);
			}
		}

		private static T Get<T>(CtrlCrm ctrlCrm,string name) {
			return (T)typeof(CtrlCrm).GetField(name,BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public)!.GetValue(ctrlCrm)!;
		}

		private static bool IsTabsShown(CtrlCrm ctrlCrm) {
			return Get<System.Windows.UIElement>(ctrlCrm,"tabControl").IsEnabled && Get<System.Windows.UIElement>(ctrlCrm,"gridInboxPanel").Visibility==System.Windows.Visibility.Visible;
		}

		[TestMethod]
		public void UntilTheFirstListIsThere_ItSaysLoading_AsTheOtherModules() {
			using FakeApiServer server=ApiTestKit.StartServer();
			FakeCommApi fakeCommApi=new FakeCommApi(server);
			fakeCommApi.AddContact("+15555550125","Morgan","Sample","Lead");
			server.Comm=fakeCommApi;
			using ApiTransport apiTransport=ApiTestKit.CreateTransport(server.Address,new List<string>());
			ApiSession apiSession=ApiSession.Open(apiTransport,TimeProvider.System,7,ApiAuthMethod.Password,"WS-EXAMPLE");
			using ManualResetEventSlim eventAnswer=new ManualResetEventSlim();
			RunWithDispatcher(() => {
				CtrlCrm ctrlCrm=new CtrlCrm();
				ctrlCrm.ShowLoadState(ScreenLoadState.Loading);
				Assert.AreEqual(ScreenLoadNoticeKind.Waiting,ctrlCrm.NoticeKind,"Nothing is said for a moment.");
				Assert.IsFalse(IsTabsShown(ctrlCrm),"The tabs have nothing yet.");
				WaitFor(() => ctrlCrm.NoticeKind==ScreenLoadNoticeKind.Loading,"Loading... after a moment.");
				Assert.AreEqual("Loading...",Get<System.Windows.Controls.TextBlock>(ctrlCrm,"textNotice").Text);
				ctrlCrm.Initialize(MakeUi(() => {
					eventAnswer.Wait();
					return apiSession;
				}));
				ctrlCrm.ShowLoadState(ScreenLoadState.Shown);
				ctrlCrm.RefreshShown();//as the main window does for the module on the screen
				Assert.AreEqual(ScreenLoadNoticeKind.Loading,ctrlCrm.NoticeKind,"The check is back, the list is not.");
				Assert.IsTrue(ctrlCrm.IsNothingRead);
				eventAnswer.Set();
				WaitFor(() => ctrlCrm.NoticeKind==ScreenLoadNoticeKind.None,"The list is there.");
				Assert.IsFalse(ctrlCrm.IsNothingRead);
				Assert.IsTrue(IsTabsShown(ctrlCrm));
				ctrlCrm.RefreshShown();
				Assert.AreEqual(ScreenLoadNoticeKind.None,ctrlCrm.NoticeKind,"A refresh keeps the list on the screen.");
				ctrlCrm.Clear();
				Assert.IsTrue(ctrlCrm.IsNothingRead,"The next user's list is another one.");
			});
		}

		[TestMethod]
		public void WithoutAnAnswer_ItSaysWhy_AndTheNextRefreshShowsTheList() {
			using FakeApiServer server=ApiTestKit.StartServer();
			server.Comm=new FakeCommApi(server);
			using ApiTransport apiTransport=ApiTestKit.CreateTransport(server.Address,new List<string>());
			ApiSession apiSession=ApiSession.Open(apiTransport,TimeProvider.System,7,ApiAuthMethod.Password,"WS-EXAMPLE");
			bool isDown=true;
			RunWithDispatcher(() => {
				CtrlCrm ctrlCrm=new CtrlCrm();
				int countRechecks=0;
				ctrlCrm.ActionRecheck=() => countRechecks++;
				ctrlCrm.ShowLoadState(ScreenLoadState.Failed,CrmEntry.TextNotServed);
				Assert.AreEqual(CrmEntry.TextNotServed,Get<System.Windows.Controls.TextBlock>(ctrlCrm,"textNotice").Text);
				Assert.IsTrue(Get<WpfControls.UI.Button>(ctrlCrm,"butRefresh").Visible,"Refresh stays at its place.");
				typeof(CtrlCrm).GetMethod("butRefresh_Click",BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(ctrlCrm,new object?[] { null,EventArgs.Empty });
				Assert.AreEqual(1,countRechecks,"It asks again.");
				ctrlCrm.Initialize(MakeUi(() => isDown ? throw new ApiUnavailableException("listCommInbox","The OpenPMS API is not answering.") : apiSession));
				ctrlCrm.RefreshShown();
				WaitFor(() => ctrlCrm.NoticeKind==ScreenLoadNoticeKind.Failed && ctrlCrm.IsNothingRead,"No answer.");
				WaitFor(() => Get<System.Windows.Controls.TextBlock>(ctrlCrm,"textNotice").Text.StartsWith("The CRM cannot be shown now.",StringComparison.Ordinal),"It says why.");
				isDown=false;
				ctrlCrm.RefreshFromTimer();
				WaitFor(() => ctrlCrm.NoticeKind==ScreenLoadNoticeKind.None,"The list, without a click.");
				isDown=true;
				ctrlCrm.RefreshShown();
				WaitFor(() => Get<WpfControls.UI.Label>(ctrlCrm,"labelBanner").Text!="","With a list on the screen the line above the tabs says it.");
				Assert.AreEqual(ScreenLoadNoticeKind.None,ctrlCrm.NoticeKind);
			});
		}

		private static void SelectTab(CtrlCrm ctrlCrm,string name) {
			Get<System.Windows.Controls.TabControl>(ctrlCrm,"tabControl").SelectedItem=Get<object>(ctrlCrm,name);
		}

		///<summary>One user leaves the CRM on a list of contacts; the next one opens it, and clicks Inbox in the toolbar while that list is still on its way.</summary>
		[TestMethod]
		public void AnotherTabWhileTheFirstListIsOnItsWay_IsReadBeforeTheNoticeGoes() {
			using FakeApiServer server=ApiTestKit.StartServer();
			FakeCommApi fakeCommApi=new FakeCommApi(server);
			fakeCommApi.AddContact("+15555550125","Morgan","Sample","Lead");
			server.Comm=fakeCommApi;
			using ApiTransport apiTransport=ApiTestKit.CreateTransport(server.Address,new List<string>());
			ApiSession apiSession=ApiSession.Open(apiTransport,TimeProvider.System,7,ApiAuthMethod.Password,"WS-EXAMPLE");
			using ManualResetEventSlim eventAnswer=new ManualResetEventSlim(true);
			ApiSession GetSession() {
				eventAnswer.Wait();
				return apiSession;
			}
			RunWithDispatcher(() => {
				CtrlCrm ctrlCrm=new CtrlCrm();
				ctrlCrm.Initialize(MakeUi(GetSession));
				SelectTab(ctrlCrm,"tabLead");
				WaitFor(() => !ctrlCrm.IsNothingRead,"The first user's list.");
				ctrlCrm.Clear();
				Assert.IsTrue(Get<System.Windows.Controls.TabItem>(ctrlCrm,"tabInbox").IsSelected,"The next user begins on the Inbox.");
				Assert.AreEqual("",Get<WpfControls.UI.Label>(ctrlCrm,"labelContactsEmpty").Text+Get<WpfControls.UI.Label>(ctrlCrm,"labelInboxEmpty").Text);
				ctrlCrm.Initialize(MakeUi(GetSession));
				eventAnswer.Reset();
				server.ClearRequests();
				SelectTab(ctrlCrm,"tabLead");
				ctrlCrm.ShowInboxTab();
				ctrlCrm.RefreshShown();
				bool isInboxReadFirst=false;
				eventAnswer.Set();
				WaitFor(() => {
					isInboxReadFirst=server.GetRequests().Any(x => x.PathAndQuery.Contains("/comm/inbox?",StringComparison.Ordinal));
					return ctrlCrm.NoticeKind==ScreenLoadNoticeKind.None;
				},"The Inbox.");
				Assert.IsTrue(isInboxReadFirst,"The notice goes when the tab on the screen has its list, not the one before.");
				Assert.IsFalse(ctrlCrm.IsNothingRead);
			});
		}

		[TestMethod]
		public void ATabWithoutAnAnswer_LeavesTheOthersUsable() {
			using FakeApiServer server=ApiTestKit.StartServer();
			server.Comm=new FakeCommApi(server);
			using ApiTransport apiTransport=ApiTestKit.CreateTransport(server.Address,new List<string>());
			ApiSession apiSession=ApiSession.Open(apiTransport,TimeProvider.System,7,ApiAuthMethod.Password,"WS-EXAMPLE");
			bool isDown=true;
			RunWithDispatcher(() => {
				CtrlCrm ctrlCrm=new CtrlCrm { Width=1100,Height=620 };
				int countFailed=0;
				ctrlCrm.ActionFirstListFailed=() => countFailed++;
				ctrlCrm.ShowLoadState(ScreenLoadState.Loading);
				Assert.IsFalse(Get<System.Windows.UIElement>(ctrlCrm,"tabControl").IsEnabled,"Nothing to choose yet.");
				ctrlCrm.Initialize(MakeUi(() => isDown ? throw new ApiUnavailableException("listCommCalls","The OpenPMS API is not answering.") : apiSession));
				SelectTab(ctrlCrm,"tabCalls");
				WaitFor(() => ctrlCrm.NoticeKind==ScreenLoadNoticeKind.Failed,"Calls has no answer.");
				Assert.AreEqual(1,countFailed,"It is asked again soon.");
				Assert.IsTrue(Get<System.Windows.UIElement>(ctrlCrm,"tabControl").IsEnabled);
				WpfGalleryKit.LayOut(ctrlCrm);
				System.Windows.Controls.TabItem tabItem=Get<System.Windows.Controls.TabItem>(ctrlCrm,"tabInbox");
				double yBelowHeader=tabItem.TranslatePoint(new System.Windows.Point(0,tabItem.ActualHeight),ctrlCrm).Y;
				Assert.IsTrue(Get<System.Windows.FrameworkElement>(ctrlCrm,"borderNotice").Margin.Top>=yBelowHeader-3,"The notice does not lie over the tabs.");
				isDown=false;
				SelectTab(ctrlCrm,"tabInbox");
				WaitFor(() => ctrlCrm.NoticeKind==ScreenLoadNoticeKind.None && !ctrlCrm.IsNothingRead,"The Inbox.");
			});
		}

		///<summary>The module is opened before the check after the sign-in is back: the calls that are going on are read every 10 seconds all the same.</summary>
		[TestMethod]
		public void OpenedBeforeTheCheckIsBack_TheCallsGoingOnAreRead() {
			RunWithDispatcher(() => {
				CtrlCrm ctrlCrm=new CtrlCrm { Width=1100,Height=620 };
				System.Windows.Interop.HwndSourceParameters hwndSourceParameters=new System.Windows.Interop.HwndSourceParameters("CrmLive",1100,620);
				hwndSourceParameters.WindowStyle=unchecked((int)0x80000000);//a popup, not shown
				using System.Windows.Interop.HwndSource hwndSource=new System.Windows.Interop.HwndSource(hwndSourceParameters);
				hwndSource.RootVisual=ctrlCrm;
				WpfGalleryKit.LayOut(ctrlCrm);
				Assert.IsTrue(ctrlCrm.IsVisible);
				ctrlCrm.ShowLoadState(ScreenLoadState.Loading);
				Assert.IsNull(Get<DispatcherTimer?>(ctrlCrm,"_dispatcherTimerLive"));
				ctrlCrm.Initialize(MakeUi(() => throw new ApiUnavailableException("listCommInbox","The OpenPMS API is not answering.")));
				Assert.IsTrue(Get<DispatcherTimer?>(ctrlCrm,"_dispatcherTimerLive")?.IsEnabled);
				ctrlCrm.Clear();
				Assert.IsFalse(Get<DispatcherTimer?>(ctrlCrm,"_dispatcherTimerLive")?.IsEnabled);
			});
		}

		///<summary>"in CRM, Have callerID be a different column" (owner, 2026-12-31).</summary>
		[TestMethod]
		public void Calls_CallerSaysWho_CallerIdWhatThePhoneCompanySends() {
			RunWithDispatcher(() => {
				CtrlCrm ctrlCrm=new CtrlCrm { Width=1100,Height=620 };
				ctrlCrm.Initialize(MakeUi(() => throw new InvalidOperationException("Nothing is read."),isPreview:true));
				ctrlCrm.ShowCalls(new List<CommCall> {
					new CommCall { CallNum=1,Direction="Inbound",State="Ended",Phone="+15555550101",ContactName="Alex Sample",CallerName="WIRELESS CALLER",PatNum=501,DateTimeStart=_now },
					new CommCall { CallNum=2,Direction="Inbound",State="Ended",Phone="+15555550102",CallerName="SAMPLE R",PatNum=501,DateTimeStart=_now },
					new CommCall { CallNum=3,Direction="Inbound",State="Ended",Phone="+15555550103",CallerName="NEW CALLER",DateTimeStart=_now },
					new CommCall { CallNum=4,Direction="Inbound",State="Ended",Phone="+15555550104",DateTimeStart=_now },
				},false);
				WpfControls.UI.Grid gridCalls=Get<WpfControls.UI.Grid>(ctrlCrm,"gridCalls");
				List<string> listHeadings=gridCalls.Columns.ToList().Select(x => x.Heading).ToList();
				int columnCaller=listHeadings.IndexOf("Caller");
				Assert.AreEqual(columnCaller+1,listHeadings.IndexOf("Caller ID"));
				CollectionAssert.AreEqual(new[] { "Alex Sample|WIRELESS CALLER","Robin Sample|SAMPLE R","|NEW CALLER","|" },
					gridCalls.ListGridRows.Select(x => x.Cells[columnCaller].Text+"|"+x.Cells[columnCaller+1].Text).ToList());
			});
		}

		///<summary>A window that is restored from full screen: the lists are not read again, and have no scroll bar for columns beyond the edge.</summary>
		[TestMethod]
		public void MadeNarrower_EveryColumnStillShows_AndTheRowStaysSelected() {
			RunWithDispatcher(() => {
				CtrlCrm ctrlCrm=new CtrlCrm { Width=1300,Height=620 };
				System.Windows.Interop.HwndSourceParameters hwndSourceParameters=new System.Windows.Interop.HwndSourceParameters("CrmNarrower",1300,620);
				hwndSourceParameters.WindowStyle=unchecked((int)0x80000000);//a popup, not shown
				using System.Windows.Interop.HwndSource hwndSource=new System.Windows.Interop.HwndSource(hwndSourceParameters);
				hwndSource.RootVisual=ctrlCrm;
				WpfGalleryKit.LayOut(ctrlCrm);
				ctrlCrm.Initialize(MakeUi(() => throw new InvalidOperationException("Nothing is read."),isPreview:true));
				List<CommContact> listContacts=Enumerable.Range(1,3).Select(x => new CommContact { ContactNum=x,Phone="+1555555010"+x,FName="Alex",LName="Sample",DisplayName="Alex Sample",Stage="Lead",
					Contacted=new CommContactContacted { State="NotYet" } }).ToList();
				ctrlCrm.ShowContactTab(CrmContactTab.All,null,listContacts);
				WpfGalleryKit.LayOut(ctrlCrm);
				WpfControls.UI.Grid gridContacts=Get<WpfControls.UI.Grid>(ctrlCrm,"gridContacts");
				gridContacts.SetSelected(1);
				int GetWidth(string heading) => gridContacts.Columns.ToList().Single(x => x.Heading==heading).ColWidth;
				int GetWidthFixed() => gridContacts.Columns.ToList().Where(x => !x.IsWidthDynamic).Sum(x => x.ColWidth);
				Assert.AreEqual(150,GetWidth("Contact"));
				ctrlCrm.Width=1100;
				WpfGalleryKit.LayOut(ctrlCrm);
				Assert.AreEqual(100,GetWidth("Contact"));
				Assert.IsTrue(GetWidthFixed()+70<=gridContacts.ActualWidth,"Fixed columns "+GetWidthFixed()+" in "+gridContacts.ActualWidth);
				Assert.AreEqual(1,gridContacts.GetSelectedIndex());
				Assert.AreEqual(3,gridContacts.ListGridRows.Count);
				ctrlCrm.Width=1300;
				WpfGalleryKit.LayOut(ctrlCrm);
				Assert.AreEqual(150,GetWidth("Contact"));
			});
		}

		///<summary>No list hides a column at the module's usual size, nor with the wider columns of a wider one, and each heading is read whole (without the room that a sort arrow takes).</summary>
		[TestMethod]
		[DataRow(1100)]
		[DataRow(1300)]
		public void EveryList_ShowsAllItsColumns(int width) {
			RunWithDispatcher(() => {
				CtrlCrm ctrlCrm=new CtrlCrm { Width=width,Height=620 };
				ctrlCrm.Initialize(MakeUi(() => throw new InvalidOperationException("Nothing is read."),isPreview:true));
				foreach(string method in new[] { "FillInboxColumns","FillContactColumns" }) {
					typeof(CtrlCrm).GetMethod(method,BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(ctrlCrm,new object[] { true });//with Reached and Booked
				}
				foreach(string name in new[] { "gridInbox","gridClosed","gridContacts","gridCalls" }) {
					WpfControls.UI.Grid grid=Get<WpfControls.UI.Grid>(ctrlCrm,name);
					List<WpfControls.UI.GridColumn> listColumns=grid.Columns.ToList();
					Assert.AreEqual(1,listColumns.Count(x => x.Heading=="Caller ID"),name);
					int widthLeft=width-4*8-19-listColumns.Where(x => !x.IsWidthDynamic).Sum(x => x.ColWidth);//the margins, the border and the scroll bar
					WpfControls.UI.GridColumn gridColumnFill=listColumns.Single(x => x.IsWidthDynamic);
					Assert.IsTrue(widthLeft>=grid.GetWidthHeadingMin(listColumns.IndexOf(gridColumnFill))-WIDTH_SORT_ARROW,name+": "+gridColumnFill.Heading+" has "+widthLeft+" left.");
					for(int i=0;i<listColumns.Count;i++) {
						Assert.IsTrue(listColumns[i].IsWidthDynamic || listColumns[i].ColWidth>=grid.GetWidthHeadingMin(i)-WIDTH_SORT_ARROW,name+": "+listColumns[i].Heading+" needs "+(grid.GetWidthHeadingMin(i)-WIDTH_SORT_ARROW));
					}
				}
			});
		}
	}
}
