// FB-4 follow-up (staff report, 2026-12-17): the Delete key does nothing in a group note typed in the Chart's Progress Notes (Backspace works), and
// does not delete the selected procedures in the Treatment Plan module. FB4K presses Delete in the real program, on the synthetic dump, as the
// keyboard does: WM_KEYDOWN and WM_KEYUP posted to the control that has the focus, after the click a person makes, with the mouse resting where
// that click left it. It records which KeyDown handlers see the key (every grid of the main window, the main window itself, the note box) and
// expects what a person expects: the character after the cursor removed from the note, and Tx Plan's question "Delete ... from the treatment
// plan?" (answered No, so nothing is deleted). Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using OpenPmsDental;
using OpenPmsDentalBusiness;

namespace WindowChecksTests.InProc {
	public static partial class InProcChecks {
		#region FB4K helpers
		[DllImport("user32.dll")]
		private static extern IntPtr GetFocus();

		private const int WM_KEYDOWN=0x0100;
		private const int WM_KEYUP=0x0101;
		private const int VK_DELETE=0x2E;

		///<summary>Records the Delete key's KeyDown on the main window and on the controls given, after their own handlers (so Handled and
		///SuppressKeyPress say whether one of them took the key). Made, read and removed on the UI thread.</summary>
		private sealed class DeleteKeyRecorder {
			private readonly List<(Control Control,KeyEventHandler Handler)> _listHandlers=new List<(Control,KeyEventHandler)>();
			public readonly List<string> ListLines=new List<string>();

			public void Add(Control control) {
				KeyEventHandler handler=(sender,e) => {
					if(e.KeyCode==Keys.Delete) {
						ListLines.Add(DescribeControl(control)+(e.Handled ? ", handled" : "")+(e.SuppressKeyPress ? ", key press suppressed" : ""));
					}
				};
				control.KeyDown+=handler;
				_listHandlers.Add((control,handler));
			}

			public void Remove() {
				foreach((Control control,KeyEventHandler handler) in _listHandlers) {
					control.KeyDown-=handler;
				}
				_listHandlers.Clear();
			}
		}

		///<summary>"name (hidden) in module": the control and the module it belongs to.</summary>
		private static string DescribeControl(Control? control) {
			if(control==null) {
				return "nothing";
			}
			string module="";
			for(Control? controlParent=control.Parent;controlParent!=null;controlParent=controlParent.Parent) {
				if(controlParent.Name.StartsWith("control",StringComparison.Ordinal)) {
					module=controlParent.Name;
					break;
				}
			}
			bool isShown=true;
			for(Control? controlUp=control;controlUp!=null;controlUp=controlUp.Parent) {
				isShown&=controlUp.Visible;
			}
			return (control.Name=="" ? control.GetType().Name : control.Name)+(isShown ? "" : " (hidden)")+(module=="" ? "" : " in "+module);
		}

		///<summary>Every grid of the main window, and the main window, on the recorder (on the UI thread).</summary>
		private static DeleteKeyRecorder RecordDeleteKey(Ui ui,params Control?[] arrayExtra) {
			return ui.Invoke(() => {
				DeleteKeyRecorder deleteKeyRecorder=new DeleteKeyRecorder();
				deleteKeyRecorder.Add(FormMain);
				foreach(Control control in Ui.AllControls(FormMain).Where(x => x is OpenPmsDental.UI.GridOD || x is OpenPmsDental.UI.GridOld)) {
					deleteKeyRecorder.Add(control);
				}
				foreach(Control? control in arrayExtra) {
					if(control!=null) {
						deleteKeyRecorder.Add(control);
					}
				}
				return deleteKeyRecorder;
			});
		}

		///<summary>Delete pressed as the keyboard sends it, to the control with the focus. Returns that control's description.</summary>
		private static string PressDelete(Ui ui) {
			return ui.Invoke(() => {
				IntPtr hwndFocus=GetFocus();
				IntPtr lParamDown=(IntPtr)(1|(0x53<<16)|(1<<24));//repeat 1, scan code 0x53, extended key
				IntPtr lParamUp=(IntPtr)unchecked((int)(1|(0x53<<16)|(1<<24)|0xC0000000));
				Native.PostMessage(hwndFocus,WM_KEYDOWN,(IntPtr)VK_DELETE,lParamDown);
				Native.PostMessage(hwndFocus,WM_KEYUP,(IntPtr)VK_DELETE,lParamUp);
				return DescribeControl(Control.FromChildHandle(hwndFocus));
			});
		}

		///<summary>The client y of the middle of the grid row (the grid's own PointToRow, so its scrolling and note lines count), or -1.</summary>
		private static int GetRowMiddleY(Control grid,int rowIndex) {
			Func<int,int> funcPointToRow=y => (int)Ui.Call(grid,"PointToRow",y);
			List<int> listYs=Enumerable.Range(0,grid.Height).Where(y => funcPointToRow(y)==rowIndex).ToList();
			return listYs.Count==0 ? -1 : (listYs.First()+listYs.Last())/2;
		}

		///<summary>A message box that opens within the time, read into the notes and answered No (or cancelled). Its text, or "" when none opened.
		///</summary>
		private static string AnswerNoToQuestion(Ui ui,CheckResult checkResult,List<IntPtr> listBefore,int timeoutMs) {
			IntPtr hwnd=ui.WaitForNewWindow(listBefore,timeoutMs);
			if(hwnd==IntPtr.Zero) {
				return "";
			}
			string text=ui.DescribeWindow(hwnd);
			checkResult.Note("Asked: "+text+"; answered No");
			if(!Native.IsDialogClass(hwnd) || !Native.ClickDialogButton(hwnd,"No")) {
				ui.Close(hwnd);
			}
			ui.WaitGone(hwnd);
			return text;
		}

		private static void SelectPatientWhere(Ui ui,CheckResult checkResult,string query) {
			long patNum=PIn.Long(DataCore.GetScalar(query));
			if(patNum==0) {
				patNum=1;
			}
			ui.Invoke(() => {
				if(FormOpenDental.PatNumCur!=patNum) {
					GlobalFormOpenDental.PatientSelected(Patients.GetPat(patNum),true);
				}
			});
			Thread.Sleep(800);
			checkResult.Note("Patient #"+patNum);
		}
		#endregion FB4K helpers

		public static void CheckFB4K(Ui ui,CheckResult checkResult) {
			Maximize(ui);
			long procNumMax=PIn.Long(DataCore.GetScalar("SELECT MAX(ProcNum) FROM procedurelog"));
			try {
				CheckFB4KNote(ui,checkResult);
				CheckFB4KTreatPlan(ui,checkResult);
			}
			finally {//the group note that the check made, so that the clean-up finds the copy as it was
				DataCore.NonQ("DELETE FROM procnote WHERE ProcNum>"+POut.Long(procNumMax));
				DataCore.NonQ("DELETE FROM procgroupitem WHERE GroupNum>"+POut.Long(procNumMax));
				DataCore.NonQ("DELETE FROM procedurelog WHERE ProcNum>"+POut.Long(procNumMax));
			}
		}

		///<summary>A group note opened in its row, the cursor at its start, the mouse resting on the note: Delete removes the first character.</summary>
		private static void CheckFB4KNote(Ui ui,CheckResult checkResult) {
			//the patient with the most completed procedures, and a group note made on their latest visit (the dump has none)
			long patNum=PIn.Long(DataCore.GetScalar("SELECT PatNum FROM procedurelog WHERE ProcStatus=2 GROUP BY PatNum ORDER BY COUNT(*) DESC LIMIT 1"));
			ui.Invoke(() => {
				List<Procedure> listProcedures=Procedures.Refresh(patNum).FindAll(x => x.ProcStatus==ProcStat.C);
				DateTime dateVisit=listProcedures.Max(x => x.ProcDate);
				listProcedures=listProcedures.FindAll(x => x.ProcDate==dateVisit);
				Procedure procedureGroup=new Procedure { PatNum=patNum,ProcStatus=ProcStat.EC,DateEntryC=dateVisit,ProcDate=dateVisit,
					ProvNum=listProcedures[0].ProvNum,CodeNum=ProcedureCodes.GetCodeNum(ProcedureCodes.GroupProcCode) };
				Procedures.Insert(procedureGroup);
				foreach(Procedure procedure in listProcedures) {
					ProcGroupItems.Insert(new ProcGroupItem { ProcNum=procedure.ProcNum,GroupNum=procedureGroup.ProcNum });
				}
				ProcNotes.Insert(new ProcNote { PatNum=patNum,ProcNum=procedureGroup.ProcNum,UserNum=Security.CurUser.UserNum,
					Note="Recall visit. Exam and adult prophy.",EntryDateTime=DateTime.Now });
			});
			SelectPatientWhere(ui,checkResult,"SELECT "+POut.Long(patNum));
			GoToModule(ui,EnumModuleType.TreatPlan);//Tx Plan's grid made and laid out, then hidden, as after a visit to Tx Plan
			GoToModule(ui,EnumModuleType.Chart);
			Control controlChart=ModuleControl("controlChart");
			string opened=ui.Invoke(() => {
				OpenPmsDental.UI.GridOld gridProg=(OpenPmsDental.UI.GridOld)Ui.GetField(controlChart,"gridProg");
				int countRows=gridProg.ListGridRows.Count;
				for(int i=0;i<countRows;i++) {
					if(!(bool)Ui.Call(controlChart,"NoteRow_IsGroupNoteRow",i)) {
						continue;
					}
					if((bool)Ui.Call(controlChart,"NoteRow_Open",i,null)) {
						return "row "+i;
					}
				}
				return "";
			});
			if(opened=="") {
				checkResult.Fail("No group note of the patient opens for typing; the note's Delete was not checked");
				return;
			}
			Thread.Sleep(500);
			Control textNote=ui.Invoke(() => (Control)Ui.GetField(controlChart,"_textNoteRow"));
			string textBefore=ui.Invoke(() => {
				TextBoxBase textBox=(TextBoxBase)textNote;
				textBox.Focus();
				textBox.Select(0,0);
				//the mouse rests on the note, where the click that opened it left it
				Cursor.Position=textBox.PointToScreen(new Point(textBox.Width/2,Math.Min(textBox.Height/2,20)));
				return textBox.Text;
			});
			checkResult.Note("Group note opened ("+opened+"), "+textBefore.Length+" characters, the cursor at its start; the mouse at "
				+ui.Invoke(() => Cursor.Position.ToString()));
			DeleteKeyRecorder deleteKeyRecorder=RecordDeleteKey(ui,textNote);
			List<IntPtr> listBefore=ui.GetWindows();
			string focus=PressDelete(ui);
			Thread.Sleep(1200);
			string asked=AnswerNoToQuestion(ui,checkResult,listBefore,1500);
			string textAfter=ui.Invoke(() => textNote.Text);
			List<string> listSeen=ui.Invoke(() => { deleteKeyRecorder.Remove(); return deleteKeyRecorder.ListLines.ToList(); });
			checkResult.Note("Delete pressed in "+focus+"; seen by: "+(listSeen.Count==0 ? "nothing" : string.Join("; ",listSeen)));
			checkResult.Expect(asked=="","Delete in a group note asks nothing (asked: "+asked+")");
			checkResult.Expect(textBefore.Length>0 && textAfter==textBefore.Substring(1),
				"Delete in a group note removes the character after the cursor ("+textBefore.Length+" characters before, "+textAfter.Length+" after)");
			//put the note back as it was, without saving
			ui.Invoke(() => {
				object noteInRow=Ui.GetField(controlChart,"_noteInRow");
				Ui.Call(controlChart,"NoteRow_ShowNote",(long)Ui.GetField(noteInRow,"ProcNum"),(string)Ui.GetField(noteInRow,"NoteSaved"));
				Ui.Call(controlChart,"NoteRow_Close");
			});
		}

		///<summary>A planned procedure clicked in Tx Plan's Procedures grid, the mouse resting there: Delete asks "Delete ... from the treatment plan?",
		///and so does the Delete button. Answered No.</summary>
		private static void CheckFB4KTreatPlan(Ui ui,CheckResult checkResult) {
			SelectPatientWhere(ui,checkResult,"SELECT PatNum FROM procedurelog WHERE ProcStatus=1 GROUP BY PatNum ORDER BY COUNT(*) DESC LIMIT 1");
			GoToModule(ui,EnumModuleType.Chart);//the Chart's grids made and laid out, then hidden, as after a visit to the Chart
			GoToModule(ui,EnumModuleType.TreatPlan);
			Control controlTreat=ModuleControl("controlTreat");
			Control gridMain=ui.Invoke(() => (Control)Ui.GetField(controlTreat,"gridMain"));
			Point pointClick=ui.Invoke(() => {
				OpenPmsDental.UI.GridOD grid=(OpenPmsDental.UI.GridOD)gridMain;
				int rowIndex=grid.ListGridRows.FindIndex(x => x.Tag is ProcTP);
				if(rowIndex<0) {
					return new Point(-1,-1);
				}
				return new Point(grid.Width/3,GetRowMiddleY(grid,rowIndex));
			});
			if(pointClick.Y<0) {
				checkResult.Fail("The patient's treatment plan shows no procedure; Tx Plan's Delete was not checked");
				return;
			}
			IntPtr hwndGrid=ui.Invoke(() => gridMain.Handle);
			ui.Invoke(() => Cursor.Position=gridMain.PointToScreen(pointClick));
			Native.PostClick(hwndGrid,pointClick.X,pointClick.Y);
			Thread.Sleep(1000);
			string state=ui.Invoke(() => {
				OpenPmsDental.UI.GridOD grid=(OpenPmsDental.UI.GridOD)gridMain;
				OpenPmsDental.UI.GridOD gridPlans=(OpenPmsDental.UI.GridOD)Ui.GetField(controlTreat,"gridPlans");
				return "procedures selected: "+grid.SelectedIndices.Length+", plans selected: "+gridPlans.SelectedIndices.Length+", the grid "
					+(grid.Focused ? "has" : "does not have")+" the focus";
			});
			checkResult.Note("A procedure clicked in Tx Plan: "+state);
			DeleteKeyRecorder deleteKeyRecorder=RecordDeleteKey(ui);
			List<IntPtr> listBefore=ui.GetWindows();
			string focus=PressDelete(ui);
			string asked=AnswerNoToQuestion(ui,checkResult,listBefore,4000);
			List<string> listSeen=ui.Invoke(() => { deleteKeyRecorder.Remove(); return deleteKeyRecorder.ListLines.ToList(); });
			checkResult.Note("Delete pressed in "+focus+"; seen by: "+(listSeen.Count==0 ? "nothing" : string.Join("; ",listSeen)));
			checkResult.Expect(asked.Contains("from the treatment plan"),"The Delete key in Tx Plan asks to delete the selected procedures (asked: "
				+(asked=="" ? "nothing" : asked)+")");
			//The Delete button, as its click does
			listBefore=ui.GetWindows();
			ui.Post("Tx Plan's Delete button",() => Ui.Call(controlTreat,"butDeleteProcs_Click",controlTreat,EventArgs.Empty));
			asked=AnswerNoToQuestion(ui,checkResult,listBefore,4000);
			checkResult.Expect(asked.Contains("from the treatment plan"),"Tx Plan's Delete button asks to delete the selected procedures (asked: "
				+(asked=="" ? "nothing" : asked)+")");
		}
	}
}
