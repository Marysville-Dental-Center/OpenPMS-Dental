using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using OpenPmsDentalBusiness;

namespace OpenPmsDental{
	///<summary>Handles a global event to keep local data synchronized. Tied to Signalod table in the database. In other words, it's used to tell other computers in the office about a change. Mostly for cache, but also for some non-cached types. Also see CodeBase.ODEvent, which is being deprecated. Also, see GlobalFormOpenDental, which is used for user actions for things like switching modules or refreshing screen data. If you have a window that needs to process incoming signals from the db, see FormODBase.ProcessSignalODs and FormFrame.ProcessSignalODs.</summary>
	public class DataValid{
		///<summary>FormOpenDental subscribes to this event. Frms fire this event to cause event handler to run.</summary>
		public static event EventHandler<ValidEventArgs> EventInvalid;
		///<summary>The modal windows that were open when a window on this thread began to close, itself among them. Null while none closes.</summary>
		[ThreadStatic]
		private static HashSet<Form> _hashSetFormsAtClosing;

		///<summary>Around the closing of every window (FormODBase, FormFrame), also one that is cancelled. What is read again meanwhile, after a save, may fail: with the OpenPMS API away the exception would stop the
		///closing, and nobody could leave the window. It goes to the log; the event stream has the lists read again when the API answers.</summary>
		public static void WhileClosing(Action action) {
			HashSet<Form> hashSetFormsBefore=_hashSetFormsAtClosing;
			_hashSetFormsAtClosing=GetFormsModal().ToHashSet();
			try {
				action();
			}
			finally {
				_hashSetFormsAtClosing=hashSetFormsBefore;
			}
		}

		///<summary>Those of this thread. Other threads (a progress window, a message) add to Application.OpenForms and take from it meanwhile, so it is not enumerated: that would throw, and stop a closing.</summary>
		private static List<Form> GetFormsModal() {
			List<Form> listForms=new List<Form>();
			for(int i=Application.OpenForms.Count-1;i>=0;i--) {
				Form form;
				try {
					form=Application.OpenForms[i];
				}
				catch(ArgumentOutOfRangeException) {//closed since the count
					continue;
				}
				if(form!=null && !form.InvokeRequired && form.Modal && form.Visible) {
					listForms.Add(form);
				}
			}
			return listForms;
		}

		///<summary>What a window does that the closing one has opened on the way (a question, another window) is no closing. Application.EnterThreadModal does not tell: it comes for the first modal window of a thread alone.</summary>
		private static bool IsClosing() {
			return _hashSetFormsAtClosing!=null && GetFormsModal().All(_hashSetFormsAtClosing.Contains);
		}

		///<summary>No answer, or the sign-in has ended. A refusal, or an answer that cannot be used, is said as ever.</summary>
		internal static bool IsApiAway(OpenPmsDentalBusiness.Api.ApiException apiException) {
			return apiException.Status==0 || apiException.Status>=500 || apiException.Status==401;
		}

		private static void Raise(ValidEventArgs e) {
			try {
				EventInvalid?.Invoke(null,e);
			}
			catch(OpenPmsDentalBusiness.Api.ApiException ex) when(IsApiAway(ex) && IsClosing()) {
				OpenPmsDentalBusiness.Api.ApiLog.Write("Lists were not read again as a window closed ("+string.Join(", ",e.ITypes)+"): "+ex.ToLogLine());
			}
		}

		///<summary>Triggers an event that causes a signal to be sent to all other computers telling them what kind of locally stored data needs to be updated.  Either supply a set of flags for the types, or supply a date if the appointment screen needs to be refreshed.  Yes, this does immediately refresh the local data, too.  The AllLocal override does all types except appointment date for the local computer only, such as when starting up. If you only want to refresh local data, use the RefreshCache() method of your s class. This works on MT.</summary>
		public static void SetInvalid(params InvalidType[] arrayITypes) {
			if(OpenPmsDentalBusiness.Api.PreferencesArea.PreferenceSave.IsCollecting) {//MA-ROUTE-PREFS: nothing is saved yet
				OpenPmsDentalBusiness.Api.PreferencesArea.PreferenceSave.AfterSaved(() => SetInvalid(arrayITypes));
				return;
			}
			ValidEventArgs e=new ValidEventArgs(DateTime.MinValue,arrayITypes,false,0);
			Raise(e);
			//FormOpenDental.S_DataValid_BecomeInvalid();
		}

		///<summary>Triggers an event that causes a signal to be sent to all other computers telling them what kind of locally stored data needs to be updated.  Either supply a set of flags for the types, or supply a date if the appointment screen needs to be refreshed.  Yes, this does immediately refresh the local data, too.  The AllLocal override does all types except appointment date for the local computer only, such as when starting up. If you only want to refresh local data, use the RefreshCache() method of your s class. This works on MT.</summary>
		public static void SetInvalid(bool onlyLocal) {
			ValidEventArgs e=new ValidEventArgs(DateTime.MinValue,new[] { InvalidType.AllLocal },true,0);
			Raise(e);
			//FormOpenDental.S_DataValid_BecomeInvalid();
		}

		///<summary>As SetInvalid, after a save that was refused part-way: what it had stored before is told. The refusal is said already, so a list that cannot be read again now goes to the log alone.</summary>
		public static void SetInvalidAfterRefusal(params InvalidType[] arrayITypes) {
			try {
				SetInvalid(arrayITypes);
			}
			catch(OpenPmsDentalBusiness.Api.ApiException ex) {
				OpenPmsDentalBusiness.Api.ApiLog.Write("Lists were not read again after a refused save ("+string.Join(", ",arrayITypes)+"): "+ex.ToLogLine());
			}
		}

		///<summary>MA-ROUTE-2: refreshes these types on this computer alone: what changed was saved through the OpenPMS API, which signals the others.
		///</summary>
		public static void SetInvalidNoSignal(params InvalidType[] arrayITypes) {
			ValidEventArgs e=new ValidEventArgs(DateTime.MinValue,arrayITypes,false,0);
			e.IsSignalSent=true;
			Raise(e);
		}

	}

	///<summary></summary>
	public class ValidEventArgs{
		public DateTime DateViewing;
		public InvalidType[] ITypes;
		public bool OnlyLocal;
		public long TaskNum;
		///<summary>True when the other computers are told already (the OpenPMS API's own signal): only this computer refreshes.</summary>
		public bool IsSignalSent;
		
		///<summary></summary>
		public ValidEventArgs(DateTime dateViewing,InvalidType[] itypes,bool onlyLocal,long taskNum){
			DateViewing=dateViewing;
			ITypes=itypes;
			OnlyLocal=onlyLocal;
			TaskNum=taskNum;
		}
	}
}
