// The program's own log-off closes the windows (FormOpenDental.CloseOpenForms): what must not stop it. Synthetic data only, no database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class LogOffWindowsTests {
		///<summary>A window that closes by itself while the log-off closes it: the error went through the log-off, and the user stayed signed in.</summary>
		[TestMethod]
		[Timeout(60000)]
		public void AWindowThatIsGoneAlready_DoesNotStopTheLogOff() {
			ApiSendAsyncTests.RunInWindow(async form => {
				Form formGone=new Form();
				formGone.Show(form);
				formGone.Close();
				Form formNeverShown=new Form();
				Form formOpen=new Form();
				formOpen.Show(form);
				await Task.Run(() => {//as the log-off, beside the windows' thread
					FormODBase.DisposeWindow(formGone);
					FormODBase.DisposeWindow(formNeverShown);
					FormODBase.DisposeWindow(formOpen);
				});
				Assert.IsTrue(formOpen.IsDisposed);
				formNeverShown.Dispose();
			});
		}

		private sealed class PlainWindow:FormODBase {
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

		///<summary>A message is open in the window's Load when the log-off comes, and its closing handler says no. The window went, but whoever had opened it waited on, with the main window disabled.</summary>
		[TestMethod]
		[Timeout(60000)]
		[DataRow(false,false)]
		[DataRow(false,true)]
		[DataRow(true,false)]
		public void AWindowThatIsStillOpening_AndDoesNotWantToClose_GivesTheProgramBack(bool isWpf,bool isAsking) {
			bool hasReturned=false;
			int countClosing=0;
			ApiSendAsyncTests.RunInWindow(form => {
				void WhileOpening(Form formOpening) {
					Task task=Task.Run(() => {//as the log-off, beside the windows' thread
						formOpening.Invoke(formOpening.Close);
						FormODBase.DisposeWindow(formOpening);
					});
					Stopwatch stopwatch=Stopwatch.StartNew();
					while(!task.IsCompleted && stopwatch.ElapsedMilliseconds<10000) {//as the loop of the message
						Application.DoEvents();
						Thread.Sleep(10);
					}
					Assert.IsTrue(formOpening.IsDisposed);
				}
				if(isWpf) {
					PlainFrm plainFrm=new PlainFrm();
					plainFrm.Load+=(sender,e) => WhileOpening(Application.OpenForms.OfType<FormFrame>().Last());
					plainFrm.FormClosing+=(sender,e) => {
						countClosing++;
						e.Cancel=true;
					};
					plainFrm.ShowDialog();
				}
				else {
					using PlainWindow plainWindow=new PlainWindow();
					plainWindow.Load+=(sender,e) => WhileOpening(plainWindow);
					plainWindow.FormClosing+=(sender,e) => {
						countClosing++;
						if(isAsking) {
							_=plainWindow.Handle;//as a question with the window as its owner
						}
						e.Cancel=true;
					};
					plainWindow.ShowDialog(form);
				}
				hasReturned=true;
				return Task.CompletedTask;
			});
			Assert.IsTrue(hasReturned);
			Assert.AreEqual(1,countClosing,"Not a second time, on a window that is gone.");
		}
	}
}
