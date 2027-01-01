// HALF-FILLED (docs/port-notes/TYPED-TEXT.md): a window whose Load gets no answer closes, whichever way it was opened; every other failure is seen as before. No database. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness.Api;
using B=OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class OpeningWindowTests {
		private sealed class PlainWindow:FormODBase {
			public bool IsKept;
			protected override bool IsKeptWithoutAnswer => IsKept;

			public PlainWindow() {
				ShowInTaskbar=false;
				Opacity=0;
				InitializeLayoutManager();
			}
		}

		private sealed class PlainFrm:FrmODBase {
			public PlainFrm() {
				Width=400;
				Height=200;
				Content=new System.Windows.Controls.Grid();
			}
		}

		private static ApiException NotRead(int status) => new ApiException("getPatient",status,"","","It was not read.");

		///<summary>Runs func on a window's thread, and returns what the program would have said (ProgramEntry).</summary>
		private static List<Exception> RunNoting(Action<Form> action,Func<Task>? funcAfter=null) {
			List<Exception> listSaid=new List<Exception>();
			ApiSendAsyncTests.RunInWindow(async form => {
				Application.ThreadException+=(sender,e) => listSaid.Add(e.Exception);//of this thread, which ends with the test
				action(form);
				if(funcAfter!=null) {
					await funcAfter();
				}
			});
			return listSaid;
		}

		///<summary>No answer, a server's failure and an ended sign-in. The handlers of its closing run once, as with the X.</summary>
		[TestMethod]
		[Timeout(120000)]
		[DataRow(0)]
		[DataRow(401)]
		[DataRow(503)]
		public void ShownModal_WithoutAnAnswer_IsSaid_AndCloses(int status) {
			int countClosing=0;
			List<Exception> listSaid=RunNoting(form => {
				using PlainWindow plainWindow=new PlainWindow();
				plainWindow.Load+=(sender,e) => throw NotRead(status);
				plainWindow.FormClosing+=(sender,e) => countClosing++;
				Assert.AreEqual(DialogResult.Cancel,plainWindow.ShowDialog(form));
			});
			Assert.AreEqual(status,((ApiException)listSaid.Single()).Status);
			Assert.AreEqual(1,countClosing);
		}

		[TestMethod]
		[Timeout(120000)]
		public void ShownBesideTheProgram_WithoutAnAnswer_IsSaid_AndCloses() {
			PlainWindow? plainWindow=null;
			List<Exception> listSaid=RunNoting(form => {
				plainWindow=new PlainWindow();
				plainWindow.Load+=(sender,e) => throw NotRead(503);
				plainWindow.Show();
				Assert.IsFalse(plainWindow.IsDisposed,"Not within its own Load.");
			},async () => {
				await Task.Delay(200);
				Assert.IsTrue(plainWindow!.IsDisposed);
				Assert.AreEqual(DialogResult.Cancel,plainWindow.DialogResult);
			});
			Assert.HasCount(1,listSaid);
		}

		[TestMethod]
		[Timeout(120000)]
		[DataRow(true)]
		[DataRow(false)]
		public void AWpfWindow_WithoutAnAnswer_IsSaid_AndCloses(bool isModal) {
			bool isClosed=false;
			List<Exception> listSaid=RunNoting(form => {
				PlainFrm plainFrm=new PlainFrm();
				plainFrm.Load+=(sender,e) => throw NotRead(503);
				plainFrm.FormClosed+=(sender,e) => isClosed=true;
				if(isModal) {
					Assert.IsFalse(plainFrm.ShowDialog());
					Assert.IsTrue(isClosed);
				}
				else {
					plainFrm.Show();
				}
			},async () => await Task.Delay(200));
			Assert.IsTrue(isClosed);
			Assert.HasCount(1,listSaid);
		}

		///<summary>A refusal, an answer that cannot be used and a fault of the program: said, and the window stays. So does one that is kept, and one without any failure, of which nothing is said.</summary>
		[TestMethod]
		[Timeout(120000)]
		[DataRow(403,false)]
		[DataRow(404,false)]
		[DataRow(200,false)]
		[DataRow(-1,false)]
		[DataRow(503,true)]
		[DataRow(-2,false)]
		public void EverythingElse_IsAsBefore(int status,bool isKept) {
			List<Exception> listSaid=RunNoting(form => {
				using PlainWindow plainWindow=new PlainWindow { IsKept=isKept };
				plainWindow.Load+=(sender,e) => {
					if(status!=-2) {
						throw status==-1 ? (Exception)new InvalidOperationException("A fault.") : NotRead(status);
					}
				};
				using System.Windows.Forms.Timer timer=new System.Windows.Forms.Timer { Interval=300 };//a stopped Load raises no Shown
				timer.Tick+=(sender,e) => {
					timer.Stop();
					plainWindow.DialogResult=DialogResult.OK;//it stands there
				};
				timer.Start();
				Assert.AreEqual(DialogResult.OK,plainWindow.ShowDialog(form));
			});
			Assert.HasCount(status==-2 ? 0 : 1,listSaid);
		}

		///<summary>A window that has shown one of its own before the failure, such as a message: that one is closed by then, and the window closes after it.</summary>
		[TestMethod]
		[Timeout(120000)]
		public void AFailureAfterAMessageOfTheWindow_ClosesIt() {
			List<Exception> listSaid=RunNoting(form => {
				using PlainWindow plainWindow=new PlainWindow();
				plainWindow.Load+=(sender,e) => {
					using PlainWindow plainWindowMessage=new PlainWindow();
					plainWindowMessage.Shown+=(senderShown,eShown) => plainWindowMessage.DialogResult=DialogResult.OK;
					Assert.AreEqual(DialogResult.OK,plainWindowMessage.ShowDialog(plainWindow));
					throw NotRead(503);
				};
				Assert.AreEqual(DialogResult.Cancel,plainWindow.ShowDialog(form));
			});
			Assert.HasCount(1,listSaid);
		}

		///<summary>A window that another one opens in its Load, and that gets no answer: it alone closes, and the one behind it goes on.</summary>
		[TestMethod]
		[Timeout(120000)]
		public void AWindowOpenedInTheLoadOfAnother_ClosesAlone() {
			DialogResult dialogResultInner=DialogResult.None;
			List<Exception> listSaid=RunNoting(form => {
				using PlainWindow plainWindow=new PlainWindow();
				plainWindow.Load+=(sender,e) => {
					using PlainWindow plainWindowInner=new PlainWindow();
					plainWindowInner.Load+=(senderInner,eInner) => throw NotRead(503);
					dialogResultInner=plainWindowInner.ShowDialog(plainWindow);
				};
				plainWindow.Shown+=(sender,e) => plainWindow.DialogResult=DialogResult.OK;//its Load came to its end
				Assert.AreEqual(DialogResult.OK,plainWindow.ShowDialog(form));
			});
			Assert.AreEqual(DialogResult.Cancel,dialogResultInner);
			Assert.HasCount(1,listSaid);
		}

		///<summary>Closing is tried once. A handler that says no keeps the window, as with the X, and so does one that fails, which is said too. Nothing in it can be reached then but the X.</summary>
		[TestMethod]
		[Timeout(120000)]
		[DataRow(true,true)]
		[DataRow(true,false)]
		[DataRow(false,true)]
		[DataRow(false,false)]
		public void AClosingHandlerThatSaysNoOrFails_IsAskedOnce(bool isModal,bool isFailing) {
			int countClosing=0;
			bool isAtEnd=false;
			PlainWindow? plainWindow=null;
			List<Exception> listSaid=RunNoting(form => {
				plainWindow=new PlainWindow();
				plainWindow.Load+=(sender,e) => throw NotRead(503);
				plainWindow.FormClosing+=(sender,e) => {
					if(isAtEnd) {
						return;
					}
					countClosing++;
					if(isFailing) {
						throw new InvalidOperationException("A fault.");
					}
					e.Cancel=true;
				};
				if(!isModal) {
					plainWindow.Show();
					return;
				}
				using System.Windows.Forms.Timer timer=new System.Windows.Forms.Timer { Interval=300 };
				timer.Tick+=(sender,e) => {
					isAtEnd=true;
					plainWindow.DialogResult=DialogResult.OK;//it stands there
				};
				timer.Start();
				Assert.AreEqual(DialogResult.OK,plainWindow.ShowDialog(form));
			},async () => {
				await Task.Delay(300);
				Assert.AreEqual(isModal,!plainWindow!.Visible);
				Assert.IsFalse(plainWindow.PanelClient.Enabled);
				Assert.IsTrue(plainWindow.PanelBorders.Enabled,"The X.");
				isAtEnd=true;
				plainWindow.Dispose();
			});
			Assert.AreEqual(1,countClosing);
			Assert.HasCount(isFailing ? 2 : 1,listSaid);
		}

		///<summary>The same for a WPF window, and nothing is disabled in one that was filled.</summary>
		[TestMethod]
		[Timeout(120000)]
		[DataRow(true)]
		[DataRow(false)]
		public void AWpfWindowThatStays_HasItsContentDisabled(bool isUnanswered) {
			bool? isEnabled=null;
			bool? isBordersEnabled=null;
			RunNoting(form => {
				PlainFrm plainFrm=new PlainFrm();
				bool isAtEnd=false;
				plainFrm.Load+=(sender,e) => {
					if(isUnanswered) {
						throw NotRead(503);
					}
				};
				plainFrm.FormClosing+=(sender,e) => e.Cancel=!isAtEnd;
				using System.Windows.Forms.Timer timer=new System.Windows.Forms.Timer { Interval=300 };
				timer.Tick+=(sender,e) => {
					timer.Stop();
					FormFrame formFrame=(FormFrame)typeof(FrmODBase).GetField("_formFrame",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic
						|System.Reflection.BindingFlags.Public)!.GetValue(plainFrm)!;
					isEnabled=formFrame.ElementHostUI.Enabled;
					isBordersEnabled=formFrame.PanelBorders.Enabled;
					isAtEnd=true;
					formFrame.DialogResult=DialogResult.Cancel;
				};
				timer.Start();
				plainFrm.ShowDialog();
			});
			Assert.AreEqual(!isUnanswered,isEnabled);
			Assert.IsTrue(isBordersEnabled);
		}

		///<summary>One picture that is locked or broken is answered with store_unavailable each time: the window opens as before, or it could never be opened to take the picture away. The other codes of 503 pass.</summary>
		[TestMethod]
		[Timeout(120000)]
		[DataRow("store_unavailable",true)]
		[DataRow("database_unavailable",false)]
		[DataRow("busy",false)]
		public void AFileThatIsNotGiven_LeavesTheWindowOpen(string code,bool isOpen) {
			List<Exception> listSaid=RunNoting(form => {
				using PlainWindow plainWindow=new PlainWindow();
				plainWindow.Load+=(sender,e) => throw new ApiException("getPracticeFile",503,code,"","It was not read.");
				using System.Windows.Forms.Timer timer=new System.Windows.Forms.Timer { Interval=300 };
				timer.Tick+=(sender,e) => {
					timer.Stop();
					plainWindow.DialogResult=DialogResult.OK;//it stands there
				};
				timer.Start();
				Assert.AreEqual(isOpen ? DialogResult.OK : DialogResult.Cancel,plainWindow.ShowDialog(form));
			});
			Assert.HasCount(1,listSaid);
		}

		///<summary>What it decided itself before the failure stays.</summary>
		[TestMethod]
		[Timeout(120000)]
		public void AResultThatTheWindowGaveItself_Stays() {
			RunNoting(form => {
				using PlainWindow plainWindow=new PlainWindow();
				plainWindow.Load+=(sender,e) => {
					plainWindow.DialogResult=DialogResult.No;
					throw NotRead(503);
				};
				Assert.AreEqual(DialogResult.No,plainWindow.ShowDialog(form));
			});
		}

		///<summary>A sheet whose pictures get no answer had no signature boxes, and a signed one was not locked: it closes, at the kiosk too, where the kiosk's own window stays behind it.</summary>
		[TestMethod]
		[Timeout(120000)]
		public void ASheet_IsNotKept_TheKioskIs() {
			System.Reflection.PropertyInfo propertyInfo=typeof(FormODBase).GetProperty("IsKeptWithoutAnswer",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!;
			RunNoting(form => {
				using FormSheetFillEdit formSheetFillEdit=new FormSheetFillEdit();
				using FormTerminal formTerminal=new FormTerminal();
				Assert.AreEqual(false,propertyInfo.GetValue(formSheetFillEdit));
				Assert.AreEqual(true,propertyInfo.GetValue(formTerminal));
			});
		}

		///<summary>The log-off waits for a window that is just opening. One whose Load failed is never shown: the wait ends all the same, and the window can be closed; for a closed one it doesn't wait.</summary>
		[TestMethod]
		[Timeout(120000)]
		public void TheLogOff_DoesNotWaitForever_ForAWindowThatIsNeverShown() {
			RunNoting(form => {
				using PlainWindow plainWindow=new PlainWindow { IsKept=true };
				plainWindow.Load+=(sender,e) => throw NotRead(503);
				plainWindow.Show();
				Application.DoEvents();
				Assert.IsFalse(plainWindow.HasShown);
				System.Diagnostics.Stopwatch stopwatch=System.Diagnostics.Stopwatch.StartNew();
				FormODBase.WaitUntilShown(plainWindow,500);
				Assert.IsTrue(stopwatch.ElapsedMilliseconds>=500 && stopwatch.ElapsedMilliseconds<20000,stopwatch.ElapsedMilliseconds.ToString());
				plainWindow.Close();
				Assert.IsTrue(FormODBase.IsDisposedOrClosed(plainWindow));
				using PlainWindow plainWindowShown=new PlainWindow();
				plainWindowShown.Show();
				Application.DoEvents();
				Assert.IsTrue(plainWindowShown.HasShown);
				stopwatch.Restart();
				FormODBase.WaitUntilShown(plainWindow,60000);
				FormODBase.WaitUntilShown(plainWindowShown,60000);
				Assert.IsTrue(stopwatch.ElapsedMilliseconds<30000,stopwatch.ElapsedMilliseconds.ToString());
			});
		}

		///<summary>A window that is filled when its answer has come, and whose filling asks for more. It counts as not filled before its closing handlers run.</summary>
		[TestMethod]
		[Timeout(120000)]
		[DataRow(true)]
		[DataRow(false)]
		public void FilledLater_WithoutAnAnswer_CountsAsNotFilled_AndCloses(bool isModal) {
			bool isFilled=false;
			List<bool> listFilledAtClosing=new List<bool>();
			PlainWindow? plainWindow=null;
			List<Exception> listSaid=RunNoting(form => {
				plainWindow=new PlainWindow();
				plainWindow.Shown+=(sender,e) => OpeningWindow.Fill(plainWindow,() => {
					isFilled=true;
					throw NotRead(503);
				},() => isFilled=false);
				plainWindow.FormClosing+=(sender,e) => listFilledAtClosing.Add(isFilled);
				if(isModal) {
					Assert.AreEqual(DialogResult.Cancel,plainWindow.ShowDialog(form));
				}
				else {
					plainWindow.Show();
				}
			},async () => {
				await Task.Delay(300);
				Assert.IsFalse(plainWindow!.Visible);
				plainWindow.Dispose();
			});
			Assert.AreEqual(503,((ApiException)listSaid.Single()).Status);
			Assert.IsFalse(listFilledAtClosing.Single());
		}

		///<summary>Filled to its end, refused, or with a fault of the program: as without it. The failure goes on to whoever called.</summary>
		[TestMethod]
		[DataRow(-2)]
		[DataRow(403)]
		[DataRow(-1)]
		public void FilledLater_EverythingElse_IsAsBefore(int status) {
			int countNotFilled=0;
			RunNoting(form => {
				using PlainWindow plainWindow=new PlainWindow();
				Exception? exception=null;
				try {
					OpeningWindow.Fill(plainWindow,() => {
						if(status!=-2) {
							throw status==-1 ? (Exception)new InvalidOperationException("A fault.") : NotRead(status);
						}
					},() => countNotFilled++);
				}
				catch(Exception ex) {
					exception=ex;
				}
				Assert.AreEqual(status==-2 ? null : status==-1 ? typeof(InvalidOperationException) : typeof(ApiException),exception?.GetType());
				Assert.AreEqual(DialogResult.None,plainWindow.DialogResult);
			});
			Assert.AreEqual(0,countNotFilled);
		}

		///<summary>ApiWindowRead takes the cover away before it fills the window: without the second answer nothing in it can be reached, and it closes.</summary>
		[TestMethod]
		[Timeout(120000)]
		[DataRow(true)]
		[DataRow(false)]
		public void AWindowOfOneAnswer_WhoseFillingGetsNone_Closes(bool isAnswered) {
			using TasksKit tasksKit=new TasksKit();
			bool isEnabledAtClosing=false;
			string answer="";
			List<Exception> listSaid=RunNoting(form => {
				System.Threading.Thread.CurrentThread.CurrentCulture=new System.Globalization.CultureInfo("en-US");
				using PlainWindow plainWindow=new PlainWindow();
				using System.Windows.Forms.Button button=new System.Windows.Forms.Button { Name="butSave" };
				plainWindow.Load+=(sender,e) => {
					plainWindow.GetLayoutManager().Add(button,plainWindow.PanelClient??(Control)plainWindow);
					ApiWindowRead.Open(plainWindow,plainWindow.GetLayoutManager(),() => "an answer",x => {
						answer=x;
						if(!isAnswered) {
							throw NotRead(503);
						}
						plainWindow.DialogResult=DialogResult.OK;
					},x => throw x);
				};
				plainWindow.FormClosing+=(sender,e) => isEnabledAtClosing=button.Enabled;
				Assert.AreEqual(isAnswered ? DialogResult.OK : DialogResult.Cancel,plainWindow.ShowDialog(form));
			});
			Assert.AreEqual("an answer",answer);
			Assert.AreEqual(isAnswered,isEnabledAtClosing);
			Assert.HasCount(isAnswered ? 0 : 1,listSaid);
		}

		///<summary>Two that stored empty boxes: a patient's medication, and the text of an auto note. They close, and nothing is sent.</summary>
		[TestMethod]
		[Timeout(120000)]
		[DataRow(true)]
		[DataRow(false)]
		public void AWindowOfTheProgram_ClosesAndSavesNothing(bool isMedication) {
			using TasksKit tasksKit=new TasksKit();
			ApiRouting.FuncIsReadRoutedOverride=x => x==(isMedication ? ApiArea.Clinical : ApiArea.SetupLists);
			try {
				tasksKit.Server.FuncRaw=x => new FakeRawAnswer { Status=503,ContentType="application/problem+json",
					Body=System.Text.Encoding.UTF8.GetBytes("{\"type\":\"about:blank\",\"title\":\"The database cannot be reached\",\"status\":503}") };
				List<Exception> listSaid=RunNoting(form => {
					System.Threading.Thread.CurrentThread.CurrentCulture=new System.Globalization.CultureInfo("en-US");
					using Form formShown=isMedication ? (Form)new FormMedPat { MedicationPatCur=new B.MedicationPat { MedicationPatNum=3,PatNum=5,RxCui=161,PatNote="Sample" } }
						: new FormAutoNoteEdit { AutoNoteCur=new B.AutoNote { AutoNoteNum=3,AutoNoteName="Sample",MainText="The text of the note" } };
					formShown.ShowInTaskbar=false;
					Assert.AreEqual(DialogResult.Cancel,formShown.ShowDialog(form));
				});
				Assert.AreEqual(1,listSaid.Count+tasksKit.ListShown.Count,"Said once, by the window itself or for it: "+string.Join(" | ",listSaid.Select(x => x.Message).Concat(tasksKit.ListShown)));
				Assert.AreEqual(0,tasksKit.Server.GetRequests().Count(x => x.Method!="GET"));
			}
			finally {
				ApiRouting.FuncIsReadRoutedOverride=null;
			}
		}
	}
}
