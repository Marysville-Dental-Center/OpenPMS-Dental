// The clicks that staff do most, with every area on (docs/specs/complete-run.md, "The clicks"; docs/port-notes/CLICKS.md has their counts): in the program that the complete run starts, one after the other, each as often as
// asked. Of each: its requests, how many of them wait for one another, how many the window waits for, and the milliseconds.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Windows.Forms;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using WindowChecksTests.InProc;

namespace ApiTrialTests.Windows {
	///<summary>Whose records are opened: made-up rows of the start, found by WindowRun before the program starts. 0: the start has none.</summary>
	public sealed class ClickKeys {
		public long PatNum { get; set; }
		///<summary>Of another family.</summary>
		public long PatNumOther { get; set; }
		public string LNameOther { get; set; }="";
		public long AptNum { get; set; }
		public DateTime AptDate { get; set; }
		public long ProcNum { get; set; }
		public long PatNumOfProc { get; set; }
		public long ClaimNumSent { get; set; }
		public long PatNumOfSent { get; set; }
		public long ClaimNumWaiting { get; set; }
		public long PatNumOfWaiting { get; set; }
		public long TaskNum { get; set; }
	}

	///<summary>One click, once.</summary>
	public sealed class ClickResult {
		public const string BEGINS="begins";
		public string Click { get; set; }="";
		///<summary>0: the first time in its process, which pays for what the program loads once.</summary>
		public int Round { get; set; }
		///<summary>Until the last answer is drawn, and how long of it the window took no click.</summary>
		public double MsDone { get; set; }
		public double MsBusy { get; set; }
		public string Opened { get; set; }="";
		///<summary>Why it could not be done, or BEGINS: a process that ended in it has no other line.</summary>
		public string Why { get; set; }="";
		public List<string> Messages { get; set; }=new List<string>();
		public List<string> Exceptions { get; set; }=new List<string>();
		public List<SentTime> Requests { get; set; }=new List<SentTime>();

		///<summary>Without what the program asks for by itself while nobody clicks.</summary>
		public List<SentTime> GetOfClick() {
			return Requests.Where(x => !x.IsBackground).OrderBy(x => x.MsStart).ToList();
		}

		public int CountWaited => GetOfClick().Count(x => x.IsWindowWaiting);

		///<summary>The longest row of requests of which each was sent after the answer to the one before.</summary>
		public static int CountChain(List<SentTime> listSentTimes) {
			List<SentTime> listByStart=listSentTimes.OrderBy(x => x.MsStart).ToList();
			int[] arrayLengths=new int[listByStart.Count];
			for(int i=0;i<listByStart.Count;i++) {
				arrayLengths[i]=1+Enumerable.Range(0,i).Where(x => listByStart[x].MsEnd<=listByStart[i].MsStart).Select(x => arrayLengths[x]).DefaultIfEmpty(0).Max();
			}
			return arrayLengths.DefaultIfEmpty(0).Max();
		}
	}

	///<summary>Asks the window's thread again and again whether it answers.</summary>
	internal sealed class WindowPulse:IDisposable {
		///<summary>Milliseconds. A thread with nothing to do answers sooner.</summary>
		private const double BUSY=15;
		private readonly Control _control;
		private readonly object _lock=new object();
		private readonly List<(long begin,long end)> _listBusy=new List<(long begin,long end)>();
		private readonly Thread _thread;
		private volatile bool _isStopped;

		public WindowPulse(Control control) {
			_control=control;
			_thread=new Thread(Run) { IsBackground=true,Name="Whether the window answers" };
			_thread.Start();
		}

		private void Run() {
			while(!_isStopped) {
				ManualResetEventSlim manualResetEventSlim=new ManualResetEventSlim();//not disposed: the window may answer after the end
				long begin=Stopwatch.GetTimestamp();
				try {
					_control.BeginInvoke(manualResetEventSlim.Set);
				}
				catch(InvalidOperationException) {//the program ends
					return;
				}
				while(!manualResetEventSlim.Wait(100) && !_isStopped) {
				}
				long end=Stopwatch.GetTimestamp();
				if(Stopwatch.GetElapsedTime(begin,end).TotalMilliseconds>BUSY) {
					lock(_lock) {
						_listBusy.Add((begin,end));
					}
				}
				Thread.Sleep(5);
			}
		}

		///<summary>When the thread was busy last, at or after that moment; the moment itself when it was not.</summary>
		public long GetEnd(long timestamp) {
			lock(_lock) {
				return _listBusy.Where(x => x.end>timestamp).Select(x => x.end).Append(timestamp).Max();
			}
		}

		public double GetMsBusy(long from,long to) {
			lock(_lock) {
				return _listBusy.Where(x => x.end>from && x.begin<to).Sum(x => Stopwatch.GetElapsedTime(Math.Max(x.begin,from),Math.Min(x.end,to)).TotalMilliseconds);
			}
		}

		public void Dispose() {
			_isStopped=true;
			_thread.Join(2000);
		}
	}

	public sealed class ClickRun {
		public const string FILE="clicks.jsonl";
		public const string CLICK_START="The program starts";
		///<summary>So often each click is done after the first time.</summary>
		public const int ROUNDS=5;
		private const string ACTION_SAVE="butSave_Click";
		private static readonly string[] _arrayModules=new[] { "Appointments","Family","Account","TreatPlan","Chart","Imaging","Manage" };
		private readonly Ui _ui;
		private readonly WindowCrawl _windowCrawl;
		private readonly RequestRecorder _requestRecorder;
		private readonly ClickKeys _clickKeys;
		private readonly string _path;
		private readonly DateTime _dateTimeLimit;
		private readonly IntPtr _hwndMain;
		///<summary>A process ended in them.</summary>
		private readonly HashSet<string> _hashSetLost;
		private int _round;

		public ClickRun(Ui ui,WindowCrawl windowCrawl,RequestRecorder requestRecorder,ClickKeys clickKeys,string folder,DateTime dateTimeLimit) {
			_ui=ui;
			_windowCrawl=windowCrawl;
			_windowCrawl.IsAnsweredYes=true;
			_requestRecorder=requestRecorder;
			_clickKeys=clickKeys;
			_path=Path.Combine(folder,FILE);
			_dateTimeLimit=dateTimeLimit;
			_hwndMain=windowCrawl.GetMain();
			List<ClickResult> listClickResults=Read(folder);
			_hashSetLost=listClickResults.Where((x,i) => x.Why==ClickResult.BEGINS && (i+1==listClickResults.Count || listClickResults[i+1].Click!=x.Click)).Select(x => x.Click).ToHashSet(StringComparer.Ordinal);
			_round=listClickResults.Where(x => x.Click!=CLICK_START).Select(x => x.Round).DefaultIfEmpty(0).Max();
		}

		public static List<ClickResult> Read(string folder) {
			string path=Path.Combine(folder,FILE);
			return File.Exists(path) ? File.ReadAllLines(path).Where(x => x.EndsWith("}",StringComparison.Ordinal)).Select(x => JsonSerializer.Deserialize<ClickResult>(x)!).ToList() : new List<ClickResult>();
		}

		private void Write(ClickResult clickResult) {
			File.AppendAllText(_path,JsonSerializer.Serialize(clickResult)+"\n",new UTF8Encoding(false));
		}

		///<summary>What the program asked for until its main window was there and filled.</summary>
		public void NoteStart(long timestampStart,long timestampShown) {
			_windowCrawl.WaitUntilQuiet(Stopwatch.StartNew());
			List<SentTime> listSentTimes=_requestRecorder.GetTimes(timestampStart);
			Write(new ClickResult { Click=CLICK_START,MsDone=listSentTimes.Where(x => !x.IsBackground).Select(x => x.MsEnd).Append(Stopwatch.GetElapsedTime(timestampStart,timestampShown).TotalMilliseconds).Max(),
				Requests=listSentTimes });
		}

		///<summary>True when every round is done; false when the time is up.</summary>
		public bool Run() {
			using WindowPulse windowPulse=new WindowPulse(_ui.FormMain);
			for(;_round<=ROUNDS;_round++) {
				foreach(Action<WindowPulse> action in new Action<WindowPulse>[] { DoModules,DoPatients,DoSchedule,DoProcedure,DoPayment,
					x => DoClaim(x,"Edit Claim",_clickKeys.PatNumOfSent,_clickKeys.ClaimNumSent),x => DoClaim(x,"Edit Claim, waiting to be sent",_clickKeys.PatNumOfWaiting,_clickKeys.ClaimNumWaiting),DoTask })
				{
					if(DateTime.Now>_dateTimeLimit) {
						return false;
					}
					action(windowPulse);
					_windowCrawl.CloseAll();
				}
			}
			return true;
		}

		#region The clicks
		private void DoModules(WindowPulse windowPulse) {
			_windowCrawl.ChoosePatient(_clickKeys.PatNum);
			GoToModule("Manage");
			foreach(string module in _arrayModules) {
				string name="Module opened: "+module;
				Try(name,() => {
					Clickable clickable=_ui.Invoke(() => FindInMain("module:"+module));
					Measure(windowPulse,name,_hwndMain,clickable.Press);
				});
			}
		}

		private void DoPatients(WindowPulse windowPulse) {
			long patNum=_clickKeys.PatNumOther;
			foreach(string module in _arrayModules) {
				string name="A patient chosen, with "+module+" open";
				GoToModule(module);
				long patNumChosen=patNum;
				Try(name,() => {
					IntPtr hwnd=PressBefore(() => FindInMain("Select Patient").Press());
					if(module==_arrayModules[0]) {
						Measure(windowPulse,"Select Patient: a pause in the typing",hwnd,() => SetSearch(hwnd,"textLName",_clickKeys.LNameOther.Substring(0,Math.Min(3,_clickKeys.LNameOther.Length))),isAnswerAwaited:true);
						_ui.Invoke(() => SetSearch(hwnd,"textLName",""));
					}
					_ui.Invoke(() => SetSearch(hwnd,"textPatNum",patNumChosen.ToString(CultureInfo.InvariantCulture)));
					WaitFor(() => GetRowsFound(hwnd) is List<long> listPatNums && listPatNums.Count==1 && listPatNums[0]==patNumChosen,"the patient is not found");
					_windowCrawl.WaitUntilQuiet(Stopwatch.StartNew());
					Measure(windowPulse,name,hwnd,() => {
						object frmPatientSelect=GetFrm(hwnd);
						((WpfControls.UI.Grid)Ui.GetField(frmPatientSelect,"gridMain")).SetSelected(0,true);
						Ui.Call(frmPatientSelect,"butOK_Click",frmPatientSelect,EventArgs.Empty);
					},funcWhy:() => FormOpenDental.PatNumCur==patNumChosen ? "" : "somebody else is on the screen");
				});
				patNum=patNum==_clickKeys.PatNumOther ? _clickKeys.PatNum : _clickKeys.PatNumOther;
			}
		}

		private void DoSchedule(WindowPulse windowPulse) {
			if(_clickKeys.AptNum==0) {
				Note("An appointment dragged to another time","the start has no appointment");
				return;
			}
			GoToModule("Appointments");
			Control controlAppt=GetModule("controlAppt");
			void GoToAppointment() => PressBefore(() => ((ControlAppt)controlAppt).ModuleSelectedGoToAppt(_clickKeys.AptNum,_clickKeys.AptDate));
			GoToAppointment();
			Measure(windowPulse,"The next day in the schedule",_hwndMain,() => Ui.Call(controlAppt,"butFwd_Click",controlAppt,EventArgs.Empty));
			GoToAppointment();
			ControlApptPanel controlApptPanel=(ControlApptPanel)Ui.GetField(controlAppt,"contrApptPanel");
			long GetPatNum() => controlApptPanel.TableAppointments?.Rows.Cast<DataRow>().Where(x => PIn.Long(x["AptNum"].ToString())==_clickKeys.AptNum).Select(x => PIn.Long(x["PatNum"].ToString())).FirstOrDefault()??0;
			long patNum=_ui.Invoke(GetPatNum);
			if(patNum==0) {
				Note("An appointment dragged to another time","the appointment is not in the schedule");
				return;
			}
			_windowCrawl.ChoosePatient(patNum);
			GoToAppointment();
			//Early in the morning, where nobody has one, and each time another place.
			DateTime dateTimeNew=_clickKeys.AptDate.Date.AddHours(5).AddMinutes(10*(_round+1));
			Measure(windowPulse,"An appointment dragged to another time",_hwndMain,() => {
				controlApptPanel.SelectedAptNum=_clickKeys.AptNum;
				Appointment appointmentOld=controlApptPanel.FuncGetAppointment?.Invoke(_clickKeys.AptNum)??Appointments.GetOneApt(_clickKeys.AptNum);
				Appointment appointment=appointmentOld.Copy();
				appointment.AptDateTime=dateTimeNew;
				Ui.Call(controlAppt,"contrApptPanel_ApptMoved",controlApptPanel,new ApptMovedEventArgs { Appt=appointment,ApptOld=appointmentOld });
			},funcWhy:() => controlApptPanel.TableAppointments.Rows.Cast<DataRow>().Any(x => PIn.Long(x["AptNum"].ToString())==_clickKeys.AptNum && PIn.DateT(x["AptDateTime"].ToString())==dateTimeNew)
				? "" : "it is not there");
			OpenAndSave(windowPulse,"Edit Appointment","textNote",() => {
				controlApptPanel.SelectedAptNum=_clickKeys.AptNum;
				Ui.Call(controlAppt,"contrApptPanel_ApptDoubleClicked",controlApptPanel,new ApptEventArgs { Appt=new Appointment { AptNum=_clickKeys.AptNum,PatNum=patNum } });
			});
		}

		private void DoProcedure(WindowPulse windowPulse) {
			if(_clickKeys.ProcNum==0) {
				Note("Edit Procedure opened","the start has no procedure");
				return;
			}
			_windowCrawl.ChoosePatient(_clickKeys.PatNumOfProc);
			GoToModule("Chart");
			GridOD gridOD=(GridOD)Ui.GetField(GetModule("controlChart"),"gridProg");
			int row=_ui.Invoke(() => Enumerable.Range(0,gridOD.ListGridRows.Count).Where(x => gridOD.ListGridRows[x].Tag is DataRow dataRow && dataRow.Table.Columns.Contains("ProcNum")
				&& PIn.Long(dataRow["ProcNum"].ToString())==_clickKeys.ProcNum).DefaultIfEmpty(-1).First());
			if(row<0) {
				Note("Edit Procedure opened","the procedure is not in the progress notes");
				return;
			}
			OpenAndSave(windowPulse,"Edit Procedure","textNotes",() => InProcChecks.DoubleClickRowOnThread(gridOD,row));
		}

		private void DoPayment(WindowPulse windowPulse) {
			_windowCrawl.ChoosePatient(_clickKeys.PatNumOfProc!=0 ? _clickKeys.PatNumOfProc : _clickKeys.PatNum);
			GoToModule("Account");
			const string NAME="New Payment";
			Try(NAME+" opened",() => {
				Clickable clickable=_ui.Invoke(() => FindInMain("Payment","ControlAccount/"));
				IntPtr hwnd=Measure(windowPulse,NAME+" opened",_hwndMain,clickable.Press,opened:nameof(FormPayment));
				if(hwnd==IntPtr.Zero) {
					return;
				}
				Form form=(Form)Control.FromHandle(hwnd);
				PressBefore(() => {
					((Control)Ui.GetField(form,"textAmount")).Text="5";
					Ui.Call(form,"butPay_Click",form,EventArgs.Empty);//its splits
				});
				Measure(windowPulse,NAME+" saved",hwnd,() => Ui.Call(form,ACTION_SAVE,form,EventArgs.Empty),funcWhy:() => GetWhyOpen(form));
			});
		}

		private void DoClaim(WindowPulse windowPulse,string name,long patNum,long claimNum) {
			if(claimNum==0) {
				Note(name+" opened","the start has no such claim");
				return;
			}
			_windowCrawl.ChoosePatient(patNum);
			GoToModule("Account");
			Control controlAccount=GetModule("controlAccount");
			int row=_ui.Invoke(() => ((DataSet)Ui.GetField(controlAccount,"_dataSetMain")).Tables["account"]!.Rows.Cast<DataRow>().ToList().FindIndex(x => PIn.Long(x["ClaimNum"].ToString())==claimNum
				&& PIn.Long(x["ProcNum"].ToString())==0 && PIn.Long(x["PayNum"].ToString())==0));
			if(row<0) {
				Note(name+" opened","the claim is not in the account");
				return;
			}
			OpenAndSave(windowPulse,name,"textNote",() => InProcChecks.DoubleClickRowOnThread((GridOD)Ui.GetField(controlAccount,"gridAccount"),row));
		}

		private void DoTask(WindowPulse windowPulse) {
			if(_clickKeys.TaskNum==0) {
				Note("A task opened","the start has no task");
				return;
			}
			OpenPmsDentalBusiness.Task? task=_ui.Invoke(() => Tasks.GetOne(_clickKeys.TaskNum));//the list has it
			if(task==null) {
				Note("A task opened","it is not there");
				return;
			}
			OpenAndSave(windowPulse,"A task","textDescript",() => new FormTaskEdit(task).Show());//as a double click in the list
		}

		///<summary>With another note each time, so that there is something to save.</summary>
		private void OpenAndSave(WindowPulse windowPulse,string name,string textBox,Action actionOpen) {
			Try(name+" opened",() => {
				IntPtr hwnd=Measure(windowPulse,name+" opened",_hwndMain,actionOpen);
				if(hwnd==IntPtr.Zero) {
					return;
				}
				Form form=(Form)Control.FromHandle(hwnd);
				PressBefore(() => ((Control)Ui.GetField(form,textBox)).Text="Sample note "+DateTime.Now.ToString("HH:mm:ss.fff",CultureInfo.InvariantCulture));
				Measure(windowPulse,name+" saved",hwnd,() => Ui.Call(form,ACTION_SAVE,form,EventArgs.Empty),funcWhy:() => GetWhyOpen(form));
			});
		}
		#endregion The clicks

		#region Before a click
		private static string GetWhyOpen(Form form) {
			return form.IsDisposed || !form.Visible ? "" : "the window stays open";
		}

		private Clickable FindInMain(string text,string prefix="") {
			return Clickables.Find(_ui.FormMain).FirstOrDefault(x => x.Key==prefix+text || x.Text==text && (prefix=="" || x.Key.StartsWith(prefix,StringComparison.Ordinal)))
				??throw new InvalidOperationException("The main window has no \""+text+"\".");
		}

		private Control GetModule(string field) {
			return (Control)Ui.GetField(_ui.FormMain,field);
		}

		private void GoToModule(string module) {
			PressBefore(() => FindInMain("module:"+module).Press());
		}

		///<summary>Nothing of it is measured. The window that it opened, zero for none.</summary>
		private IntPtr PressBefore(Action action) {
			IntPtr hwnd=_windowCrawl.Press(_hwndMain,WindowCrawl.MAIN,new Clickable { Key="(before)",Press=action },new CrawlLine(),out Ui.Posted posted);
			if(posted.Exception!=null) {
				throw new InvalidOperationException(posted.Exception.GetType().Name+": "+posted.Exception.Message+" "+Ui.Frames(posted.Exception));
			}
			return hwnd;
		}

		private static object GetFrm(IntPtr hwnd) {
			return Ui.GetFrmOnThread(Control.FromHandle(hwnd));
		}

		private static void SetSearch(IntPtr hwnd,string textBox,string text) {
			((WpfControls.UI.TextBox)Ui.GetField(GetFrm(hwnd),textBox)).Text=text;
		}

		private static List<long>? GetRowsFound(IntPtr hwnd) {
			return (Ui.GetField(GetFrm(hwnd),"_tablePats") as DataTable)?.Rows.Cast<DataRow>().Select(x => PIn.Long(x["PatNum"].ToString())).ToList();
		}

		private void WaitFor(Func<bool> func,string why) {
			Stopwatch stopwatch=Stopwatch.StartNew();
			while(!_ui.Invoke(func)) {
				if(stopwatch.ElapsedMilliseconds>10000) {
					throw new InvalidOperationException(why);
				}
				Thread.Sleep(50);
			}
		}

		private void Note(string name,string why) {
			Write(new ClickResult { Click=name,Round=_round,Why=why });
		}

		private void Try(string name,Action action) {
			try {
				action();
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException) && !(ex is WindowLostException)) {//the other clicks go on
				Note(name,ex.Message);
				_windowCrawl.CloseAll();
			}
		}
		#endregion Before a click

		///<summary>The window that it opened, zero for none. funcWhy: on the window's thread afterwards, "" when it did what it should. isAnswerAwaited: the program itself waits a moment before it asks.</summary>
		private IntPtr Measure(WindowPulse windowPulse,string name,IntPtr hwnd,Action action,string opened="",Func<string>? funcWhy=null,bool isAnswerAwaited=false) {
			if(_hashSetLost.Contains(name)) {
				Note(name,"the program did not live to see its end");
				return IntPtr.Zero;
			}
			Write(new ClickResult { Click=name,Round=_round,Why=ClickResult.BEGINS });
			long timestampBegin=Stopwatch.GetTimestamp();
			long timestampEnd=0;
			CrawlLine crawlLine=new CrawlLine();
			IntPtr hwndOpened=_windowCrawl.Press(hwnd,name,new Clickable { Key=name,Press=() => {
				timestampBegin=Stopwatch.GetTimestamp();
				action();
				Volatile.Write(ref timestampEnd,Stopwatch.GetTimestamp());
			} },crawlLine,out _);
			if(isAnswerAwaited) {
				for(int i=0;i<60 && _requestRecorder.GetTimes(timestampBegin).Count==0;i++) {
					Thread.Sleep(50);
				}
				_windowCrawl.WaitUntilQuiet(Stopwatch.StartNew());
			}
			ClickResult clickResult=new ClickResult { Click=name,Round=_round,Opened=crawlLine.Opened,Messages=crawlLine.Messages,Exceptions=crawlLine.Exceptions,Requests=_requestRecorder.GetTimes(timestampBegin) };
			long timestampLast=clickResult.GetOfClick().Select(x => timestampBegin+(long)(x.MsEnd*Stopwatch.Frequency/1000)).Append(timestampBegin).Append(Volatile.Read(ref timestampEnd)).Max();
			timestampLast=windowPulse.GetEnd(timestampLast);//what came is drawn
			clickResult.MsDone=Stopwatch.GetElapsedTime(timestampBegin,timestampLast).TotalMilliseconds;
			clickResult.MsBusy=windowPulse.GetMsBusy(timestampBegin,timestampLast);
			clickResult.Why=opened!="" && crawlLine.Opened!=opened ? "it opened "+(crawlLine.Opened=="" ? "nothing" : crawlLine.Opened) : funcWhy==null ? "" : _ui.Invoke(funcWhy);
			Write(clickResult);
			return hwndOpened;
		}
	}
}
