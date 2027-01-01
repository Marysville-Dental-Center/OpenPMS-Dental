// READS-HELD (docs/port-notes/READS-S3.md, "While a patient is on the way"): a module whose next patient is on the way raises no command: not from a click or a key that began before, nor from an open menu.
// Without a database. The modules themselves: Press, which their tests call.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using BPROCTests;
using CodeBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness.Api;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class HeldCommandsTests {
		private const BindingFlags FLAGS=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;

		private sealed class Module:UserControl,IHoldsCommands {
			public bool IsHoldingCommands { get; set; }
			public readonly List<string> ListRaised=new List<string>();
			public readonly GridOD Grid=new GridOD { Bounds=new Rectangle(0,40,300,200) };
			public readonly ToolBarOD Bar=new ToolBarOD { Bounds=new Rectangle(0,0,300,30) };
			public readonly TextBox Box=new TextBox { Bounds=new Rectangle(0,250,200,20) };
			public readonly ContextMenuStrip Menu=new ContextMenuStrip();
			public readonly ScreenNoticePanel Notice;

			public Module() {
				Notice=new ScreenNoticePanel(new LayoutManagerForms(),_ => ClientRectangle);
				Bar.Buttons.Add(new ODToolBarButton("Edit",-1,"","Edit"));
				Bar.ButtonClick+=(sender,e) => ListRaised.Add("button "+e.Button.Tag);
				Grid.CellDoubleClick+=(sender,e) => ListRaised.Add("row "+e.Row);
				Grid.KeyDown+=(sender,e) => ListRaised.Add("key "+(int)e.KeyCode);
				Menu.Items.Add("Delete");
				Controls.AddRange(new Control[] { Grid,Bar,Box,Notice });
			}
		}

		///<summary>What the mouse and the keyboard do in each grid and on each toolbar of the module, sent to the controls themselves. Returns how many there were.</summary>
		internal static int Press(Control module) {
			int count=0;
			foreach(Control control in GetAll(module).ToList()) {
				if(control is ToolBarOD toolBarOD) {
					MethodInfo methodInfoClick=typeof(ToolBarOD).GetMethod("PerformButtonClick",FLAGS)!;
					foreach(ODToolBarButton toolBarButton in toolBarOD.Buttons.Cast<ODToolBarButton>().Where(x => x.Tag!=null).ToList()) {
						methodInfoClick.Invoke(toolBarOD,new object[] { toolBarButton });
						count++;
					}
				}
				if(control is GridOD gridOD) {
					gridOD.PerformCellDoubleClick(gridOD,new ODGridClickEventArgs(0,0,MouseButtons.Left));
					SendKey(gridOD);
					count++;
				}
				if(control is GridOld gridOld) {
					typeof(GridOld).GetMethod("OnCellDoubleClick",FLAGS)!.Invoke(gridOld,new object[] { 0,0 });
					SendKey(gridOld);
					count++;
				}
			}
			return count;
		}

		private static void SendKey(Control control) {
			typeof(Control).GetMethod("OnKeyDown",FLAGS)!.Invoke(control,new object[] { new KeyEventArgs(Keys.Enter) });
		}

		private static IEnumerable<Control> GetAll(Control control) {
			return control.Controls.Cast<Control>().SelectMany(x => new[] { x }.Concat(GetAll(x)));
		}

		[TestMethod]
		[Timeout(180000)]
		public void WhatBeganBefore_RaisesNothing_WhileTheModuleHoldsItsCommands() {
			WindowRig.Run(() => {
				using Form form=new Form { StartPosition=FormStartPosition.Manual,Location=new Point(-6000,0),ShowInTaskbar=false,ClientSize=new Size(400,300) };
				using Module module=new Module { Dock=DockStyle.Fill };
				form.Controls.Add(module);
				form.Show();
				Press(module);
				CollectionAssert.AreEquivalent(new[] { "row 0","key "+(int)Keys.Enter,"button Edit" },module.ListRaised);
				module.ListRaised.Clear();
				module.IsHoldingCommands=true;
				Press(module);
				Assert.AreEqual("",string.Join(", ",module.ListRaised));
				module.IsHoldingCommands=false;
				form.Controls.Remove(module);
				Assert.IsFalse(HeldCommands.IsHeld(module.Grid));
			});
		}

		///<summary>The main window's choice of a patient fails: with the number of the one and the title of the other, the next note or payment would go into the wrong chart.</summary>
		[TestMethod]
		[DataRow(0)]//no answer
		[DataRow(403)]
		[DataRow(404)]
		public void APatientWhoCannotBeShown_LeavesNobodyChosen_AndSaysSo(int status) {
			(long patNumCur,long patNumTitle)=(7,5);
			int countNobody=0;
			void Nobody() {
				countNobody++;
				(patNumCur,patNumTitle)=(0,0);
			}
			void Show(Action action) => PatientChoice.Show(action,() => patNumCur!=patNumTitle,Nobody);
			ApiException apiExceptionThrown=status==0 ? new ApiUnavailableException("getPatient","Not there.") : new ApiException("getPatient",status,"refused","r1","Not there.");
			//One in the other, as the module's refresh in the choice.
			Exception exception=Assert.Throws<ApiException>(() => Show(() => Show(() => throw apiExceptionThrown)));
			Assert.AreEqual((0L,0L,1),(patNumCur,patNumTitle,countNobody));
			Assert.AreEqual("The patient could not be opened, so no patient is selected now.\r\nNot there.",exception.Message);
			Assert.AreEqual((status,apiExceptionThrown.GetType()),(((ApiException)exception).Status,exception.GetType()),"What asks for the kind of the failure finds the same.");
			//A fault of the program is no other case.
			(patNumCur,patNumTitle)=(7,5);
			Assert.ThrowsExactly<InvalidOperationException>(() => Show(() => throw new InvalidOperationException()));
			Assert.AreEqual((0L,0L,2),(patNumCur,patNumTitle,countNobody));
			//The patient who is shown is read again: they stay.
			(patNumCur,patNumTitle)=(5,5);
			Assert.AreSame(apiExceptionThrown,Assert.Throws<ApiException>(() => Show(() => throw apiExceptionThrown)));
			Assert.AreEqual((5L,5L,2),(patNumCur,patNumTitle,countNobody));
		}

		///<summary>The keys that a user who types on presses while the next patient is on the way: Tab reaches no button of the patient before, and a letter presses none.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void WhatIsTypedMeanwhile_ReachesNoButton() {
			WindowRig.Run(() => {
				using Form form=new Form { StartPosition=FormStartPosition.Manual,Location=new Point(-6000,0),ShowInTaskbar=false,ClientSize=new Size(400,300) };
				using Module module=new Module { Dock=DockStyle.Fill };
				System.Windows.Forms.Button button=new System.Windows.Forms.Button { Text="&Down",Bounds=new Rectangle(0,275,100,20) };
				button.Click+=(sender,e) => module.ListRaised.Add("button Down");
				module.Controls.Add(button);
				form.Controls.Add(module);
				form.Show();
				module.ActiveControl=module.Box;
				bool Send(string method,object arg) => (bool)typeof(ScreenNoticePanel).GetMethod(method,FLAGS|BindingFlags.DeclaredOnly)!.Invoke(module.Notice,new[] { arg })!;
				//Another question about the same patient: the keyboard is not taken.
				module.Notice.SetNotice(ScreenLoadNoticeKind.Waiting,"");
				Send("ProcessDialogChar",'d');
				Assert.AreEqual("button Down",string.Join(", ",module.ListRaised),"As in any window.");
				module.ListRaised.Clear();
				module.Notice.SetNotice(ScreenLoadNoticeKind.None,"");
				module.IsHoldingCommands=true;
				module.Notice.SetNotice(ScreenLoadNoticeKind.Waiting,"");
				Control? controlActive=module.ActiveControl;
				Assert.IsTrue(Send("ProcessDialogChar",'d'));
				Assert.IsTrue(Send("ProcessDialogKey",Keys.Tab));
				Assert.IsTrue(Send("ProcessDialogKey",Keys.Tab|Keys.Shift));
				Assert.AreSame(controlActive,module.ActiveControl);
				Assert.AreEqual("",string.Join(", ",module.ListRaised));
			});
		}

		[TestMethod]
		[Timeout(180000)]
		public void TheMouseTheKeyboardAndTheMenu_LeaveTheModule_AndTheKeyboardComesBack() {
			WindowRig.Run(() => {
				using Form form=new Form { StartPosition=FormStartPosition.Manual,Location=new Point(-6000,0),ShowInTaskbar=false,ClientSize=new Size(400,300) };
				using Module module=new Module { Dock=DockStyle.Fill };
				form.Controls.Add(module);
				form.Show();
				form.Activate();
				module.Box.Focus();
				bool isFocused=module.Box.Focused;//not on a computer where nobody is signed in to the screen
				module.Menu.Show(module.Grid,new Point(5,5));
				module.Bar.Capture=true;
				//Another question about the same patient: nothing is taken from the user.
				module.Notice.SetNotice(ScreenLoadNoticeKind.Waiting,"");
				Assert.IsTrue(module.Bar.Capture);
				module.Notice.SetNotice(ScreenLoadNoticeKind.None,"");
				module.IsHoldingCommands=true;
				module.Notice.SetNotice(ScreenLoadNoticeKind.Waiting,"");
				Assert.IsFalse(module.Bar.Capture,"The end of the click falls on what lies over the module.");
				Assert.IsFalse(module.Menu.Visible);
				if(isFocused) {
					Assert.IsTrue(module.Notice.Focused);
				}
				module.Notice.SetNotice(ScreenLoadNoticeKind.Loading,"Loading...");
				module.IsHoldingCommands=false;
				module.Notice.SetNotice(ScreenLoadNoticeKind.None,"");
				Assert.IsFalse(module.Notice.Visible);
				if(isFocused) {
					Assert.IsTrue(module.Box.Focused);
				}
			});
		}
	}
}
