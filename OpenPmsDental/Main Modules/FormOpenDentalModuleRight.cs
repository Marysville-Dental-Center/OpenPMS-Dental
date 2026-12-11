// FB-2c (docs/specs/fb2-modules-side-by-side.md, 5.11; owner, 2026-12-02: "Both", "Per left module"): a second module on the right side of the
// main window. Each user's choice is kept per left module on this computer (ModuleRightSide.txt); clicking a module shows it on the left and its
// own choice on the right; the default is None, so nothing changes until a user chooses. The right module is moved into ModuleSideHost (one
// instance), stays visible and so follows the patient, the signals and RefreshCurrentModule like the left one. When the two do not fit, the right
// side is not shown and the menu says why. The module bar's right-click offers Show on the right side; the chooser at the right end of the right
// module's toolbar row changes or closes it.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;

namespace OpenPmsDental {
	public partial class FormOpenDental {
		private ModuleSideHost? _moduleSideHost;
		///<summary>The module on the right side, None when the left module is alone.</summary>
		private EnumModuleType _moduleRight;
		///<summary>The left module's width the user set with the splitter, at 96 dpi; 0 for its natural width.</summary>
		private int _widthLeftWanted96;
		private List<ModuleRightChoice>? _listRightChoices;
		private long _userNumRightChoices;
		private FormWindowState _windowStateLastRight;

		private ModuleSideHost ModuleRight_GetHost() {
			if(_moduleSideHost==null) {
				_moduleSideHost=new ModuleSideHost(LayoutManager,splitContainer.Panel1);
				_moduleSideHost.EventChosen+=(sender,item) => ModuleRight_Chosen(item);
				_moduleSideHost.EventClosed+=(sender,e) => ModuleRight_Choose(EnumModuleType.None);
				_moduleSideHost.EventSplitterMoved+=(sender,widthLeft96) => {
					_widthLeftWanted96=widthLeft96;
					ModuleRight_Apply();
				};
				SizeChanged+=(sender,e) => {
					if(WindowState!=_windowStateLastRight) {//maximise and restore raise no ResizeEnd
						_windowStateLastRight=WindowState;
						BeginInvoke((Action)ModuleRight_Apply);
					}
				};
			}
			return _moduleSideHost;
		}

		///<summary>The user's kept choices, read again when the user changes.</summary>
		private List<ModuleRightChoice> ModuleRight_GetChoices() {
			long userNum=Security.CurUser?.UserNum??0;
			if(_listRightChoices==null || _userNumRightChoices!=userNum) {
				_listRightChoices=ModuleRight_ReadFile();
				_userNumRightChoices=userNum;
			}
			return _listRightChoices;
		}

		///<summary>The module area's width at 96 dpi.</summary>
		private int ModuleRight_GetAreaWidth96() {
			return LayoutManager.Unscale(splitContainer.Panel1.ClientSize.Width);
		}

		///<summary>Whether the module could be shown on the right beside the left one now, and why not.</summary>
		private string ModuleRight_GetRefusal(EnumModuleType moduleRight) {
			EnumModuleType moduleLeft=moduleBar.SelectedModule;
			if(moduleLeft==EnumModuleType.None || moduleLeft==EnumModuleType.Crm || moduleRight==moduleLeft || !ModuleWindowRules.ListModulesOffered.Contains(moduleRight)) {
				return "This module cannot be shown on the right side.";
			}
			if(!ModuleWindows_MayOpen(moduleRight)) {
				return "You do not have permission for this module.";
			}
			if(!ModuleWindowRules.TryGetSideWidths(ModuleRight_GetAreaWidth96(),moduleLeft,moduleRight,_widthLeftWanted96,out _,out _)) {
				return Lan.g(this,"Not enough room beside")+" "+Lan.g(this,ModuleWindowRules.GetModuleName(moduleLeft))+": "
					+Lan.g(this,"open it in its own window instead.");
			}
			return "";
		}

		///<summary>Shows the left module's kept choice on the right, or nothing: after a module switch, a resize, a sign-in, a module put back.</summary>
		private void ModuleRight_Apply() {
			if(Security.CurUser==null || moduleBar.SelectedModule==EnumModuleType.None || Disposing || IsDisposed) {
				ModuleRight_Release();
				return;
			}
			EnumModuleType moduleLeft=moduleBar.SelectedModule;
			EnumModuleType moduleWanted=ModuleRightSideFile.Get(ModuleRight_GetChoices(),Security.CurUser.UserNum,moduleLeft);
			if(moduleWanted!=EnumModuleType.None && (ModuleWindows_IsInWindow(moduleWanted) || ModuleRight_GetRefusal(moduleWanted)!="")) {
				moduleWanted=EnumModuleType.None;//kept, shown again when it fits
			}
			if(moduleWanted!=_moduleRight) {
				ModuleRight_Release();
				if(moduleWanted!=EnumModuleType.None) {
					ModuleRight_Show(moduleWanted);
				}
				return;
			}
			if(_moduleRight!=EnumModuleType.None) {
				ModuleRight_LayOut();
			}
		}

		private void ModuleRight_Show(EnumModuleType moduleType) {
			Control? control=ModuleWindows_GetControl(moduleType);
			if(control==null || !ModuleWindowRules.TryGetSideWidths(ModuleRight_GetAreaWidth96(),moduleBar.SelectedModule,moduleType,_widthLeftWanted96,
				out _,out int widthRight96))
			{
				return;
			}
			if(moduleType==EnumModuleType.Chart) {
				ChartLetterL.WatchProgramClosing(this);
			}
			ModuleSideHost moduleSideHost=ModuleRight_GetHost();
			using(_moduleRefreshGuard.EnterMain()) {
				ModuleWindows_Initialize(moduleType);
				moduleSideHost.Show(control,widthRight96);
				_moduleRight=moduleType;
				moduleBar.SetPlace(moduleType,EnumModulePlace.RightSide);
				ModuleWindows_Select(moduleType);
			}
			ModuleRight_FillChooser();
			ModuleRight_LayOut();
			CrashReport.Note("Module right side: "+moduleType+" beside "+moduleBar.SelectedModule);//FB-1
		}

		///<summary>Puts the right module back in the module area, not shown; the left module alone.</summary>
		private void ModuleRight_Release() {
			if(_moduleRight==EnumModuleType.None || _moduleSideHost==null) {
				return;
			}
			EnumModuleType moduleType=_moduleRight;
			ModuleWindows_SaveNotes(moduleType);
			using(_moduleRefreshGuard.EnterMain()) {
				Control? control=_moduleSideHost.ControlRight;
				if(control!=null && control.Visible) {
					ModuleWindows_Unselect(moduleType);
				}
				_moduleSideHost.Release();
				_moduleRight=EnumModuleType.None;
				moduleBar.SetPlace(moduleType,EnumModulePlace.Main);
			}
			ModuleRight_HoldToothChart();
			ModuleRight_LayOutLeft();
		}

		///<summary>FB-3b: while a second module is shown beside Chart, the tooth chart is its layout size (docs/specs/fb3-revisions.md, section 3).</summary>
		private void ModuleRight_HoldToothChart() {
			bool isBesideChart=_moduleRight!=EnumModuleType.None && (_moduleRight==EnumModuleType.Chart || moduleBar.SelectedModule==EnumModuleType.Chart);
			controlChart?.ToothChart_SetHeld(isBesideChart);
		}

		///<summary>The widths kept as the user set them within the limits, and both modules laid out.</summary>
		private void ModuleRight_LayOut() {
			if(_moduleSideHost==null || _moduleRight==EnumModuleType.None) {
				return;
			}
			if(!ModuleWindowRules.TryGetSideWidths(ModuleRight_GetAreaWidth96(),moduleBar.SelectedModule,_moduleRight,_widthLeftWanted96,out _,out int widthRight96)) {
				ModuleRight_Release();
				return;
			}
			ModuleRight_HoldToothChart();
			_moduleSideHost.SetWidthRight96(widthRight96);
			ModuleWindows_LayOutModule(_moduleRight);
			ModuleRight_LayOutLeft();
		}

		private void ModuleRight_LayOutLeft() {
			if(moduleBar.SelectedModule!=EnumModuleType.None && !ModuleWindows_IsInWindow(moduleBar.SelectedModule)) {
				ModuleWindows_LayOutModule(moduleBar.SelectedModule);
			}
		}

		///<summary>"Beside Family:" with None, the modules that may be shown, and Open in its own window.</summary>
		private void ModuleRight_FillChooser() {
			if(_moduleSideHost==null) {
				return;
			}
			EnumModuleType moduleLeft=moduleBar.SelectedModule;
			List<KeyValuePair<string,object?>> listItems=new List<KeyValuePair<string,object?>>();
			listItems.Add(new KeyValuePair<string,object?>(Lan.g(this,"None")+" ("+Lan.g(this,ModuleWindowRules.GetModuleName(moduleLeft))+" "+Lan.g(this,"alone")+")",EnumModuleType.None));
			foreach(EnumModuleType moduleType in ModuleWindowRules.GetRightChoices(moduleLeft).Where(x => x==_moduleRight || (!ModuleWindows_IsInWindow(x) && ModuleWindows_MayOpen(x)))) {
				listItems.Add(new KeyValuePair<string,object?>(Lan.g(this,ModuleWindowRules.GetModuleName(moduleType)),moduleType));
			}
			listItems.Add(new KeyValuePair<string,object?>(Lan.g(this,"Open")+" "+Lan.g(this,ModuleWindowRules.GetModuleName(_moduleRight))+" "+Lan.g(this,"in its own window"),"window"));
			int idxSelected=listItems.FindIndex(x => x.Value is EnumModuleType moduleType && moduleType==_moduleRight);
			_moduleSideHost.SetChooser(Lan.g(this,"Beside")+" "+Lan.g(this,ModuleWindowRules.GetModuleName(moduleLeft))+":",listItems,idxSelected);
		}

		private void ModuleRight_Chosen(object? item) {
			if(item is EnumModuleType moduleType) {
				ModuleRight_Choose(moduleType);
				return;
			}
			if(item is string text && text=="window" && _moduleRight!=EnumModuleType.None) {
				EnumModuleType moduleRight=_moduleRight;
				ModuleRight_Choose(EnumModuleType.None);
				ModuleWindows_Open(moduleRight,null);
			}
		}

		///<summary>Keeps the user's choice for the left module and shows it (None: the left module alone).</summary>
		private void ModuleRight_Choose(EnumModuleType moduleRight) {
			if(Security.CurUser==null || moduleBar.SelectedModule==EnumModuleType.None) {
				return;
			}
			if(moduleRight!=EnumModuleType.None) {
				string refusal=ModuleRight_GetRefusal(moduleRight);
				if(refusal!="") {
					MsgBox.Show(this,refusal);
					return;
				}
				if(!IsModuleAuthorized(moduleRight)) {
					return;
				}
				if(ModuleWindows_IsInWindow(moduleRight)) {
					ModuleWindows_PutBack(moduleRight,isKeptOpen:false);//one place at a time
				}
			}
			_listRightChoices=ModuleRightSideFile.Put(ModuleRight_GetChoices(),Security.CurUser.UserNum,moduleBar.SelectedModule,moduleRight);
			ModuleRight_WriteFile(_listRightChoices);
			ModuleRight_Apply();
		}

		#region The file
		private static string ModuleRight_GetFilePath() {
			return Path.Combine(Path.GetDirectoryName(ModuleWindows_GetFilePath())!,ModuleRightSideFile.FILE_NAME);
		}

		private static List<ModuleRightChoice> ModuleRight_ReadFile() {
			string path=ModuleRight_GetFilePath();
			try {
				if(!File.Exists(path) || new FileInfo(path).Length>1_000_000) {
					return new List<ModuleRightChoice>();
				}
				List<string> listProblems=new List<string>();
				List<ModuleRightChoice> listChoices=ModuleRightSideFile.Parse(File.ReadAllText(path),listProblems);
				foreach(string problem in listProblems) {
					Logger.WriteLine("FB-2c: "+ModuleRightSideFile.FILE_NAME+": "+problem+", skipped","ModuleWindows");
				}
				return listChoices;
			}
			catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException) {
				Logger.WriteLine("FB-2c: "+ModuleRightSideFile.FILE_NAME+" was not read: "+ex.GetType().Name,"ModuleWindows");
				return new List<ModuleRightChoice>();
			}
		}

		private static void ModuleRight_WriteFile(List<ModuleRightChoice> listChoices) {
			string path=ModuleRight_GetFilePath();
			try {
				Directory.CreateDirectory(Path.GetDirectoryName(path)!);
				File.WriteAllText(path,ModuleRightSideFile.Format(listChoices));
			}
			catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException) {
				Logger.WriteLine("FB-2c: "+ModuleRightSideFile.FILE_NAME+" was not written: "+ex.GetType().Name,"ModuleWindows");
			}
		}
		#endregion The file
	}
}
