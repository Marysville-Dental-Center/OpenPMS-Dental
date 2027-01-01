// FB-4d (docs/specs/fb4-revisions.md, section 5, items 1 and 2): staff report that Account sometimes shows empty until the program restarts, and
// that a module chosen for the right side (the module bar's right-click, Show on the right side) stays blank. These checks walk the ways a module
// moves in the real program, on the synthetic dump, as a person's clicks do (the module buttons, the right side's choice, a module's own window
// and putting it back), and after every step record what a person sees of the module: on screen (it and every container shown), its size,
// nothing covering its middle, its rows, and its grids drawing. FB4A: Account after each move; FB4R: each module on the right beside Family and
// beside Chart. The patient is the one with the most completed procedures, so Account has rows to show. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading;
using System.Windows.Forms;
using OpenPmsDental;
using OpenPmsDentalBusiness;

namespace WindowChecksTests.InProc {
	public static partial class InProcChecks {
		#region FB-4 helpers
		///<summary>The patient with the most completed procedures, selected as the patient selection does.</summary>
		private static long SelectPatientWithAccount(Ui ui,CheckResult checkResult) {
			long patNum=PIn.Long(DataCore.GetScalar("SELECT PatNum FROM procedurelog WHERE ProcStatus=2 GROUP BY PatNum ORDER BY COUNT(*) DESC LIMIT 1"));
			if(patNum==0) {
				patNum=1;
			}
			ui.Invoke(() => {
				if(FormOpenDental.PatNumCur!=patNum) {
					GlobalFormOpenDental.PatientSelected(Patients.GetPat(patNum),true);
				}
			});
			Thread.Sleep(500);
			checkResult.Note("Patient #"+patNum);
			return patNum;
		}

		///<summary>What a person sees of the module control: on screen, its size, what is on top at its middle, its rows, the grids that draw
		///nothing. Empty Problem when the module shows.</summary>
		private class ModuleSeen {
			public string Text="";
			public string Problem="";
			public int Rows=-1;
		}

		private static ModuleSeen SeeModule(Ui ui,Control control,string gridField) {
			return ui.Invoke(() => {
				ModuleSeen moduleSeen=new ModuleSeen();
				List<string> listProblems=new List<string>();
				bool isShown=control.Visible;
				string hidden="";
				for(Control controlParent=control.Parent;controlParent!=null;controlParent=controlParent.Parent) {
					if(!controlParent.Visible && hidden=="") {
						hidden=controlParent.Name;
					}
				}
				Form form=control.FindForm();
				string where=(control.Parent?.Name??"no parent")+" in "+(form?.Name??"no window");
				if(!isShown) {
					listProblems.Add("not visible");
				}
				if(hidden!="") {
					listProblems.Add("its container "+hidden+" is hidden");
				}
				if(control.Width<100 || control.Height<100) {
					listProblems.Add("size "+control.Width+"x"+control.Height);
				}
				//In the module area, the module fills what the right side leaves: its whole height, and its width up to the splitter.
				if(control.Parent!=null && control.Parent.Name=="splitterPanel1") {
					int widthRight=control.Parent.Controls.Cast<Control>().Where(x => x.Visible && (x.Name=="panelModuleRight" || x.Name=="panelModuleSplitter"))
						.Sum(x => x.Width);
					Size sizeWanted=new Size(control.Parent.ClientSize.Width-widthRight,control.Parent.ClientSize.Height);
					if(control.Location!=Point.Empty || control.Size!=sizeWanted) {
						listProblems.Add("at "+control.Left+","+control.Top+" "+control.Width+"x"+control.Height+", not filling its area ("+sizeWanted.Width+"x"
							+sizeWanted.Height+")");
					}
				}
				//What is on top at the module's middle, found the way a click finds it (the deepest shown child at that point).
				string onTop="";
				if(form!=null && isShown && hidden=="") {
					Point pointScreen=control.PointToScreen(new Point(control.Width/2,control.Height/2));
					Control controlAt=form;
					while(true) {
						Control child=controlAt.GetChildAtPoint(controlAt.PointToClient(pointScreen),GetChildAtPointSkip.Invisible);
						if(child==null) {
							break;
						}
						controlAt=child;
					}
					bool isInModule=false;
					for(Control c=controlAt;c!=null;c=c.Parent) {
						if(c==control) {
							isInModule=true;
						}
					}
					onTop=controlAt.Name+" ("+controlAt.GetType().Name+")";
					if(!isInModule) {
						listProblems.Add("covered at its middle by "+onTop);
						//The evidence: the module area's children in their docking order (last docked first), as the layout left them.
						Control controlArea=control.Parent?.Parent;
						if(controlArea!=null) {
							listProblems.Add(controlArea.Name+" holds: "+string.Join(", ",controlArea.Controls.Cast<Control>().Select((x,i) => i+" "+x.Name
								+" "+x.Bounds.X+","+x.Bounds.Y+" "+x.Width+"x"+x.Height+" "+x.Dock+(x.Visible ? "" : " hidden"))));
						}
					}
				}
				int rows=-1;
				if(gridField!="" && Ui.GetField(control,gridField) is Control gridRows) {
					rows=GridRows(gridRows).Count;
				}
				//Account: the Patient Account list and the Communications Log share the height, the list 3/5 of it when the module starts (Open Dental's
				//split); a list squeezed to its title shows no rows however many it holds.
				string split="";
				if(gridField=="gridAccount" && Ui.GetField(control,"splitContainerAccountCommLog") is OpenPmsDental.UI.SplitContainer splitContainer
					&& Ui.GetField(control,"gridAccount") is Control gridAccount && Ui.GetField(control,"gridComm") is Control gridComm)
				{
					split=", split "+splitContainer.SplitterDistance+" of "+splitContainer.Height+", list "+gridAccount.Height
						+", log "+gridComm.Height;
					if(gridAccount.Height*5<(gridAccount.Height+gridComm.Height)*2) {
						listProblems.Add("the Patient Account list squeezed to "+gridAccount.Height+" px beside a log of "+gridComm.Height+" px");
					}
				}
				List<string> listBlank=new List<string>();
				foreach(Control grid in Ui.AllControls(control).Where(x => (x.GetType().Name=="GridOD" || x.GetType().Name=="GridOld") && x.Visible && x.Width>0 && x.Height>0)) {
					using Bitmap bitmap=new Bitmap(grid.Width,grid.Height);
					grid.DrawToBitmap(bitmap,new Rectangle(0,0,grid.Width,grid.Height));
					if(WindowChecksTests.Shot.Bitmap(bitmap,null).CountColors<3) {
						listBlank.Add(grid.Name);
					}
				}
				if(listBlank.Count>0) {
					listProblems.Add("grids drawing nothing: "+string.Join(", ",listBlank));
				}
				moduleSeen.Text="in "+where+", "+control.Width+"x"+control.Height+(onTop=="" ? "" : ", on top at its middle "+onTop)
					+(rows<0 ? "" : ", "+rows+" rows")+split;
				moduleSeen.Problem=string.Join("; ",listProblems);
				moduleSeen.Rows=rows;
				return moduleSeen;
			});
		}

		///<summary>Records the module as seen after the step; fails when it does not show.</summary>
		private static void ExpectModuleShows(Ui ui,CheckResult checkResult,string step,Control control,string gridField,int rowsMinimum) {
			ModuleSeen moduleSeen=SeeModule(ui,control,gridField);
			checkResult.Note(step+": "+moduleSeen.Text);
			bool hasRows=rowsMinimum<=0 || moduleSeen.Rows>=rowsMinimum;
			checkResult.Expect(moduleSeen.Problem=="" && hasRows,step+": the module shows"+(rowsMinimum>0 ? " with its rows" : ""),moduleSeen.Problem+" ("+moduleSeen.Text+")");
		}

		///<summary>Runs the main window's method posted, as a click does, closing any message it shows (noted).</summary>
		private static void PostMain(Ui ui,string description,Action action) {
			List<IntPtr> listBefore=ui.GetWindows();
			Ui.Posted posted=ui.Post(description,action);
			System.Diagnostics.Stopwatch stopwatch=System.Diagnostics.Stopwatch.StartNew();
			while(!posted.ManualResetEventDone.WaitOne(200) && stopwatch.Elapsed.TotalSeconds<90) {
				foreach(IntPtr hwnd in ui.GetWindows().Where(x => !listBefore.Contains(x) && Native.IsDialogClass(x))) {
					ui.CheckResultCur?.Note(description+" asked: "+ui.DescribeWindow(hwnd)+"; closed");
					if(!Native.ClickDialogButton(hwnd,"OK") && !Native.ClickDialogButton(hwnd,"No")) {
						Native.CancelDialog(hwnd);
					}
					ui.WaitGone(hwnd);
				}
			}
			Thread.Sleep(800);//the BeginInvoke the step leaves (ModuleRight_Apply after a put back)
		}

		private static void Maximize(Ui ui) {
			ui.Invoke(() => FormMain.WindowState=FormWindowState.Maximized);
			Thread.Sleep(800);
		}
		#endregion FB-4 helpers

		public static void CheckFB4A(Ui ui,CheckResult checkResult) {
			Maximize(ui);
			SelectPatientWithAccount(ui,checkResult);
			Control controlAccount=ModuleControl("controlAccount");
			GoToModule(ui,EnumModuleType.Account);
			ExpectModuleShows(ui,checkResult,"Account",controlAccount,"gridAccount",1);
			checkResult.AddShot(ui.Shot(MainHwnd(ui),"FB4A-1-account.png"),"Account");
			GoToModule(ui,EnumModuleType.Family);
			GoToModule(ui,EnumModuleType.Account);
			ExpectModuleShows(ui,checkResult,"Family, then Account",controlAccount,"gridAccount",1);
			GoToModule(ui,EnumModuleType.Chart);
			GoToModule(ui,EnumModuleType.Account);
			ExpectModuleShows(ui,checkResult,"Chart, then Account",controlAccount,"gridAccount",1);
			//On the right beside Family, then back alone
			GoToModule(ui,EnumModuleType.Family);
			string refusal=ui.Invoke(() => (string)Ui.Call(FormMain,"ModuleRight_GetRefusal",EnumModuleType.Account));//a small screen has no room for both
			if(refusal!="") {
				checkResult.Note("Account beside Family: "+refusal);
			}
			else {
				PostMain(ui,"Account on the right beside Family",() => Ui.Call(FormMain,"ModuleRight_Choose",EnumModuleType.Account));
				ExpectModuleShows(ui,checkResult,"Account on the right beside Family",controlAccount,"gridAccount",1);
				checkResult.AddShot(ui.Shot(MainHwnd(ui),"FB4A-2-account-right.png"),"Account on the right beside Family");
				PostMain(ui,"The right side closed",() => Ui.Call(FormMain,"ModuleRight_Choose",EnumModuleType.None));
				GoToModule(ui,EnumModuleType.Account);
				ExpectModuleShows(ui,checkResult,"The right side closed, then Account",controlAccount,"gridAccount",1);
				//Account's button while it is on the right beside Family: it moves to the left
				GoToModule(ui,EnumModuleType.Family);
				PostMain(ui,"Account on the right beside Family again",() => Ui.Call(FormMain,"ModuleRight_Choose",EnumModuleType.Account));
				GoToModule(ui,EnumModuleType.Account);
				ExpectModuleShows(ui,checkResult,"Account's button while Account is on the right",controlAccount,"gridAccount",1);
				GoToModule(ui,EnumModuleType.Family);
				ExpectModuleShows(ui,checkResult,"Family again: its own choice on the right, Account",controlAccount,"gridAccount",1);
				PostMain(ui,"The right side closed",() => Ui.Call(FormMain,"ModuleRight_Choose",EnumModuleType.None));
			}
			//In its own window, then put back
			PostMain(ui,"Account in its own window",() => Ui.Call(FormMain,"ModuleWindows_Open",EnumModuleType.Account,null));
			ExpectModuleShows(ui,checkResult,"Account in its own window",controlAccount,"gridAccount",1);
			PostMain(ui,"Account's window put back",() => Ui.Call(FormMain,"ModuleWindows_PutBack",EnumModuleType.Account,false));
			GoToModule(ui,EnumModuleType.Account);
			ExpectModuleShows(ui,checkResult,"Account's window put back, then Account",controlAccount,"gridAccount",1);
			checkResult.AddShot(ui.Shot(MainHwnd(ui),"FB4A-3-account-after-window.png"),"Account after its own window");
			//The main window resized after Chart has been shown (its tooth chart grip made) and Account has moved after Chart among the module area's
			//controls: every module is laid out again.
			GoToModule(ui,EnumModuleType.Chart);
			GoToModule(ui,EnumModuleType.Account);
			ui.Invoke(() => {
				FormMain.WindowState=FormWindowState.Normal;
				FormMain.Bounds=new Rectangle(FormMain.Left,FormMain.Top,Math.Max(1000,FormMain.Width-200),Math.Max(700,FormMain.Height-100));
			});
			Thread.Sleep(800);
			ExpectModuleShows(ui,checkResult,"The main window made smaller, Account",controlAccount,"gridAccount",1);
			Maximize(ui);
			ExpectModuleShows(ui,checkResult,"The main window maximised again, Account",controlAccount,"gridAccount",1);
			checkResult.AddShot(ui.Shot(MainHwnd(ui),"FB4A-4-account-after-resize.png"),"Account after the main window was resized");
		}

		public static void CheckFB4R(Ui ui,CheckResult checkResult) {
			Maximize(ui);
			SelectPatientWithAccount(ui,checkResult);
			foreach(EnumModuleType moduleLeft in new[] { EnumModuleType.Family,EnumModuleType.Chart }) {
				GoToModule(ui,moduleLeft);
				List<EnumModuleType> listRight=ModuleWindowRules.GetRightChoices(moduleLeft).ToList();
				foreach(EnumModuleType moduleRight in listRight) {
					string refusal=ui.Invoke(() => (string)Ui.Call(FormMain,"ModuleRight_GetRefusal",moduleRight));
					if(refusal!="") {
						checkResult.Note(moduleRight+" beside "+moduleLeft+": "+refusal);
						continue;
					}
					PostMain(ui,moduleRight+" on the right beside "+moduleLeft,() => Ui.Call(FormMain,"ModuleRight_Choose",moduleRight));
					Control control=ui.Invoke(() => (Control)Ui.Call(FormMain,"ModuleWindows_GetControl",moduleRight));
					ExpectModuleShows(ui,checkResult,moduleRight+" on the right beside "+moduleLeft,control,"",0);
					checkResult.AddShot(ui.Shot(MainHwnd(ui),"FB4R-"+moduleLeft+"-"+moduleRight+".png"),moduleRight+" beside "+moduleLeft);
				}
				PostMain(ui,"The right side closed",() => Ui.Call(FormMain,"ModuleRight_Choose",EnumModuleType.None));
			}
		}
	}
}
