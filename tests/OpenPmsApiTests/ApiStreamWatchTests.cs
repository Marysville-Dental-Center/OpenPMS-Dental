// API-READS, piece L5 (docs/specs/api-reads.md, sections 4.4 and 15.2): the main window tells the stream that Windows woke and that the user is there, from every kind of window; and the one
// place that says that the stream is not open: when it says so, when it does not, and what staff read.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using System.Windows.Forms.Integration;
using System.Windows.Interop;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Microsoft.Win32;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Workflow;

namespace OpenPmsApi.Tests {
	using Task=System.Threading.Tasks.Task;

	[TestClass]
	public class ApiStreamWatchTests {
		private const BindingFlags FLAGS=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
		private const int WM_KEYDOWN=0x0100;

		[DllImport("user32.dll")]
		[return:MarshalAs(UnmanagedType.Bool)]
		private static extern bool PostMessage(IntPtr hWnd,int msg,IntPtr wParam,IntPtr lParam);

		private sealed class Follower:IApiEventFollower {
			public readonly List<(ApiEventNewsKind kind,int thread)> ListHeard=new List<(ApiEventNewsKind,int)>();

			public ApiAsOf? Shows => null;

			public ApiAsOf? MustHave => null;

			public void Hear(ApiEventNews apiEventNews) {
				lock(ListHeard) {
					ListHeard.Add((apiEventNews.Kind,Environment.CurrentManagedThreadId));
				}
			}

			public List<(ApiEventNewsKind kind,int thread)> GetHeard() {
				lock(ListHeard) {
					return new List<(ApiEventNewsKind,int)>(ListHeard);
				}
			}
		}

		///<summary>A stream that is open, its watch, and a clock that the test moves.</summary>
		private sealed class Rig:IDisposable {
			public readonly TimersClock Clock=new TimersClock();
			public readonly FollowedEventsApi Api;
			public readonly ApiEventStream Stream;
			public readonly ApiStreamWatch Watch;
			public readonly Follower Follower=new Follower();
			public volatile bool IsActive=true;
			public int CountLooked;
			public int CountChanged;

			public Rig() {
				Api=new FollowedEventsApi(Clock) { Num=100 };
				Stream=new ApiEventStream(Api.OpenAsync,Clock,true,x => { });
				Stream.Follow(Follower);
				Watch=new ApiStreamWatch(Stream,Clock,() => Interlocked.Increment(ref CountChanged));
				Stream.Start(() => {
					Interlocked.Increment(ref CountLooked);
					return IsActive;
				});
				WaitUntil(() => Stream.IsConnected,"open");
			}

			public void Cut() {
				Api.IsAway=true;
				Api.End(isError:true);
				WaitUntil(() => !Stream.IsConnected,"cut");
				//The watch hears of it a moment later; were the clock moved before that, it would count from the later time.
				FieldInfo fieldInfoLost=typeof(ApiStreamWatch).GetField("_lost",FLAGS)!;
				WaitUntil(() => fieldInfoLost.GetValue(Watch)!=null,"heard by the watch");
				_=Watch.Line;//waits until the watch has set its timer
			}

			///<summary>Nobody there: the stream is closed and waits for an input.</summary>
			public void Leave() {
				IsActive=false;
				Clock.Advance(TimeSpan.FromSeconds(5));
				WaitUntil(() => Stream.Why==ApiEventStream.WhyInactive,"closed");
				Thread.Sleep(50);
			}

			public void Dispose() {
				Watch.Dispose();
				Stream.Dispose();
			}
		}

		private static void WaitUntil(Func<bool> funcIs,string what) {
			Assert.IsTrue(SpinWait.SpinUntil(funcIs,TimeSpan.FromSeconds(20)),"Not within 20 seconds: "+what);
		}

		#region What is said
		[TestMethod]
		public void ACut_IsSaidAfter5Seconds_AndGoesByItself() {
			using Rig rig=new Rig();
			Assert.AreEqual("",rig.Watch.Line);
			DateTimeOffset dateTimeCut=rig.Clock.GetLocalNow();
			rig.Cut();
			for(int i=0;i<4;i++) {
				rig.Clock.Advance(TimeSpan.FromSeconds(1));
			}
			Thread.Sleep(50);
			Assert.AreEqual("",rig.Watch.Line,"A short cut is told nobody.");
			Assert.AreEqual(("",false),rig.Watch.Notice,"nor does the main window make room for it");
			Assert.AreEqual(0,rig.CountChanged);
			rig.Clock.Advance(TimeSpan.FromSeconds(1));
			WaitUntil(() => rig.Watch.Line!="","said");
			Assert.AreEqual(ApiStreamWatch.GetLineLost(dateTimeCut),rig.Watch.Line);
			Assert.AreEqual((ApiStreamWatch.GetNoticeLost(dateTimeCut),true),rig.Watch.Notice);
			Assert.AreEqual(1,rig.CountChanged);
			for(int i=0;i<70;i++) {
				rig.Clock.Advance(TimeSpan.FromSeconds(1));
			}
			Assert.AreEqual(ApiStreamWatch.GetLineLost(dateTimeCut),rig.Watch.Line,"Since when stays, however often it is tried.");
			rig.Api.IsAway=false;
			WaitUntil(() => {
				rig.Clock.Advance(TimeSpan.FromSeconds(1));
				Thread.Sleep(5);
				return rig.Stream.IsConnected;
			},"open again");
			WaitUntil(() => rig.Watch.Line=="","gone");
			Assert.AreEqual(("",false),rig.Watch.Notice);
			WaitUntil(() => rig.CountChanged==2,"told once more");
		}

		[TestMethod]
		public void AStreamClosedBecauseNobodyIsThere_IsNoCut() {
			using Rig rig=new Rig();
			rig.Leave();
			rig.Clock.Advance(TimeSpan.FromHours(1));
			Thread.Sleep(50);
			Assert.AreEqual("",rig.Watch.Line);
			Assert.AreEqual(0,rig.CountChanged);
		}

		[TestMethod]
		public void ASessionThatEndedEarly_IsSaidAtOnce() {
			TimersClock timersClock=new TimersClock();
			using ApiEventStream apiEventStream=new ApiEventStream((x,cancellationToken) => throw new ApiException("streamEvents",401,"session_ended","",ApiSession.MessageEnded),
				timersClock,isPosition:true,x => { });
			using ApiStreamWatch apiStreamWatch=new ApiStreamWatch(apiEventStream,timersClock,() => { });
			Assert.AreEqual("",apiStreamWatch.Line,"not started");
			apiEventStream.Start(() => true);
			WaitUntil(() => apiStreamWatch.Line==ApiSession.MessageEnded,"ended");
			Assert.AreEqual((ApiSession.MessageEnded,false),apiStreamWatch.Notice,"Refresh would show nothing new.");
		}

		[TestMethod]
		public void AfterLogOff_NothingIsSaid() {
			using Rig rig=new Rig();
			rig.Cut();
			rig.Watch.Dispose();
			rig.Clock.Advance(TimeSpan.FromMinutes(1));
			Thread.Sleep(50);
			Assert.AreEqual("",rig.Watch.Line);
			Assert.AreEqual(0,rig.CountChanged);
			rig.Watch.NoteInput();
			rig.Watch.ComputerWoke();
		}

		[TestMethod]
		public void AlertsMenu_HasTheQuestionMarkForTheStreamToo() {
			const string LINE="Example line.";
			AlertMenuText alertMenuText=AlertList.GetMenuText(1,new WorkflowAlertStatus(WorkflowAlertMonitorState.Counted,2,false,""),LINE);
			Assert.AreEqual(" (3?)",alertMenuText.Suffix);
			Assert.IsTrue(alertMenuText.IsRed);
			Assert.AreEqual(LINE,alertMenuText.WindowLine);
			alertMenuText=AlertList.GetMenuText(0,new WorkflowAlertStatus(WorkflowAlertMonitorState.Off,0,false,""),LINE);
			Assert.AreEqual(" (0?)",alertMenuText.Suffix);
			Assert.IsTrue(alertMenuText.IsRed);
			Assert.AreEqual(LINE,alertMenuText.WindowLine);
			alertMenuText=AlertList.GetMenuText(1,new WorkflowAlertStatus(WorkflowAlertMonitorState.Failed,0,false,"The OpenPMS API is not answering."),LINE);
			Assert.AreEqual(" (1?)",alertMenuText.Suffix);
			StringAssert.Contains(alertMenuText.WindowLine,"is not answering","the reason behind the other");
			Assert.AreEqual(" (3)",AlertList.GetMenuText(1,new WorkflowAlertStatus(WorkflowAlertMonitorState.Counted,2,false,"")).Suffix);
		}
		#endregion What is said

		#region What the stream is told
		///<summary>Back at the computer: the first input opens the stream at once, and none of its work is done on the window's thread.</summary>
		[TestMethod]
		public void TheFirstInput_OpensTheStreamAtOnce_NotOnTheWindowsThread() {
			using Rig rig=new Rig();
			rig.Leave();
			int threadWindow=0;
			rig.IsActive=true;
			ApiSendAsyncTests.RunInWindow(async form => {
				threadWindow=Environment.CurrentManagedThreadId;
				rig.Watch.NoteInput();
				await Task.Run(() => WaitUntil(() => rig.Stream.IsConnected,"open, though no time passed"));
			});
			List<(ApiEventNewsKind kind,int thread)> listHeard=rig.Follower.GetHeard();
			Assert.IsTrue(listHeard.Exists(x => x.kind==ApiEventNewsKind.UserBack));
			Assert.IsFalse(listHeard.Exists(x => x.thread==threadWindow));
		}

		[TestMethod]
		public void AMouseThatMoves_IsToldOnceASecond() {
			using Rig rig=new Rig();
			rig.Leave();
			int count=rig.CountLooked;
			for(int i=0;i<500;i++) {
				rig.Watch.NoteInput();
			}
			WaitUntil(() => rig.CountLooked>count,"looked");
			Thread.Sleep(100);
			Assert.IsTrue(rig.CountLooked<=count+2,"One input ends the wait and is looked at once more at most: "+(rig.CountLooked-count));
			count=rig.CountLooked;
			for(int i=0;i<500;i++) {
				rig.Watch.NoteInput();
			}
			Thread.Sleep(50);
			Assert.AreEqual(count,rig.CountLooked);
			rig.Clock.Advance(TimeSpan.FromSeconds(1));
			rig.Watch.NoteInput();
			WaitUntil(() => rig.CountLooked>count,"looked again");
		}

		///<summary>The main window's own methods, as Windows and the message filter call them.</summary>
		[TestMethod]
		public void TheMainWindow_TellsOfInputAndOfWaking_AndOfNothingWhileNoAreaIsRead() {
			using Rig rig=new Rig();
			FormOpenDental formOpenDental=(FormOpenDental)RuntimeHelpers.GetUninitializedObject(typeof(FormOpenDental));
			GC.SuppressFinalize(formOpenDental);
			MethodInfo methodInput=typeof(FormOpenDental).GetMethod("ApiEvents_NoteInput",FLAGS)!;
			methodInput.Invoke(formOpenDental,null);//no watch: nothing
			Wake();
			Thread.Sleep(50);
			Assert.HasCount(1,rig.Api.GetOpened());
			Assert.AreEqual(ApiRouting.AreasReadInThisBuild.Count>0,ApiStreamWatch.IsUsedInThisBuild,"The main window makes a watch only when screens are read through the API.");
			typeof(FormOpenDental).GetField("_apiStreamWatch",FLAGS)!.SetValue(formOpenDental,rig.Watch);
			Wake();
			WaitUntil(() => rig.Api.GetOpened().Count==2,"opened anew after waking");
			WaitUntil(() => rig.Stream.IsConnected,"open");
			rig.Leave();
			rig.IsActive=true;
			methodInput.Invoke(formOpenDental,null);
			WaitUntil(() => rig.Api.GetOpened().Count==3,"opened anew at the input");
			void Wake() {
				try {
					typeof(FormOpenDental).GetMethod("Visits_PowerModeChanged",FLAGS)!.Invoke(formOpenDental,new object[] { this,new PowerModeChangedEventArgs(PowerModes.Resume) });
				}
				catch(TargetInvocationException) {
					//The visit's part needs the real window.
				}
			}
		}

		///<summary>A key in a WinForms dialog, in a WPF control inside one, and in a WPF window of its own reaches the program's one message filter.</summary>
		[TestMethod]
		public void AKeyInEveryKindOfWindow_IsAnInput() {
			DateTime dateTimeBefore=Security.DateTimeLastActivity;
			try {
				ApiSendAsyncTests.RunInWindow(async form => {
					int count=0;
					ODGlobalUserActiveHandler odGlobalUserActiveHandler=new ODGlobalUserActiveHandler(() => count++);
					Application.AddMessageFilter(odGlobalUserActiveHandler);
					try {
						await Press(form.Handle,"the main window");
						System.Windows.Window window=new System.Windows.Window { ShowInTaskbar=false,ShowActivated=false,Left=-5000,Top=-5000,Width=100,Height=100,
							WindowStartupLocation=System.Windows.WindowStartupLocation.Manual };
						window.Show();
						await Press(new WindowInteropHelper(window).Handle,"a WPF window of its own");
						window.Close();
						using Form formDialog=new Form { ShowInTaskbar=false,StartPosition=FormStartPosition.Manual,Location=new System.Drawing.Point(-5000,-5000) };
						ElementHost elementHost=new ElementHost { Child=new System.Windows.Controls.TextBox() };
						formDialog.Controls.Add(elementHost);
						Exception? exceptionThrown=null;
						formDialog.Shown+=async (sender,e) => {
							try {
								await Press(formDialog.Handle,"a dialog");
								await Press(((HwndSource)System.Windows.PresentationSource.FromVisual(elementHost.Child)).Handle,"a WPF control in a dialog");
							}
							catch(Exception ex) {
								exceptionThrown=ex;
							}
							formDialog.Close();
						};
						formDialog.ShowDialog();
						Assert.IsNull(exceptionThrown,exceptionThrown?.Message);
					}
					finally {
						Application.RemoveMessageFilter(odGlobalUserActiveHandler);
					}
					async Task Press(IntPtr handle,string what) {
						int countBefore=count;
						Security.DateTimeLastActivity=DateTime.MinValue;
						Assert.IsTrue(PostMessage(handle,WM_KEYDOWN,(IntPtr)0x87,IntPtr.Zero));//F24
						for(int i=0;i<200 && count==countBefore;i++) {
							await Task.Delay(10);
						}
						Assert.AreEqual(countBefore+1,count,what);
						Assert.AreNotEqual(DateTime.MinValue,Security.DateTimeLastActivity,what);
					}
				});
			}
			finally {
				Security.DateTimeLastActivity=dateTimeBefore;
			}
		}
		#endregion What the stream is told
	}
}
