// A button that is clicked by a key (ALT and its letter, or Enter for the window's default button) takes the focus first, so that the box or the grid's cell somebody still types in is taken over as with the
// mouse. Real key messages, windows of the test alone, no database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;
using BPROCTests;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental.UI;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class AccessKeyTests {
		private const int WM_KEYDOWN=0x0100;
		private const int WM_CHAR=0x0102;
		private const int WM_SYSCHAR=0x0106;
		private const uint GW_CHILD=5;

		[DllImport("user32.dll",EntryPoint="PostMessageW")]
		private static extern bool PostMessage(IntPtr hWnd,int msg,IntPtr wParam,IntPtr lParam);

		[DllImport("user32.dll")]
		private static extern IntPtr GetWindow(IntPtr hWnd,uint cmd);

		[DllImport("user32.dll")]
		private static extern IntPtr GetFocus();

		///<summary>ALT and the letter, as Windows sends it to the control that has the focus.</summary>
		internal static void PressAlt(Control control,char letter) {
			Assert.IsTrue(PostMessage(control.Handle,WM_SYSCHAR,new IntPtr(letter),new IntPtr(0x20000001)));
		}

		private static void Press(Control control,Keys keys) {
			Assert.IsTrue(PostMessage(control.Handle,WM_KEYDOWN,new IntPtr((int)keys),new IntPtr(1)));
		}

		private static void Pump() {
			DateTime dateTimeEnd=DateTime.Now.AddMilliseconds(200);
			while(DateTime.Now<dateTimeEnd) {
				Application.DoEvents();
				Thread.Sleep(5);
			}
		}

		///<summary>A window with a box, Save as its default button and Cancel, and what happened in it.</summary>
		private sealed class KeyWindow:IDisposable {
			public readonly Form Form=new Form { StartPosition=FormStartPosition.Manual,Location=new Point(-6000,0),ShowInTaskbar=false,Size=new Size(500,400) };
			public readonly System.Windows.Forms.TextBox Box=new System.Windows.Forms.TextBox { Text="5.21" };
			public readonly OpenPmsDental.UI.Button ButSave=new OpenPmsDental.UI.Button { Text="&Save",Location=new Point(0,300),Size=new Size(75,24) };
			public readonly OpenPmsDental.UI.Button ButCancel=new OpenPmsDental.UI.Button { Text="&Cancel",Location=new Point(100,300),Size=new Size(75,24) };
			public readonly List<string> ListDone=new List<string>();

			public KeyWindow() {
				Form.Controls.Add(Box);
				Form.Controls.Add(ButSave);
				Form.Controls.Add(ButCancel);
				Form.AcceptButton=ButSave;
				Form.CancelButton=ButCancel;
				Box.Leave+=(sender,e) => ListDone.Add("left "+Box.Text);
				ButSave.Click+=(sender,e) => ListDone.Add("saved");
				ButCancel.Click+=(sender,e) => ListDone.Add("cancelled");
			}

			public void Show(Control? controlFocused=null) {
				Form.Show();
				(controlFocused??Box).Focus();
				Pump();
			}

			public string TakeDone() {
				string done=string.Join(", ",ListDone);
				ListDone.Clear();
				return done;
			}

			public void Dispose() {
				Form.Dispose();
			}
		}

		[TestMethod]
		[Timeout(60000)]
		public void AltAndTheLetter_LeavesTheBoxFirst_Once() {
			WindowRig.Run(() => {
				using KeyWindow keyWindow=new KeyWindow();
				keyWindow.Show();
				keyWindow.Box.Text="7.21";
				PressAlt(keyWindow.Box,'s');
				Pump();
				Assert.AreEqual("left 7.21, saved",keyWindow.TakeDone());
			});
		}

		///<summary>A save that is refused leaves the window open: the cursor is in the box again, and a letter is typed, not taken for a button's (D would delete).</summary>
		[TestMethod]
		[Timeout(60000)]
		public void AfterARefusedSave_TypingGoesOnInTheBox() {
			WindowRig.Run(() => {
				using KeyWindow keyWindow=new KeyWindow();
				OpenPmsDental.UI.Button butDelete=new OpenPmsDental.UI.Button { Text="&Delete",Location=new Point(200,300),Size=new Size(75,24) };
				butDelete.Click+=(sender,e) => keyWindow.ListDone.Add("deleted");
				keyWindow.Form.Controls.Add(butDelete);
				keyWindow.Show();
				keyWindow.Box.Text="Smith";
				keyWindow.Box.Select(5,0);
				PressAlt(keyWindow.Box,'s');
				Pump();
				Assert.AreEqual("left Smith, saved",keyWindow.TakeDone());
				Assert.IsTrue(keyWindow.Box.Focused);
				Assert.IsTrue(PostMessage(GetFocus(),WM_CHAR,new IntPtr('d'),new IntPtr(1)));
				Pump();
				Assert.AreEqual("Smithd",keyWindow.Box.Text);
				Assert.AreEqual("",keyWindow.TakeDone());
			});
		}

		///<summary>Two buttons with one letter: Windows Forms looks for the letter from the focus on, and found the other one with the second press.</summary>
		[TestMethod]
		[Timeout(60000)]
		public void TwoButtonsWithOneLetter_TheSameOneIsClickedTwice() {
			WindowRig.Run(() => {
				using KeyWindow keyWindow=new KeyWindow();
				foreach(string name in new[] { "Down","Delete" }) {
					OpenPmsDental.UI.Button button=new OpenPmsDental.UI.Button { Text="&"+name,Location=new Point(200,name=="Down" ? 270 : 300),Size=new Size(75,24) };
					button.Click+=(sender,e) => keyWindow.ListDone.Add(name);
					keyWindow.Form.Controls.Add(button);
				}
				keyWindow.Show();
				for(int i=0;i<2;i++) {
					Assert.IsTrue(PostMessage(GetFocus(),WM_SYSCHAR,new IntPtr('d'),new IntPtr(0x20000001)));
					Pump();
				}
				Assert.AreEqual("left 5.21, Down, left 5.21, Down",keyWindow.TakeDone());
			});
		}

		///<summary>And the focus is in the box again when the window stays open, as after a wrong password.</summary>
		[TestMethod]
		[Timeout(60000)]
		public void Enter_LeavesTheBoxFirst_AndTypingGoesOnThereWhenTheWindowStays() {
			WindowRig.Run(() => {
				using KeyWindow keyWindow=new KeyWindow();
				keyWindow.Show();
				keyWindow.Box.Text="7.21";
				Press(keyWindow.Box,Keys.Enter);
				Pump();
				Assert.AreEqual("left 7.21, saved",keyWindow.TakeDone());
				Assert.IsTrue(keyWindow.Box.Focused);
				keyWindow.Box.Select(2,0);
				keyWindow.Box.Enter+=(sender,e) => keyWindow.Box.SelectAll();//as the filter of the task lists does
				Press(keyWindow.Box,Keys.Enter);
				Pump();
				Assert.AreEqual("left 7.21, saved",keyWindow.TakeDone());
				Assert.AreEqual((2,0),(keyWindow.Box.SelectionStart,keyWindow.Box.SelectionLength),"The cursor stays where it was.");
				Press(keyWindow.Box,Keys.Escape);
				Pump();
				Assert.AreEqual("cancelled",keyWindow.TakeDone(),"Escape takes nothing over.");
			});
		}

		///<summary>The same in a list with a box to type in, which selects its text as it gets the focus.</summary>
		[TestMethod]
		[Timeout(60000)]
		public void Enter_InAListToTypeIn_KeepsTheCursor() {
			WindowRig.Run(() => {
				using KeyWindow keyWindow=new KeyWindow();
				System.Windows.Forms.ComboBox comboBox=new System.Windows.Forms.ComboBox { Location=new Point(0,50),Text="9:00" };
				keyWindow.Form.Controls.Add(comboBox);
				keyWindow.Show(comboBox);
				keyWindow.TakeDone();
				comboBox.Select(1,0);
				Assert.IsTrue(PostMessage(GetWindow(comboBox.Handle,GW_CHILD),WM_KEYDOWN,new IntPtr((int)Keys.Enter),new IntPtr(1)));
				Pump();
				Assert.AreEqual("saved",keyWindow.TakeDone());
				Assert.IsTrue(comboBox.ContainsFocus);
				Assert.AreEqual((1,0),(comboBox.SelectionStart,comboBox.SelectionLength));
			});
		}

		///<summary>A click that the program makes itself, while another window of it is the active one.</summary>
		[TestMethod]
		[Timeout(60000)]
		public void WhileAnotherWindowIsActive_TheClickCounts() {
			WindowRig.Run(() => {
				using KeyWindow keyWindow=new KeyWindow();
				keyWindow.Show();
				using KeyWindow keyWindowOther=new KeyWindow();
				keyWindowOther.Show();
				Assert.IsFalse(keyWindow.Box.Focused);
				keyWindow.TakeDone();
				((IButtonControl)keyWindow.ButSave).PerformClick();
				StringAssert.EndsWith(keyWindow.TakeDone(),"saved");
			});
		}

		///<summary>A box that doesn't let go (its own check says no) is asked once, and nothing is saved.</summary>
		[TestMethod]
		[Timeout(60000)]
		public void TheBoxKeepsTheFocus_NothingIsSaved() {
			WindowRig.Run(() => {
				using KeyWindow keyWindow=new KeyWindow();
				bool isRefused=true;
				keyWindow.Box.Validating+=(sender,e) => {
					keyWindow.ListDone.Add("checked");
					e.Cancel=isRefused;
				};
				keyWindow.Show();
				PressAlt(keyWindow.Box,'s');
				Pump();
				Assert.AreEqual("left 5.21, checked",keyWindow.TakeDone());
				Assert.IsTrue(keyWindow.Box.Focused);
				isRefused=false;
				PressAlt(keyWindow.Box,'s');
				Pump();
				Assert.AreEqual("left 5.21, checked, saved",keyWindow.TakeDone());
			});
		}

		///<summary>What is typed is wrong and a message says so: it is read first, and the cursor is in the box again. The next press saves, also when the message comes every time (a warning).</summary>
		[TestMethod]
		[Timeout(60000)]
		public void AMessageAsTheBoxIsLeft_NothingIsSavedByThatPress() {
			List<string> listMessages=WindowRig.Run(() => {
				using KeyWindow keyWindow=new KeyWindow();
				keyWindow.Box.Leave+=(sender,e) => {
					using Form form=new Form { StartPosition=FormStartPosition.Manual,Location=new Point(-6000,500),ShowInTaskbar=false };
					form.Controls.Add(new System.Windows.Forms.Label { Text="Not a number." });
					form.ShowDialog();//the rig closes it
				};
				keyWindow.Show();
				PressAlt(keyWindow.Box,'s');
				Pump();
				Assert.AreEqual("left 5.21",keyWindow.TakeDone());
				Assert.IsTrue(keyWindow.Box.Focused);
				PressAlt(keyWindow.Box,'s');
				Pump();
				Assert.AreEqual("left 5.21, saved",keyWindow.TakeDone());
				keyWindow.Box.Text="7.21";//typed since: the message is read again
				PressAlt(keyWindow.Box,'s');
				Pump();
				Assert.AreEqual("left 7.21",keyWindow.TakeDone());
			});
			CollectionAssert.AreEqual(new[] { "Not a number.","Not a number.","Not a number." },listMessages);
		}

		///<summary>A click that fills the grid anew: another row stands there now, and its cell stays closed. Opening one can enter something by itself.</summary>
		[TestMethod]
		[Timeout(60000)]
		public void AClickThatFillsTheGridAnew_OpensNoCell() {
			WindowRig.Run(() => {
				using KeyWindow keyWindow=new KeyWindow();
				GridOD gridOD=new GridOD { SelectionMode=GridSelectionMode.OneCell,Location=new Point(0,50),Size=new Size(300,200) };
				keyWindow.Form.Controls.Add(gridOD);
				void Fill() {
					gridOD.BeginUpdate();
					gridOD.Columns.Clear();
					gridOD.Columns.Add(new GridColumn("Amount",100,true));
					gridOD.ListGridRows.Clear();
					GridRow gridRow=new GridRow();
					gridRow.Cells.Add("5.21");
					gridOD.ListGridRows.Add(gridRow);
					gridOD.EndUpdate();
				}
				Fill();
				keyWindow.ButSave.Click+=(sender,e) => Fill();
				keyWindow.Show(gridOD);
				gridOD.SetSelected(new Point(0,0));
				Pump();
				keyWindow.TakeDone();
				gridOD.CellEnter+=(sender,e) => keyWindow.ListDone.Add("cell opened");
				PressAlt(WindowRig.Get<TextBoxBase>(gridOD,"textEdit"),'s');
				Pump();
				Assert.AreEqual("saved",keyWindow.TakeDone());
				Assert.IsFalse(keyWindow.ButSave.Focused);
			});
		}

		///<summary>A list that is filled anew as a cell is left (Supplies, Count Supplies) can have another item in that place: the box is opened for the same item where it stands now, or not at all.</summary>
		[TestMethod]
		[Timeout(60000)]
		[DataRow(true)]
		[DataRow(false)]
		public void LeavingTheCellFillsTheGridAnew_OnlyTheSameItemIsOpenedAgain(bool isStillThere) {
			WindowRig.Run(() => {
				using KeyWindow keyWindow=new KeyWindow();
				GridOD gridOD=new GridOD { SelectionMode=GridSelectionMode.OneCell,Location=new Point(0,50),Size=new Size(300,200) };
				keyWindow.Form.Controls.Add(gridOD);
				void Fill(params long[] arraySupplyNums) {
					gridOD.BeginUpdate();
					gridOD.Columns.Clear();
					gridOD.Columns.Add(new GridColumn("Qty",100,true));
					gridOD.ListGridRows.Clear();
					foreach(long supplyNum in arraySupplyNums) {
						GridRow gridRow=new GridRow { Tag=new OpenPmsDentalBusiness.Supply { SupplyNum=supplyNum } };//read anew: another object of the same supply
						gridRow.Cells.Add(supplyNum.ToString());
						gridOD.ListGridRows.Add(gridRow);
					}
					gridOD.EndUpdate();
				}
				Fill(81,82);
				keyWindow.Show(gridOD);
				gridOD.SetSelected(new Point(0,0));
				Pump();
				keyWindow.TakeDone();
				gridOD.CellLeave+=(sender,e) => Fill(isStillThere ? new long[] { 82,81 } : new long[] { 82 });
				PressAlt(WindowRig.Get<TextBoxBase>(gridOD,"textEdit"),'s');
				Pump();
				Assert.AreEqual("saved",keyWindow.TakeDone());
				TextBoxBase? textBox=(TextBoxBase?)typeof(GridOD).GetField("textEdit",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!.GetValue(gridOD);
				if(isStillThere) {
					Assert.AreEqual(new Point(0,1),gridOD.SelectedCell);
					Assert.IsTrue(textBox!.Focused);
					Assert.AreEqual("81",textBox.Text);
				}
				else {
					Assert.IsTrue(textBox==null || textBox.IsDisposed || !textBox.Focused,"What is typed next does not go to supply 82.");
				}
				Assert.IsFalse(keyWindow.ButSave.Focused);
			});
		}

		///<summary>The message for a wrong text was read in one cell. The same text in another cell has its own message, and the first press there does not save behind it.</summary>
		[TestMethod]
		[Timeout(60000)]
		public void TheSameWrongTextInAnotherCell_IsReadFirstToo() {
			WindowRig.Run(() => {
				using KeyWindow keyWindow=new KeyWindow();
				GridOD gridOD=new GridOD { SelectionMode=GridSelectionMode.OneCell,Location=new Point(0,50),Size=new Size(300,200) };
				keyWindow.Form.Controls.Add(gridOD);
				gridOD.BeginUpdate();
				gridOD.Columns.Add(new GridColumn("Qty",100,true));
				for(int i=0;i<2;i++) {
					GridRow gridRow=new GridRow();
					gridRow.Cells.Add("5");
					gridOD.ListGridRows.Add(gridRow);
				}
				gridOD.EndUpdate();
				keyWindow.Show(gridOD);
				gridOD.CellLeave+=(sender,e) => {
					if(gridOD.ListGridRows[e.Row].Cells[e.Col].Text!="15o0") {
						return;
					}
					using Form form=new Form { StartPosition=FormStartPosition.Manual,Location=new Point(-6000,500),ShowInTaskbar=false };
					form.Controls.Add(new System.Windows.Forms.Label { Text="Not a number." });
					form.ShowDialog();//the rig closes it
				};
				string TypeAndSave(int row) {
					gridOD.SetSelected(new Point(0,row));
					Pump();
					keyWindow.TakeDone();
					TextBoxBase textBox=WindowRig.Get<TextBoxBase>(gridOD,"textEdit");
					textBox.Text="15o0";
					PressAlt(textBox,'s');
					Pump();
					return keyWindow.TakeDone();
				}
				Assert.AreEqual("",TypeAndSave(0));
				Assert.AreEqual("",TypeAndSave(1),"Another cell: its message comes first.");
				PressAlt(WindowRig.Get<TextBoxBase>(gridOD,"textEdit"),'s');
				Pump();
				Assert.AreEqual("saved",keyWindow.TakeDone(),"Read once here, too.");
			});
		}

		///<summary>The cell of a grid that is being typed in (a fee, the amount of a payment plan's procedure, a count).</summary>
		[TestMethod]
		[Timeout(60000)]
		public void TheCellOfAGrid_IsTakenOverFirst() {
			WindowRig.Run(() => {
				using KeyWindow keyWindow=new KeyWindow();
				GridOD gridOD=new GridOD { SelectionMode=GridSelectionMode.OneCell,Location=new Point(0,50),Size=new Size(300,200) };
				keyWindow.Form.Controls.Add(gridOD);
				System.Windows.Forms.TextBox textBoxNext=new System.Windows.Forms.TextBox { Location=new Point(0,270) };
				keyWindow.Form.Controls.Add(textBoxNext);//the grid's own box goes away as it is left, and WinForms looks for a neighbour then
				gridOD.BeginUpdate();
				gridOD.Columns.Add(new GridColumn("Amount",100,true));
				GridRow gridRow=new GridRow();
				gridRow.Cells.Add("5.21");
				gridOD.ListGridRows.Add(gridRow);
				gridOD.EndUpdate();
				gridOD.CellLeave+=(sender,e) => keyWindow.ListDone.Add("cell "+gridOD.ListGridRows[e.Row].Cells[e.Col].Text);
				keyWindow.Show(gridOD);
				gridOD.SetSelected(new Point(0,0));
				Pump();
				keyWindow.TakeDone();
				TextBoxBase textBox=WindowRig.Get<TextBoxBase>(gridOD,"textEdit");
				Assert.IsTrue(textBox.Focused);
				textBox.Text="7.21";
				textBox.Select(2,0);
				PressAlt(textBox,'s');
				Pump();
				string done=keyWindow.TakeDone();//the grid can tell it twice
				StringAssert.StartsWith(done,"cell 7.21");
				StringAssert.EndsWith(done,", saved");
				Assert.AreEqual(1,Regex.Matches(done,"saved").Count,done);
				TextBoxBase textBoxAgain=WindowRig.Get<TextBoxBase>(gridOD,"textEdit");
				Assert.IsTrue(textBoxAgain.Focused,"The window stays open: the cell is being typed in again.");
				Assert.AreEqual(("7.21",2,0),(textBoxAgain.Text,textBoxAgain.SelectionStart,textBoxAgain.SelectionLength));
			});
		}
	}
}
