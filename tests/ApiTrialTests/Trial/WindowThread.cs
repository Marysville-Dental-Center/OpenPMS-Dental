// The thread on which one side does everything: it can hold a window of the program between two commands, and it answers the message boxes and windows that an action
// opens, as staff would, and keeps what they say. Much of what an area does is decided in its windows, so many actions press a window's own button (README.md).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.ExceptionServices;
using System.Threading;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDental;
using OpenPmsDentalBusiness;

namespace ApiTrialTests {
	internal sealed class WindowThread {
		private static readonly DialogResult[] _arrayAnswersUsual=new[] { DialogResult.Yes,DialogResult.OK };
		///<summary>While a window that did not load is put away: it may ask whether to save.</summary>
		private static readonly DialogResult[] _arrayAnswersNoSave=new[] { DialogResult.No,DialogResult.Cancel,DialogResult.OK };
		///<summary>So often a window may refuse to be closed: a second or two.</summary>
		private const int MAX_CLOSES=50;
		///<summary>Milliseconds. The timer below looks every 20, so a message box that stands this long has a thread that cannot answer it.</summary>
		private const int WAIT_FOR_OTHER_THREAD=1000;
		///<summary>The windows that had their answer. Weak, as the one below: a form that is still referred to keeps the font handles of its controls, also after Dispose, and a long run would
		///reach the 10,000 handles a process may have.</summary>
		private readonly ConditionalWeakTable<Form,object> _tableSeen=new ConditionalWeakTable<Form,object>();
		///<summary>Windows whose Load broke off. What they hold is half of a row, and a save would write it.</summary>
		private readonly ConditionalWeakTable<Form,object> _tableNotLoaded=new ConditionalWeakTable<Form,object>();
		private bool _isPuttingAway;
		private Form? _formClosing;
		private int _countCloses;
		private SynchronizationContext? _synchronizationContext;
		private readonly Func<TrialContext> _funcGetTrialContext;
		///<summary>The windows whose action has not come back yet, each opened by a click in the one before.</summary>
		private readonly List<Form> _listFormsActing=new List<Form>();

		public WindowThread(Func<TrialContext> funcGetTrialContext) {
			_funcGetTrialContext=funcGetTrialContext;
			using ManualResetEventSlim manualResetEventSlim=new ManualResetEventSlim();
			Thread thread=new Thread(() => {
				TrialCulture.Set();
				Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException,threadScope:true);
				_synchronizationContext=new WindowsFormsSynchronizationContext();
				SynchronizationContext.SetSynchronizationContext(_synchronizationContext);
				Application.ThreadException+=(sender,e) => {
					_funcGetTrialContext().Said.Add(SideHost.DescribeFailure(e.Exception," (in a window)"));
					NoteWindowNotLoaded();
				};
				using System.Windows.Forms.Timer timer=new System.Windows.Forms.Timer { Interval=20 };
				timer.Tick+=(sender,e) => AnswerWindows();
				timer.Start();
				manualResetEventSlim.Set();
				Application.Run();
			});
			thread.SetApartmentState(ApartmentState.STA);
			thread.IsBackground=true;
			thread.Name="The side's windows";
			thread.Start();
			manualResetEventSlim.Wait();
			Thread threadBeside=new Thread(AnswerMessageBoxesOfOtherThreads);
			threadBeside.IsBackground=true;
			threadBeside.Name="The side's message boxes on other threads";
			threadBeside.Start();
		}

		///<summary>While a progress window is open, ODMessageBox shows a message on that window's thread, and the thread of the windows waits for the answer: its timer does not tick, and nobody
		///would answer. A box of any other kind has its answer from the timer long before.</summary>
		private void AnswerMessageBoxesOfOtherThreads() {
			TrialCulture.Set();
			FormUiMessageBox? formUiMessageBoxLast=null;
			long ticksFirstSeen=0;
			while(true) {
				Thread.Sleep(100);
				FormUiMessageBox? formUiMessageBox;
				try {
					formUiMessageBox=Application.OpenForms.Cast<Form>().OfType<FormUiMessageBox>().LastOrDefault(x => x.Modal && x.Visible && x.IsHandleCreated && !x.IsDisposed && x.InvokeRequired);
				}
				catch(InvalidOperationException) {
					continue;//a window opened or closed meanwhile: at the next look
				}
				if(formUiMessageBox==null || formUiMessageBox!=formUiMessageBoxLast) {
					formUiMessageBoxLast=formUiMessageBox;
					ticksFirstSeen=Environment.TickCount64;
					continue;
				}
				if(Environment.TickCount64-ticksFirstSeen<WAIT_FOR_OTHER_THREAD || !_tableSeen.TryAdd(formUiMessageBox,new object())) {
					continue;
				}
				try {
					AnswerMessageBox(formUiMessageBox);
				}
				catch(InvalidOperationException) when(formUiMessageBox.IsDisposed || !formUiMessageBox.IsHandleCreated) {
					formUiMessageBoxLast=null;//it was closed by the program meanwhile
				}
			}
		}

		///<summary>Runs func on the thread and waits. What it throws is thrown here.</summary>
		public T Run<T>(Func<T> func) {
			T result=default!;
			ExceptionDispatchInfo? exceptionDispatchInfo=null;
			_synchronizationContext!.Send(x => {
				_isPuttingAway=false;//a window that refused to close leaves it on
				try {
					result=func();
				}
				catch(Exception ex) {
					exceptionDispatchInfo=ExceptionDispatchInfo.Capture(ex);
				}
			},null);
			exceptionDispatchInfo?.Throw();
			return result;
		}

		///<summary>The open windows as they are now. The list is the whole program's: one that opens or closes on another thread meanwhile stops whoever goes through it.</summary>
		private static List<Form> GetOpenForms() {
			for(int i=0;;i++) {
				try {
					return Application.OpenForms.Cast<Form>().ToList();
				}
				catch(InvalidOperationException) when(i<100) {
					Thread.Sleep(1);
				}
			}
		}

		///<summary>An exception that comes after a window was opened and before it had its first answer is its Load's: the newest window has it, those behind it had theirs or wait for it.</summary>
		private void NoteWindowNotLoaded() {
			Form? form=GetOpenForms().LastOrDefault(x => x.Modal && !x.IsDisposed && !IsProgress(x));
			if(form!=null && !_tableSeen.TryGetValue(form,out _)) {
				_tableNotLoaded.TryAdd(form,new object());
			}
		}

		///<summary>A message box gets the answer the action names for its words, or Yes or OK. A window gets what the action names for it, or is closed. One that did not load gets nothing.</summary>
		private void AnswerWindows() {
			List<Form> listFormsOpen=GetOpenForms();
			List<Form> listForms=listFormsOpen.Where(x => x.Modal && x.Visible && !x.IsDisposed && !IsProgress(x)).ToList();
			FormUiMessageBox? formUiMessageBox=listForms.OfType<FormUiMessageBox>().LastOrDefault();
			if(formUiMessageBox!=null) {
				if(_tableSeen.TryAdd(formUiMessageBox,new object())) {
					AnswerMessageBox(formUiMessageBox);
				}
				return;
			}
			CodeBase.MsgBoxCopyPaste? msgBoxCopyPaste=listFormsOpen.OfType<CodeBase.MsgBoxCopyPaste>().FirstOrDefault(x => !x.Modal && x.Visible);
			if(msgBoxCopyPaste!=null) {//a message that stays open beside the window
				string textShown=msgBoxCopyPaste.textMain.Text.TrimEnd();//an empty line at its end says nothing
				if(!SaveBreaker.TakeMessage(textShown)) {
					_funcGetTrialContext().Say("Message []",textShown);
				}
				msgBoxCopyPaste.Close();
				return;
			}
			Form? form=listForms.LastOrDefault();
			if(form==null || _listFormsActing.Contains(form)) {
				return;
			}
			if(listFormsOpen.Any(x => x.Modal && x.Visible && !x.IsDisposed && IsProgress(x))) {
				return;//the window behind it is not ready: one that fills its grid as it opens has no rows yet, on one side longer than on the other
			}
			if(form is OpenPmsDental.FormEmailInbox && form.Cursor==Cursors.WaitCursor) {
				return;//it shows itself before it has read its messages
			}
			if(!_tableSeen.TryAdd(form,new object())) {
				_countCloses=form==_formClosing ? _countCloses+1 : 1;
				_formClosing=form;
				if(_countCloses<=MAX_CLOSES) {
					form.Close();//its action is done, or it had none, and it is still open
					return;
				}
				_funcGetTrialContext().Said.Add(SideHost.FAILED+"a window that does not close: "+WindowParts.GetWindow(form).GetType().Name+" (the messages above say why)");
				form.Hide();//ends its ShowDialog
				return;
			}
			TrialContext trialContext=_funcGetTrialContext();
			string name=WindowParts.GetWindow(form).GetType().Name;
			trialContext.Say("Window",name);
			_isPuttingAway=false;
			if(_tableNotLoaded.TryGetValue(form,out _)) {
				trialContext.Said.Add(SideHost.FAILED+"a window that did not load: "+name+" (the line above says why)");
				_isPuttingAway=true;
				form.FormClosed+=(sender,e) => _isPuttingAway=false;
				form.Hide();//ends its ShowDialog as Cancel does, also when it refuses to be closed
				return;
			}
			_listFormsActing.Add(form);
			try {
				WindowParts.WaitForReads();
				if(!trialContext.Windows.TryGetValue(name,out Action<Form>? action)) {
					return;//closed at the next tick
				}
				action(form);
			}
			catch(ControlIsOffException ex) {
				trialContext.Say("Not possible",ex.Message);//and the window is closed at the next tick
			}
			catch(Exception ex) {
				Exception exception=ex is TargetInvocationException && ex.InnerException!=null ? ex.InnerException : ex;
				trialContext.Said.Add(SideHost.DescribeFailure(exception," (in "+name+")"));
			}
			finally {
				_listFormsActing.Remove(form);
			}
		}

		///<summary>It closes by itself when the work is done. Closed earlier, it is a click on Cancel, on one side sooner than on the other.</summary>
		private static bool IsProgress(Form form) {
			return form is FormProgressBase || WindowParts.GetWindow(form) is WpfControls.UI.FrmProgressAuto;
		}

		private void AnswerMessageBox(FormUiMessageBox formUiMessageBox) {
			UiMessageBoxRequest request=formUiMessageBox.Request;
			DialogResult[] arrayResults=UiMessageBoxLayout.GetButtonResults(request.Buttons);
			TrialContext trialContext=_funcGetTrialContext();
			DialogResult answer=(_isPuttingAway ? _arrayAnswersNoSave
				: trialContext.Answers.Where(x => request.Text.Contains(x.Key)).SelectMany(x => x.Value==DialogResult.Cancel ? new[] { x.Value,DialogResult.No } : new[] { x.Value })
				.Concat(_arrayAnswersUsual))//a question of the API has Yes and No where the program had OK and Cancel
				.Where(x => arrayResults.Contains(x))
				.DefaultIfEmpty(arrayResults[0]).First();
			if(!SaveBreaker.TakeMessage(request.Text+" -> "+answer)) {
				trialContext.Say("Message ["+string.Join(", ",request.Labels??arrayResults.Select(x => x.ToString()).ToArray())+"]",request.Text+" -> "+answer);
			}
			Button button=formUiMessageBox.Buttons[Array.IndexOf(arrayResults,answer)];
			formUiMessageBox.BeginInvoke(new Action(() => button.PerformClick()));//a worker's box is on a thread of its own
		}
	}

	///<summary>Staff could not click or type there: what is off on one side has to be off on the other.</summary>
	public sealed class ControlIsOffException:ApplicationException {
		public ControlIsOffException(string message):base(message) {
		}
	}

	///<summary>A window's fields and handlers by name, as a click or typing would reach them. For a WPF window the frame it is in does as well.</summary>
	public static class WindowParts {
		private const BindingFlags FLAGS=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;

		///<summary>The window itself: a WPF one is hosted in a FormFrame.</summary>
		public static object GetWindow(object window) {
			return window is FormFrame formFrame && formFrame.UIManager_?.FrmODBaseHosted!=null ? formFrame.UIManager_.FrmODBaseHosted : window;
		}

		///<summary>The Account module shows the aging stored last and works it out in the background. What is clicked before that has ended waits for it, and would come after the action's end; what
		///the account shows after a save starts it again. Press asks this; who only shows the module, calls it. Nothing for any other window.</summary>
		public static void WaitForAging(object window) {
			if(!(window is ControlAccount)) {
				return;
			}
			DateTime dateTimeLimit=DateTime.UtcNow.AddMinutes(1);
			while(!Get<AccountAgingAfterShow>(window,"_accountAgingAfterShow").GetPendingAsync().IsCompleted) {
				if(DateTime.UtcNow>dateTimeLimit) {
					throw new TimeoutException("The aging that the account started has not ended after a minute.");
				}
				Application.DoEvents();
				Thread.Sleep(10);
			}
			Application.DoEvents();//what it does with the result
		}

		///<summary>Only where a window reads through the API (RoutedConnection.IsReadsOn): how many requests went out so far, and whether one of them has no answer yet.</summary>
		public static Func<(int CountSent,bool IsWaiting)>? FuncGetRequests;

		///<summary>A window that reads through the API opens before what it shows is there, with its controls off, and asks again after a save. Staff look at what it shows before they click: nothing is pressed or typed
		///until no request has been under way for a moment and no window says that it is loading: on a busy computer the next request can take longer than that moment. isThere: what else says so, for a module that no
		///open window holds.</summary>
		public static void WaitForReads(Func<bool>? isThere=null) {
			if(FuncGetRequests==null) {
				return;
			}
			long ticksLimit=Environment.TickCount64+60000;
			long ticksChanged=Environment.TickCount64;
			int count=FuncGetRequests().CountSent;
			while((Environment.TickCount64-ticksChanged<150 || IsLoading() || isThere?.Invoke()==false) && Environment.TickCount64<ticksLimit) {
				Application.DoEvents();
				Thread.Sleep(10);
				(int countNow,bool isWaiting)=FuncGetRequests();
				if(countNow!=count || isWaiting) {
					count=countNow;
					ticksChanged=Environment.TickCount64;
				}
			}
		}

		private static bool IsLoading() {
			static bool IsLoadingIn(Control control) {
				return (control is OpenPmsDental.UI.ScreenNoticePanel screenNoticePanel && (screenNoticePanel.Kind==ScreenLoadNoticeKind.Waiting || screenNoticePanel.Kind==ScreenLoadNoticeKind.Loading))
					|| control.Controls.Cast<Control>().Any(IsLoadingIn);
			}
			return Application.OpenForms.Cast<Form>().ToArray().Any(x => !x.IsDisposed && !x.InvokeRequired && x.Visible && IsLoadingIn(x));
		}

		///<summary>Calls a handler or method: Press(form,"butSave_Click"), if its button is on. An event handler's arguments may be left out.</summary>
		public static void Press(object window,string method,params object?[] arrayArgs) {
			window=GetWindow(window);
			MethodInfo[] arrayMethods=GetTypes(window).SelectMany(x => x.GetMethods(FLAGS|BindingFlags.DeclaredOnly)).Where(x => x.Name==method).ToArray();
			MethodInfo? methodInfo=arrayMethods.FirstOrDefault(x => x.GetParameters().Length==arrayArgs.Length)
				??arrayMethods.FirstOrDefault(x => arrayArgs.Length==0 && x.GetParameters().Length==2 && x.GetParameters()[0].ParameterType==typeof(object));
			if(methodInfo==null) {
				throw new MissingMethodException(window.GetType().Name,method);
			}
			WaitForAging(window);
			WaitForReads();
			CheckIsOn(window,method.Split('_')[0]);
			try {
				methodInfo.Invoke(window,arrayArgs.Length==0 && methodInfo.GetParameters().Length==2 ? new object?[] { window,EventArgs.Empty } : arrayArgs);
			}
			catch(TargetInvocationException ex) when(ex.InnerException!=null) {
				ExceptionDispatchInfo.Capture(ex.InnerException).Throw();
			}
			WaitForAging(window);
			WaitForReads();
		}

		public static T Get<T>(object window,string field) {
			window=GetWindow(window);
			return (T)Find(window,field).GetValue(window)!;
		}

		public static void Set(object window,string field,object? value) {
			window=GetWindow(window);
			Find(window,field).SetValue(window,value);
		}

		///<summary>Types into a text box, combo box or note field of the window.</summary>
		public static void Type(object window,string control,string text) {
			WaitForReads();
			CheckIsOn(GetWindow(window),control);
			object found=Get<object>(window,control);
			if(found is Control controlFound) {
				controlFound.Text=text;
				return;
			}
			PropertyInfo propertyInfo=GetTypes(found).Select(x => x.GetProperty("Text",FLAGS|BindingFlags.DeclaredOnly)).FirstOrDefault(x => x!=null)??throw new MissingMemberException(control,"Text");
			propertyInfo.SetValue(found,text);
		}

		private static void CheckIsOn(object window,string control) {
			object? found=GetTypes(window).Select(x => x.GetField(control,FLAGS|BindingFlags.DeclaredOnly)).FirstOrDefault(x => x!=null)?.GetValue(window);
			bool Is(string property) {
				return found!.GetType().GetProperties(FLAGS).Any(x => x.Name==property && x.PropertyType==typeof(bool) && x.GetIndexParameters().Length==0 && (bool)x.GetValue(found)!);
			}
			if(found is Control ? !Is("Enabled") || Is("ReadOnly") : found is System.Windows.UIElement && !Is("IsEnabled")) {
				throw new ControlIsOffException(control+" is off in "+window.GetType().Name);
			}
		}

		private static FieldInfo Find(object window,string field) {
			return GetTypes(window).Select(x => x.GetField(field,FLAGS|BindingFlags.DeclaredOnly)).FirstOrDefault(x => x!=null)??throw new MissingFieldException(window.GetType().Name,field);
		}

		private static IEnumerable<Type> GetTypes(object window) {
			for(Type? type=window.GetType();type!=null;type=type.BaseType) {
				yield return type;
			}
		}
	}
}
