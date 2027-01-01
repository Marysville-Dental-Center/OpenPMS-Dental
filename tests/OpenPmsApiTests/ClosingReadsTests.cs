// CLOSING-READS: setup windows that read their lists as they open or close, with the server away. Opened then, a window stood there half filled, and closing it ended the
// program or saved an empty box; closed then, it stayed open at every try. No database: the lists come from a stand-in. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows.Forms;
using BPROCTests;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness.Api;
using B=OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class ClosingReadsTests {
		private TasksKit _kit=null!;
		private ListsStandIn _listsStandIn=null!;
		private bool _isAway;
		private string _folderReports=null!;

		[TestInitialize]
		public void TestInitialize() {
			ListsStandIn.KeepCaches();
			_folderReports=System.IO.Path.Combine(System.IO.Path.GetTempPath(),"opms-closing-"+Guid.NewGuid().ToString("N"));
			CodeBase.CrashReport.FolderOverride=_folderReports;
			_kit=new TasksKit();
			ListsStandIn listsStandIn=new ListsStandIn();
			_listsStandIn=listsStandIn;
			foreach(string name in new[] { nameof(B.Operatories),nameof(B.AutoCodeItems),nameof(B.AutoCodeConds),nameof(B.Employees),nameof(B.PayPeriods),nameof(B.TimeCardRules),
				nameof(B.ApptViews),nameof(B.ApptViewItems),nameof(B.RequiredFields),nameof(B.PatFieldDefs),nameof(B.Clinics),nameof(B.UserGroups),nameof(B.GroupPermissions),nameof(B.SigButDefs),
				nameof(B.Computers),nameof(B.DiseaseDefs) }) {
				listsStandIn.Add(name,false,name.ToLowerInvariant()+".*");
			}
			listsStandIn.Set(nameof(B.Operatories),new B.Operatory { OperatoryNum=1,OpName="Op 1",Abbrev="1" });
			listsStandIn.FuncAnswer=x => _isAway ? throw new ApiException("getReferenceData",503,"","","The database cannot be reached") : x;
			ApiLists.ListsOverride=new ListsInMemory(listsStandIn,() => null);
			ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.ReferenceData || x==ApiArea.SetupLists;
			ApiRouting.FuncIsRoutedOverride=x => x==ApiArea.SetupLists || x==ApiArea.Appointments || x==ApiArea.TimeClock;
			_isAway=false;
		}

		[TestCleanup]
		public void TestCleanup() {
			ApiRouting.FuncIsReadRoutedOverride=null;
			ApiLists.ListsOverride=null;
			_kit.Dispose();
			ListsStandIn.RestoreCaches();
			CodeBase.CrashReport.FolderOverride=null;
			if(System.IO.Directory.Exists(_folderReports)) {
				System.IO.Directory.Delete(_folderReports,recursive:true);
			}
		}

		private static Form Make(string window) {
			return window switch {
				nameof(FormOperatories) => new FormOperatories(),
				nameof(FormApptViews) => new FormApptViews(),
				nameof(FormRequiredFields) => new FormRequiredFields(),
				nameof(FormScheduledProcesses) => new FormScheduledProcesses(),
				nameof(FormPatFieldDefs) => new FormPatFieldDefs(),
				nameof(FormClinics) => new FormClinics(),
				nameof(FormDashboardWidgetSetup) => new FormDashboardWidgetSetup(),
				nameof(FormMessagingButSetup) => new FormMessagingButSetup(),
				nameof(FormDiseaseDefs) => new FormDiseaseDefs(),
				nameof(FormAutoCodeEdit) => new FormAutoCodeEdit { AutoCodeCur=new B.AutoCode { AutoCodeNum=4,Description="Sample" } },
				_ => new FormTimeCardSetup(),
			};
		}

		///<summary>It says so once and closes. Before, the X met a list that was not there (the program ended), or saved boxes that were never filled.</summary>
		[TestMethod]
		[Timeout(120000)]
		[DataRow(nameof(FormOperatories))]
		[DataRow(nameof(FormAutoCodeEdit))]
		[DataRow(nameof(FormTimeCardSetup))]
		[DataRow(nameof(FormApptViews))]
		[DataRow(nameof(FormRequiredFields))]
		[DataRow(nameof(FormScheduledProcesses))]
		[DataRow(nameof(FormPatFieldDefs))]
		[DataRow(nameof(FormClinics))]
		[DataRow(nameof(FormDashboardWidgetSetup))]
		[DataRow(nameof(FormMessagingButSetup))]
		[DataRow(nameof(FormDiseaseDefs))]
		public void OpenedWithTheServerAway_SaysSo_AndCloses_AndSavesNothing(string window) {
			_isAway=true;
			//The clinics are in memory from the sign-in on; a clinic box reads them by itself as it is shown, which nobody catches or answers here.
			_listsStandIn.Kinds.Keys.Where(x => x!=nameof(B.Clinics) || window==nameof(FormClinics)).ToList().ForEach(x => ListsStandIn.GetClass(x).GetMethod("ClearCache",BindingFlags.Static|BindingFlags.Public)!.Invoke(null,null));//nothing of these lists is in memory yet
			_kit.Server.FuncRaw=x => new FakeRawAnswer { Status=503,ContentType="application/problem+json",
				Body=System.Text.Encoding.UTF8.GetBytes("{\"type\":\"about:blank\",\"title\":\"The database cannot be reached\",\"status\":503}") };
			ApiSendAsyncTests.RunInWindow(form => {
				using Form formShown=Make(window);
				formShown.ShowInTaskbar=false;
				Assert.AreEqual(DialogResult.Cancel,formShown.ShowDialog(form));
				return Task.CompletedTask;
			});
			Assert.AreEqual("This could not be read. Please try again.",string.Join(" | ",_kit.ListShown));
			Assert.AreEqual("",string.Join(" | ",_kit.Server.GetRequests().Where(x => x.Method!="GET").Select(x => x.Method+" "+x.PathAndQuery)));
		}

		///<summary>Its first question comes before most boxes are filled. Left open, Save stored an interval of 0 and no time pattern for the recall type, and then ended the program.</summary>
		[TestMethod]
		[Timeout(120000)]
		public void RecallType_OpenedWithTheServerAway_SaysSo_AndCloses_AndSavesNothing() {
			ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.ReferenceData || x==ApiArea.Recalls;
			_kit.Server.FuncRaw=x => new FakeRawAnswer { Status=503,ContentType="application/problem+json",
				Body=System.Text.Encoding.UTF8.GetBytes("{\"type\":\"about:blank\",\"title\":\"The database cannot be reached\",\"status\":503}") };
			ApiSendAsyncTests.RunInWindow(form => {
				using FormRecallTypeEdit formRecallTypeEdit=new FormRecallTypeEdit { ShowInTaskbar=false,
					RecallTypeCur=new B.RecallType { RecallTypeNum=4,Description="Sample",DefaultInterval=new B.Interval(1,0,6,0),TimePattern="/XX/" } };
				Assert.AreEqual(DialogResult.Cancel,formRecallTypeEdit.ShowDialog(form));
				return Task.CompletedTask;
			});
			Assert.AreEqual("This could not be read. Please try again.",string.Join(" | ",_kit.ListShown));
			Assert.IsFalse(_kit.Server.GetRequests().Any(x => x.PathAndQuery.Contains("/recalltypes",StringComparison.OrdinalIgnoreCase)));
		}

		#region Under every window
		///<summary>A window of the program with nothing in it, never seen.</summary>
		private sealed class PlainWindow:FormODBase {
			public PlainWindow() {
				ShowInTaskbar=false;
				Opacity=0;
				InitializeLayoutManager();
			}
		}

		private static ApiException NotRead(int status) => new ApiException("getReferenceData",status,"","","The list was not read.");

		///<summary>Whatever a window asks for as it closes: without an answer it asks once whether to close all the same. No goes back, and the next try asks again.</summary>
		[TestMethod]
		[Timeout(120000)]
		[DataRow(false,503,0)]
		[DataRow(true,503,0)]
		[DataRow(false,422,409)]
		[DataRow(true,422,409)]
		public void AClosingWithoutAnAnswer_OrRefused_AsksOnce_AndCanBeLeft(bool isModal,int status,int statusSecond) {
			bool isLeaving=false;
			List<string> listMessages=WindowRig.Run(() => {
				using PlainWindow plainWindow=new PlainWindow();
#pragma warning disable WFDEV004//many windows still use it
				plainWindow.Closing+=(sender,e) => throw NotRead(status);
#pragma warning restore WFDEV004
				plainWindow.FormClosing+=(sender,e) => throw NotRead(statusSecond);
				if(isModal) {//its closing comes from the loop of ShowDialog, by another way than Close()
					using System.Windows.Forms.Timer timer=new System.Windows.Forms.Timer { Interval=700 };
					int countTries=0;
					timer.Tick+=(sender,e) => {
						if(Application.OpenForms.Cast<Form>().ToList().Exists(x => x!=plainWindow && x.Modal && x.Visible)) {
							return;//the question still stands: a busy computer
						}
						isLeaving=++countTries>1;
						if(countTries>2) {
							timer.Stop();
							return;
						}
						plainWindow.DialogResult=DialogResult.OK;
					};
					plainWindow.Shown+=(sender,e) => timer.Start();
					Assert.AreEqual(DialogResult.OK,plainWindow.ShowDialog());
					Assert.AreEqual(2,countTries,"No goes back.");
					return;
				}
				plainWindow.Show();
				plainWindow.Close();
				Assert.IsTrue(plainWindow.Visible,"No goes back.");
				isLeaving=true;
				plainWindow.Close();
				Assert.IsFalse(plainWindow.Visible);
			},form => {
				if(form is PlainWindow) {
					return true;
				}
				Button? button=isLeaving ? form.Controls.OfType<Button>().FirstOrDefault(x => x.Text=="&Yes") : null;//the rig presses No
				button?.BeginInvoke(new Action(() => button.PerformClick()));
				return button!=null;
			});
			listMessages.Remove("("+nameof(PlainWindow)+")");//the rig's name for the modal window itself
			Assert.AreEqual(2,listMessages.Count,string.Join(" | ",listMessages));
			Assert.IsTrue(listMessages.All(x => x.Contains("Close it all the same?",StringComparison.Ordinal)),string.Join(" | ",listMessages));
		}

		[TestMethod]
		[Timeout(120000)]
		[DataRow(503)]
		[DataRow(422)]
		public void AtALogOffByTheProgram_NothingIsAsked_AndItsUserIsToldLater(int status) {
			List<string> listMessages=WindowRig.Run(() => {
				using PlainWindow plainWindow=new PlainWindow { Text="Plain Window" };
				plainWindow.FormClosing+=(sender,e) => throw NotRead(status);
				plainWindow.FormClosed+=(sender,e) => throw NotRead(status);
				plainWindow.Show();
				Assert.IsTrue(LogOffL.CloseWindows(true,() => {
					plainWindow.Close();
					return !plainWindow.Visible;
				}));
			},form => form is PlainWindow);
			Assert.AreEqual(0,listMessages.Count,string.Join(" | ",listMessages));
			StringAssert.Contains(LogOffL.TakeWaiting(TasksKit.UserNumMe).Single(),"Plain Window: What this window does as it closes may not be finished.");
		}

		///<summary>The program closes every window by itself, after a fault for example, and ends: what a window said then waited in memory for a sign-in that never came. It is shown before the end, once.</summary>
		[TestMethod]
		[Timeout(120000)]
		public void WhatWaitsAsTheProgramEnds_IsShownOnce() {
			List<string> listTold=new List<string>();
			PatientNoteL.ActionShowOverride=listTold.Add;
			try {
				WindowRig.Run(() => {
					using PlainWindow plainWindow=new PlainWindow { Text="Plain Window" };
					plainWindow.FormClosing+=(sender,e) => throw NotRead(422);
					plainWindow.Show();
					Assert.IsTrue(LogOffL.CloseWindows(true,() => {
						plainWindow.Close();
						return !plainWindow.Visible;
					}));
					Assert.AreEqual(1,LogOffL.CountWaiting());
					PatientNoteL.TellBeforeTheEnd();
					PatientNoteL.TellBeforeTheEnd();
				},form => form is PlainWindow);
			}
			finally {
				PatientNoteL.ActionShowOverride=null;
			}
			StringAssert.Contains(listTold.Single(),"Plain Window: What this window does as it closes may not be finished.");
			Assert.AreEqual(0,LogOffL.CountWaiting());
			string closing=System.IO.File.ReadAllText(System.IO.Path.Combine(FrontDeskTests.FindRoot(),"OpenPmsDental","Main Modules","FormOpenDental.cs"));
			Assert.IsTrue(closing.IndexOf("PatientNoteL.TellUnderWay",StringComparison.Ordinal)>0 && closing.IndexOf("PatientNoteL.TellUnderWay",StringComparison.Ordinal)<closing.IndexOf("PatientNoteL.TellBeforeTheEnd",StringComparison.Ordinal));
		}

		///<summary>What follows a closing (a module that reads again) stopped it half-way: the window stood there, and each X ran everything once more. The program still says what was not finished.</summary>
		[TestMethod]
		[Timeout(120000)]
		[DataRow(503)]
		[DataRow(403)]
		public void WhatFollowsTheClosing_NeverKeepsTheWindow_AndIsSaid(int status) {
			List<Exception> listSaid=new List<Exception>();
			WindowRig.Run(() => {
				System.Threading.ThreadExceptionEventHandler threadExceptionEventHandler=(sender,e) => listSaid.Add(e.Exception);
				Application.ThreadException+=threadExceptionEventHandler;
				try {
					using PlainWindow plainWindow=new PlainWindow();
					plainWindow.FormClosed+=(sender,e) => throw NotRead(status);
					plainWindow.Show();
					plainWindow.Close();
					Assert.IsTrue(plainWindow.IsDisposed);
				}
				finally {
					Application.ThreadException-=threadExceptionEventHandler;
				}
			},form => form is PlainWindow);
			Assert.AreEqual(status,((ApiException)listSaid.Single()).Status);
		}

		///<summary>What the program made of a refusal is asked about in its own words, and the report of it says which window left it to this.</summary>
		[TestMethod]
		[Timeout(120000)]
		public void ARefusalInTheProgramsWords_IsAskedAbout_AndReported() {
			List<string> listMessages=WindowRig.Run(() => {
				using PlainWindow plainWindow=new PlainWindow();
				plainWindow.FormClosing+=(sender,e) => throw new ApplicationException("It is in use.",NotRead(409));
				plainWindow.Show();
				plainWindow.Close();
				Assert.IsTrue(plainWindow.Visible,"No goes back.");
			},form => form is PlainWindow);
			StringAssert.Contains(listMessages.Single(),"It is in use.");
			StringAssert.Contains(System.IO.File.ReadAllText(System.IO.Directory.GetFiles(_folderReports).Single()),"The closing of PlainWindow");
		}

		///<summary>Without a database such a question is refused at each try to close.</summary>
		[TestMethod]
		[Timeout(120000)]
		public void AQuestionForTheDatabase_OnAComputerThatHasNone_IsAskedAbout() {
			List<string> listMessages=WindowRig.Run(() => {
				using PlainWindow plainWindow=new PlainWindow();
				plainWindow.FormClosing+=(sender,e) => throw new DataConnectionBase.NoDatabaseException("SecurityLogs.MakeLogEntry");
				plainWindow.Show();
				plainWindow.Close();
				Assert.IsTrue(plainWindow.Visible,"No goes back.");
			},form => form is PlainWindow);
			StringAssert.Contains(listMessages.Single(),"This can't be done here yet.");
			StringAssert.Contains(listMessages.Single(),"Close it all the same?");
		}

		///<summary>With no answer to a save it may be done: whoever read that it is not would enter it again. A refusal is not done, but what the window saved before it is.</summary>
		[TestMethod]
		[Timeout(120000)]
		[DataRow("createStatement",503,"It may have been done all the same")]
		[DataRow("createStatement",409,"What was not finished is not done.")]
		[DataRow("getReferenceData",503,"What was not finished is not done.")]
		public void TheQuestion_SaysWhetherItMayBeDone(string operationId,int status,string text) {
			List<string> listMessages=WindowRig.Run(() => {
				using PlainWindow plainWindow=new PlainWindow();
				plainWindow.FormClosing+=(sender,e) => throw new ApiException(operationId,status,"","","Not now.");
				plainWindow.Show();
				plainWindow.Close();
			},form => form is PlainWindow);
			StringAssert.Contains(listMessages.Single(),text);
		}

		///<summary>Yes was the answer to the first reason: another one in the same closing is said too, and the window goes.</summary>
		[TestMethod]
		[Timeout(120000)]
		public void AnotherReasonInTheSameClosing_IsSaid() {
			List<string> listMessages=WindowRig.Run(() => {
				using PlainWindow plainWindow=new PlainWindow();
#pragma warning disable WFDEV004//many windows still use it
				plainWindow.Closing+=(sender,e) => throw NotRead(409);
#pragma warning restore WFDEV004
				plainWindow.FormClosing+=(sender,e) => throw new ApiException("setUserOdPrefs",403,"","","Not allowed.");
				plainWindow.Show();
				plainWindow.Close();
				Assert.IsFalse(plainWindow.Visible);
			},form => {
				if(form is PlainWindow) {
					return true;
				}
				Button? button=form.Controls.OfType<Button>().FirstOrDefault(x => x.Text=="&Yes");
				button?.BeginInvoke(new Action(() => button.PerformClick()));
				return button!=null;
			});
			Assert.AreEqual(2,listMessages.Count,string.Join(" | ",listMessages));
			StringAssert.Contains(listMessages[1],"Not allowed.");
			Assert.IsFalse(listMessages[1].Contains("Close it all the same?",StringComparison.Ordinal));
		}

		///<summary>No to a question of the save: the user has answered, and goes on in the window.</summary>
		[TestMethod]
		public void NoToAQuestionOfTheSave_KeepsTheWindow_AndNothingIsSaid() {
			using Form form=new Form();
			System.ComponentModel.CancelEventArgs cancelEventArgs=new System.ComponentModel.CancelEventArgs();
			ClosingWindow.Raise(form,cancelEventArgs,() => throw new OpenPmsDentalBusiness.Api.SetupLists.ApiConfirmDeclinedException(NotRead(409)));
			Assert.IsTrue(cancelEventArgs.Cancel);
			Assert.IsFalse(System.IO.Directory.Exists(_folderReports) && System.IO.Directory.GetFiles(_folderReports).Length>0);
		}

		///<summary>A fault of the program goes on as ever, also with an answer of the API behind it; so does a closing that was stopped already.</summary>
		[TestMethod]
		public void OnlyWhatTheApiSaid_IsAskedAbout() {
			using Form form=new Form();
			foreach(Exception exception in new Exception[] { new InvalidOperationException("A fault."),new NullReferenceException(),new InvalidOperationException("A fault.",NotRead(409)) }) {
				System.ComponentModel.CancelEventArgs cancelEventArgs=new System.ComponentModel.CancelEventArgs();
				Assert.AreSame(exception,Assert.Throws<Exception>(() => ClosingWindow.Raise(form,cancelEventArgs,() => throw exception)));
				Assert.AreSame(exception,Assert.Throws<Exception>(() => ClosingWindow.RaiseClosed(form,EventArgs.Empty,() => throw exception)));
			}
			Assert.Throws<ApiException>(() => ClosingWindow.Raise(form,new System.ComponentModel.CancelEventArgs(cancel:true),() => throw NotRead(503)));
			Assert.Throws<ApiException>(() => ClosingWindow.Raise(form,new System.ComponentModel.CancelEventArgs(cancel:true),() => throw NotRead(422)));
		}
		#endregion Under every window

		///<summary>The overtime rules are read once more as it closes. Without them nobody could leave the window.</summary>
		[TestMethod]
		[Timeout(120000)]
		public void TimeCardSetup_CanBeLeft_WithTheServerAway() {
			B.Prefs.UpdateValueForKey(new B.Pref { PrefName=nameof(B.PrefName.ADPCompanyCode),ValueString="AB1" });//the stand-in's "0" is refused, with a message box
			ApiSendAsyncTests.RunInWindow(form => {
				using FormTimeCardSetup formTimeCardSetup=new FormTimeCardSetup { ShowInTaskbar=false,Opacity=0 };
				formTimeCardSetup.Show(form);
				Assert.IsTrue(formTimeCardSetup.Visible);
				_isAway=true;
				formTimeCardSetup.Close();
				Assert.IsFalse(formTimeCardSetup.Visible);
				return Task.CompletedTask;
			});
			Assert.AreEqual("",string.Join(" | ",_kit.ListShown));
		}

		///<summary>What has to be corrected held the window open. The program's own log-off closed the message and the window after a moment, and nobody heard of it: now it asks nothing, and its user reads it at the next sign-in.</summary>
		[TestMethod]
		[Timeout(120000)]
		public void TimeCardSetup_WithSomethingToCorrect_ClosesAsTheProgramLogsOff_AndItsUserIsToldLater() {
			_listsStandIn.Set(nameof(B.TimeCardRules),new B.TimeCardRule { TimeCardRuleNum=1,BeforeTimeOfDay=TimeSpan.FromHours(8),OverHoursPerDay=TimeSpan.FromHours(8) });
			List<string> listTold=new List<string>();
			PatientNoteL.ActionShowOverride=listTold.Add;
			try {
				ApiSendAsyncTests.RunInWindow(form => {
					using FormTimeCardSetup formTimeCardSetup=new FormTimeCardSetup { ShowInTaskbar=false,Opacity=0 };
					formTimeCardSetup.Show(form);
					((Control)typeof(FormTimeCardSetup).GetField("textADPCompanyCode",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(formTimeCardSetup)!).Text="12-4";
					Assert.IsTrue(LogOffL.CloseWindows(true,() => {
						formTimeCardSetup.Close();
						return !formTimeCardSetup.Visible;
					}));
					Assert.AreEqual(0,listTold.Count);
					PatientNoteL.TellWaiting();
					return Task.CompletedTask;
				});
			}
			finally {
				PatientNoteL.ActionShowOverride=null;
			}
			string told=string.Join(" | ",listTold);
			StringAssert.Contains(told,"Both a time of day rule and an over hours per day rule found.");
			StringAssert.Contains(told,"ADP Company Code must be two or three alpha-numeric characters.");
			Assert.AreEqual("",string.Join(" | ",_kit.ListShown));
		}
	}
}
