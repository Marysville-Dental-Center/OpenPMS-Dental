// FB-2c (docs/specs/fb2-modules-side-by-side.md, sections 5.1, 5.3, 5.6 and 5.8): the decisions about modules in their own windows, kept apart from
// the windows so they are tested without a window or a database: which module may be opened in its own window, which module the main window
// falls back to, where a window first opens, the layout file, and the guard that refreshes the other live modules once after one changed data.
// Licensed under the GNU General Public License, version 2 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Text;
using OpenPmsDentalBusiness;

namespace OpenPmsDental {
	///<summary>Where a module is shown.</summary>
	public enum EnumModulePlace {
		///<summary>In the main window's module area (shown or not).</summary>
		Main,
		///<summary>In its own window.</summary>
		OwnWindow,
	}

	///<summary>The rules of FB-2c, without windows.</summary>
	public static class ModuleWindowRules {
		///<summary>The modules offered in their own window: Family and Account (FB-2c-1), Treatment Plan and Appointments (FB-2c-2), Chart (FB-2c-3),
		///Imaging and Manage (FB-2c-4). The CRM stays in the main window (its web view is not moved between windows).</summary>
		public static readonly IReadOnlyList<EnumModuleType> ListModulesOffered=new[] { EnumModuleType.Appointments,EnumModuleType.Family,
			EnumModuleType.Account,EnumModuleType.TreatPlan,EnumModuleType.Chart,EnumModuleType.Imaging,EnumModuleType.Manage };

		///<summary>The module's name in its window's title.</summary>
		public static string GetModuleName(EnumModuleType moduleType) {
			switch(moduleType) {
				case EnumModuleType.Appointments: return "Appointments";
				case EnumModuleType.TreatPlan: return "Treatment Plan";
				default: return moduleType.ToString();
			}
		}

		///<summary>The module's minimum in its own window at 96 dpi (5.2): its natural size on the layout grid, so nothing is cut at 100% or 150%.
		///</summary>
		public static Size GetMinimumSize96(EnumModuleType moduleType) {
			switch(moduleType) {
				case EnumModuleType.Appointments: return new Size(1000,800);
				case EnumModuleType.Account: return new Size(990,600);
				case EnumModuleType.TreatPlan: return new Size(1000,780);
				case EnumModuleType.Chart: return new Size(1240,700);
				case EnumModuleType.Imaging: return new Size(900,600);
				case EnumModuleType.Manage: return new Size(1120,600);
				default: return new Size(940,600);
			}
		}

		///<summary>The module bar's order, for the main window's fallback.</summary>
		public static readonly IReadOnlyList<EnumModuleType> ListModuleOrder=new[] { EnumModuleType.Appointments,EnumModuleType.Family,
			EnumModuleType.Account,EnumModuleType.TreatPlan,EnumModuleType.Chart,EnumModuleType.Imaging,EnumModuleType.Manage };

		///<summary>Why a module may not be opened in its own window now, or "" when it may. isHidden: the module bar does not show it (Show Features, HL7);
		///isEcwFamily: Family is eCW's in tight or full mode; mayOpen: the user has the module's permission; isAnotherLeftInMain: another module the
		///user may open stays in the main window.</summary>
		public static string GetOpenRefusal(EnumModuleType moduleType,bool isHidden,bool isEcwFamily,bool mayOpen,bool isAnotherLeftInMain) {
			if(!ListModulesOffered.Contains(moduleType)) {
				return "This module cannot be opened in its own window.";
			}
			if(isHidden) {
				return "This module is hidden.";
			}
			if(moduleType==EnumModuleType.Family && isEcwFamily) {
				return "The Family module of eClinicalWorks integration cannot be opened in its own window.";
			}
			if(!mayOpen) {
				return "You do not have permission for this module.";
			}
			if(!isAnotherLeftInMain) {
				return "The main window must keep one module: no other module you may open is left in it.";
			}
			return "";
		}

		///<summary>The module the main window shows after its module moved to its own window: the one it showed before, else the first one in the
		///module bar's order the user may open, never a module in a window. None when there is none.</summary>
		public static EnumModuleType GetFallback(EnumModuleType moduleMoved,EnumModuleType modulePrevious,ICollection<EnumModuleType> collectionInWindows,
			Func<EnumModuleType,bool> funcMayOpen)
		{
			bool IsCandidate(EnumModuleType x) => x!=EnumModuleType.None && x!=moduleMoved && !collectionInWindows.Contains(x) && funcMayOpen(x);
			if(IsCandidate(modulePrevious)) {
				return modulePrevious;
			}
			return ListModuleOrder.FirstOrDefault(IsCandidate);
		}

		///<summary>Whether another module the user may open would stay in the main window if moduleMoved left it.</summary>
		public static bool IsAnotherLeftInMain(EnumModuleType moduleMoved,ICollection<EnumModuleType> collectionInWindows,Func<EnumModuleType,bool> funcMayOpen) {
			return GetFallback(moduleMoved,EnumModuleType.None,collectionInWindows,funcMayOpen)!=EnumModuleType.None;
		}

		///<summary>Where a module's window first opens (5.1): maximised on another monitor when there is one (the first other one), else the right half
		///of the main window's monitor. Returns the bounds the window restores to; isMaximized says whether it opens maximised.</summary>
		public static Rectangle GetFirstBounds(Rectangle rectangleWorkingMain,IReadOnlyList<Rectangle> listWorkingAreas,out bool isMaximized) {
			Rectangle? rectangleOther=listWorkingAreas.Where(x => x!=rectangleWorkingMain && !x.IntersectsWith(rectangleWorkingMain))
				.Cast<Rectangle?>().FirstOrDefault();
			if(rectangleOther!=null) {
				isMaximized=true;
				Rectangle r=rectangleOther.Value;
				return new Rectangle(r.X+r.Width/8,r.Y+r.Height/8,r.Width*3/4,r.Height*3/4);
			}
			isMaximized=false;
			int widthHalf=rectangleWorkingMain.Width/2;
			return new Rectangle(rectangleWorkingMain.X+rectangleWorkingMain.Width-widthHalf,rectangleWorkingMain.Y,widthHalf,rectangleWorkingMain.Height);
		}

		///<summary>A saved position is used only when it is on a screen now (5.8).</summary>
		public static bool IsOnAScreen(Rectangle rectangle,IReadOnlyList<Rectangle> listWorkingAreas) {
			return listWorkingAreas.Any(x => {
				Rectangle rectangleCommon=Rectangle.Intersect(x,rectangle);
				return rectangleCommon.Width>=100 && rectangleCommon.Height>=50;
			});
		}
	}

	///<summary>One line of the layout file: a user's module window on this computer.</summary>
	public class ModuleWindowLine {
		public long UserNum;
		public EnumModuleType ModuleType;
		///<summary>The bounds the window restores to.</summary>
		public Rectangle Bounds;
		public bool IsMaximized;
		///<summary>Whether the module was in its window when the user signed off; it opens again at the next sign-in.</summary>
		public bool IsOpen;
	}

	///<summary>The layout file ModuleWindows.txt (5.8): one line per user and module, "userNum,module,x,y,width,height,maximized,open", written and read
	///invariantly. No patient data. A bad line is skipped and reported; other users' lines are kept as they are.</summary>
	public static class ModuleWindowsFile {
		public const string FILE_NAME="ModuleWindows.txt";

		public static List<ModuleWindowLine> Parse(string? text,List<string> listProblems) {
			List<ModuleWindowLine> listLines=new List<ModuleWindowLine>();
			if(string.IsNullOrEmpty(text)) {
				return listLines;
			}
			string[] arrayRows=text!.Split(new[] { "\r\n","\n" },StringSplitOptions.None);
			for(int i=0;i<arrayRows.Length;i++) {
				string row=arrayRows[i].Trim();
				if(row=="") {
					continue;
				}
				ModuleWindowLine? line=ParseLine(row);
				if(line==null) {
					listProblems.Add("line "+(i+1).ToString(CultureInfo.InvariantCulture)+" is not a module window");
					continue;
				}
				listLines.RemoveAll(x => x.UserNum==line.UserNum && x.ModuleType==line.ModuleType);//the last line of a user and module wins
				listLines.Add(line);
			}
			return listLines;
		}

		private static ModuleWindowLine? ParseLine(string row) {
			string[] arrayParts=row.Split(',');
			if(arrayParts.Length!=8 || arrayParts.Any(x => x.Length>20)) {
				return null;
			}
			if(!long.TryParse(arrayParts[0],NumberStyles.None,CultureInfo.InvariantCulture,out long userNum) || userNum<=0) {
				return null;
			}
			EnumModuleType moduleType=ModuleWindowRules.ListModuleOrder.FirstOrDefault(x => string.Equals(x.ToString(),arrayParts[1],StringComparison.Ordinal));
			if(moduleType==EnumModuleType.None) {
				return null;
			}
			int[] arrayNumbers=new int[4];
			for(int i=0;i<4;i++) {
				if(!int.TryParse(arrayParts[2+i],NumberStyles.AllowLeadingSign,CultureInfo.InvariantCulture,out arrayNumbers[i])) {
					return null;
				}
			}
			if(arrayNumbers[2]<100 || arrayNumbers[3]<100 || arrayNumbers[2]>100000 || arrayNumbers[3]>100000) {
				return null;
			}
			if(!TryParseFlag(arrayParts[6],out bool isMaximized) || !TryParseFlag(arrayParts[7],out bool isOpen)) {
				return null;
			}
			return new ModuleWindowLine { UserNum=userNum,ModuleType=moduleType,Bounds=new Rectangle(arrayNumbers[0],arrayNumbers[1],arrayNumbers[2],arrayNumbers[3]),
				IsMaximized=isMaximized,IsOpen=isOpen };
		}

		private static bool TryParseFlag(string text,out bool value) {
			value=text=="1";
			return text=="0" || text=="1";
		}

		public static string Format(IEnumerable<ModuleWindowLine> listLines) {
			StringBuilder stringBuilder=new StringBuilder();
			foreach(ModuleWindowLine line in listLines.OrderBy(x => x.UserNum).ThenBy(x => x.ModuleType)) {
				stringBuilder.Append(string.Join(",",new[] { line.UserNum.ToString(CultureInfo.InvariantCulture),line.ModuleType.ToString(),
					line.Bounds.X.ToString(CultureInfo.InvariantCulture),line.Bounds.Y.ToString(CultureInfo.InvariantCulture),
					line.Bounds.Width.ToString(CultureInfo.InvariantCulture),line.Bounds.Height.ToString(CultureInfo.InvariantCulture),
					line.IsMaximized ? "1" : "0",line.IsOpen ? "1" : "0" }));
				stringBuilder.Append("\r\n");
			}
			return stringBuilder.ToString();
		}

		///<summary>The lines with one user's module replaced (or added).</summary>
		public static List<ModuleWindowLine> Put(IEnumerable<ModuleWindowLine> listLines,ModuleWindowLine lineNew) {
			List<ModuleWindowLine> listResult=listLines.Where(x => !(x.UserNum==lineNew.UserNum && x.ModuleType==lineNew.ModuleType)).ToList();
			listResult.Add(lineNew);
			return listResult;
		}
	}

	///<summary>5.6: after one live module refreshed itself (its own action, not the main window's refresh), every other live module is refreshed
	///once; the refreshes that causes are not passed on, and nothing happens while only one module is live.</summary>
	public class ModuleRefreshGuard {
		private int _depthMain;
		private bool _isPassing;

		///<summary>The main window refreshes or switches modules itself (RefreshCurrentModule, SetModuleSelected, GoToModule): nothing is passed on
		///meanwhile. Dispose the result when done.</summary>
		public IDisposable EnterMain() {
			_depthMain++;
			return new Exit(() => _depthMain--);
		}

		public bool IsInMain => _depthMain>0;

		///<summary>The modules to refresh after moduleSource refreshed itself: the other live ones, or none.</summary>
		public List<EnumModuleType> GetTargets(EnumModuleType moduleSource,IReadOnlyCollection<EnumModuleType> collectionLive) {
			if(_depthMain>0 || _isPassing || collectionLive.Count<2 || !collectionLive.Contains(moduleSource)) {
				return new List<EnumModuleType>();
			}
			return collectionLive.Where(x => x!=moduleSource).Distinct().ToList();
		}

		///<summary>Runs the refreshes of the targets; whatever they raise is not passed on.</summary>
		public void Pass(Action action) {
			_isPassing=true;
			try {
				action();
			}
			finally {
				_isPassing=false;
			}
		}

		private sealed class Exit:IDisposable {
			private Action? _action;
			public Exit(Action action) { _action=action; }
			public void Dispose() {
				_action?.Invoke();
				_action=null;
			}
		}
	}
}
