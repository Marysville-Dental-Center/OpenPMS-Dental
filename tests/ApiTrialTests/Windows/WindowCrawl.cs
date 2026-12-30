// The complete run in the program's process (docs/specs/complete-run.md): presses what can be pressed in the main window, and in each window that opens for the first time the same again.
// The windows live on the program's own thread (WindowChecksTests: ProgramDriver); this is a second one, which posts what a click would run and looks at what opened.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDental.UI;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using WindowChecksTests;
using WindowChecksTests.InProc;

namespace ApiTrialTests.Windows {
	///<summary>The window's thread does not answer: this process is of no use any more.</summary>
	public sealed class WindowLostException:Exception {
		public WindowLostException(string message):base(message) {
		}
	}

	public sealed partial class WindowCrawl {
		public const string MAIN="FormOpenDental";
		///<summary>Milliseconds that a press may take before the window counts as lost.</summary>
		private const int LIMIT_PRESS=60000;
		///<summary>So long nothing is asked before a window counts as filled.</summary>
		private const int QUIET=250;
		private const int LIMIT_QUIET=20000;
		private const int DEPTH=6;
		///<summary>A button that closes its window makes it open again for the rest. So often at most.</summary>
		private const int REOPENED=60;
		///<summary>A window that comes in another form (to pick from instead of to edit, for a row that is new) is gone through again for what is new in it. So often at most.</summary>
		private const int FORMS=4;
		private const int LENGTH_TEXT=400;
		private const int LENGTH_SHOWN=3000;
		///<summary>Combine asks this before it lets one be picked that the others become. Nothing is done until then, and the pick is not pressed (notpressed.tsv).</summary>
		private const string QUESTION_COMBINE=" into a single ";
		///<summary>They only say something: their words are kept, and nothing is pressed in them.</summary>
		private static readonly string[] _arraySaying=new[] { "MsgBoxCopyPaste","FormFriendlyException","FormMsgBoxCopyPaste","FrmFriendlyException","FrmMsgBoxCopyPaste","FormNotice","FrmNotice" };
		///<summary>They come and go by themselves while something is done.</summary>
		private static readonly string[] _arrayProgress=new[] { "FrmProgressAuto","FormProgressExtended","FormProgressStatus","FormProgressBase" };
		private readonly Ui _ui;
		private readonly CrawlJournal _crawlJournal;
		private readonly RequestRecorder? _requestRecorder;
		private readonly List<NotPressed> _listNotPressed;
		private readonly HashSet<string> _hashSetDone;
		private readonly HashSet<string> _hashSetBegun;
		private readonly Dictionary<string,int> _dictForms=new Dictionary<string,int>(StringComparer.Ordinal);
		///<summary>A Save that the window only turned down with words, or that made a new record: pressed again when the window comes with another.</summary>
		private readonly HashSet<string> _hashSetSavesAgain=new HashSet<string>(StringComparer.Ordinal);
		///<summary>Of the main window: only what has one of these words. Empty for all.</summary>
		private readonly string[] _arrayWords;
		private readonly DateTime _dateTimeLimit;
		private readonly long _patNum;
		private readonly string _folder;

		public WindowCrawl(Ui ui,CrawlJournal crawlJournal,RequestRecorder? requestRecorder,List<NotPressed> listNotPressed,string words,DateTime dateTimeLimit,long patNum,string folder="") {
			_folder=folder;
			_ui=ui;
			_crawlJournal=crawlJournal;
			_requestRecorder=requestRecorder;
			_listNotPressed=listNotPressed;
			_arrayWords=words.Split(";;",StringSplitOptions.RemoveEmptyEntries);
			_dateTimeLimit=dateTimeLimit;
			_patNum=patNum;
			_hashSetDone=crawlJournal.GetDone();
			_hashSetBegun=crawlJournal.Lines.Where(x => x.Kind==CrawlLineKind.WindowBegins).Select(x => x.Window).ToHashSet(StringComparer.Ordinal);
		}

		private bool IsTimeUp => DateTime.Now>_dateTimeLimit || _crawlJournal.IsStopped;

		///<summary>True when nothing is left; false when the time is up.</summary>
		public bool Run() {
			if(_arrayWords.Contains(SomebodyElse.WORD) && !_crawlJournal.Lines.Any(x => x.Window==SomebodyElse.WORD)) {
				RunSomebodyElse();
			}
			if(_arrayWords.Contains(PAYMENTS)) {
				RunPaymentScenes();
			}
			foreach(CrawlLine crawlLine in _crawlJournal.GetUnfinished().Where(x => x.Window!=MAIN)) {
				if(IsTimeUp) {
					return false;
				}
				GoOnWith(crawlLine);
			}
			return Explore(GetMain(),MAIN,new List<CrawlStep>()) && !IsTimeUp;
		}

		internal IntPtr GetMain() {
			return Ask(() => _ui.FormMain.Handle);
		}

		private T Ask<T>(Func<T> func) {
			try {
				return _ui.Invoke(func,LIMIT_PRESS);
			}
			catch(TimeoutException ex) {
				throw new WindowLostException(ex.Message);
			}
		}

		///<summary>As Ask, for what types into a window: one may ask something at once, as whether an unknown number is right, and is answered as somebody who goes on.</summary>
		private T AskTyping<T>(CrawlLine crawlLine,Func<T> func) {
			List<IntPtr> listBefore=GetWindows();
			T result=default!;
			Ui.Posted posted=_ui.Post("typing",() => {
				Security.DateTimeLastActivity=DateTime.Now;
				result=func();
			});
			Stopwatch stopwatch=Stopwatch.StartNew();
			bool isAnsweredYes=IsAnsweredYes;
			IsAnsweredYes=true;
			try {
				while(!posted.Wait(20)) {
					IntPtr hwndNew=GetWindows().FirstOrDefault(x => !listBefore.Contains(x));
					if(hwndNew!=IntPtr.Zero && IsSaying(hwndNew)) {
						crawlLine.Messages.Add("While typing: "+Shorten(Say(hwndNew)));
						Answer(hwndNew);
					}
					else if(hwndNew!=IntPtr.Zero) {
						Close(hwndNew);
					}
					if(stopwatch.ElapsedMilliseconds>LIMIT_PRESS) {
						throw new WindowLostException("Typing did not end within a minute.");
					}
				}
			}
			finally {
				IsAnsweredYes=isAnsweredYes;
			}
			if(posted.Exception!=null) {
				crawlLine.Exceptions.Add(Shorten("Typing: "+posted.Exception.GetBaseException().GetType().Name+": "+posted.Exception.GetBaseException().Message+" "+Ui.Frames(posted.Exception.GetBaseException())));
			}
			return result;
		}

		#region Somebody else in between
		///<summary>Two records are opened here, changed by somebody else, and saved here: with No to the question, and once more with Yes.</summary>
		private void RunSomebodyElse() {
			void Note(string what,string expected,string found,CrawlLine crawlLinePress) {
				_crawlJournal.Add(new CrawlLine { Kind=CrawlLineKind.SaveChecked,Window=SomebodyElse.WORD,Key=what,Text=expected,Why=found==expected ? CrawlJournal.KEPT : "NOT AS EXPECTED: "+found,
					Messages=crawlLinePress.Messages,Requests=crawlLinePress.Requests,Exceptions=crawlLinePress.Exceptions });
			}
			IntPtr hwndMain=GetMain();//before: on the window's thread it would wait for itself
			ChoosePatient();
			PressMain("module:TreatPlan");
			long treatPlanNum=Ask(() => {
				ControlTreat controlTreat=Ui.AllControls(Control.FromHandle(hwndMain)).OfType<ControlTreat>().First();
				GridOD gridPlans=(GridOD)Ui.GetField(controlTreat,"gridPlans");
				TextBoxBase textNote=(TextBoxBase)Ui.GetField(controlTreat,"textNote");
				for(int i=0;i<gridPlans.ListGridRows.Count;i++) {
					Clickables.SelectRow(gridPlans,i);
					if(!textNote.ReadOnly) {
						return ((List<TreatPlan>)Ui.GetField(controlTreat,"_listTreatPlans"))[i].TreatPlanNum;
					}
				}
				return 0;
			});
			WaitUntilQuiet(Stopwatch.StartNew());
			foreach(bool isYes in new[] { false,true }) {
				if(treatPlanNum==0) {
					Note("the note of a treatment plan","a plan whose note can be typed","none",new CrawlLine());
					break;
				}
				string mine="Typed here, "+(isYes ? "Yes" : "No"),theirs="Somebody else's, "+(isYes ? "Yes" : "No");
				CrawlLine crawlLine=new CrawlLine();
				Ask(() => {
					TextBoxBase textNote=(TextBoxBase)Ui.GetField(Ui.AllControls(Control.FromHandle(hwndMain)).OfType<ControlTreat>().First(),"textNote");
					textNote.Focus();
					textNote.Text=mine;
					return true;
				});
				SomebodyElse.Ask(_folder,SomebodyElse.NOTE,treatPlanNum,theirs);
				IsAnsweredYes=isYes;
				Press(GetMain(),MAIN,new Clickable { Key="the note is left",Press=() => Ui.AllControls(Control.FromHandle(hwndMain)).OfType<ControlTreat>().First().UpdateTPNoteIfNeeded() },crawlLine,out _);
				IsAnsweredYes=false;
				Note("the note of a treatment plan, answered "+(isYes ? "Yes" : "No")+": stored",isYes ? mine : theirs,SomebodyElse.Ask(_folder,SomebodyElse.NOTE_STORED,treatPlanNum),crawlLine);
				Note("the note of a treatment plan, answered "+(isYes ? "Yes" : "No")+": shown",isYes ? mine : theirs,
					Ask(() => ((TextBoxBase)Ui.GetField(Ui.AllControls(Control.FromHandle(hwndMain)).OfType<ControlTreat>().First(),"textNote")).Text),new CrawlLine());
				CloseAll();
			}
			PressMain("module:Account");
			List<IntPtr> listKeep=GetWindows();
			foreach(bool isYes in new[] { false,true }) {
				Clickable? clickableRow=FindAgain(GetMain(),MAIN,"ControlAccount/gridAutoOrtho:first row");
				CrawlLine crawlLine=new CrawlLine();
				IntPtr hwnd=clickableRow==null ? IntPtr.Zero : Press(GetMain(),MAIN,clickableRow,crawlLine,out _);
				if(hwnd==IntPtr.Zero) {
					Note("the fee of Auto Ortho","its window","none",crawlLine);
					break;
				}
				long patPlanNum=Ask(() => ((PatPlan)Ui.GetField(Control.FromHandle(hwnd),"_patPlan")).PatPlanNum);
				string mine=isYes ? "72" : "71",theirs=isYes ? "62" : "61";
				AskTyping(crawlLine,() => Clickables.Type(Control.FromHandle(hwnd),"textFee",mine));
				SomebodyElse.Ask(_folder,SomebodyElse.FEE,patPlanNum,theirs);
				CrawlLine crawlLineSave=new CrawlLine();
				IsAnsweredYes=isYes;
				Clickable? clickableSave=FindIn(hwnd).FirstOrDefault(x => x.Kind==ClickKind.Save);
				IntPtr hwndAfter=clickableSave==null ? IntPtr.Zero : Press(hwnd,"FormOrthoPat",clickableSave,crawlLineSave,out _);
				IsAnsweredYes=false;
				string stored=SomebodyElse.Ask(_folder,SomebodyElse.FEE_STORED,patPlanNum);
				Note("the fee of Auto Ortho, answered "+(isYes ? "Yes" : "No")+": stored",isYes ? mine : theirs,stored.Split(' ')[0],crawlLineSave);
				if(!isYes) {
					Note("the fee of Auto Ortho, answered No: the window comes again with what was typed","71",hwndAfter==IntPtr.Zero ? "no window" : Ask(() => Clickables.ReadText(Control.FromHandle(hwndAfter),"textFee"))??"",new CrawlLine());
				}
				CloseBut(listKeep);
			}
		}

		private void PressMain(string key) {
			Clickable? clickable=FindIn(GetMain()).FirstOrDefault(x => x.Key==key);
			if(clickable!=null) {
				Press(GetMain(),MAIN,clickable,new CrawlLine(),out _);
			}
			CloseAll();
		}
		#endregion Somebody else in between

		///<summary>Instead of Run: the windows that no run reached, one after the other (DirectOpen). True when nothing is left.</summary>
		public bool RunDirect(List<Clickable> listClickables) {
			foreach(Clickable clickable in listClickables.Where(x => !_hashSetDone.Contains(CrawlJournal.GetName(DirectOpen.WINDOW,x.Key)))) {
				if(IsTimeUp) {
					return false;
				}
				if(clickable.Text!="") {
					_crawlJournal.Add(new CrawlLine { Kind=CrawlLineKind.NotPressed,Window=DirectOpen.WINDOW,Key=clickable.Key,Why=clickable.Text });
					continue;
				}
				ChoosePatient();
				PressOnce(GetMain(),DirectOpen.WINDOW,clickable,new List<CrawlStep>(),GetWindows());
				CloseAll();
			}
			return true;
		}

		///<summary>Opens a window again that a process before was in, by the same way.</summary>
		private void GoOnWith(CrawlLine crawlLine) {
			for(int i=0;i<REOPENED && !IsTimeUp;i++) {
				IntPtr hwnd=GetMain();
				foreach(CrawlStep crawlStep in crawlLine.Way) {
					Clickable? clickable=FindAgain(hwnd,crawlStep.Window,crawlStep.Key);
					if(clickable==null) {
						hwnd=IntPtr.Zero;
						break;
					}
					hwnd=PressChosen(hwnd,crawlStep.Window,clickable,new CrawlLine());
					if(hwnd==IntPtr.Zero) {
						break;
					}
				}
				bool isThere=hwnd!=IntPtr.Zero && GetTypeName(hwnd)==crawlLine.Window;
				int countDone=_hashSetDone.Count;
				bool isFinished=isThere && Explore(hwnd,crawlLine.Window,crawlLine.Way);
				CloseAll();
				if(isFinished) {
					return;
				}
				if(!isThere || _hashSetDone.Count==countDone) {
					_crawlJournal.Add(new CrawlLine { Kind=CrawlLineKind.WindowEnds,Window=crawlLine.Window,Why=isThere ? "" : "could not be opened again" });
					return;
				}
			}
		}

		#region One window
		///<summary>The tabs that were chosen when a control was first seen, by the control.</summary>
		private readonly Dictionary<string,List<string>> _dictTabs=new Dictionary<string,List<string>>(StringComparer.Ordinal);

		///<summary>True when everything in it was pressed. False when it closed before, or the time is up.</summary>
		private bool Explore(IntPtr hwnd,string window,List<CrawlStep> listWay) {
			if(_hashSetBegun.Add(window)) {
				_crawlJournal.Add(new CrawlLine { Kind=CrawlLineKind.WindowBegins,Window=window,Way=listWay });
			}
			List<string> listTabs=new List<string>();
			List<IntPtr> listKeep=GetWindows();//this one and those it was opened from
			while(!IsTimeUp) {
				if(window!=MAIN && !Native.IsWindowVisible(hwnd)) {
					return IsAllDone(window);
				}
				if(window==MAIN) {
					ChoosePatient();
				}
				List<Clickable> listClickables=FindIn(hwnd);
				foreach(Clickable clickable in listClickables) {
					string name=CrawlJournal.GetName(window,clickable.Key);
					_dictTabs.TryAdd(name,listTabs.ToList());
					string why=_hashSetDone.Contains(name) ? "" : clickable.Kind==ClickKind.Save && listWay.Count>0 && listWay[0].Window==DirectOpen.WINDOW ? "opened directly: what it holds may not belong together"
						: NotPressed.GetWhy(_listNotPressed,window,clickable);
					if(why!="") {
						_hashSetDone.Add(name);
						_crawlJournal.Add(new CrawlLine { Kind=CrawlLineKind.NotPressed,Window=window,Key=clickable.Key,Text=clickable.Text,Why=why });
					}
				}
				Clickable? clickableNext=listClickables.Where(x => !_hashSetDone.Contains(CrawlJournal.GetName(window,x.Key)) && IsWanted(window,x)).OrderBy(x => _regexFewerRows.IsMatch(x.Key) ? ClickKind.Tab : x.Kind).ThenBy(GetOrderOfClinic).FirstOrDefault();
				if(clickableNext!=null && clickableNext.Kind==ClickKind.Save && GetHidden(window,listClickables)!=null) {
					clickableNext=null;//what other tabs have comes before the save
				}
				if(clickableNext==null) {
					string? hidden=GetHidden(window,listClickables);
					if(hidden==null) {
						_crawlJournal.Add(new CrawlLine { Kind=CrawlLineKind.WindowEnds,Window=window });
						return true;
					}
					clickableNext=FindAgain(hwnd,window,hidden);
					listTabs=_dictTabs[CrawlJournal.GetName(window,hidden)].ToList();
					if(clickableNext==null) {
						_hashSetDone.Add(CrawlJournal.GetName(window,hidden));
						_crawlJournal.Add(new CrawlLine { Kind=CrawlLineKind.NotPressed,Window=window,Key=hidden,Why="no longer shown" });
						continue;
					}
				}
				if(clickableNext.Kind==ClickKind.Tab) {
					//Tabs of the same control take each other's place; those within the page before are gone with it.
					string control=clickableNext.Key.Substring(0,clickableNext.Key.LastIndexOf(':')+1);
					int index=listTabs.FindIndex(x => x.StartsWith(control,StringComparison.Ordinal));
					if(index>=0) {
						listTabs.RemoveRange(index,listTabs.Count-index);
					}
					listTabs.Add(clickableNext.Key);
				}
				PressOnce(hwnd,window,clickableNext,listWay,listKeep);
			}
			return false;
		}

		///<summary>The clinics after every other button, since the program stays in the one that was chosen; and at the end back to all of them.</summary>
		private static int GetOrderOfClinic(Clickable clickable) {
			return !clickable.Key.StartsWith("menu:Clinics > ",StringComparison.Ordinal) ? 0 : clickable.Text=="Headquarters" ? 2 : 1;
		}

		///<summary>Of the main window, in a run that was asked for only some.</summary>
		///<summary>They leave out rows of the Account, or put another list in their place: only after its rows.</summary>
		private static readonly Regex _regexFewerRows=new Regex(@"^ControlAccount/(but(Today|\d+days)|gridAccount:context > Service Date View)$",RegexOptions.CultureInvariant);

		private bool IsWanted(string window,Clickable clickable) {
			return window!=MAIN || _arrayWords.Length==0 || clickable.Kind==ClickKind.Tab || _arrayWords.Any(x => clickable.Key.Contains(x,StringComparison.OrdinalIgnoreCase));
		}

		private bool IsAllDone(string window) {
			string start=CrawlJournal.GetName(window,"");
			if(_dictTabs.Keys.Any(x => x.StartsWith(start,StringComparison.Ordinal) && !_hashSetDone.Contains(x))) {
				return false;
			}
			_crawlJournal.Add(new CrawlLine { Kind=CrawlLineKind.WindowEnds,Window=window });
			return true;
		}

		///<summary>A control that was seen on a tab which is not shown now, and not pressed yet. Null for none.</summary>
		private string? GetHidden(string window,List<Clickable> listClickables) {
			string start=CrawlJournal.GetName(window,"");
			return _dictTabs.Keys.Where(x => x.StartsWith(start,StringComparison.Ordinal) && !_hashSetDone.Contains(x)).Select(x => x.Substring(start.Length))
				.FirstOrDefault(x => listClickables.All(y => y.Key!=x) && IsWanted(window,new Clickable { Key=x }));
		}

		///<summary>With the tabs that were chosen when it was seen. In a new process they are not known: then each tab is tried.</summary>
		private Clickable? FindAgain(IntPtr hwnd,string window,string key) {
			Clickable? Find() => FindIn(hwnd).FirstOrDefault(x => x.Key==key);
			Clickable? clickable=Find();
			if(clickable!=null) {
				return clickable;
			}
			List<IntPtr> listKeep=GetWindows();
			List<string> listTabs=_dictTabs.TryGetValue(CrawlJournal.GetName(window,key),out List<string>? list) ? list
				: FindIn(hwnd).Where(x => x.Kind==ClickKind.Tab).Select(x => x.Key).ToList();
			foreach(string tab in listTabs) {
				Clickable? clickableTab=FindIn(hwnd).FirstOrDefault(x => x.Key==tab);
				if(clickableTab==null) {
					continue;
				}
				Press(hwnd,window,clickableTab,new CrawlLine(),out _);
				CloseBut(listKeep);
				clickable=Find();
				if(clickable!=null) {
					return clickable;
				}
			}
			return null;
		}

		private List<Clickable> FindIn(IntPtr hwnd) {
			return Ask(() => Control.FromHandle(hwnd) is Control control ? Clickables.Find(control) : new List<Clickable>());
		}

		///<summary>Another window may have chosen somebody else, or nobody.</summary>
		private void ChoosePatient() {
			ChoosePatient(_patNum);
		}

		internal void ChoosePatient(long patNum) {
			if(Ask(() => FormOpenDental.PatNumCur)!=patNum) {
				_ui.Post("Choose the patient",() => GlobalFormOpenDental.PatientSelected(Patients.GetPat(patNum),true)).Wait(LIMIT_PRESS);
				WaitUntilQuiet(Stopwatch.StartNew());//until then a panel lies over the module, and nobody presses its buttons
				CloseAll();
			}
		}
		#endregion One window

		#region One press
		///<summary>Presses, looks at what opens, and closes it again: after its own controls when it is seen for the first time.</summary>
		private void PressOnce(IntPtr hwnd,string window,Clickable clickable,List<CrawlStep> listWay,List<IntPtr> listKeep) {
			_hashSetDone.Add(CrawlJournal.GetName(window,clickable.Key));
			_crawlJournal.Add(new CrawlLine { Kind=CrawlLineKind.PressBegins,Window=window,Key=clickable.Key,Text=clickable.Text,Way=listWay });
			CrawlLine crawlLine=new CrawlLine { Kind=CrawlLineKind.PressEnds,Window=window,Key=clickable.Key,Text=clickable.Text,IsSave=clickable.Kind==ClickKind.Save };
			(string name,string before,string after) changed=("","","");
			List<string> listRowsBefore=crawlLine.IsSave || clickable.Kind==ClickKind.Tab ? new List<string>() : Ask(() => ReadRows(hwnd));
			if(crawlLine.IsSave && window!=MAIN) {
				changed=TypeValues(hwnd,window,crawlLine,listKeep);
				if(!Native.IsWindowVisible(hwnd)) {
					_crawlJournal.Add(crawlLine);
					return;
				}
				if(changed.name=="") {
					changed=AskTyping(crawlLine,() => ChangeText(hwnd,crawlLine));
				}
				_othersAtSave=Ask(() => ReadOthers(hwnd,changed.name));
			}
			if(crawlLine.IsSave && window!=MAIN) {
				_dictAtSave=ReadEverything(hwnd);
			}
			IntPtr hwndOpened=PressChosen(hwnd,window,clickable,crawlLine);
			bool isNamed=false;
			//First with a name, then with everything that is still empty, then with Yes to what it asks.
			for(int i=0;i<3 && hwndOpened==IntPtr.Zero && window!=MAIN && IsTurnedDown(crawlLine);i++) {
				if(i<2 && crawlLine.Messages.Any(_regexOnlyAsks.IsMatch)) {//it lacks nothing: it asks whether to go on, and filling in lists would make another record of it
					continue;
				}
				if(i<2 && !AskTyping(crawlLine,() => i==0 ? FillNames(hwnd,crawlLine) : FillEverything(hwnd,crawlLine))) {
					continue;
				}
				isNamed=isNamed || i<2;
				IsAnsweredYes=i==2;
				Clickable? clickableAgain=FindIn(hwnd).FirstOrDefault(x => x.Key==clickable.Key);
				_dictAtSave=ReadEverything(hwnd);
				if(clickableAgain!=null) {//the first words stay in the line, before what it says now
					CrawlLine crawlLineFilled=new CrawlLine { IsSave=true };
					hwndOpened=PressChosen(hwnd,window,clickableAgain,crawlLineFilled);
					crawlLineFilled.Messages.InsertRange(0,crawlLine.Messages);
					crawlLineFilled.Window=window;
					crawlLineFilled.Key=clickable.Key;
					crawlLineFilled.Text=clickable.Text;
					crawlLineFilled.Kind=CrawlLineKind.PressEnds;
					crawlLineFilled.Database.InsertRange(0,crawlLine.Database);
					crawlLine=crawlLineFilled;
				}
				IsAnsweredYes=false;
				_othersAtSave=crawlLine.IsClosed ? _othersAtSave : Ask(() => ReadOthers(hwnd,changed.name));
			}
			//A new record is not what the same button opens again: that is another new one.
			bool isNew=(listWay.Count>0 && (_regexOpensNew.IsMatch(listWay[^1].Key) || listWay[^1].Window.EndsWith("Picker",StringComparison.Ordinal))) || crawlLine.Requests.Any(x => x.StartsWith("create",StringComparison.Ordinal));
			bool isSent=crawlLine.Requests.Any(x => !IsQuestion(x));
			if(changed.name!="" && crawlLine.IsClosed && crawlLine.Exceptions.Count==0 && !isNew && isSent && !isNamed) {//with another name it may stand elsewhere in its list
				_saveToCheck=(window,changed.name,changed.before,changed.after);
			}
			else if(crawlLine.IsSave && window!=MAIN && crawlLine.IsClosed && crawlLine.Exceptions.Count==0 && isSent) {
				_newToCheck=(window,changed.name,changed.after,isNew);
			}
			if(crawlLine.IsSave && isSent) {
				string shownAtSave=string.Join("; ",_dictAtSave.Where(x => x.Value!="" && x.Value!="False").OrderBy(x => x.Key,StringComparer.Ordinal).Select(x => x.Key+"="+x.Value));
				crawlLine.Shown=shownAtSave.Length>LENGTH_SHOWN ? shownAtSave.Substring(0,LENGTH_SHOWN) : shownAtSave;
			}
			hwndOpened=PressAgainWhenSlow(hwnd,window,clickable,crawlLine,hwndOpened,listKeep);
			if(IsTurnedDown(crawlLine) || (crawlLine.IsSave && isNew)) {
				_hashSetSavesAgain.Add(CrawlJournal.GetName(window,clickable.Key));
			}
			_crawlJournal.Add(crawlLine);
			//Before anything else is pressed in it: the window before can keep in memory what a refused Save left in the record, and shows that as if it were stored.
			if(hwndOpened!=IntPtr.Zero && window!=DirectOpen.WINDOW && !_regexOpensNew.IsMatch(clickable.Key) && Native.IsWindowVisible(hwnd)) {//else the way back is gone, as after a box that asked for an amount
				string besideOf=GetTypeName(hwndOpened);
				List<Clickable> listInside=_hashSetBeside.Contains(besideOf) || listWay.Any(x => x.Window==besideOf) ? new List<Clickable>() : FindIn(hwndOpened);
				if(listInside.Any(x => x.Kind==ClickKind.Save) && listInside.Any(Clickables.IsBesideField)) {
					CloseBut(listKeep);
					if(Native.IsWindowVisible(hwnd)) {
						CheckBeside(hwnd,window,clickable,besideOf,listKeep);
					}
					Clickable? clickableAfter=IsTimeUp || !Native.IsWindowVisible(hwnd) ? null : FindAgain(hwnd,window,clickable.Key);
					hwndOpened=clickableAfter==null ? IntPtr.Zero : PressChosen(hwnd,window,clickableAfter,new CrawlLine());
				}
			}
			List<CrawlStep> listWayOpened=listWay.Append(new CrawlStep { Window=window,Key=clickable.Key }).ToList();
			for(int i=0;i<REOPENED && hwndOpened!=IntPtr.Zero && listWayOpened.Count<=DEPTH && !IsTimeUp;i++) {
				string opened=GetTypeName(hwndOpened);
				if((_crawlJournal.Lines.Any(x => x.Kind==CrawlLineKind.WindowEnds && x.Window==opened) || (i==0 && _hashSetBegun.Contains(opened)))
					&& !IsAnotherForm(hwndOpened,opened,listWayOpened,isFirst:i==0))
				{
					Clickable? clickableSave=i==0 && Clickables.EverySave.Contains(opened) && !listWay.Any(x => x.Window==opened)
						? FindIn(hwndOpened).FirstOrDefault(x => x.Kind==ClickKind.Save && NotPressed.GetWhy(_listNotPressed,opened,x)=="") : null;
					if(clickableSave!=null) {
						PressOnce(hwndOpened,opened,clickableSave,listWayOpened,GetWindows());
					}
					break;
				}
				int countDone=_hashSetDone.Count;
				if(Explore(hwndOpened,opened,listWayOpened)) {
					break;
				}
				CloseBut(listKeep);
				if(!Native.IsWindowVisible(hwnd) || _hashSetDone.Count==countDone) {
					_crawlJournal.Add(new CrawlLine { Kind=CrawlLineKind.WindowEnds,Window=opened,Why="closes at once" });
					break;
				}
				Clickable? clickableAgain=IsTimeUp ? null : FindAgain(hwnd,window,clickable.Key);
				if(clickableAgain==null) {
					break;
				}
				hwndOpened=PressChosen(hwnd,window,clickableAgain,new CrawlLine());
			}
			CloseBut(listKeep);
			if(_saveToCheck.window!="" && _saveToCheck.window==crawlLine.Opened) {
				CheckSave(hwnd,window,clickable,listKeep);
			}
			//A small box or a list that asked something first is gone by now: the window before it has the new row.
			if(_newToCheck.window!="" && (_newToCheck.window==crawlLine.Opened || _isNewForWindowBefore)) {
				_isNewForWindowBefore=!Native.IsWindowVisible(hwnd) && listWay.Count>0;
				if(!_isNewForWindowBefore) {
					CheckNew(hwnd,window,clickable,listRowsBefore,listKeep);
				}
			}
		}

		///<summary>A window whose Save closed it with a new record, or with another name, until the one that opened it was looked through for its row.</summary>
		private bool _isNewForWindowBefore;
		private (string window,string name,string after,bool isNew) _newToCheck=("","","",false);
		///<summary>Every box of the window whose Save was pressed last, as it was sent.</summary>
		private Dictionary<string,string> _dictAtSave=new Dictionary<string,string>();

		///<summary>So many of them are opened to find the record.</summary>
		private const int NEW_ROWS=6;
		private static readonly Regex _regexEdit=new Regex("^(.*:)?(Edit|butEdit)$",RegexOptions.CultureInvariant);

		private static List<string> ReadRows(IntPtr hwnd) {
			try {
				return Control.FromHandle(hwnd) is Control control ? Clickables.ReadRows(control) : new List<string>();
			}
			catch(InvalidOperationException) {//a grid that was just being filled
				return new List<string>();
			}
		}

		private static string ReadOthers(IntPtr hwnd,string name) {
			return Control.FromHandle(hwnd) is Control control ? Clickables.ReadOtherTexts(control,name) : "";
		}

		///<summary>Opens the row that is new in the window since it opened the other one, and compares what was typed. A record that has no row there, as an image or a setting, cannot be looked at in this way.</summary>
		private void CheckNew(IntPtr hwnd,string window,Clickable clickable,List<string> listRowsBefore,List<IntPtr> listKeep) {
			(string saved,string name,string after,bool isNew)=_newToCheck;
			_newToCheck=("","","",false);
			Dictionary<string,string> dictAtSave=_dictAtSave;
			if(IsTimeUp || !Native.IsWindowVisible(hwnd) || window==DirectOpen.WINDOW) {
				return;
			}
			WaitUntilQuiet(Stopwatch.StartNew());
			List<Clickable> listNew=Ask(() => Control.FromHandle(hwnd) is Control control ? Clickables.FindNewRows(control,listRowsBefore,after) : new List<Clickable>());
			Clickable? clickableRow=listNew.FirstOrDefault();
			CrawlLine crawlLine=new CrawlLine { Kind=CrawlLineKind.SaveChecked,Window=saved,Key=name,Text=after,Way=new List<CrawlStep> { new CrawlStep { Window=window,Key=clickableRow?.Key??"" } } };
			if(clickableRow==null && !isNew) {//settings, or what belongs to the record before: the same press opens them again
				Clickable? clickableAgain=FindAgain(hwnd,window,clickable.Key);
				CrawlLine crawlLineSame=new CrawlLine();
				IntPtr hwndSame=clickableAgain==null ? IntPtr.Zero : PressChosen(hwnd,window,clickableAgain,crawlLineSame);
				if(hwndSame!=IntPtr.Zero && GetTypeName(hwndSame)==saved) {
					Dictionary<string,string> dictAgain=ReadEverything(hwndSame);
					List<string> listDifferent=dictAtSave.Where(x => dictAgain.TryGetValue(x.Key,out string? again) && !Clickables.IsSame(again,x.Value)).Select(x => x.Key+": "+Shorten(x.Value)+" -> "+Shorten(dictAgain[x.Key])).ToList();
					crawlLine.Key=name;
					crawlLine.Way[0].Key=clickable.Key;
					crawlLine.Requests=crawlLineSame.Requests;
					crawlLine.Why=listDifferent.Count>0 ? (name!="" && dictAgain.TryGetValue(name,out string? shownName) && !Clickables.IsSame(shownName,after) ? "NOT KEPT, or another record: " : "opens; fields differ: ")+string.Join(", ",listDifferent.Take(6))
						: name!="" ? CrawlJournal.KEPT : "the same in every box, but none had been changed";
					_crawlJournal.Add(crawlLine);
					CloseBut(listKeep);
					return;
				}
				CloseBut(listKeep);
			}
			if(clickableRow==null) {
				crawlLine.Why="no new row in "+window+" to open it from";
				_crawlJournal.Add(crawlLine);
				return;
			}
			CrawlLine crawlLineAgain=new CrawlLine();
			IntPtr hwndOpened=PressChosen(hwnd,window,clickableRow,crawlLineAgain);
			string? ReadShown() {
				return name=="" ? null : Ask(() => Control.FromHandle(hwndOpened) is Control control ? Clickables.ReadTextAgain(control,name) : null);
			}
			//Another row can have changed too: it is the record only when it has the text. When none has, the last one that is such a record is what is told.
			for(int i=1;i<Math.Min(listNew.Count,NEW_ROWS) && (hwndOpened==IntPtr.Zero || GetTypeName(hwndOpened)!=saved || (name!="" && !Clickables.IsSame(ReadShown(),after))) && Native.IsWindowVisible(hwnd) && !IsTimeUp;i++) {
				CloseBut(listKeep);
				crawlLineAgain=new CrawlLine();
				hwndOpened=PressChosen(hwnd,window,listNew[i],crawlLineAgain);
			}
			//Where a double click does something else, as choosing it for the window before: Edit.
			for(int i=0;i<Math.Min(listNew.Count,NEW_ROWS) && (hwndOpened==IntPtr.Zero || GetTypeName(hwndOpened)!=saved) && Native.IsWindowVisible(hwnd) && !IsTimeUp;i++) {
				Clickable? clickableEdit=FindIn(hwnd).FirstOrDefault(x => _regexEdit.IsMatch(x.Text) || _regexEdit.IsMatch(x.Key));
				if(clickableEdit==null) {
					break;
				}
				CloseBut(listKeep);
				Clickable clickableNew=listNew[i];
				AskTyping(crawlLineAgain,() => {
					clickableNew.Select();
					return true;
				});
				crawlLineAgain=new CrawlLine();
				hwndOpened=PressChosen(hwnd,window,clickableEdit,crawlLineAgain);
			}
			crawlLine.Requests=crawlLineAgain.Requests;
			crawlLine.Messages=crawlLineAgain.Messages;
			if(hwndOpened==IntPtr.Zero || GetTypeName(hwndOpened)!=saved) {
				crawlLine.Why="the new row opens "+(hwndOpened==IntPtr.Zero ? "nothing" : GetTypeName(hwndOpened));
			}
			else {
				string? shown=ReadShown();
				string different=DescribeDifferent(dictAtSave,ReadEverything(hwndOpened),name);
				crawlLine.Why=name!="" && !Clickables.IsSame(shown,after) ? "NOT KEPT in the new record"+(listNew.Count>1 ? " (or in "+(Math.Min(listNew.Count,NEW_ROWS)-1)+" other new rows)" : "")+", it shows: "+Shorten(shown??"nothing") : different=="" ? CrawlJournal.KEPT : name!="" ? CrawlJournal.KEPT+", but other fields differ: "+different
					: "opens; fields differ: "+different;
			}
			_crawlJournal.Add(crawlLine);
			CloseBut(listKeep);
		}

		///<summary>A window whose Save closed it with a changed text, until whatever opened it has opened it again.</summary>
		private (string window,string name,string before,string after) _saveToCheck=("","","","");
		private string _othersAtSave="";

		///<summary>A Save that only said something: nothing was sent but questions, and the window is open as before.</summary>
		private static bool IsTurnedDown(CrawlLine crawlLine) {
			return crawlLine.IsSave && !crawlLine.IsClosed && crawlLine.Opened=="" && crawlLine.Messages.Count>0 && crawlLine.Exceptions.Count==0
				&& crawlLine.Requests.All(IsQuestion);
		}

		private static readonly Regex _regexOnlyAsks=new Regex(@"\[(OK/Cancel|Yes/No|Yes/No/Cancel)\]$",RegexOptions.CultureInvariant);
		private static readonly Regex _regexOpensNew=new Regex(@"(^|/|but|:)(Add|New|Blank)",RegexOptions.CultureInvariant);

		///<summary>Of a request as the journal has it: it changes nothing.</summary>
		private static bool IsQuestion(string request) {
			return request.StartsWith("get",StringComparison.OrdinalIgnoreCase) || request.StartsWith("list",StringComparison.Ordinal) || request.StartsWith("logAuditLines",StringComparison.Ordinal)
				|| request.StartsWith("search",StringComparison.Ordinal);
		}

		private static bool FillNames(IntPtr hwnd,CrawlLine crawlLine) {
			try {
				return Control.FromHandle(hwnd) is Control control && Clickables.FillNames(control);
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {
				crawlLine.Exceptions.Add(Shorten("Filling in a name: "+ex.GetType().Name+": "+ex.Message+" "+Ui.Frames(ex)));
				return false;
			}
		}

		private static bool FillEverything(IntPtr hwnd,CrawlLine crawlLine) {
			try {
				return Control.FromHandle(hwnd) is Control control && Clickables.FillEverything(control);
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {
				crawlLine.Exceptions.Add(Shorten("Filling in the rest: "+ex.GetType().Name+": "+ex.Message+" "+Ui.Frames(ex)));
				return false;
			}
		}

		///<summary>What typed.tsv has for the window, one after the other. Returns the first one that shows something else now: that is compared after the Save. What could not be done is said in the line.</summary>
		private (string name,string before,string after) TypeValues(IntPtr hwnd,string window,CrawlLine crawlLine,List<IntPtr> listKeep) {
			(string name,string before,string after) changed=("","","");
			foreach((string _,string name,string value) in Clickables.Typed.Where(x => x.window==window)) {
				if(value==Clickables.PICK) {
					Pick(hwnd,window,name,crawlLine,listKeep);
					if(!Native.IsWindowVisible(hwnd)) {
						return changed;
					}
					continue;
				}
				if(value==Clickables.PRESS) {
					Clickable? clickablePress=FindIn(hwnd).FirstOrDefault(x => x.Key==name);
					CrawlLine crawlLinePress=new CrawlLine();
					IsAnsweredYes=true;
					if(clickablePress!=null) {
						Press(hwnd,window,clickablePress,crawlLinePress,out _);
					}
					IsAnsweredYes=false;
					CloseBut(listKeep);
					crawlLine.Exceptions.AddRange(crawlLinePress.Exceptions);
					crawlLine.Why+=clickablePress!=null ? "" : (crawlLine.Why=="" ? "" : "; ")+"nothing pressed: "+name;
					if(!Native.IsWindowVisible(hwnd)) {
						return changed;
					}
					continue;
				}
				(string before,string after)? typed=AskTyping(crawlLine,() => {
					try {
						return Control.FromHandle(hwnd) is Control control ? Clickables.Type(control,name,value) : null;
					}
					catch(Exception ex) when(!(ex is OutOfMemoryException)) {
						crawlLine.Exceptions.Add(Shorten("Typing into "+name+": "+ex.GetType().Name+": "+ex.Message+" "+Ui.Frames(ex)));
						return null;
					}
				});
				if(typed==null) {
					crawlLine.Why+=(crawlLine.Why=="" ? "" : "; ")+"nothing typed into "+name;
				}
				else if(changed.name=="" && typed.Value.before!=typed.Value.after) {
					changed=(name,typed.Value.before,typed.Value.after);
				}
			}
			return changed;
		}

		///<summary>As staff do who choose from a list that a button opens: the first row, and OK.</summary>
		private void Pick(IntPtr hwnd,string window,string key,CrawlLine crawlLine,List<IntPtr> listKeep) {
			Clickable? clickable=FindIn(hwnd).FirstOrDefault(x => x.Key==key);
			CrawlLine crawlLinePick=new CrawlLine();
			IntPtr hwndList=clickable==null ? IntPtr.Zero : PressChosen(hwnd,window,clickable,crawlLinePick);
			string list=hwndList==IntPtr.Zero ? "" : GetTypeName(hwndList);
			Clickable? clickableSave=hwndList!=IntPtr.Zero && ChooseRow(hwndList,list,0,crawlLinePick) ? FindIn(hwndList).FirstOrDefault(x => x.Kind==ClickKind.Save) : null;
			if(clickableSave!=null && Native.IsWindowVisible(hwndList)) {
				PressChosen(hwndList,list,clickableSave,crawlLinePick);
			}
			if(clickableSave==null || Native.IsWindowVisible(hwndList)) {
				crawlLine.Why+=(crawlLine.Why=="" ? "" : "; ")+"nothing picked with "+key+(list=="" ? "" : ": "+list+" has nothing to choose, or did not take it");
			}
			crawlLine.Exceptions.AddRange(crawlLinePick.Exceptions);
			CloseBut(listKeep);
		}

		private static (string name,string before,string after) ChangeText(IntPtr hwnd,CrawlLine crawlLine) {
			try {
				return Control.FromHandle(hwnd) is Control control ? Clickables.ChangeText(control) : ("","","");
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {
				crawlLine.Exceptions.Add(Shorten("Changing a text: "+ex.GetType().Name+": "+ex.Message+" "+Ui.Frames(ex)));
				return ("","","");
			}
		}

		///<summary>Opens the window that was saved once more, in the same way, and compares. A list may stand in another order then, or have the record no longer: neither the old text nor the new one is
		///there, and that says nothing about the Save.</summary>
		private void CheckSave(IntPtr hwnd,string window,Clickable clickable,List<IntPtr> listKeep) {
			(string saved,string name,string before,string after)=_saveToCheck;
			_saveToCheck=("","","","");
			Clickable? clickableAgain=IsTimeUp || !Native.IsWindowVisible(hwnd) || window==DirectOpen.WINDOW ? null : FindAgain(hwnd,window,clickable.Key);
			if(clickableAgain==null) {
				return;
			}
			CrawlLine crawlLineAgain=new CrawlLine();
			IntPtr hwndOpened=PressChosen(hwnd,window,clickableAgain,crawlLineAgain);
			string? shown=hwndOpened==IntPtr.Zero || GetTypeName(hwndOpened)!=saved ? null : Ask(() => Control.FromHandle(hwndOpened) is Control control ? Clickables.ReadTextAgain(control,name) : null);
			string different=shown==null ? "" : DescribeDifferent(_dictAtSave,ReadEverything(hwndOpened),name);
			string others=shown==null ? "" : Ask(() => Control.FromHandle(hwndOpened) is Control control ? Clickables.ReadOtherTexts(control,name) : "");
			_crawlJournal.Add(new CrawlLine { Kind=CrawlLineKind.SaveChecked,Window=saved,Key=name,Text=after,Requests=crawlLineAgain.Requests,Messages=crawlLineAgain.Messages,
				Way=new List<CrawlStep> { new CrawlStep { Window=window,Key=clickableAgain.ToString() } },
				Why=Clickables.IsSame(shown,after) ? CrawlJournal.KEPT+(different=="" ? "" : ", but other fields differ: "+different) : shown==null ? (hwndOpened==IntPtr.Zero ? "did not open again" : "opened again without the box in which it was typed") : crawlLineAgain.Requests.Any(x => x.StartsWith("getNew",StringComparison.Ordinal) || x.StartsWith("fill",StringComparison.Ordinal))
					? "a new one opened, not the saved one" : shown==before ? (others==_othersAtSave ? "NOT KEPT, it shows what was there before" : "other fields are different too, so perhaps another record") : "another text, so perhaps another record: "+Shorten(shown) });
			CloseBut(listKeep);
		}

		private const string NOT_AGAIN="did not open again";
		///<summary>Of a list that a button opens.</summary>
		private const int ROWS_TRIED=3;
		private readonly HashSet<string> _hashSetBeside=new HashSet<string>(StringComparer.Ordinal);

		///<summary>For each button beside a field (Today, None, a choice from a list): the record is opened again, that button alone pressed, saved, and opened once more. A window that keeps the record as it was only when it
		///is saved, and not when it opens, finds nothing changed then, or takes the change for somebody else's; with another change beside it that does not show.</summary>
		private void CheckBeside(IntPtr hwnd,string window,Clickable clickable,string saved,List<IntPtr> listKeep) {
			if(window==DirectOpen.WINDOW || !_hashSetBeside.Add(saved)) {
				return;
			}
			HashSet<string> hashSetTried=_crawlJournal.Lines.Where(x => x.Kind==CrawlLineKind.SaveChecked && x.Window==saved && x.Why!=NOT_AGAIN).Select(x => x.Key).ToHashSet(StringComparer.Ordinal);
			while(true) {
				IntPtr hwndRecord=OpenAgain();
				if(hwndRecord==IntPtr.Zero) {
					CloseBut(listKeep);
					_hashSetBeside.Remove(saved);//this way makes a new one each time: the next way goes on
					return;
				}
				Clickable? clickableBeside=FindIn(hwndRecord).FirstOrDefault(x => Clickables.IsBesideField(x) && NotPressed.GetWhy(_listNotPressed,saved,x)=="" && !hashSetTried.Contains("only "+x.Key));
				if(clickableBeside==null) {
					CloseBut(listKeep);
					return;
				}
				hashSetTried.Add("only "+clickableBeside.Key);
				CrawlLine crawlLine=new CrawlLine { Kind=CrawlLineKind.SaveChecked,Window=saved,Key="only "+clickableBeside.Key,Way=new List<CrawlStep> { new CrawlStep { Window=window,Key=clickable.Key } } };
				Dictionary<string,string> dictBefore=ReadEverything(hwndRecord);
				string shownBefore=string.Join("|",dictBefore.Values);
				//The first row can be the one that is chosen already: then the next.
				for(int row=0;row<ROWS_TRIED && Native.IsWindowVisible(hwndRecord) && (row==0 || string.Join("|",ReadEverything(hwndRecord).Values)==shownBefore);row++) {
					Clickable? clickablePick=row==0 ? clickableBeside : FindIn(hwndRecord).FirstOrDefault(x => x.Key==clickableBeside.Key);
					IntPtr hwndList=clickablePick==null ? IntPtr.Zero : PressChosen(hwndRecord,saved,clickablePick,new CrawlLine());
					if(hwndList==IntPtr.Zero) {
						break;
					}
					string list=GetTypeName(hwndList);
					Clickable? clickableOk=ChooseRow(hwndList,list,row,crawlLine) ? FindIn(hwndList).FirstOrDefault(x => x.Kind==ClickKind.Save) : null;
					if(clickableOk!=null && Native.IsWindowVisible(hwndList)) {
						Press(hwndList,list,clickableOk,new CrawlLine(),out _);
					}
					CloseBut(listKeep.Append(hwndRecord).ToList());
				}
				Dictionary<string,string> dictAfter=Native.IsWindowVisible(hwndRecord) ? ReadEverything(hwndRecord) : dictBefore;
				List<string> listChanged=dictAfter.Where(x => !dictBefore.TryGetValue(x.Key,out string? before) || before!=x.Value).Select(x => x.Key).ToList();
				Clickable? clickableSave=listChanged.Count==0 ? null : FindIn(hwndRecord).FirstOrDefault(x => x.Kind==ClickKind.Save);
				crawlLine.Text=Shorten(string.Join(", ",listChanged.Select(x => x+": "+(dictBefore.TryGetValue(x,out string? before) ? before : "")+" -> "+dictAfter[x])));
				if(clickableSave==null) {
					crawlLine.Why=listChanged.Count==0 ? "that changed no field" : "no Save";
					_crawlJournal.Add(crawlLine);
					CloseBut(listKeep);
					continue;
				}
				CrawlLine crawlLineSave=new CrawlLine { IsSave=true };
				PressChosen(hwndRecord,saved,clickableSave,crawlLineSave);
				if(!crawlLineSave.IsClosed && crawlLineSave.Messages.Count>0 && !crawlLineSave.Requests.Any(x => !IsQuestion(x))) {//it may only ask whether to go on: then Yes
					Clickable? clickableYes=FindIn(hwndRecord).FirstOrDefault(x => x.Kind==ClickKind.Save);
					if(clickableYes!=null) {
						crawlLineSave=new CrawlLine { IsSave=true };
						IsAnsweredYes=true;
						PressChosen(hwndRecord,saved,clickableYes,crawlLineSave);
						IsAnsweredYes=false;
					}
				}
				crawlLine.Requests=crawlLineSave.Requests;
				crawlLine.Messages=crawlLineSave.Messages;
				crawlLine.Exceptions=crawlLineSave.Exceptions;
				if(!crawlLineSave.IsClosed) {
					crawlLine.Why="stays open: "+(crawlLineSave.Messages.LastOrDefault()??"");
					_crawlJournal.Add(crawlLine);
					CloseBut(listKeep);
					continue;
				}
				CloseBut(listKeep);
				IntPtr hwndAgain=OpenAgain();
				Dictionary<string,string> dictAgain=hwndAgain==IntPtr.Zero ? new Dictionary<string,string>() : ReadEverything(hwndAgain);
				List<string> listLost=listChanged.Where(x => !dictAgain.TryGetValue(x,out string? again) || again!=dictAfter[x]).ToList();
				bool isSent=crawlLineSave.Requests.Any(x => !IsQuestion(x));
				//Shown again it can be what this computer remembers, so without a request it is a finding all the same: right only where the window before saves it.
				crawlLine.Why=!isSent ? "NOTHING WAS SENT"+(hwndAgain==IntPtr.Zero ? "" : listLost.Count==0 ? ", though it is shown again" : "; shown again: "+Shorten(string.Join(", ",listLost.Select(x => x+" "+(dictAgain.TryGetValue(x,out string? again) ? again : "nothing")))))
					: hwndAgain==IntPtr.Zero ? NOT_AGAIN : listLost.Count==0 ? CrawlJournal.KEPT
					: (dictAfter.Count(x => dictAgain.TryGetValue(x.Key,out string? again) && again!=x.Value)>listLost.Count ? "other fields are different too, so perhaps another record: " : "NOT KEPT: ")
						+Shorten(string.Join(", ",listLost.Select(x => x+" shows "+(dictAgain.TryGetValue(x,out string? again) ? again : "nothing"))));
				_crawlJournal.Add(crawlLine);
				CloseBut(listKeep);
				if(IsTimeUp) {
					return;
				}
			}

			IntPtr OpenAgain() {
				Clickable? clickableAgain=IsTimeUp || !Native.IsWindowVisible(hwnd) ? null : FindAgain(hwnd,window,clickable.Key);
				if(clickableAgain==null) {
					return IntPtr.Zero;
				}
				IntPtr hwndOpened=PressChosen(hwnd,window,clickableAgain,new CrawlLine());
				return hwndOpened!=IntPtr.Zero && GetTypeName(hwndOpened)==saved ? hwndOpened : IntPtr.Zero;
			}
		}

		///<summary>Of the boxes that are there both times, lists and marks too: what was sent, and what is shown.</summary>
		private static string DescribeDifferent(Dictionary<string,string> dictAtSave,Dictionary<string,string> dictAgain,string name) {
			return string.Join(", ",dictAtSave.Where(x => x.Key!=name && x.Value!="" && dictAgain.TryGetValue(x.Key,out string? again) && !Clickables.IsSame(again,x.Value)).Select(x => x.Key+": "+Shorten(x.Value)+" -> "+Shorten(dictAgain[x.Key])).Take(8));
		}

		///<summary>A long list, as of codes, shows nothing until somebody searches.</summary>
		private bool ChooseRow(IntPtr hwndList,string list,int row,CrawlLine crawlLine) {
			bool Choose() => AskTyping(crawlLine,() => Control.FromHandle(hwndList) is Control control && Clickables.ChooseRow(control,row));
			if(Choose()) {
				return true;
			}
			Clickable? clickableSearch=FindIn(hwndList).FirstOrDefault(x => x.Key=="butSearch");
			if(clickableSearch==null) {
				return false;
			}
			Press(hwndList,list,clickableSearch,new CrawlLine(),out _);
			return Native.IsWindowVisible(hwndList) && Choose();
		}

		private Dictionary<string,string> ReadEverything(IntPtr hwnd) {
			return Ask(() => Control.FromHandle(hwnd) is Control control ? Clickables.ReadEverything(control) : new Dictionary<string,string>());
		}

		///<summary>An opening above this many milliseconds is done a second time: once may only say that the computer was busy.</summary>
		private const int SLOW=1000;

		///<summary>Returns the window that is open then.</summary>
		private IntPtr PressAgainWhenSlow(IntPtr hwnd,string window,Clickable clickable,CrawlLine crawlLine,IntPtr hwndOpened,List<IntPtr> listKeep) {
			if(hwndOpened==IntPtr.Zero || crawlLine.MsShown<=SLOW || crawlLine.IsClosed) {
				return hwndOpened;
			}
			CloseBut(listKeep);
			if(!Native.IsWindowVisible(hwnd)) {
				return IntPtr.Zero;
			}
			Clickable? clickableAgain=window==DirectOpen.WINDOW ? clickable : FindAgain(hwnd,window,clickable.Key);
			if(clickableAgain==null) {
				return IntPtr.Zero;
			}
			CrawlLine crawlLineAgain=new CrawlLine();
			hwndOpened=PressChosen(hwnd,window,clickableAgain,crawlLineAgain);
			if(crawlLineAgain.Opened==crawlLine.Opened) {
				crawlLine.MsTwice=new List<int> { crawlLine.MsShown,crawlLineAgain.MsShown,crawlLine.MsQuiet,crawlLineAgain.MsQuiet };
				crawlLine.Times=crawlLineAgain.MsShown<crawlLine.MsShown ? crawlLineAgain.Times : crawlLine.Times;
				crawlLine.MsShown=Math.Min(crawlLine.MsShown,crawlLineAgain.MsShown);
				crawlLine.MsQuiet=Math.Min(crawlLine.MsQuiet,crawlLineAgain.MsQuiet);
			}
			crawlLine.Exceptions.AddRange(crawlLineAgain.Exceptions.Except(crawlLine.Exceptions).ToList());
			crawlLine.Database.AddRange(crawlLineAgain.Database.Except(crawlLine.Database).ToList());
			return hwndOpened;
		}

		///<summary>Whether a window that was gone through before has something now that it did not have then. Not one that is on the way itself.</summary>
		private bool IsAnotherForm(IntPtr hwnd,string window,List<CrawlStep> listWay,bool isFirst) {
			_dictForms.TryGetValue(window,out int count);
			if(count>=FORMS || listWay.Any(x => x.Window==window)) {
				return false;
			}
			List<Clickable> listClickables=FindIn(hwnd);
			if(isFirst) {
				foreach(string name in listClickables.Select(x => CrawlJournal.GetName(window,x.Key)).Where(_hashSetSavesAgain.Remove).ToList()) {
					_hashSetDone.Remove(name);
				}
			}
			if(!listClickables.Any(x => !_hashSetDone.Contains(CrawlJournal.GetName(window,x.Key)) && NotPressed.GetWhy(_listNotPressed,window,x)=="")) {
				return false;
			}
			if(isFirst) {//else it was only opened again, because a press had closed it
				_dictForms[window]=count+1;
			}
			return true;
		}

		private static readonly Regex _regexChooseTwo=new Regex(@"\b(two|multiple|more than one)\b",RegexOptions.CultureInvariant|RegexOptions.IgnoreCase);
		private static readonly Regex _regexChooseFirst=new Regex(@"\b(select|choose|pick|highlight)(ed)?\b",RegexOptions.CultureInvariant|RegexOptions.IgnoreCase);

		///<summary>What the window itself does wrong when a row is chosen is a finding, and not the end of the run.</summary>
		private static bool ChooseFirst(IntPtr hwnd,CrawlLine crawlLine) {
			try {
				return Control.FromHandle(hwnd) is Control control && Clickables.ChooseFirst(control,isTwo:crawlLine.Messages.Any(_regexChooseTwo.IsMatch));
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {
				crawlLine.Exceptions.Add(Shorten("Choosing the first row: "+ex.GetType().Name+": "+ex.Message+" "+Ui.Frames(ex)));
				return false;
			}
		}

		///<summary>Press; and when the window says that something has to be chosen first, once more with the first row chosen.</summary>
		private IntPtr PressChosen(IntPtr hwnd,string window,Clickable clickable,CrawlLine crawlLine) {
			IntPtr hwndOpened=Press(hwnd,window,clickable,crawlLine,out _);
			if(hwndOpened!=IntPtr.Zero || crawlLine.IsClosed || !crawlLine.Messages.Any(_regexChooseFirst.IsMatch)
				|| !Ask(() => ChooseFirst(hwnd,crawlLine)))
			{
				return hwndOpened;
			}
			Clickable? clickableAgain=FindIn(hwnd).FirstOrDefault(x => x.Key==clickable.Key);
			if(clickableAgain==null) {
				return IntPtr.Zero;
			}
			CrawlLine crawlLineChosen=new CrawlLine();
			hwndOpened=Press(hwnd,window,clickableAgain,crawlLineChosen,out _);
			crawlLine.Opened=crawlLineChosen.Opened;
			crawlLine.MsShown=crawlLineChosen.MsShown;
			crawlLine.MsQuiet=crawlLineChosen.MsQuiet;
			crawlLine.IsClosed=crawlLineChosen.IsClosed;
			crawlLine.Why=crawlLineChosen.Why;
			if(crawlLineChosen.Opened!="") {
				crawlLine.Messages.Clear();//they were of the window before, and are none of the one that opened
			}
			crawlLine.Messages.AddRange(crawlLineChosen.Messages);
			crawlLine.Requests.AddRange(crawlLineChosen.Requests);
			crawlLine.Times=crawlLineChosen.Times;//as MsShown: of the press that counts
			crawlLine.Exceptions.AddRange(crawlLineChosen.Exceptions);
			crawlLine.Database.AddRange(crawlLineChosen.Database);
			return hwndOpened;
		}

		///<summary>Returns the window that opened, zero for none. Message boxes are answered with No, else Cancel, else OK, and their words kept.</summary>
		internal IntPtr Press(IntPtr hwnd,string window,Clickable clickable,CrawlLine crawlLine,out Ui.Posted posted) {
			List<IntPtr> listBefore=GetWindows();
			int countExceptions=_ui.CountExceptions;
			_requestRecorder?.Clear();
			long timestampPress=Stopwatch.GetTimestamp();
			_messageLast="";
			Stopwatch stopwatch=Stopwatch.StartNew();
			//As a click of the mouse: in the context of the window's thread, and not of this one. What a dialog's caller keeps for the saves made in it (ApiSaveScope) is not found else.
			using(ExecutionContext.SuppressFlow()) {
				posted=_ui.Post(window+" "+clickable.Key,() => {
					Security.DateTimeLastActivity=DateTime.Now;//as a real click sets it (FormOpenDental.PreFilterMessage): ten minutes without one, and nothing loads in the background any more
					clickable.Press();
				});
			}
			IntPtr hwndOpened=IntPtr.Zero;
			long msLast=0;
			long msDone=-1;
			int countSent=_requestRecorder?.CountSent??0;
			while(hwndOpened==IntPtr.Zero) {
				List<IntPtr> listNew=GetWindows().Where(x => !listBefore.Contains(x) && !_arrayProgress.Contains(GetTypeName(x))).ToList();
				IntPtr hwndSaying=listNew.LastOrDefault(IsSaying);
				if(hwndSaying!=IntPtr.Zero) {
					crawlLine.Messages.Add(Shorten(Say(hwndSaying)));
					Answer(hwndSaying);
					msLast=stopwatch.ElapsedMilliseconds;
					if(crawlLine.Messages.Count>=25) {
						throw new WindowLostException("It asks again and again: "+crawlLine.Messages.Last());
					}
					continue;
				}
				hwndOpened=listNew.FirstOrDefault();
				if(hwndOpened!=IntPtr.Zero) {
					break;
				}
				if(posted.Wait(0)) {
					msDone=msDone<msLast ? stopwatch.ElapsedMilliseconds : msDone;
					//A window may open only when an answer is there.
					if(_requestRecorder!=null && (_requestRecorder.IsWaiting || _requestRecorder.CountSent!=countSent)) {
						countSent=_requestRecorder.CountSent;
						msDone=stopwatch.ElapsedMilliseconds;
					}
					if(stopwatch.ElapsedMilliseconds-msDone>150) {
						break;
					}
				}
				if(stopwatch.ElapsedMilliseconds-msLast>LIMIT_PRESS) {
					throw new WindowLostException("After a minute neither done nor a window.");
				}
				Thread.Sleep(20);
			}
			if(hwndOpened!=IntPtr.Zero) {
				crawlLine.Opened=GetTypeName(hwndOpened);
				NoteWhoCloses(hwndOpened);
			}
			crawlLine.MsShown=(int)(hwndOpened==IntPtr.Zero ? msDone : stopwatch.ElapsedMilliseconds);
			crawlLine.MsQuiet=WaitUntilQuiet(stopwatch);
			//While a window fills itself, Windows Forms may make its handle anew; and one that was not there before may be now.
			if(hwndOpened==IntPtr.Zero || !Native.IsWindow(hwndOpened) || !Native.IsWindowVisible(hwndOpened)) {
				hwndOpened=GetWindows().FirstOrDefault(x => !listBefore.Contains(x) && !IsSaying(x) && !_arrayProgress.Contains(GetTypeName(x)));
				if(hwndOpened!=IntPtr.Zero && crawlLine.Opened=="") {
					crawlLine.Opened=GetTypeName(hwndOpened);
					crawlLine.MsShown=(int)stopwatch.ElapsedMilliseconds;
					crawlLine.MsQuiet=WaitUntilQuiet(stopwatch);
				}
				else if(hwndOpened==IntPtr.Zero && crawlLine.Opened!="") {
					crawlLine.Why="closed by itself"+_closedBy;
				}
			}
			//One that opens over it once its answer is there, as the choice of one payment of an ERA: that is what somebody has to do first.
			IntPtr hwndOver=hwndOpened==IntPtr.Zero || Native.IsWindowEnabled(hwndOpened) ? IntPtr.Zero : GetWindows().FirstOrDefault(x => x!=hwndOpened && !listBefore.Contains(x) && Native.IsWindowEnabled(x) && !IsSaying(x)
				&& !_arrayProgress.Contains(GetTypeName(x)));
			if(hwndOver!=IntPtr.Zero) {
				crawlLine.Why="over "+crawlLine.Opened;
				hwndOpened=hwndOver;
				crawlLine.Opened=GetTypeName(hwndOpened);
			}
			//What a window says while it fills itself in the background.
			foreach(IntPtr hwndSaying in GetWindows().Where(x => x!=hwndOpened && !listBefore.Contains(x) && IsSaying(x))) {
				crawlLine.Messages.Add(Shorten(Say(hwndSaying)));
				Answer(hwndSaying);
			}
			crawlLine.IsClosed=hwnd!=GetMain() && !Native.IsWindowVisible(hwnd);
			IntPtr hwndUnder=crawlLine.IsClosed && hwndOpened==IntPtr.Zero && window.EndsWith("PickEob",StringComparison.Ordinal) ? GetWindows().FirstOrDefault(x => GetTypeName(x)=="FormEtrans835Edit") : IntPtr.Zero;
			string loading=WaitUntilLoaded(hwndOpened!=IntPtr.Zero ? hwndOpened : hwndUnder!=IntPtr.Zero ? hwndUnder : hwnd);
			if(hwndUnder!=IntPtr.Zero) {
				crawlLine.Shown=GetTypeName(hwndUnder)+": "+string.Join("; ",ReadEverything(hwndUnder).Where(x => x.Value!="" && x.Value!="False").Select(x => x.Key+"="+x.Value));
			}
			crawlLine.Requests=_requestRecorder?.GetRequests()??new List<string>();
			crawlLine.Times=(_requestRecorder?.GetTimes(timestampPress)??new List<SentTime>()).Where(x => !x.IsByItself)
				.Select(x => FormattableString.Invariant($"{x.Operation} {x.MsStart:0}-{x.MsEnd:0}{(x.IsWindowWaiting ? " waits" : "")}")).ToList();
			crawlLine.Database=WindowCrawlHost.TakeDatabaseQuestions();
			crawlLine.Exceptions=_ui.GetExceptionsFrom(countExceptions).Select(Shorten).ToList();
			if(loading!="") {
				crawlLine.Exceptions.Add(CrawlJournal.NOT_LOADED+loading);
			}
			if(posted.Exception!=null) {
				Exception exception=posted.Exception is System.Reflection.TargetInvocationException ? posted.Exception.GetBaseException() : posted.Exception;
				crawlLine.Exceptions.Add(Shorten(exception.GetType().Name+": "+exception.Message+" "+Ui.Frames(exception)));
			}
			return hwndOpened;
		}

		///<summary>So long a window may say that it is loading: then it is empty, whatever else is right with it.</summary>
		private const int LIMIT_LOADING=10000;

		///<summary>"" when nothing in the window says any more that it is loading, or why it could not; else what it says.</summary>
		private string WaitUntilLoaded(IntPtr hwnd) {
			Stopwatch stopwatch=Stopwatch.StartNew();
			while(true) {
				string text=!Native.IsWindowVisible(hwnd) ? "" : Ask(() => Control.FromHandle(hwnd) is Control control
					? string.Join("; ",Ui.AllControls(control).OfType<OpenPmsDental.UI.ScreenNoticePanel>().Where(x => x.Visible && x.Kind!=ScreenLoadNoticeKind.None)
						.Select(x => (x.Parent?.Name??"")+": "+x.Kind+" "+x.Text)) : "");
				if(text=="" || stopwatch.ElapsedMilliseconds>LIMIT_LOADING) {
					return Shorten(text);
				}
				Thread.Sleep(100);
			}
		}

		///<summary>Of the window that opened last: why it closed, and from where in the program.</summary>
		private volatile string _closedBy="";

		private void NoteWhoCloses(IntPtr hwnd) {
			_closedBy="";
			Ask(() => {
				if(Control.FromHandle(hwnd) is Form form) {
					//One that others wait for is closed after it was hidden, or has its answer: whoever did that is no longer on the way then.
					form.VisibleChanged+=(sender,e) => _closedBy=_closedBy=="" && !form.Visible ? ": hidden"+DescribeWay() : _closedBy;
					form.FormClosed+=(sender,e) => _closedBy=_closedBy=="" ? ": "+e.CloseReason+" "+form.DialogResult+DescribeWay() : _closedBy;
				}
				return true;
			});
		}

		private static string DescribeWay() {
			return string.Concat(new StackTrace(2).GetFrames().Select(x => x.GetMethod()).Where(x => x?.DeclaringType!=null).Select(x => " < "+x!.DeclaringType!.Name+"."+x.Name).Take(30));
		}

		///<summary>When the last thing happened, in milliseconds of the stopwatch.</summary>
		internal int WaitUntilQuiet(Stopwatch stopwatch) {
			long msChanged=stopwatch.ElapsedMilliseconds;
			long msLimit=msChanged+LIMIT_QUIET;
			int count=_requestRecorder?.CountSent??0;
			while(stopwatch.ElapsedMilliseconds<msLimit) {
				Thread.Sleep(25);
				Ask(() => true);
				int countNow=_requestRecorder?.CountSent??0;
				if(countNow!=count || _requestRecorder?.IsWaiting==true) {
					count=countNow;
					msChanged=stopwatch.ElapsedMilliseconds;
				}
				if(stopwatch.ElapsedMilliseconds-msChanged>(_requestRecorder==null ? 100 : QUIET)) {
					break;
				}
			}
			return (int)msChanged;
		}

		private static string Shorten(string text) {
			text=Regex.Replace(text,@"\s+"," ").Trim();
			return text.Length>LENGTH_TEXT ? text.Substring(0,LENGTH_TEXT)+"..." : text;
		}
		#endregion One press

		#region Windows
		private List<IntPtr> GetWindows() {
			try {
				return _ui.GetWindows();
			}
			catch(TimeoutException ex) {
				throw new WindowLostException(ex.Message);
			}
		}

		///<summary>FormFrame is only the frame of a WPF window, which is what is named then.</summary>
		private string GetTypeName(IntPtr hwnd) {
			return Ask(() => {
				Control? control=Control.FromHandle(hwnd);
				return control==null ? Native.GetClass(hwnd) : Ui.GetFrmOnThread(control)?.GetType().Name??control.GetType().Name;
			});
		}

		private bool IsSaying(IntPtr hwnd) {
			return Native.IsDialogClass(hwnd) || _arraySaying.Contains(GetTypeName(hwnd));
		}

		private string Say(IntPtr hwnd) {
			return Native.IsDialogClass(hwnd) ? _ui.DescribeWindow(hwnd) : GetTypeName(hwnd)+": "+Ask(() => {
				Control? control=Control.FromHandle(hwnd);
				return control==null ? "" : string.Join(" ",Ui.AllControls(control).Where(x => x.Visible && !(x is ButtonBase) && !string.IsNullOrWhiteSpace(x.Text)).Select(x => x.Text));
			});
		}

		private static readonly string[] _arrayAnswers=new[] { "No","Cancel","OK" };
		private static readonly string[] _arrayAnswersOther=new[] { "Yes","OK","Continue" };
		private static readonly string[] _arrayAnswersYes=new[] { "Yes","OK","Continue","No","Cancel" };
		///<summary>A click that is measured is done, whatever is asked first.</summary>
		internal bool IsAnsweredYes { get; set; }
		private string _messageLast="";
		private int _countMessageLast;

		///<summary>No, else Cancel, else OK. The other way round when a window is closed and says that changes will be lost, and when the same box comes back again and again.</summary>
		private void Answer(IntPtr hwnd) {
			if(!Native.IsDialogClass(hwnd)) {
				PostClose(hwnd,false);
			}
			else {
				string message=Native.GetDialogMessage(hwnd);
				_countMessageLast=message==_messageLast ? _countMessageLast+1 : 0;
				_messageLast=message;
				bool isOther=_countMessageLast>=3 || Ui.ArrayDiscardQuestions.Append(QUESTION_COMBINE).Any(x => message.Contains(x,StringComparison.Ordinal));
				if(!(isOther && _arrayAnswersOther.Any(x => Native.ClickDialogButton(hwnd,x))) && !(IsAnsweredYes ? _arrayAnswersYes : _arrayAnswers).Any(x => Native.ClickDialogButton(hwnd,x))) {
					Native.CancelDialog(hwnd);
				}
			}
			if(!_ui.WaitGone(hwnd)) {
				throw new WindowLostException("It does not close: "+Shorten(Say(hwnd)));
			}
		}

		///<summary>Every window but these. One that others wait for is the only one that is enabled, so it goes first.</summary>
		private void CloseBut(List<IntPtr> listKeep) {
			List<string> listMessages=new List<string>();
			for(int i=0;i<20;i++) {
				List<IntPtr> listOthers=GetWindows().Where(x => !listKeep.Contains(x)).ToList();
				if(listOthers.Count==0) {
					return;
				}
				IntPtr hwnd=listOthers.OrderByDescending(Native.IsDialogClass).ThenByDescending(Native.IsWindowEnabled).First();
				if(IsSaying(hwnd)) {
					listMessages.Add(Shorten(Say(hwnd)));
					Answer(hwnd);
				}
				else {
					Close(hwnd);
				}
			}
			throw new WindowLostException("Windows stay open: "+string.Join("; ",GetWindows().Select(GetTypeName))+string.Concat(listMessages.Distinct().Select(x => " | "+x)));
		}

		///<summary>As its X would. One that refuses, because what is in it is not right, is closed without being asked. The log-on window of the start, whose closing ends the program, is none that a press opens
		///(notpressed.tsv).</summary>
		private void Close(IntPtr hwnd) {
			string name=GetTypeName(hwnd);
			List<string> listMessages=new List<string>();
			List<string> listDatabase=new List<string>();
			List<string> listThrown=new List<string>();
			int countExceptions=_ui.CountExceptions;
			for(int i=0;i<2;i++) {
				List<IntPtr> listBefore=GetWindows();
				Ui.Posted posted=PostClose(hwnd,isForced:i==1);
				Stopwatch stopwatch=Stopwatch.StartNew();
				long msAnswered=-1;
				while(Native.IsWindow(hwnd) && Native.IsWindowVisible(hwnd) && stopwatch.ElapsedMilliseconds<15000 && (msAnswered<0 || stopwatch.ElapsedMilliseconds-msAnswered<1000)) {
					IntPtr hwndSaying=GetWindows().FirstOrDefault(x => !listBefore.Contains(x) && IsSaying(x));
					if(hwndSaying!=IntPtr.Zero) {
						listMessages.Add(Shorten(Say(hwndSaying)));
						Answer(hwndSaying);
						msAnswered=stopwatch.ElapsedMilliseconds;
					}
					Thread.Sleep(20);
				}
				bool isGone=!Native.IsWindow(hwnd) || !Native.IsWindowVisible(hwnd);
				if(posted.Exception!=null) {
					listThrown.Add(Shorten(posted.Exception.GetType().Name+": "+posted.Exception.Message+" "+Ui.Frames(posted.Exception)));
				}
				listDatabase.AddRange(WindowCrawlHost.TakeDatabaseQuestions());//else it would stand with whatever is pressed next
				if(isGone || i==1) {
					List<string> listExceptions=_ui.GetExceptionsFrom(countExceptions).Select(Shorten).Concat(listThrown).Distinct().ToList();
					if(listMessages.Count>0 || listDatabase.Count>0 || listExceptions.Count>0 || i==1) {
						_crawlJournal.Add(new CrawlLine { Kind=CrawlLineKind.Closes,Window=name,Messages=listMessages,Database=listDatabase,Exceptions=listExceptions,
							Why=i==0 ? "" : isGone ? "had to be forced" : "does not close" });
					}
					if(!isGone) {
						throw new WindowLostException(name+" does not close.");
					}
					return;
				}
			}
		}

		private Ui.Posted PostClose(IntPtr hwnd,bool isForced) {
			return _ui.Post("Close",() => {
				if(!(Control.FromHandle(hwnd) is Form form)) {
					return;
				}
				if(isForced) {
					ProgramDriver.RemoveEventHandlers(form,"EVENT_FORMCLOSING");
				}
				form.Close();
			});
		}

		internal void CloseAll() {
			CloseBut(new List<IntPtr>());
		}
		#endregion Windows
	}
}
