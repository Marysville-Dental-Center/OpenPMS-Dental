using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Net.Sockets;
using System.IO;
using System.Reflection;
using System.Text;
using System.Xml.Serialization;
using System.Windows.Forms;
using CodeBase;
using System.Threading;
using OpenPmsDentalBusiness;
using Microsoft.Win32;
using System.Runtime.InteropServices;

namespace OpenPmsDental {
	static class ProgramEntry {
		///<summary>Before Main, whose first call of Windows Forms (SetDefaultFont) already brings its own part of the exit: ExitGuard's comes before that.</summary>
		static ProgramEntry() {
			ExitGuard.Install();//an answer that comes while the program ends is no crash
		}

		[STAThread]
		static void Main(string[] args) {
			//The stylesheet child of EhrStylesheetStarter (docs/port-notes/EHR-3.md): first, with no window, database, ODInitialize or Application call.
			if(args.Length==2 && args[0]=="/ehr-render") { Environment.Exit(EhrRenderChild.Run(args[1])); }
			//Then, before anything creates a window (S3b-4 of docs/specs/net10-plan.md; before the splash screen and the NoDpi handling below):
			//the body font (UiTheme.FontBody, Segoe UI 9 since UI-2b), which about 72 plain forms take (SetDefaultFont throws once a window
			//exists, and it applies the Windows text scale factor, decision 9), then per-monitor DPI awareness, which the .NET Framework build read
			//from its app.config (.NET does not read that section). Dpi.SetUnaware below still makes the thread DPI unaware where asked.
			//ODInitialize.Initialize registers the code pages.
			Application.SetDefaultFont(new System.Drawing.Font("Segoe UI",9f));
			Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
			System.Windows.Media.RenderOptions.ProcessRenderMode=System.Windows.Interop.RenderMode.SoftwareOnly;
			//The UI refresh's token renderer (UI-6, docs/specs/ui-refresh-plan.md section 3.6) for every stock menu and tool strip of this thread
			//(after O-34's render mode, which the tests keep right after the DPI mode).
			CodeBase.UiTheme.InitWinForms();
			//Application.EnableVisualStyles() uses version 6 of comctl32.dll instead of version 5.
			//See https://support.microsoft.com/en-us/topic/system-accessviolationexception-occurs-with-tooltips-in-windows-forms-application-71a775b2-8a03-6846-f810-76930766cda0?ui=en-us&rs=en-us&ad=us
			//See also http://stackoverflow.com/questions/8335983/accessviolationexception-on-tooltip-that-faults-comctl32-dll-net-4-0
			Application.EnableVisualStyles();//This line fixes rare AccessViolationExceptions for ToolTips on our ValidDate boxes, ValidDouble boxes, etc...
			Application.SetCompatibleTextRenderingDefault(false);//designer uses new text rendering.  This makes the exe use matching text rendering.  Before this was added, it was common for labels to be longer in the running program than they were in the designer.
			try {
				ODInitialize.Initialize();
				//The PDF library's licence and font fallback, before anything makes a PDF.
				PdfSharpSetup.Init();
				Security.CurComputerName=ODEnvironment.MachineName;
				//A question for the database on a computer that has none is refused at once, with a line in the log.
				DataConnectionBase.WithoutDatabase.Install(() => OpenPmsDentalBusiness.Api.StartWithoutDatabase.IsOn,OpenPmsDentalBusiness.Api.ApiLog.Write);
			}
			catch(Exception e) {
				if(OpenPmsDentalBusiness.Api.StartCheck.IsAsked(args)) {//no window: nobody may be there, and the script that asked must not take it for a good answer
					Environment.Exit(OpenPmsDentalBusiness.Api.StartCheck.TellBroken(args,e));
				}
				FriendlyException.Show("Critical Error: "+e.Message,e,isUnhandledException:true);
				return;
			}
			//PUBLIC-INSTALL (docs/specs/public-install.md, section 4): whether the program would start here, without a window; for a script that connects a computer.
			if(OpenPmsDentalBusiness.Api.StartCheck.IsAsked(args)) {
				Environment.Exit(OpenPmsDentalBusiness.Api.StartCheck.Run(args,() => OpenPmsDentalBusiness.Api.StartCheck.AskThisComputer(AboutBoxInfo.ProductName)));
			}
			//FB-1: every exception nothing else handled gets a crash report (CodeBase.CrashReport), including those that end the process,
			//which before left only Windows' event log entry. A task's exception nobody observed does not end the process; it is only reported.
			CrashReportMask.FuncDescribe=CrashFolder.Describe;//CRASH-FOLDER
			AppDomain.CurrentDomain.UnhandledException+=(object sender,UnhandledExceptionEventArgs e) => {
				CrashReport.Write(e.ExceptionObject as Exception??new Exception("Non-exception object thrown: "+e.ExceptionObject),
					"AppDomain.UnhandledException",e.IsTerminating);
			};
			System.Threading.Tasks.TaskScheduler.UnobservedTaskException+=(object sender,System.Threading.Tasks.UnobservedTaskExceptionEventArgs e) => {
				CrashReport.Write(e.Exception,"TaskScheduler.UnobservedTaskException",isTerminating:false);
			};
			CrashReport.Note("Program started");
			//CRASH-FOLDER: the reports of earlier runs that wait for the practice's folder, also of one that Windows ended while it did not answer.
			CrashFreezeWatch.TakeLeft();
			CrashReportCopies.Start();
			bool isSecondInstance=false ;//or more.
			Process[] processes=Process.GetProcesses();
			for(int i=0;i<processes.Length;i++) {
				if(processes[i].Id==Process.GetCurrentProcess().Id) {
					continue;
				}
				//The whole process name, never a prefix: a prefix would also match other programs whose names start the same way.
				if(ProgramNames.IsProgramProcessName(processes[i].ProcessName)) {
					isSecondInstance=true;
					break;
				}
			}
			/*
			if(args.Length>0) {//if any command line args, then we will attempt to reuse an existing OD window.
				if(isSecondInstance){
					FormCommandLinePassOff formCommandLine=new FormCommandLinePassOff();
					formCommandLine.CommandLineArgs=new string[args.Length];
					args.CopyTo(formCommandLine.CommandLineArgs,0);
					Application.Run(formCommandLine);
					return;
				}
			}*/
			string[] commandLineArgs=new string[args.Length];
			args.CopyTo(commandLineArgs,0);
			//Minimum version for dpi support is Windows 10, version 1607, which is the same as build 15063.
			//Windows recommends checking the specific windows version:
			//https://docs.microsoft.com/en-us/dotnet/desktop/winforms/high-dpi-support-in-windows-forms?view=netframeworkdesktop-4.8
			//But checking versions violates many other MS guidelines that recommend only checking feature support instead of versions.
			//Also, this page cryptically mentions that no server version supports high dpi. Checking versions would not catch that nuance:
			//https://docs.microsoft.com/en-us/windows/win32/hidpi/dpi-awareness-context
			//So we will only test if the feature is supported.
			if(!Dpi.SupportsHighDpi()){
				Dpi.SetUnaware();
			}
			string appDir=Application.StartupPath;
			if(File.Exists(Path.Combine(appDir,"NoDpi.txt"))){
				Dpi.SetUnaware();
				FormODBase.IsDpiSystem=true;
			}
			if(File.Exists(Path.Combine(appDir,"NoCustomBorders.txt"))){
				FormODBase.AreBordersMS=true;
				FormFrame.AreBordersMS=true;
			}
			//In Win10, this registry entry is for 'Let Windows try to fix apps so they're not blurry'.
			//In Win11, behavior is true, but the registry entry is gone and there is no option to change it.
			//So starting with OD 23.1, we will turn this option on for Win 10 users for consistency.
			RegistryKey registryKey=Registry.CurrentUser.OpenSubKey("Control Panel\\Desktop",RegistryKeyPermissionCheck.ReadWriteSubTree);
			object objectVal=registryKey.GetValue("EnablePerProcessSystemDPI");
			if(!ODBuild.IsDebug() && objectVal!=null) {
				int intVal=(int)objectVal;
				if(intVal==0){
					try{
						registryKey.SetValue("EnablePerProcessSystemDPI",1);
					}
					catch{
						MessageBox.Show("Unable to change registry entry.  You should go to Windows Settings, System, Display. Click on Advanced scaling settings about halfway down in blue.  Uncheck the option for 'Let Windows try to fix apps so they're not blurry'.");
						Application.Exit();
						return;
					}
					MessageBox.Show("Registry updated to EnablePerProcessSystemDPI. Please restart Open PMS - Dental.");
					Application.Exit();
					return;
				}
			}
			StartupWarmUp.Start();//PERF-FIX (performance-fixes.md, 3.2): the version checks' inputs, computed while the main window is made
			FormOpenDental formOpenDental=new FormOpenDental(commandLineArgs);
			CrashReport.FuncAppState=() => GetCrashAppState(formOpenDental);
			//CLAIMS-MOVE-5 follow-up (G15): who answers the OpenPMS API's next insurance question during a send or print, and prints what it chose.
			OpenPmsDentalBusiness.ClaimsNextInsurance.FuncAskProgram=ClaimsApiQuestionL.Ask;
			OpenPmsDentalBusiness.ClaimsNextInsurance.ActionPrintProgram=x => ClaimL.CarryOutNextInsurance(x,ClaimL.PrintClaimsChosenByQuestion);
			OpenPmsDentalBusiness.ClaimsNextInsurance.ActionSendProgram=x => ClaimL.CarryOutNextInsurance(x,ClaimL.SendClaimsChosenByQuestion);//LEGACY-SEND: while the program sends
			OpenPmsDentalBusiness.Api.Ledger.MoneySaves.ActionTellEarlier=text => MessageBox.Show(text);
			//READS-FILES: what shows on a window's thread while the OpenPMS API is asked for one of the practice's files.
			OpenPmsDentalBusiness.Api.ImagesArea.PracticeFiles.ActionWait=PracticeFilesL.Wait;
			//CLAIMS-MOVE-11: who is asked to retry when the OpenPMS API could not update the claims for a merge or move.
			OpenPmsDentalBusiness.ClaimsOutsideRouted.FuncAskRetryProgram=text => MessageBox.Show(text,"",MessageBoxButtons.YesNo)==DialogResult.Yes;
			//CLAIMS-MOVE-12: who shows the OpenPMS API's words when the claims area's part of a writer outside the windows failed and the writer goes on;
			//from another thread it is shown on the main window's thread, without waiting.
			OpenPmsDentalBusiness.ClaimsOutsideRouted.ActionShowProgram=text => {
				if(formOpenDental.IsHandleCreated && formOpenDental.InvokeRequired) {
					formOpenDental.BeginInvoke(() => MessageBox.Show(text));
					return;
				}
				MessageBox.Show(text);
			};
			//LEGACY-SEND: what became of a claim's send that the OpenPMS API did not take, when nobody was at the window that sent it; found by the heartbeat's thread.
			OpenPmsDentalBusiness.Eclaims.LegacySendRecovery.ActionShowProgram=() => {
				if(formOpenDental.IsHandleCreated) {
					formOpenDental.BeginInvoke(() => {
						try {
							OpenPmsDentalBusiness.Eclaims.LegacySendRecovery.ShowLeft(x => MessageBox.Show(x));
						}
						catch(Exception ex) {//shown the next time: its note goes only once it was read
							OpenPmsDentalBusiness.Api.ApiLog.Write("LEGACY-SEND: what became of a send could not be shown: "+ex.GetType().Name);
						}
					});
				}
			};
			//FB-4e: a failed estimate preview (the program goes on with the estimates last saved) shown once, after the module or window finished
			//loading, however many procedures failed in it.
			bool isPreviewFailureShowing=false;
			OpenPmsDentalBusiness.ClaimEstimatesRouted.ActionShowPreviewFailure=text => {
				if(isPreviewFailureShowing || !formOpenDental.IsHandleCreated) {
					return;
				}
				isPreviewFailureShowing=true;
				formOpenDental.BeginInvoke(() => {
					MessageBox.Show(text);
					isPreviewFailureShowing=false;
				});
			};
			Exception submittedException=null;
			int countNoDatabaseShown=0;//1 while GetNoDatabaseText's message is on its way or on the screen
			Action<Exception,string> actionUnhandled=new Action<Exception,string>((e,threadName) => {
				//FB-1: the crash report first, before anything that could fail or wait for the user.
				string pathCrashReport=CrashReport.Write(e,"Unhandled exception"+(string.IsNullOrEmpty(threadName) ? "" : " on thread "+threadName),isTerminating:false);
				//FB-4e (staff report, 2026-12-19: Treatment Plan closed the program): the OpenPMS API refusing a request or not answering is a failure at
				//the API's boundary, not a broken state of this program, and ending the program would lose the user's other open work; so it is shown in
				//the API's words and the program keeps running, with the crash report written for support. Any other unhandled exception still ends the
				//program, as before.
				//FB-4f (staff report, 2026-12-19: Print Progress Notes closed the program): a printer that refuses a page is likewise outside this
				//program, and the print or preview is all that is lost.
				string text=GetApiFailureText(e,pathCrashReport);
				string title=Lans.g("ProgramEntry","OpenPMS API");
				if(text==null) {
					text=GetPrintFailureText(e,pathCrashReport);
					title=Lans.g("ProgramEntry","Printing");
				}
				if(text==null) {
					text=GetNoteFailureText(e)??GetNoAnswerText(e,pathCrashReport);
					title="";
				}
				if(text==null) {
					text=GetNoDatabaseText(e)??GetNotToldText(e);
					title="";
					if(text!=null && Interlocked.Exchange(ref countNoDatabaseShown,1)==1) {
						return;//one click can come to several of them: said once, and each is in the log
					}
				}
				if(text!=null) {
					Action actionShow=() => {
						try {
							MessageBox.Show(text,title);
						}
						finally {
							Interlocked.Exchange(ref countNoDatabaseShown,0);
						}
					};
					if(formOpenDental.IsHandleCreated && formOpenDental.InvokeRequired) {
						formOpenDental.BeginInvoke(actionShow);
					}
					else {
						actionShow();
					}
					return;
				}
				//Try to automatically submit a bug report to HQ.
				string displayMsg="";
				try {
					//We want to submit a maximum of one exception per instance of OD.
					if(submittedException==null) {
						submittedException=e;
						BugSubmissions.SubmitException(e,out displayMsg,threadName,FormOpenDental.PatNumCur,formOpenDental.GetSelectedModuleName());
					}
				}
				catch(Exception ex) {
					ex.DoNothing();
				}
				string message=(displayMsg.IsNullOrEmpty()) ? "Critical Error: "+e.Message : displayMsg;
				if(pathCrashReport!="") {
					message+="\r\n\r\n"+"A crash report was saved for support: "+pathCrashReport;
				}
				FriendlyException.Show(message,e,isUnhandledException:true);
				formOpenDental.ProcessKillCommand();
			});
			CodeBase.ODThread.RegisterForUnhandledExceptions(formOpenDental,actionUnhandled);
			formOpenDental.IsSecondInstance=isSecondInstance;
			Application.AddMessageFilter(new ODGlobalUserActiveHandler(formOpenDental.ApiEvents_NoteInput));
			Application.ThreadException+=new ThreadExceptionEventHandler((object s,ThreadExceptionEventArgs e) => {
				actionUnhandled(e.Exception,"ProgramEntry");
			});
			//FB-1: an exception in a WPF control's event on the UI thread (the tooltip crash of 2026-11-25) goes to WPF's dispatcher, not to
			//Application.ThreadException: unhandled, it left the message loop and ended the process with no message and no log. It now takes the
			//same path as a WinForms exception: crash report, the error window, then the program closes.
			System.Windows.Threading.Dispatcher.CurrentDispatcher.UnhandledException+=(object s,System.Windows.Threading.DispatcherUnhandledExceptionEventArgs e) => {
				e.Handled=true;
				Exception exception=e.Exception;
				try {
					formOpenDental.BeginInvoke(() => actionUnhandled(exception,"WPF dispatcher"));
				}
				catch(Exception ex) {
					ex.DoNothing();
					actionUnhandled(exception,"WPF dispatcher");
				}
			};
			//Some referenced assemblies were built against older Newtonsoft.Json versions (7.0.0.0 or 9.0.0.0). Point them all at the copy that ships.
			ODInitialize.FixPackageAssembly("Newtonsoft.Json",ODFileUtils.CombinePaths(AppDomain.CurrentDomain.BaseDirectory,"Newtonsoft.Json.dll"));
			MouseWatcher.Start();
			if(commandLineArgs.Any(x => x.ToLower()=="issilentupdate=true")) {
				formOpenDental.FormOpenDentalShown();//Form never shows. It returns out after not too long.
				//This prevents zombie process when drawing icons in Direct2D EnumContext.Graphics.
			}
			else {
				CrashFreezeWatch.Start();//CRASH-FOLDER
				Application.Run(formOpenDental);
				//S0-F: the main window's FormClosed ends the process with Environment.Exit. Should the message loop end without it, the process still ends
				//here, instead of staying alive for any foreground thread that is left.
				ExitWatchdog.Program.Start("Main: Application.Run returned");
				Environment.Exit(FormOpenDental.ExitCode);
			}
		}

		///<summary>FB-1: the program's state for a crash report: numbers and type names only (window titles can hold patient names).
		///Called on the thread that crashed: every line is read on its own and a failing one is skipped.</summary>
		internal static List<string> GetCrashAppState(FormOpenDental formOpenDental) {
			List<string> listLines=new List<string>();
			AddCrashLine(listLines,() => "Module: "+formOpenDental?.GetSelectedModuleName());
			AddCrashLine(listLines,() => "PatNum: "+FormOpenDental.PatNumCur);
			AddCrashLine(listLines,() => "UserNum: "+(Security.CurUser?.UserNum.ToString()??"(none)"));
			AddCrashLine(listLines,() => "Database: "+DataConnectionBase.DataConnection.GetServerName()+" / "+DataConnectionBase.DataConnection.GetDatabaseName());
			AddCrashLine(listLines,() => "Active window: "+(Form.ActiveForm?.GetType().FullName??"(none)"));
			AddCrashLine(listLines,() => "Windows open: "+string.Join(", ",Application.OpenForms.Cast<Form>().Select(x => x.GetType().Name)));
			return listLines;
		}

		///<summary>FB-4e: the message for an unhandled exception that is the OpenPMS API's failure (an ApiException, or the claims area's failure
		///wrapping one): the API's words, its field errors, that the program keeps running, and the crash report's path. Null for any other exception
		///(the program ends, as before).</summary>
		internal static string GetApiFailureText(Exception e,string pathCrashReport) {
			OpenPmsDentalBusiness.Api.ApiException apiException=OpenPmsDentalBusiness.Api.ApiException.FindIn(e);
			if(apiException==null) {
				return null;
			}
			string text=Lans.g("ProgramEntry","Open PMS could not finish this: the OpenPMS API did not complete it.")+"\r\n"
				+ClaimsAreaRouted.GetUserText(e,apiException)+"\r\n\r\n"
				+Lans.g("ProgramEntry","Open PMS keeps running; what you were doing was not finished.");
			if(!string.IsNullOrEmpty(pathCrashReport)) {
				text+="\r\n"+Lans.g("ProgramEntry","A crash report was saved for support:")+" "+pathCrashReport;
			}
			return text;
		}

		///<summary>A note that could not be read to its end for card numbers (docs/specs/api-ledger.md, section 9, number 77): its save was refused, and its window is still open. Null for any other exception.
		///</summary>
		internal static string GetNoteFailureText(Exception e) {
			return (e as OpenPmsDentalBusiness.VendorDirect.CardNumberCheckException)?.Message;
		}

		///<summary>A request that ended without an answer, or that was stopped, and that nobody caught: the server's computer switched off, the network gone, a service of a vendor that does not answer. That is outside this
		///program, as the OpenPMS API's failure is, and ended it. Null for any other exception.</summary>
		internal static string GetNoAnswerText(Exception e,string pathCrashReport) {
			while(e is AggregateException aggregateException && aggregateException.InnerExceptions.Count==1) {
				e=e.InnerException;
			}
			if(!(e is OperationCanceledException) && !(e is System.Net.Http.HttpRequestException)) {
				return null;
			}
			string text=Lans.g("ProgramEntry","Open PMS could not finish this: there was no answer over the network, or it was stopped.")+"\r\n\r\n"
				+Lans.g("ProgramEntry","Open PMS keeps running. If you were saving something, look whether it was saved.");
			if(!string.IsNullOrEmpty(pathCrashReport)) {
				text+="\r\n"+Lans.g("ProgramEntry","A crash report was saved for support:")+" "+pathCrashReport;
			}
			return text;
		}

		///<summary>A step that still asks the database, on a computer that has none: nothing was sent, so the program keeps running, as with the OpenPMS API's refusal. The log has who asked (WithoutDatabase). Null for any other exception.</summary>
		internal static string GetNoDatabaseText(Exception e) {
			if(!(e is DataConnectionBase.NoDatabaseException)) {
				return null;
			}
			return Lans.g("ProgramEntry","This can't be done here yet. It has been noted for support.")+"\r\n\r\n"
				+Lans.g("ProgramEntry","Open PMS keeps running. If you were saving something, look whether it was saved.");
		}

		///<summary>A window that worked with a value which the OpenPMS API does not tell this user (a birth date, a setting), and did not see to it: the value was not there, so nothing wrong was shown or stored by this step, and the
		///program keeps running. The log has which value and who asked (ColumnNotKnownException.NoteReader). Null for any other exception.</summary>
		internal static string GetNotToldText(Exception e) {
			if(!(e is ColumnNotKnownException)) {
				return null;
			}
			return Lans.g("ProgramEntry","This needs something that you may not see, such as a birth date. Ask somebody who may. It has been noted for support.")+"\r\n\r\n"
				+Lans.g("ProgramEntry","Open PMS keeps running. If a window was just opening, close it without saving. If you were saving something, look whether it was saved.");
		}

		///<summary>FB-4f: true when the exception is a printer's failure: one a printer or GDI+ gives (ArgumentException itself, ExternalException
		///and its Win32Exception, InvalidPrinterException), thrown inside .NET's drawing code (System.Drawing, or GDI+'s interop under Windows.Win32)
		///while a document was printing or previewed (a frame of System.Drawing.Printing on its stack). A fault of the program's own page drawing
		///(a NullReferenceException, an ArgumentNullException) is not. FB-4j: a DivideByZeroException thrown there too.</summary>
		internal static bool IsPrinterFailure(Exception e) {
			if(e==null) {
				return false;
			}
			//FB-4j: DivideByZeroException too: .NET divides by the printer's resolution (HardMarginX and others), 0 when Windows makes no device
			bool isPrinterKind=e.GetType()==typeof(ArgumentException) || e is ExternalException || e is System.Drawing.Printing.InvalidPrinterException
				|| e is DivideByZeroException;
			if(!isPrinterKind) {
				return false;
			}
			StackFrame[] arrayFrames=new StackTrace(e,false).GetFrames();
			if(arrayFrames==null || arrayFrames.Length==0) {
				return false;
			}
			string namespaceThrown=arrayFrames[0].GetMethod()?.DeclaringType?.Namespace??"";
			bool isThrownInDrawing=namespaceThrown.StartsWith("System.Drawing",StringComparison.Ordinal)
				|| namespaceThrown.StartsWith("Windows.Win32",StringComparison.Ordinal);
			bool isPrinting=arrayFrames.Any(x => string.Equals(x.GetMethod()?.DeclaringType?.Namespace,"System.Drawing.Printing",StringComparison.Ordinal));
			return isThrownInDrawing && isPrinting;
		}

		///<summary>FB-4f: the message for an unhandled exception that is a printer's failure (IsPrinterFailure): what failed, what to check, that the
		///program keeps running, and the crash report's path. Null for any other exception.</summary>
		internal static string GetPrintFailureText(Exception e,string pathCrashReport) {
			if(!IsPrinterFailure(e)) {
				return null;
			}
			string text=Lans.g("ProgramEntry","Open PMS could not print or preview this: the printer did not take the page.")+" ("+e.Message+")\r\n"
				+Lans.g("ProgramEntry","Check that the printer is on and can be reached, or choose another printer.")+"\r\n\r\n"
				+Lans.g("ProgramEntry","Open PMS keeps running; what you were doing was not finished.");
			if(!string.IsNullOrEmpty(pathCrashReport)) {
				text+="\r\n"+Lans.g("ProgramEntry","A crash report was saved for support:")+" "+pathCrashReport;
			}
			return text;
		}

		private static void AddCrashLine(List<string> listLines,Func<string> funcLine) {
			try {
				listLines.Add(funcLine());
			}
			catch(Exception ex) {
				listLines.Add("(not available: "+ex.GetType().Name+")");
			}
		}
	}

	//S0-F: a closing that is held up before Windows ends the process still ends it. In the stage 0 window check, File > Exit closed every
	//window after a long session that had used the WebView2 PDF viewer, but the process stayed for more than 3 minutes (4 waiting threads, no
	//CPU). The cause is not known. FormOpenDental's FormClosed disposes the main window (whose window stays on the screen until then) and then
	//calls Environment.Exit, and .NET Framework ends Environment.Exit within seconds even when a finalizer hangs (checked off-screen in the
	//investigation of S0-F). Two places fit what was seen:
	//- Before Environment.Exit (a guess): the main thread held up after its windows were gone (the disposal of the main window destroys the
	//  window handles first and disposes the controls after), or Main returned with a foreground thread left. Such a process would still have
	//  the runtime's own threads, the WPF render thread, WebView2's threads and the ODThreads that did not stop, so 4 threads is low for it.
	//- Inside ExitProcess, where Environment.Exit ends: Windows first ends every other thread of the process, then sends DLL_PROCESS_DETACH to
	//  each DLL under the loader lock. A detach that waits (in EmbeddedBrowserWebView.dll, for example) hangs the process with its main thread
	//  and any thread started after that point, all waiting for the lock: few threads, no CPU, which fits the 4 threads as well or better.
	//The watchdog covers the first: from FormClosed on, nothing waits for the user any more, so it gives the closing a fixed time and then ends
	//the process itself, after writing down where the closing stood. It cannot end a hang inside ExitProcess: its own threads are ended with
	//the others before the detach starts, so it writes nothing and the process stays. The launch check in docs/port-notes/S0-F.md tells the
	//two apart (a dump of the process when it is still running and the log has no entry).
	//It is here, next to Main, so that no file is added to the classic project.
	///<summary>Ends the process when the program's exit is held up before Windows ends the process. Start it where the closing can no longer be
	///cancelled (FormOpenDental's FormClosed), name each step of the closing with SetStep, and call Environment.Exit as before: when the process
	///is still running GraceSeconds later, the watchdog writes the last step and the process's threads to the log (Logger, "Exit" folder), calls
	///Environment.Exit itself (the closing was held up before it), and KillSeconds after that ends the process outright (Environment.Exit itself
	///was held up). A hang inside ExitProcess (a DLL's detach) ends the watchdog's threads first, so it can do nothing there. One watchdog per
	///process (Program); tests make their own and replace the actions.</summary>
	public class ExitWatchdog {
		///<summary>The program's watchdog.</summary>
		public static readonly ExitWatchdog Program=new ExitWatchdog();
		///<summary>From Start until the watchdog acts. The closing after FormClosed normally takes about a second.</summary>
		public int GraceSeconds=15;
		///<summary>From the watchdog's Environment.Exit until it ends the process outright.</summary>
		public int KillSeconds=5;
		///<summary>Writes the watchdog's report. Never throws (the watchdog swallows what it throws).</summary>
		public Action<string> ActionLog=x => Logger.WriteLine(x,"Exit");
		///<summary>Environment.Exit, called from the watchdog's thread.</summary>
		public Action<int> ActionExit=x => Environment.Exit(x);
		///<summary>Ends the process at once, without the managed shutdown (TerminateProcess with exit code 1).</summary>
		public Action ActionTerminate=TerminateNow;
		private readonly object _lock=new object();
		private string _step="";
		private Thread _thread;
		private DateTime _dateTimeStart;

		///<summary>True once Start ran.</summary>
		public bool IsStarted {
			get {
				lock(_lock) {
					return _thread!=null;
				}
			}
		}

		///<summary>The step of the closing that is running now, for the report.</summary>
		public string Step {
			get {
				lock(_lock) {
					return _step;
				}
			}
		}

		///<summary>Starts the watchdog once, on a background thread (it never keeps the process alive itself).</summary>
		public void Start(string step) {
			lock(_lock) {
				_step=step??"";
				if(_thread!=null) {
					return;
				}
				_dateTimeStart=DateTime.Now;
				_thread=new Thread(Run);
				_thread.IsBackground=true;
				_thread.Name="ExitWatchdog";
				_thread.Start();
			}
		}

		///<summary>Names the step of the closing that starts now.</summary>
		public void SetStep(string step) {
			lock(_lock) {
				_step=step??"";
			}
		}

		private void Run() {
			Thread.Sleep(CodeBase.ODTimeSpan.FromSeconds(GraceSeconds));
			//Still running: the closing did not end the process.
			ODException.SwallowAnyException(() => ActionLog(GetReport()));
			Thread threadKill=new Thread(() => {
				Thread.Sleep(CodeBase.ODTimeSpan.FromSeconds(KillSeconds));
				ODException.SwallowAnyException(() => ActionLog("Environment.Exit did not end the process within "+KillSeconds+" seconds either. "
					+"The process is ended now."));
				ActionTerminate();
			});
			threadKill.IsBackground=true;
			threadKill.Name="ExitWatchdogKill";
			threadKill.Start();
			ActionExit(0);
		}

		///<summary>What the log gets: how long the closing has run, its last step and the process's threads.</summary>
		public string GetReport() {
			string report="The program's exit did not end the process within "+GraceSeconds+" seconds (started "+_dateTimeStart.ToString("HH:mm:ss")
				+"). Last step of the closing: "+Step+".";
			try {
				using Process process=Process.GetCurrentProcess();
				report+=" Threads: "+process.Threads.Count+" (";
				for(int i=0;i<process.Threads.Count;i++) {
					ProcessThread processThread=process.Threads[i];
					if(i>0) {
						report+=", ";
					}
					report+=processThread.Id+" "+processThread.ThreadState
						+(processThread.ThreadState==System.Diagnostics.ThreadState.Wait ? "/"+processThread.WaitReason : "");
				}
				report+=").";
			}
			catch(Exception ex) {
				ex.DoNothing();
			}
			return report+" Environment.Exit is called again now, from the watchdog.";
		}

		[DllImport("kernel32.dll")]
		private static extern IntPtr GetCurrentProcess();

		[DllImport("kernel32.dll",SetLastError=true)]
		[return: MarshalAs(UnmanagedType.Bool)]
		private static extern bool TerminateProcess(IntPtr hProcess,uint uExitCode);

		private static void TerminateNow() {
			TerminateProcess(GetCurrentProcess(),1);
		}
	}
}
