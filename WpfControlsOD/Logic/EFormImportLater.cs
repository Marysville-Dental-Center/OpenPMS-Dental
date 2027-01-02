// MA-ROUTE-FORMS (docs/port-notes/MA-ROUTE-FORMS.md, "What follows a save"): the answers of a new eForm that import by themselves, when the OpenPMS API didn't answer right after it had saved the form. Only the
// save that makes a form imports them, so nobody would do it later. EFORM-SERVER (section "What follows a save"): where the practice's server takes them over by itself, it is only asked what waits.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows.Threading;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using Task=System.Threading.Tasks.Task;

namespace OpenPmsDental {
	///<summary>Tries again every half minute for half an hour, behind the screen, while the program is open and who saved the form is still signed in from then. No longer: by then somebody may have entered something
	///newer in the chart. Nor when the form was saved again or deleted since. The answers stay in memory alone.</summary>
	public sealed class EFormImportLater {
		public const int TRIES_MAX=60;
		private readonly EForm _eForm;
		private readonly long _userNum;
		private readonly Func<EForm,List<string>> _funcImport;
		private readonly Func<EForm,List<string>> _funcImportFromForm;
		///<summary>What the server says now of who imports. Null (tests): _funcImport does.</summary>
		private readonly Func<SystemCapabilities?>? _funcAsk;
		///<summary>The server said at this try that it takes the answers over unasked.</summary>
		private bool _isImportedByServer;
		private readonly Func<EForm?>? _funcRead;
		private readonly Func<long> _funcGetGenerationSignIn;
		///<summary>The sign-in in which the form was saved. Every call of the import is its, also when somebody else signs in between two of them.</summary>
		private readonly long _generationSignIn;
		///<summary>What the tries before have done, which somebody may have corrected in the chart since.</summary>
		private readonly EFormAutoImportProgress _progress=new EFormAutoImportProgress();
		private readonly Action<string> _actionShow;
		private DispatcherTimer? _dispatcherTimer;
		private int _countTries;
		private bool _isTrying;

		///<summary>Copies the form as it was saved: its window can go on. funcImport (returns what could not be imported), actionShow, funcRead (the form as it is
		///stored now, null when it is gone), funcGetGenerationSignIn, funcAsk and funcImportFromForm are for the tests.</summary>
		public EFormImportLater(EForm eForm,long userNum,Func<EForm,List<string>>? funcImport=null,Action<string>? actionShow=null,Func<EForm?>? funcRead=null,
			Func<long>? funcGetGenerationSignIn=null,Func<SystemCapabilities?>? funcAsk=null,Func<EForm,List<string>>? funcImportFromForm=null)
		{
			_eForm=SetupListsL.Copy(eForm);
			_eForm.ListEFormFields=EFormFields.GetDeepCopy(eForm.ListEFormFields);
			_userNum=userNum;
			_funcImport=funcImport??Import;
			_funcAsk=funcAsk??(funcImport==null ? ApiConnection.AskCapabilities : (Func<SystemCapabilities?>?)null);
			_funcImportFromForm=funcImportFromForm??EFormImport.ImportFromForm;
			_actionShow=actionShow??Show;
			_funcRead=funcRead;
			_funcGetGenerationSignIn=funcGetGenerationSignIn??ApiConnection.GetGenerationSignIn;
			_generationSignIn=_funcGetGenerationSignIn();
		}

		///<summary>What follows the save of a new form with answers that import by themselves: at once, and again by itself when it did not work. Each try asks the server anew who does it (ImportByWhoDoesIt). funcMake: for the
		///tests.</summary>
		public static void AfterSave(EForm eForm,long userNum,Func<EFormImportLater>? funcMake=null) {
			EFormImportLater eFormImportLater=funcMake?.Invoke()??new EFormImportLater(eForm,userNum);
			if(!eFormImportLater.TryNow()) {
				eFormImportLater.Start();//goes on when the form's window has closed
			}
		}

		///<summary>One import, by the server or by the program, as the server says now: an update or a step back since the sign-in would have both do it, or nobody. Where the server does it unasked
		///(EFormImport.IsImportedByServer) or for the asking, it is asked, and says what waits. Else the program imports. When the server can't say who does it, nothing is imported. Returns what waits.</summary>
		private List<string> ImportByWhoDoesIt() {
			_isImportedByServer=false;
			if(_funcAsk==null) {
				return _funcImport(_eForm);
			}
			SystemCapabilities? systemCapabilities=_funcAsk();
			_isImportedByServer=EFormImport.IsImportedByServer(systemCapabilities);
			return EFormImport.IsImportedFromForm(systemCapabilities) ? _funcImportFromForm(_eForm) : _funcImport(_eForm);
		}

		///<summary>The server that takes the answers over unasked did not answer what waits. It imports the form all the same, and its alert tells what waits. A refusal is something else: then it may have stopped doing
		///it, and the next try asks anew.</summary>
		private bool IsServersConcern(ApiException ex) {
			if(!_isImportedByServer || !(ex.Status==0 || ex.Status==408 || ex.Status==429 || ex.Status>=500)) {
				return false;
			}
			ApiLog.Write("EFORM-SERVER: the server did not say what waits of eForm "+_eForm.EFormNum+", which it imports by itself: "+ex.ToLogLine());
			return true;
		}

		///<summary>Whoever saved the form has signed out. The same user, signed in anew, was told to use Import, too.</summary>
		private bool IsSignInOver() {
			return _funcGetGenerationSignIn()!=_generationSignIn || (Security.CurUser?.UserNum??0)!=_userNum;
		}

		///<summary>"" while the form is as it was saved here. The answers kept here are old otherwise. eFormStored: as it is stored now, null when it is gone.</summary>
		private string GetTextOfChange(EForm? eFormStored) {
			if(eFormStored==null) {
				return Lans.g("FrmEFormFillEdit","This form was deleted, so Open PMS stopped importing its answers. Some of them may be in the patient's chart already:")+" "+GetNameOfForm();
			}
			if(eFormStored.DateTEdited!=_eForm.DateTEdited || eFormStored.PatNum!=_eForm.PatNum) {
				return Lans.g("FrmEFormFillEdit","This form was changed after it was saved, so Open PMS stopped importing its first answers. Use Import in Patient Forms:")+" "+GetNameOfForm();
			}
			return "";
		}

		private string GetNameOfForm() {
			return _eForm.Description+", "+_eForm.DateTimeShown.ToShortDateString();
		}

		private List<string> Import(EForm eForm) {
			EFormImport.ImportAutoFields(eForm,_progress,out List<string> listNotImported);//logs its own changes
			return listNotImported;
		}

		///<summary>The first try, right after the save. False when the API didn't answer: the user was told, and Start tries again.</summary>
		public bool TryNow() {
			List<string> listNotImported=new List<string>();
			try {
				ApiConnection.RunInSignIn(_generationSignIn,() => listNotImported=ImportByWhoDoesIt());
			}
			catch(ApiException ex) when(IsServersConcern(ex)) {
				return true;
			}
			catch(ApiException ex) {
				ApiLog.Write("MA-ROUTE-FORMS: the answers of eForm "+_eForm.EFormNum+" were not imported yet: "+ex.ToLogLine());
				_actionShow(Lans.g("FrmEFormFillEdit","The form is saved, but not all of its answers are in the patient's chart yet.")+"\r\n\r\n"+SetupListsL.GetText(ex)+"\r\n\r\n"
					+Lans.g("FrmEFormFillEdit","Open PMS tries again by itself for half an hour while you are signed in here. If you sign out or close the program before, use Import in Patient Forms."));
				return false;
			}
			ShowNotImported(listNotImported);
			return true;
		}

		///<summary>On a thread with a window's message loop. The timer lives with it, also when the form's window has closed.</summary>
		public void Start() {
			_dispatcherTimer=new DispatcherTimer { Interval=TimeSpan.FromSeconds(30) };
			_dispatcherTimer.Tick+=DispatcherTimer_Tick;
			_dispatcherTimer.Start();
		}

		private async void DispatcherTimer_Tick(object? sender,EventArgs e) {
			if(_isTrying) {
				return;
			}
			_isTrying=true;
			try {
				if(await TryAgainAsync()) {
					_dispatcherTimer!.Stop();
				}
			}
			catch(Exception ex) {
				_dispatcherTimer!.Stop();
				ApiLog.Write("MA-ROUTE-FORMS: the import of eForm "+_eForm.EFormNum+" ended: "+ex.GetType().Name);
				if(!IsSignInOver()) {
					_actionShow(GetTextNotImported());
				}
			}
			finally {
				_isTrying=false;
			}
		}

		///<summary>One try. True when it was the last one: the answers are imported, the time or the sign-in is over, or the form is another one now.</summary>
		public async Task<bool> TryAgainAsync() {
			_countTries++;
			if(IsSignInOver()) {//never in the name of somebody else, who is told nothing either
				ApiLog.Write("MA-ROUTE-FORMS: the import of eForm "+_eForm.EFormNum+" ended with the sign-in.");
				return true;
			}
			string textOfChange="";
			List<string> listNotImported=new List<string>();
			try {
				await Task.Run(() => ApiConnection.RunInSignIn(_generationSignIn,() => {
					textOfChange=GetTextOfChange(_funcRead==null ? EForms.GetEForm(_eForm.EFormNum) : _funcRead());//read here, on this thread: no window waits for it
					if(textOfChange=="") {
						listNotImported=ImportByWhoDoesIt();
					}
				}));
			}
			catch(ApiException ex) when(IsServersConcern(ex)) {
				return true;
			}
			catch(ApiException ex) {
				ApiLog.Write("MA-ROUTE-FORMS: the answers of eForm "+_eForm.EFormNum+" were not imported yet: "+ex.ToLogLine());
				if(IsSignInOver()) {
					return true;
				}
				if(_countTries<TRIES_MAX) {
					return false;
				}
				_actionShow(GetTextNotImported());
				return true;
			}
			if(IsSignInOver()) {
				return true;
			}
			if(textOfChange!="") {
				_actionShow(textOfChange);
				return true;
			}
			ShowNotImported(listNotImported);
			return true;
		}

		private string GetTextNotImported() {
			return Lans.g("FrmEFormFillEdit","Not all answers of this form are in the patient's chart. Use Import in Patient Forms:")+" "+GetNameOfForm();
		}

		private void ShowNotImported(List<string> listNotImported) {
			string notImported=EFormImport.GetNotImportedMessage(listNotImported);
			if(notImported!="") {
				_actionShow(notImported);
			}
		}

		private static void Show(string text) {
			if(SetupListsL.ActionShowOverride!=null) {
				SetupListsL.ActionShowOverride(text);
				return;
			}
			MsgBox.Show(text);
		}
	}
}
