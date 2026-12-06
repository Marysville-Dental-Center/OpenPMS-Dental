// Click to call (CRM-3c, docs/specs/click-to-call.md, sections 3, 7, 9 and 11.2): the helpers with a fake dialer, without a window shown and
// without a database. The field's button: absent when off (the box exactly as it was), disabled with the reason when not registered or the box
// has no number, enabled when ready, the state followed while open, Ctrl+Enter, no listener left after the box is gone. The list grid's menu:
// the window's own items kept, the Call items after them and before the grid's Copy items, none when off. The details grid's cell button.
// The WPF field and grid menu. Synthetic 555-01xx numbers only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental.UI;

namespace OpenPmsDentalBusiness.Softphone.Tests {
	[TestClass]
	public class ClickToCallHelperTests {
		private const BindingFlags FLAGS=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;

		[TestMethod]
		public void Field_AbsentDisabledEnabled_FollowsTheState_CtrlEnter_NoListenerLeft() {
			RunSta(() => {
				FakeDialer fakeDialer=new FakeDialer { State=ClickToCallState.Absent };
				using Form form=new Form();
				TextBox textBox=new TextBox { Width=160,Text="(555)555-0123" };
				form.Controls.Add(textBox);
				form.CreateControl();
				_=textBox.Handle;
				ClickToCallField? clickToCallField=ClickToCall.AddToField(textBox,CallKind.Home,() => 7,fakeDialer);
				Assert.IsNotNull(clickToCallField);
				Assert.IsNull(clickToCallField!.Button,"off: no button");
				Assert.AreEqual(0,textBox.Controls.Count,"off: the box as it was");
				Assert.IsNull(textBox.AccessibleDescription);
				fakeDialer.SetState(ClickToCallState.NotRegistered);
				Assert.IsNotNull(clickToCallField.Button,"on: the button");
				Assert.IsFalse(clickToCallField.IsButtonEnabled);
				Assert.AreEqual(ClickToCallTexts.NotRegistered,clickToCallField.ToolTipText);
				Assert.AreEqual(textBox.ClientSize.Height,clickToCallField.Button!.Height,"a square as tall as the box's inside");
				Assert.AreEqual(textBox.ClientSize.Width,clickToCallField.Button.Right,"at the right edge");
				fakeDialer.SetState(ClickToCallState.Ready);
				Assert.IsTrue(clickToCallField.IsButtonEnabled);
				Assert.AreEqual("Call (555)555-0123 (Ctrl+Enter)",clickToCallField.ToolTipText);
				Assert.AreEqual(ClickToCallTexts.AccessibleField,textBox.AccessibleDescription);
				//Ctrl+Enter calls, Enter alone does not.
				KeyEventArgs keyEventArgsEnter=new KeyEventArgs(Keys.Enter);
				typeof(Control).GetMethod("OnKeyDown",FLAGS)!.Invoke(textBox,new object[] { keyEventArgsEnter });
				Assert.AreEqual(0,fakeDialer.ListDialled.Count);
				KeyEventArgs keyEventArgsCtrlEnter=new KeyEventArgs(Keys.Enter|Keys.Control);
				typeof(Control).GetMethod("OnKeyDown",FLAGS)!.Invoke(textBox,new object[] { keyEventArgsCtrlEnter });
				Assert.AreEqual(1,fakeDialer.ListDialled.Count);
				Assert.AreEqual(7,fakeDialer.ListDialled[0].PatNum);
				Assert.IsTrue(keyEventArgsCtrlEnter.SuppressKeyPress);
				//No number: disabled with the reason.
				textBox.Text="call me";
				Assert.IsFalse(clickToCallField.IsButtonEnabled);
				Assert.AreEqual(CallNumber.TextNoNumber,clickToCallField.ToolTipText);
				//Off again: the box as it was.
				fakeDialer.SetState(ClickToCallState.Absent);
				Assert.IsNull(clickToCallField.Button);
				Assert.AreEqual(0,textBox.Controls.Count);
				Assert.IsNull(textBox.AccessibleDescription);
				form.Dispose();
				Assert.IsFalse(clickToCallField.IsListening,"the box is gone: no listener left");
				Assert.AreEqual(0,fakeDialer.CountListeners);
			});
		}

		[TestMethod]
		public void Field_NoDialerFound_NothingAttached() {
			RunSta(() => {
				using TextBox textBox=new TextBox();
				Assert.IsNull(ClickToCall.AddToField(textBox,CallKind.Home),"no main window in the tests: nothing");
			});
		}

		[TestMethod]
		public void Grid_Menu_OwnItemsKept_CallItemsBeforeTheCopyItems_NoneWhenOff() {
			RunSta(() => {
				FakeDialer fakeDialer=new FakeDialer { State=ClickToCallState.Ready };
				using Form form=new Form();
				GridOD gridOD=NewGrid(form);
				ContextMenuStrip contextMenuStrip=new ContextMenuStrip();
				contextMenuStrip.Items.Add(new ToolStripMenuItem("Select Patient"));
				gridOD.ContextMenuStrip=contextMenuStrip;
				gridOD.DoAddGridItemsToContextMenuStrip=true;
				ClickToCall.AddToGrid(gridOD,row => CallTargets.ForPatient("(555)555-0123","","(555)555-0188",null,ContactMethod.HmPhone,5),fakeDialer);
				List<string> listItems=OpenMenu(gridOD,contextMenuStrip,0,0);
				CollectionAssert.AreEqual(new[] { "Select Patient","-","Call Home (555)555-0123","Call Wireless (555)555-0188","-","Copy Cell Text","Copy Rows" },listItems);
				//Again: the items are not added twice.
				CollectionAssert.AreEqual(listItems,OpenMenu(gridOD,contextMenuStrip,0,0));
				ToolStripMenuItem toolStripMenuItemCall=contextMenuStrip.Items.OfType<ToolStripMenuItem>().First(x => x.Name==ClickToCall.MenuItemName);
				toolStripMenuItemCall.PerformClick();
				Assert.AreEqual(5,fakeDialer.ListDialled.Single().PatNum);
				fakeDialer.SetState(ClickToCallState.NotRegistered);
				Assert.IsTrue(OpenMenu(gridOD,contextMenuStrip,0,0).Contains("Call Home (555)555-0123"));
				Assert.IsFalse(contextMenuStrip.Items.OfType<ToolStripMenuItem>().First(x => x.Name==ClickToCall.MenuItemName).Enabled,"not registered: disabled");
				fakeDialer.SetState(ClickToCallState.Absent);
				CollectionAssert.AreEqual(new[] { "Select Patient","-","Copy Cell Text","Copy Rows" },OpenMenu(gridOD,contextMenuStrip,0,0),"off: as before");
			});
		}

		[TestMethod]
		public void Grid_DetailsCellButton_ClickDials_AbsentWhenOff() {
			RunSta(() => {
				FakeDialer fakeDialer=new FakeDialer { State=ClickToCallState.Ready };
				using Form form=new Form();
				GridOD gridOD=NewGrid(form);
				ClickToCall.AddToDetailsGrid(gridOD,x => x.Cells[0].Text=="Hm Phone" ? new CallTarget(CallKind.Home,x.Cells[1].Text,9) : null,1,fakeDialer);
				Assert.IsNotNull(gridOD.FuncGetCellAction);
				GridCellAction? gridCellAction=gridOD.FuncGetCellAction(gridOD.ListGridRows[0],1);
				Assert.IsNotNull(gridCellAction);
				Assert.IsTrue(gridCellAction!.IsEnabled);
				Assert.AreEqual("Call (555)555-0123",gridCellAction.ToolTipText);
				Assert.IsNull(gridOD.FuncGetCellAction(gridOD.ListGridRows[0],0),"the value column only");
				Assert.IsNull(gridOD.FuncGetCellAction(gridOD.ListGridRows[1],1),"a row without a number: no button");
				typeof(GridOD).GetField("CellActionClick",FLAGS)!.GetValue(gridOD);
				MulticastDelegate? multicastDelegate=(MulticastDelegate?)typeof(GridOD).GetField("CellActionClick",FLAGS)!.GetValue(gridOD);
				multicastDelegate!.DynamicInvoke(gridOD,new ODGridClickEventArgs(1,0,MouseButtons.Left));
				Assert.AreEqual(9,fakeDialer.ListDialled.Single().PatNum);
				fakeDialer.SetState(ClickToCallState.NotRegistered);
				Assert.IsFalse(gridOD.FuncGetCellAction(gridOD.ListGridRows[0],1)!.IsEnabled);
				fakeDialer.SetState(ClickToCallState.Absent);
				Assert.IsNull(gridOD.FuncGetCellAction(gridOD.ListGridRows[0],1),"off: no button");
			});
		}

		[TestMethod]
		public void Grid_PhoneColumn_OffersTheCellsNumber_OnlyWithAHost() {
			RunSta(() => {
				using Form form=new Form();
				GridOD gridOD=NewGrid(form);
				gridOD.Columns[1].IsPhoneNumber=true;
				ContextMenuStrip contextMenuStrip=new ContextMenuStrip();
				gridOD.ContextMenuStrip=contextMenuStrip;
				gridOD.DoAddGridItemsToContextMenuStrip=true;
				CollectionAssert.AreEqual(new[] { "Copy Cell Text","Copy Rows" },OpenMenu(gridOD,contextMenuStrip,0,1),"no main window: no Call item");
				using HostForm hostForm=new HostForm(new FakeDialer { State=ClickToCallState.Ready });
				hostForm.ShowInTaskbar=false;
				hostForm.StartPosition=FormStartPosition.Manual;
				hostForm.Location=new System.Drawing.Point(-30000,-30000);
				hostForm.Show();
				CollectionAssert.AreEqual(new[] { "Call (555)555-0123","-","Copy Cell Text","Copy Rows" },OpenMenu(gridOD,contextMenuStrip,0,1));
				hostForm.Close();
			});
		}

		[TestMethod]
		public void Wpf_Field_And_GridMenu() {
			RunSta(() => {
				FakeDialer fakeDialer=new FakeDialer { State=ClickToCallState.Absent };
				WpfControls.UI.TextBox textBox=new WpfControls.UI.TextBox { Width=160,Height=20,Text="(555)555-0123" };
				System.Windows.Thickness thicknessBefore=textBox.PaddingOD;
				WpfControls.UI.ClickToCallFieldWpf? clickToCallFieldWpf=WpfControls.UI.ClickToCallWpf.AddToField(textBox,CallKind.Home,() => 3,fakeDialer);
				Assert.IsNotNull(clickToCallFieldWpf);
				Assert.IsFalse(clickToCallFieldWpf!.HasButton,"off: no button");
				Assert.AreEqual(thicknessBefore,textBox.PaddingOD,"off: the box as it was");
				fakeDialer.SetState(ClickToCallState.NotRegistered);
				Assert.IsTrue(clickToCallFieldWpf.HasButton);
				Assert.IsFalse(clickToCallFieldWpf.IsButtonEnabled);
				Assert.IsTrue(textBox.PaddingOD.Right>thicknessBefore.Right,"the text's right padding makes room for the button");
				fakeDialer.SetState(ClickToCallState.Ready);
				Assert.IsTrue(clickToCallFieldWpf.IsButtonEnabled);
				Assert.IsTrue(clickToCallFieldWpf.Call());
				Assert.AreEqual(3,fakeDialer.ListDialled.Single().PatNum);
				fakeDialer.SetState(ClickToCallState.Absent);
				Assert.IsFalse(clickToCallFieldWpf.HasButton);
				Assert.AreEqual(thicknessBefore,textBox.PaddingOD);
				clickToCallFieldWpf.Detach();
				Assert.AreEqual(0,fakeDialer.CountListeners);
				//The grid's menu.
				WpfControls.UI.Grid grid=new WpfControls.UI.Grid();
				grid.BeginUpdate();
				grid.Columns.Add(new WpfControls.UI.GridColumn("Name",100));
				grid.Columns.Add(new WpfControls.UI.GridColumn("Hm Phone",100));
				WpfControls.UI.GridRow gridRow=new WpfControls.UI.GridRow();
				gridRow.Cells.Add(new WpfControls.UI.GridCell("Example, Jane"));
				gridRow.Cells.Add(new WpfControls.UI.GridCell("(555)555-0123"));
				grid.ListGridRows.Add(gridRow);
				grid.EndUpdate();
				fakeDialer.SetState(ClickToCallState.Ready);
				WpfControls.UI.ClickToCallWpf.AddToGrid(grid,x => CallTargets.ForPatient("(555)555-0123","",null,null,ContactMethod.None,3),fakeDialer);
				typeof(WpfControls.UI.Grid).GetField("_mouseDownRow",FLAGS)!.SetValue(grid,0);
				typeof(WpfControls.UI.Grid).GetField("_mouseDownCol",FLAGS)!.SetValue(grid,1);
				typeof(WpfControls.UI.Grid).GetMethod("FillContextMenu",FLAGS)!.Invoke(grid,null);
				List<string> listHeaders=((System.Windows.Controls.ContextMenu)grid.ContextMenu).Items.Cast<object>()
					.Select(x => x is System.Windows.Controls.MenuItem menuItem ? menuItem.Header?.ToString()??"" : "-").ToList();
				CollectionAssert.AreEqual(new[] { "Call Home (555)555-0123","-","Copy Cell Text","Copy Rows" },listHeaders);
				fakeDialer.SetState(ClickToCallState.Absent);
				typeof(WpfControls.UI.Grid).GetMethod("FillContextMenu",FLAGS)!.Invoke(grid,null);
				listHeaders=((System.Windows.Controls.ContextMenu)grid.ContextMenu).Items.Cast<object>()
					.Select(x => x is System.Windows.Controls.MenuItem menuItem ? menuItem.Header?.ToString()??"" : "-").ToList();
				CollectionAssert.AreEqual(new[] { "Copy Cell Text","Copy Rows" },listHeaders,"off: as before");
			});
		}

		#region Helpers
		private static GridOD NewGrid(Form form) {
			GridOD gridOD=new GridOD { Name="gridTest",Size=new System.Drawing.Size(300,200) };
			form.Controls.Add(gridOD);
			gridOD.BeginUpdate();
			gridOD.Columns.Add(new GridColumn("Field",100));
			gridOD.Columns.Add(new GridColumn("Value",150));
			gridOD.ListGridRows.Add(new GridRow("Hm Phone","(555)555-0123"));
			gridOD.ListGridRows.Add(new GridRow("Name","Jane Example"));
			gridOD.EndUpdate();
			form.CreateControl();
			_=gridOD.Handle;
			return gridOD;
		}

		///<summary>Opens the strip's menu as a right click on (row, col) does, without showing it: the grid's click, the strip's source, Opening.
		///The items' texts ("-" for a separator), those that would show.</summary>
		private static List<string> OpenMenu(GridOD gridOD,ContextMenuStrip contextMenuStrip,int row,int col) {
			typeof(GridOD).GetField("_mouseDownRow",FLAGS)!.SetValue(gridOD,row);
			typeof(GridOD).GetField("_mouseDownCol",FLAGS)!.SetValue(gridOD,col);
			typeof(GridOD).GetField("_mouseButtonLastPressed",FLAGS)!.SetValue(gridOD,MouseButtons.Right);
			typeof(ContextMenuStrip).GetProperty("SourceControlInternal",FLAGS)!.SetValue(contextMenuStrip,gridOD);
			typeof(ToolStripDropDown).GetMethod("OnOpening",FLAGS)!.Invoke(contextMenuStrip,new object[] { new CancelEventArgs() });
			return contextMenuStrip.Items.Cast<ToolStripItem>().Where(x => x.Available).Select(x => x is ToolStripSeparator ? "-" : x.Text??"").ToList();
		}

		private static void RunSta(Action action) {
			Exception? exception=null;
			Thread thread=new Thread(() => {
				try {
					action();
				}
				catch(Exception ex) {
					exception=ex;
				}
			});
			thread.SetApartmentState(ApartmentState.STA);
			thread.Start();
			thread.Join();
			if(exception!=null) {
				throw new AssertFailedException("The helper test failed: "+exception,exception);
			}
		}

		internal sealed class FakeDialer:IClickToCallDialer {
			private EventHandler? _stateChanged;
			public ClickToCallState State { get; set; }
			public readonly List<CallTarget> ListDialled=new List<CallTarget>();
			public int CountListeners => _stateChanged?.GetInvocationList().Length??0;

			public event EventHandler? StateChanged {
				add { _stateChanged+=value; }
				remove { _stateChanged-=value; }
			}

			public void SetState(ClickToCallState state) {
				State=state;
				_stateChanged?.Invoke(this,EventArgs.Empty);
			}

			public bool Dial(CallTarget callTarget,string sourceWindow) {
				if(State!=ClickToCallState.Ready || !callTarget.IsValid) {
					return false;
				}
				ListDialled.Add(callTarget);
				return true;
			}
		}

		private sealed class HostForm:Form,IClickToCallHost {
			public HostForm(IClickToCallDialer clickToCallDialer) {
				ClickToCallDialer=clickToCallDialer;
			}

			public IClickToCallDialer? ClickToCallDialer { get; }
		}
		#endregion Helpers
	}
}
