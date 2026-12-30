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
