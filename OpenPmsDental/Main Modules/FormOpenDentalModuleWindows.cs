// FB-2c (docs/specs/fb2-modules-side-by-side.md, section 5): modules in their own windows, the main window's side. The main window has one instance
// of each module; opening a module in its own window moves that instance into a FormModuleWindow and putting it back moves it home, so a module
// in a window stays visible and follows the patient, the signals and RefreshCurrentModule as it does in the main window. The rules are in
// ModuleWindowRules (no window); here are the module bar's menu, the moves, the refresh of the other modules after one changed data, the notes
// saved on leaving a window, and the layout remembered per user on this computer.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDentalBusiness;

namespace OpenPmsDental {
	public partial class FormOpenDental {
		///<summary>The modules in their own windows.</summary>
		private readonly Dictionary<EnumModuleType,FormModuleWindow> _dictModuleWindows=new Dictionary<EnumModuleType,FormModuleWindow>();
		///<summary>The patient each module last showed (from its ModuleRefreshed), so a window that missed a patient change catches up.</summary>
		private readonly Dictionary<EnumModuleType,long> _dictModulePatNums=new Dictionary<EnumModuleType,long>();
		///<summary>Windows minimised since a patient change or an edit elsewhere: refreshed when restored (5.6).</summary>
		private readonly HashSet<EnumModuleType> _hashSetModulesStale=new HashSet<EnumModuleType>();
		private readonly ModuleRefreshGuard _moduleRefreshGuard=new ModuleRefreshGuard();
		///<summary>The module the main window shows, and the one it showed before (the fallback of 5.1).</summary>
		private EnumModuleType _moduleShownInMain;
		private EnumModuleType _modulePreviousInMain;
		private ContextMenuStrip? _contextMenuStripModuleBar;

		///<summary>Startup: the module bar's menu, and the modules' refresh events.</summary>
		private void ModuleWindows_Start() {
			moduleBar.ButtonMenuRequested+=ModuleWindows_MenuRequested;
			controlFamily.ModuleRefreshed+=(sender,patNum) => ModuleWindows_ModuleRefreshed(EnumModuleType.Family,patNum);
			controlAccount.ModuleRefreshed+=(sender,patNum) => ModuleWindows_ModuleRefreshed(EnumModuleType.Account,patNum);
			controlTreat.ModuleRefreshed+=(sender,patNum) => ModuleWindows_ModuleRefreshed(EnumModuleType.TreatPlan,patNum);
			controlChart.ModuleRefreshed+=(sender,patNum) => ModuleWindows_ModuleRefreshed(EnumModuleType.Chart,patNum);
			controlAppt.ModuleRefreshed+=(sender,patNum) => ModuleWindows_ModuleRefreshed(EnumModuleType.Appointments,patNum);
			ODEvent.Fired+=ModuleWindows_ODEventFired;
		}

		#region Where the modules are
		private Control? ModuleWindows_GetControl(EnumModuleType moduleType) {
			switch(moduleType) {
				case EnumModuleType.Appointments: return controlAppt;
				case EnumModuleType.Family: return controlFamily;
				case EnumModuleType.Account: return controlAccount;
				case EnumModuleType.TreatPlan: return controlTreat;
				case EnumModuleType.Chart: return controlChart;
				case EnumModuleType.Imaging: return controlImages;
				case EnumModuleType.Manage: return controlManage;
				default: return null;
			}
		}

		///<summary>Whether the module is in its own window.</summary>
		internal bool ModuleWindows_IsInWindow(EnumModuleType moduleType) {
			return _dictModuleWindows.ContainsKey(moduleType);
		}

		private bool ModuleWindows_IsInWindow(Control control) {
			return _dictModuleWindows.Keys.Any(x => ModuleWindows_GetControl(x)==control);
		}

		///<summary>Whether the module is in its own window or on the right side (5.11): not the main window's module.</summary>
		private bool ModuleWindows_IsElsewhere(Control control) {
			return ModuleWindows_IsInWindow(control) || (_moduleSideHost!=null && _moduleSideHost.ControlRight==control);
		}

		///<summary>Whether the module is the one shown in the main window (visible, not in its own window and not on the right side).</summary>
		private bool ModuleWindows_IsShownInMain(Control? control) {
			return control!=null && control.Visible && !ModuleWindows_IsElsewhere(control);
		}

		///<summary>Hides a module of the main window; a module in its own window or on the right side stays shown there.</summary>
		private void ModuleWindows_HideInMain(Control control) {
			if(!ModuleWindows_IsElsewhere(control)) {
				control.Visible=false;
			}
		}

		///<summary>Whether the user may open the module, without a message.</summary>
		private bool ModuleWindows_MayOpen(EnumModuleType moduleType) {
			if(!moduleBar.IsModuleVisible(moduleType)) {
				return false;
			}
			EnumPermType permType=GetModulePermission(moduleType);
			return permType!=EnumPermType.None && Security.IsAuthorized(permType,suppressMessage:true);
		}

		private string ModuleWindows_GetRefusal(EnumModuleType moduleType) {
			bool isEcwFamily=Programs.UsingEcwTightOrFullMode() || (HL7Defs.IsExistingHL7Enabled() && HL7Defs.GetOneDeepEnabled()?.ShowDemographics==HL7ShowDemographics.Hide);
			return ModuleWindowRules.GetOpenRefusal(moduleType,isHidden:!moduleBar.IsModuleVisible(moduleType),isEcwFamily,
				mayOpen:ModuleWindows_MayOpen(moduleType),
				isAnotherLeftInMain:ModuleWindowRules.IsAnotherLeftInMain(moduleType,_dictModuleWindows.Keys,ModuleWindows_MayOpen));
		}

		///<summary>The modules on screen and refreshed: the main window's and every window that is not minimised.</summary>
		private List<EnumModuleType> ModuleWindows_GetLive() {
			List<EnumModuleType> listLive=new List<EnumModuleType>();
			if(moduleBar.SelectedModule!=EnumModuleType.None) {
				listLive.Add(moduleBar.SelectedModule);
			}
			if(_moduleRight!=EnumModuleType.None) {
				listLive.Add(_moduleRight);
			}
			listLive.AddRange(_dictModuleWindows.Where(x => x.Value.WindowState!=FormWindowState.Minimized).Select(x => x.Key));
			return listLive;
		}
		#endregion Where the modules are

		#region The module bar
		private void ModuleWindows_MenuRequested(object? sender,ModuleBarMenuEventArgs e) {
			if(Security.CurUser==null) {
				return;
			}
			if(e.IsShiftClick) {
				if(ModuleWindows_IsInWindow(e.ModuleType)) {
					ModuleWindows_Show(e.ModuleType);
				}
				else {
					ModuleWindows_Open(e.ModuleType,null);
				}
				return;
			}
			_contextMenuStripModuleBar?.Dispose();
			_contextMenuStripModuleBar=new ContextMenuStrip();
			_contextMenuStripModuleBar.ShowItemToolTips=true;
			EnumModuleType moduleType=e.ModuleType;
			if(ModuleWindows_IsInWindow(moduleType)) {
				_contextMenuStripModuleBar.Items.Add(new ToolStripMenuItem(Lan.g(this,"Show its window"),null,(s,a) => ModuleWindows_Show(moduleType)) { Name="ShowModuleWindow" });
				_contextMenuStripModuleBar.Items.Add(new ToolStripMenuItem(Lan.g(this,"Put back in the main window"),null,(s,a) => ModuleWindows_PutBack(moduleType,isKeptOpen:false)) { Name="PutBackModule" });
			}
			else {
				ToolStripMenuItem menuItemOpen=new ToolStripMenuItem(Lan.g(this,"Open in its own window"),null,(s,a) => ModuleWindows_Open(moduleType,null)) {
					Name="OpenModuleWindow",ShortcutKeyDisplayString=Lan.g(this,"Shift+Click") };
				string refusal=ModuleWindows_GetRefusal(moduleType);
				if(refusal!="") {
					menuItemOpen.Enabled=false;
					menuItemOpen.ToolTipText=Lan.g(this,refusal);
				}
				_contextMenuStripModuleBar.Items.Add(menuItemOpen);
			}
			//5.11: the right side of the main window, beside the module shown there
			if(moduleType==_moduleRight) {
				_contextMenuStripModuleBar.Items.Add(new ToolStripMenuItem(Lan.g(this,"Remove from the right side"),null,(s,a) => ModuleRight_Choose(EnumModuleType.None)) { Name="RemoveModuleRight" });
			}
			else if(moduleType!=moduleBar.SelectedModule && ModuleWindowRules.ListModulesOffered.Contains(moduleType)) {
				ToolStripMenuItem menuItemRight=new ToolStripMenuItem(Lan.g(this,"Show on the right side"),null,(s,a) => ModuleRight_Choose(moduleType)) { Name="ShowModuleRight" };
				string refusalRight=ModuleRight_GetRefusal(moduleType);
				_contextMenuStripModuleBar.Items.Add(menuItemRight);
				if(refusalRight!="") {//why not, said where staff read it, with its own window offered above
					menuItemRight.Enabled=false;
					_contextMenuStripModuleBar.Items.Add(new ToolStripMenuItem(refusalRight) { Name="ModuleRightRefusal",Enabled=false });
				}
			}
			_contextMenuStripModuleBar.Show(e.PointScreen);
		}

		///<summary>A left click on a module that is in its own window brings its window forward (5.1). True when it was.</summary>
		private bool ModuleWindows_TryShowInsteadOfSwitch(EnumModuleType moduleType) {
			if(!ModuleWindows_IsInWindow(moduleType)) {
				return false;
			}
			ModuleWindows_Show(moduleType);
			return true;
		}
		#endregion The module bar

		#region Open, show, put back
		///<summary>Opens the module in its own window (5.1 and 5.3): at the saved place when lineSaved is on a screen, else the first place.</summary>
		private void ModuleWindows_Open(EnumModuleType moduleType,ModuleWindowLine? lineSaved) {
			if(ModuleWindows_IsInWindow(moduleType)) {
				ModuleWindows_Show(moduleType);
				return;
			}
			string refusal=ModuleWindows_GetRefusal(moduleType);
			if(refusal!="") {
				if(lineSaved==null) {
					MsgBox.Show(this,refusal);
				}
				return;
			}
			if(!IsModuleAuthorized(moduleType)) {
				return;
			}
			Control? control=ModuleWindows_GetControl(moduleType);
			if(control==null) {
				return;
			}
			if(moduleType==_moduleRight) {
				ModuleRight_Release();//one place at a time; the choice is kept for when the module is back
			}
			bool wasShownInMain=moduleBar.SelectedModule==moduleType && control.Visible;
			if(moduleType==EnumModuleType.Chart) {
				ChartLetterL.WatchProgramClosing(this);//only the first window counts: it must be the main window (7.2, FB-2c-3)
			}
			using(_moduleRefreshGuard.EnterMain()) {
				ModuleWindows_Initialize(moduleType);//once, while the module is still in the main window
				if(wasShownInMain) {
					UnselectActive();
					AllNeutral();
				}
				FormModuleWindow formModuleWindow=new FormModuleWindow(moduleType,ModuleWindows_GetTitle(moduleType),ModuleWindows_GetMinimumSize96(moduleType));
				formModuleWindow.Icon=Icon;
				List<Rectangle> listWorkingAreas=System.Windows.Forms.Screen.AllScreens.Select(x => x.WorkingArea).ToList();
				bool isMaximized;
				if(lineSaved!=null && ModuleWindowRules.IsOnAScreen(lineSaved.Bounds,listWorkingAreas)) {
					formModuleWindow.Bounds=lineSaved.Bounds;
					isMaximized=lineSaved.IsMaximized;
				}
				else {
					formModuleWindow.Bounds=ModuleWindowRules.GetFirstBounds(System.Windows.Forms.Screen.FromControl(this).WorkingArea,listWorkingAreas,out isMaximized);
				}
				formModuleWindow.EventPutBackRequested+=(sender,e) => ModuleWindows_PutBack(moduleType,isKeptOpen:false);
				formModuleWindow.EventMinimizedChanged+=(sender,isMinimized) => ModuleWindows_MinimizedChanged(moduleType,isMinimized);
				formModuleWindow.EventLeft+=(sender,e) => ModuleWindows_SaveNotes(moduleType);
				formModuleWindow.EventLayoutNeeded+=(sender,e) => ModuleWindows_Layout(moduleType);
				formModuleWindow.KeyDown+=(sender,e) => ModuleWindows_KeyDown(moduleType,e);
				formModuleWindow.Show();//not owned: an owned window would stay above the main window (5.2)
				if(isMaximized) {
					formModuleWindow.WindowState=FormWindowState.Maximized;
				}
				LayoutManager.TransferTo(formModuleWindow.GetLayoutManager(),control,formModuleWindow);
				_dictModuleWindows[moduleType]=formModuleWindow;
				moduleBar.SetPlace(moduleType,EnumModulePlace.OwnWindow);
				control.Visible=true;
				ModuleWindows_Select(moduleType);
				ModuleWindows_Layout(moduleType);
				if(wasShownInMain) {
					EnumModuleType moduleFallback=ModuleWindowRules.GetFallback(moduleType,_modulePreviousInMain,_dictModuleWindows.Keys,ModuleWindows_MayOpen);
					moduleBar.SelectedModule=moduleFallback;
					SetModuleSelected(true);
				}
				moduleBar.Invalidate();
				formModuleWindow.Activate();
			}
			CrashReport.Note("Module window: "+moduleType+" opened");//FB-1
			ModuleWindows_Remember(moduleType,isOpen:true);
		}

		///<summary>Brings the module's window forward, restoring it when minimised.</summary>
		private void ModuleWindows_Show(EnumModuleType moduleType) {
			if(!_dictModuleWindows.TryGetValue(moduleType,out FormModuleWindow? formModuleWindow)) {
				return;
			}
			if(formModuleWindow.WindowState==FormWindowState.Minimized) {
				formModuleWindow.WindowState=FormWindowState.Normal;
			}
			formModuleWindow.Activate();
		}

		///<summary>Puts the module back in the main window (5.3), not shown there, and closes its window. isKeptOpen: the window is remembered as open
		///for the next sign-in (log off, exit); false when the user closed it.</summary>
		private void ModuleWindows_PutBack(EnumModuleType moduleType,bool isKeptOpen) {
			if(!_dictModuleWindows.TryGetValue(moduleType,out FormModuleWindow? formModuleWindow)) {
				return;
			}
			Control? control=ModuleWindows_GetControl(moduleType);
			ModuleWindows_Remember(moduleType,isOpen:isKeptOpen);
			ModuleWindows_SaveNotes(moduleType);
			using(_moduleRefreshGuard.EnterMain()) {
				if(control!=null) {
					if(control.Visible) {
						ModuleWindows_Unselect(moduleType);
					}
					control.Visible=false;
					formModuleWindow.GetLayoutManager().TransferTo(LayoutManager,control,splitContainer.Panel1);
				}
				_dictModuleWindows.Remove(moduleType);
				_hashSetModulesStale.Remove(moduleType);
				moduleBar.SetPlace(moduleType,EnumModulePlace.Main);
				formModuleWindow.IsClosingByProgram=true;
				formModuleWindow.Close();
				formModuleWindow.Dispose();
			}
			CrashReport.Note("Module window: "+moduleType+" put back");//FB-1
			if(!isKeptOpen) {
				BeginInvoke((Action)ModuleRight_Apply);//5.11: it may be the right side's choice
			}
		}

		///<summary>Log off and exit (5.10): every module back, each remembered as open for the user's next sign-in.</summary>
		private void ModuleWindows_PutBackAll() {
			ModuleRight_Release();//5.11: the right side's module too; the choices are kept
			foreach(EnumModuleType moduleType in _dictModuleWindows.Keys.ToList()) {
				ModuleWindows_PutBack(moduleType,isKeptOpen:true);
			}
		}

		///<summary>A module hidden while in its window (Show Features or HL7 changed) goes back (5.10).</summary>
		private void ModuleWindows_PutBackHidden() {
			foreach(EnumModuleType moduleType in _dictModuleWindows.Keys.Where(x => !moduleBar.IsModuleVisible(x)).ToList()) {
				ModuleWindows_PutBack(moduleType,isKeptOpen:false);
			}
			if(_moduleRight!=EnumModuleType.None && !moduleBar.IsModuleVisible(_moduleRight)) {
				ModuleRight_Release();
			}
		}

		///<summary>Sign-in: the windows the user had open on this computer open again where they were (5.8).</summary>
		private void ModuleWindows_Restore() {
			if(Security.CurUser==null) {
				return;
			}
			long userNum=Security.CurUser.UserNum;
			foreach(ModuleWindowLine line in ModuleWindows_ReadFile().Where(x => x.UserNum==userNum && x.IsOpen)) {
				try {
					ModuleWindows_Open(line.ModuleType,line);
				}
				catch(Exception ex) when(ex is InvalidOperationException || ex is ArgumentException || ex is ApplicationException) {
					Logger.WriteLine("FB-2c: the "+line.ModuleType+" window did not open again: "+ex.GetType().Name+" "+ex.Message,"ModuleWindows");
				}
			}
			ModuleRight_Apply();//5.11: the user's right side beside the module shown
		}
		#endregion Open, show, put back

		#region The module in its window
		private void ModuleWindows_Select(EnumModuleType moduleType) {
			using(_moduleRefreshGuard.EnterMain()) {
				ModuleWindows_Initialize(moduleType);
				switch(moduleType) {
					case EnumModuleType.Appointments:
						controlAppt.ModuleSelected(PatNumCur);
						break;
					case EnumModuleType.Family:
						controlFamily.ModuleSelected(PatNumCur);
						break;
					case EnumModuleType.Account:
						controlAccount.ModuleSelected(PatNumCur);
						break;
					case EnumModuleType.TreatPlan:
						controlTreat.ModuleSelected(PatNumCur,true);
						break;
					case EnumModuleType.Chart:
						controlChart.ModuleSelected(PatNumCur,true);
						break;
					case EnumModuleType.Imaging:
						controlImages?.ModuleSelected(PatNumCur);
						break;
					case EnumModuleType.Manage:
						controlManage.ModuleSelected(PatNumCur);
						break;
				}
			}
			_hashSetModulesStale.Remove(moduleType);
			ModuleWindows_UpdateTitle(moduleType);
		}

		///<summary>The module's one-time start, as SetModuleSelected does it (each module runs it once).</summary>
		private void ModuleWindows_Initialize(EnumModuleType moduleType) {
			switch(moduleType) {
				case EnumModuleType.Appointments: controlAppt.InitializeOnStartup(); break;
				case EnumModuleType.Family: controlFamily.InitializeOnStartup(); break;
				case EnumModuleType.Account: controlAccount.InitializeOnStartup(); break;
				case EnumModuleType.TreatPlan: controlTreat.InitializeOnStartup(); break;
				case EnumModuleType.Chart: controlChart.InitializeOnStartup(); break;
				case EnumModuleType.Imaging: controlImages?.InitializeOnStartup(); break;
			}
		}

		private void ModuleWindows_Unselect(EnumModuleType moduleType) {
			switch(moduleType) {
				case EnumModuleType.Appointments: controlAppt.ModuleUnselected(); break;
				case EnumModuleType.Family: controlFamily.ModuleUnselected(); break;
				case EnumModuleType.Account: controlAccount.ModuleUnselected(); break;
				case EnumModuleType.TreatPlan: controlTreat.ModuleUnselected(); break;
				case EnumModuleType.Chart: controlChart.ModuleUnselected(false); break;
				case EnumModuleType.Imaging: controlImages?.ModuleUnselected(); break;
			}
		}

		///<summary>The module's keys in its window: the function keys of Appointments and Chart, Imaging's capture key (as the main window's KeyDown).
		///</summary>
		private void ModuleWindows_KeyDown(EnumModuleType moduleType,KeyEventArgs e) {
			if(e.KeyCode==Keys.F10) {
				e.SuppressKeyPress=true;
			}
			bool isFunctionKey=e.KeyCode>=Keys.F1 && e.KeyCode<=Keys.F12;
			if(moduleType==EnumModuleType.Appointments && isFunctionKey && controlAppt.Visible) {
				controlAppt.FunctionKeyPress(e.KeyCode);
			}
			else if(moduleType==EnumModuleType.Chart && isFunctionKey && controlChart.Visible) {
				controlChart.FunctionKeyPressContrChart(e.KeyCode);
			}
			else if(moduleType==EnumModuleType.Imaging && controlImages!=null && controlImages.Visible) {
				controlImages.ControlImages_KeyDown(e.KeyCode);
			}
		}

		private void ModuleWindows_Layout(EnumModuleType moduleType) {
			if(!_dictModuleWindows.TryGetValue(moduleType,out FormModuleWindow? formModuleWindow) || formModuleWindow.WindowState==FormWindowState.Minimized) {
				return;
			}
			if(formModuleWindow.PanelClient!=null) {
				formModuleWindow.GetLayoutManager().LayoutControlBoundsAndFonts(formModuleWindow.PanelClient);
			}
			ModuleWindows_LayOutModule(moduleType);
		}

		///<summary>The module's own layout after its size changed, wherever it is.</summary>
		private void ModuleWindows_LayOutModule(EnumModuleType moduleType) {
			switch(moduleType) {
				case EnumModuleType.Appointments: controlAppt.LayoutControls(); break;
				case EnumModuleType.Family: controlFamily.Update(); break;
				case EnumModuleType.Account: controlAccount.LayoutPanelsAndRefreshMainGrids(); break;
				case EnumModuleType.TreatPlan: controlTreat.Update(); break;
				case EnumModuleType.Chart: controlChart.LayoutControls(); break;
				case EnumModuleType.Imaging: controlImages?.LayoutControls(); break;
				case EnumModuleType.Manage: controlManage.Update(); break;
			}
		}

		///<summary>Notes are saved when the user leaves the window, as the main window saves them on Deactivate (5.7).</summary>
		private void ModuleWindows_SaveNotes(EnumModuleType moduleType) {
			if(Security.CurUser==null) {
				return;
			}
			if(moduleType==EnumModuleType.Account) {
				if(controlAccount.canUpdateUrgFinNote()) {
					controlAccount.UpdateUrgFinNote(EnumNoteSave.Unasked);
				}
				if(controlAccount.canUpdateFinNote()) {
					controlAccount.UpdateFinNote(EnumNoteSave.Unasked);
				}
			}
			else if(moduleType==EnumModuleType.Chart && controlChart.IsTreatmentNoteChanged) {
				controlChart.UpdateTreatmentNote(EnumNoteSave.Unasked);
			}
			else if(moduleType==EnumModuleType.TreatPlan && controlTreat.HasNoteChanged) {
				controlTreat.UpdateTPNoteIfNeeded();
			}
		}

		///<summary>A minimised window's module is hidden, so no refresh reaches it; restored, it is shown and refreshed (5.6).</summary>
		private void ModuleWindows_MinimizedChanged(EnumModuleType moduleType,bool isMinimized) {
			Control? control=ModuleWindows_GetControl(moduleType);
			if(control==null || !ModuleWindows_IsInWindow(moduleType)) {
				return;
			}
			if(isMinimized) {
				ModuleWindows_SaveNotes(moduleType);
				control.Visible=false;
				_hashSetModulesStale.Add(moduleType);
				return;
			}
			control.Visible=true;
			ModuleWindows_Layout(moduleType);
			if(_hashSetModulesStale.Contains(moduleType) || !_dictModulePatNums.TryGetValue(moduleType,out long patNum) || patNum!=PatNumCur) {
				ModuleWindows_Select(moduleType);
			}
		}

		private string ModuleWindows_GetTitle(EnumModuleType moduleType) {
			string name=Lan.g(this,ModuleWindowRules.GetModuleName(moduleType));
			if(PatNumCur==0) {
				return name;
			}
			Patient patient=Patients.GetLim(PatNumCur);
			return patient.PatNum==0 ? name : name+" - "+patient.GetNameFL();
		}

		private void ModuleWindows_UpdateTitle(EnumModuleType moduleType) {
			if(_dictModuleWindows.TryGetValue(moduleType,out FormModuleWindow? formModuleWindow)) {
				formModuleWindow.Text=ModuleWindows_GetTitle(moduleType);
			}
		}

		///<summary>The module's minimum in its window at 96 dpi: its natural width on the layout grid, so nothing is cut (5.2).</summary>
		private static Size ModuleWindows_GetMinimumSize96(EnumModuleType moduleType) {
			return ModuleWindowRules.GetMinimumSize96(moduleType);
		}
		#endregion The module in its window

		#region Keeping the modules current
		///<summary>5.6: a module refreshed itself after its own action: the other live modules are refreshed once, after this message.</summary>
		private void ModuleWindows_ModuleRefreshed(EnumModuleType moduleType,long patNum) {
			_dictModulePatNums[moduleType]=patNum;
			if(_dictModuleWindows.Count==0) {
				return;//no module window: as today
			}
			List<EnumModuleType> listTargets=_moduleRefreshGuard.GetTargets(moduleType,ModuleWindows_GetLive());
			if(listTargets.Count==0) {
				return;
			}
			BeginInvoke((Action)(() => _moduleRefreshGuard.Pass(() => {
				foreach(EnumModuleType moduleTarget in listTargets) {
					ModuleWindows_RefreshOne(moduleTarget);
				}
			})));
			foreach(EnumModuleType moduleMinimized in _dictModuleWindows.Where(x => x.Value.WindowState==FormWindowState.Minimized).Select(x => x.Key)) {
				_hashSetModulesStale.Add(moduleMinimized);
			}
		}

		///<summary>Refreshes one live module for the current patient, wherever it is.</summary>
		private void ModuleWindows_RefreshOne(EnumModuleType moduleType) {
			if(Security.CurUser==null) {
				return;
			}
			switch(moduleType) {
				case EnumModuleType.Appointments:
					if(controlAppt.Visible) {
						controlAppt.RefreshModuleDataPatient(PatNumCur);
						controlAppt.RefreshModuleScreenButtonsRight();
					}
					break;
				case EnumModuleType.Family:
					if(controlFamily.Visible) {
						controlFamily.ModuleSelected(PatNumCur);
					}
					break;
				case EnumModuleType.Account:
					if(controlAccount.Visible) {
						controlAccount.ModuleSelected(PatNumCur);
					}
					break;
				case EnumModuleType.TreatPlan:
					if(controlTreat.Visible) {
						controlTreat.ModuleSelected(PatNumCur);
					}
					break;
				case EnumModuleType.Chart:
					if(controlChart.Visible) {
						controlChart.ModuleSelected(PatNumCur,true);
					}
					break;
				case EnumModuleType.Imaging:
					if(controlImages!=null && controlImages.Visible) {
						controlImages.ModuleSelected(PatNumCur);
					}
					break;
			}
		}

		///<summary>After a patient change: the windows' titles, and a window that missed the change (a Go To from a report) catches up.</summary>
		private void ModuleWindows_ODEventFired(ODEventArgs e) {
			if(e.EventType!=ODEventType.Patient || _dictModuleWindows.Count==0) {
				return;
			}
			this.InvokeIfRequired(() => BeginInvoke((Action)(() => {
				foreach(EnumModuleType moduleType in _dictModuleWindows.Keys.ToList()) {
					ModuleWindows_UpdateTitle(moduleType);
					if(_dictModuleWindows[moduleType].WindowState==FormWindowState.Minimized) {
						_hashSetModulesStale.Add(moduleType);
						continue;
					}
					if(!_dictModulePatNums.TryGetValue(moduleType,out long patNum) || patNum!=PatNumCur) {
						ModuleWindows_Select(moduleType);
					}
				}
			})));
		}
		#endregion Keeping the modules current

		#region The layout file
		private static string ModuleWindows_GetFilePath() {
			string folderAppData=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
			if(string.IsNullOrEmpty(folderAppData)) {
				folderAppData=Path.GetTempPath();
			}
			return Path.Combine(folderAppData,ProgramNames.LocalAppDataFolderName,ModuleWindowsFile.FILE_NAME);
		}

		private static List<ModuleWindowLine> ModuleWindows_ReadFile() {
			string path=ModuleWindows_GetFilePath();
			try {
				if(!File.Exists(path) || new FileInfo(path).Length>1_000_000) {
					return new List<ModuleWindowLine>();
				}
				List<string> listProblems=new List<string>();
				List<ModuleWindowLine> listLines=ModuleWindowsFile.Parse(File.ReadAllText(path),listProblems);
				foreach(string problem in listProblems) {
					Logger.WriteLine("FB-2c: "+ModuleWindowsFile.FILE_NAME+": "+problem+", skipped","ModuleWindows");
				}
				return listLines;
			}
			catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException) {
				Logger.WriteLine("FB-2c: "+ModuleWindowsFile.FILE_NAME+" was not read: "+ex.GetType().Name,"ModuleWindows");
				return new List<ModuleWindowLine>();
			}
		}

		///<summary>Keeps the module's window place for the user (its restore bounds and whether maximised), and whether it is open.</summary>
		private void ModuleWindows_Remember(EnumModuleType moduleType,bool isOpen) {
			if(Security.CurUser==null || !_dictModuleWindows.TryGetValue(moduleType,out FormModuleWindow? formModuleWindow)) {
				return;
			}
			Rectangle rectangle=formModuleWindow.WindowState==FormWindowState.Normal ? formModuleWindow.Bounds : formModuleWindow.RestoreBounds;
			ModuleWindowLine line=new ModuleWindowLine { UserNum=Security.CurUser.UserNum,ModuleType=moduleType,Bounds=rectangle,
				IsMaximized=formModuleWindow.WindowState==FormWindowState.Maximized,IsOpen=isOpen };
			string path=ModuleWindows_GetFilePath();
			try {
				Directory.CreateDirectory(Path.GetDirectoryName(path)!);
				File.WriteAllText(path,ModuleWindowsFile.Format(ModuleWindowsFile.Put(ModuleWindows_ReadFile(),line)));
			}
			catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException) {
				Logger.WriteLine("FB-2c: "+ModuleWindowsFile.FILE_NAME+" was not written: "+ex.GetType().Name,"ModuleWindows");
			}
		}
		#endregion The layout file
	}
}
