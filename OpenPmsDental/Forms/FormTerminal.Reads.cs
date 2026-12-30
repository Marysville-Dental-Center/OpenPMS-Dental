// READS-FORMS (docs/port-notes/READS-FORMS.md, section 7): the kiosk through the OpenPMS API. It opens a kiosk there, shows the patient and the forms that the API says are on it, and closes it. What FormTerminal
// does with the database (LoadPatient, timer1_Tick), it does here with the answers.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.ImagesArea;

namespace OpenPmsDental {
	public partial class FormTerminal {
		///<summary>0 until it is open, and in simple mode.</summary>
		private long _kioskNum;
		private KioskWatch<FrontdeskKiosk>? _kioskWatch;

		///<summary>False: the name is another kiosk's of this computer.</summary>
		private bool TryOpenKiosk(string kioskName,Process process) {
			FrontdeskKiosk? frontdeskKiosk=Kiosks.Open(ODEnvironment.MachineName,kioskName,process.Id,process.SessionId);
			if(frontdeskKiosk==null) {
				return false;
			}
			_kioskNum=frontdeskKiosk.KioskNum;
			return true;
		}

		///<summary>After Load. The first answer shows the window's welcome or the patient's forms.</summary>
		private void StartWatch() {
			_=Handle;//BeginInvoke needs it
			_kioskWatch=new KioskWatch<FrontdeskKiosk>("Kiosk",ApiConnection.GetEvents(),() => Kiosks.Get(_kioskNum),ShowKiosk,x => labelConnection.Visible=!x,x => x.Key==null || x.Key==_kioskNum,
				x => BeginInvoke(x),Kiosks.EventUpdated);
			Disposed+=(sender,e) => _kioskWatch.Dispose();
			timer1.Enabled=true;
		}

		///<summary>frontdeskKiosk: null when it was removed. Shows whose forms are on it. Another patient, or none, closes the form that is open: what was typed there is lost, as staff were told.</summary>
		private void ShowKiosk(FrontdeskKiosk? frontdeskKiosk) {
			if(frontdeskKiosk==null) {
				_kioskNum=0;//nothing to close any more
				CloseOpenForm();
				Close();
				return;
			}
			long patNum=frontdeskKiosk.Patient?.PatNum??0;
			_listSheets=frontdeskKiosk.Forms.Select(x => new Sheet { SheetNum=x.SheetNum,Description=x.Description,PatNum=patNum }).ToList();
			if(patNum==0 || _listSheets.Count==0) {
				ShowWelcome();
				PatNum=0;
				CloseOpenForm();
				if(patNum>0) {//with nothing to fill in: the next patient can come
					TryKiosk(() => Kiosks.Clear(_kioskNum,patNum));
				}
				return;
			}
			ShowForms();
			if(PatNum==patNum) {
				if(IsFormOpen && _listSheets.All(x => x.SheetNum!=_formSheetFillEdit.SheetCur.SheetNum)) {
					CloseOpenForm();
				}
				return;
			}
			PatNum=patNum;
			CloseOpenForm();
			AutoShowSheets();
		}

		///<summary>Of Patient Forms: the kiosk on this computer, which is on no list.</summary>
		private void ShowSimple(bool isRefreshOnly) {
			List<PatientKioskFormsFormsItem>? listForms_=null;
			if(PatNum>0 && !ApiListWindow.TryRead(this,() => listForms_=Kiosks.GetForms(PatNum))) {
				if(!isRefreshOnly) {
					Close();
				}
				return;
			}
			_listSheets=(listForms_??new List<PatientKioskFormsFormsItem>()).Select(x => new Sheet { SheetNum=x.SheetNum,Description=x.Description,PatNum=PatNum }).ToList();
			ShowForms();
			if(!isRefreshOnly) {
				AutoShowSheets();
			}
		}

		private void ShowWelcome() {
			labelWelcome.Visible=true;
			labelForms.Visible=false;
			listForms.Visible=false;
			butDone.Visible=false;
		}

		private void ShowForms() {
			labelWelcome.Visible=false;
			labelForms.Visible=true;
			listForms.Visible=true;
			butDone.Visible=true;
			listForms.Items.Clear();
			listForms.Items.AddList(_listSheets,x => x.Description);
		}

		private bool IsFormOpen => _formSheetFillEdit!=null && !_formSheetFillEdit.IsDisposed;

		private void CloseOpenForm() {
			if(IsFormOpen) {
				_formSheetFillEdit.ForceClose();
			}
		}

		///<summary>The patient is through: they are taken off the kiosk, and their forms off the queue, in one call.</summary>
		private void FinishThroughApi() {
			long patNum=PatNum;
			if(!SetupListsL.TrySave(() => Kiosks.Clear(_kioskNum,patNum,isDone:true))) {
				return;
			}
			ShowWelcome();
			PatNum=0;
			_listSheets=new List<Sheet>();
			_kioskWatch?.RequestAfterChange();//it may have been removed meanwhile
		}

		///<summary>Whoever closes the kiosk knows the password. Without an answer nobody can tell, and it stays open.</summary>
		private bool MayCloseThroughApi() {
			bool isRight=false;
			if(!SetupListsL.TrySave(() => isRight=Kiosks.IsRightPassword("")) || isRight) {//right: the practice has none
				return isRight;
			}
			while(TryAskPassword(out string password)) {
				if(!SetupListsL.TrySave(() => isRight=Kiosks.IsRightPassword(password))) {
					return false;
				}
				if(isRight) {
					return true;
				}
				MsgBox.Show(this,"Invalid Password");
			}
			return false;
		}

		///<summary>What nobody waits for: refused or without an answer it is written into the log, and the next answer says how things stand.</summary>
		private static void TryKiosk(Action action) {
			try {
				action();
			}
			catch(ApiException ex) {
				ApiLog.Write("Kiosk: "+ex.Code+" "+ex.Status);
			}
		}

		private void CloseKiosk() {
			_kioskWatch?.Dispose();
			timer1.Enabled=false;
			if(_kioskNum>0) {
				long kioskNum=_kioskNum;
				_kioskNum=0;
				TryKiosk(() => Kiosks.Close(kioskNum));//its patient's forms go off the queue with it
			}
			CloseOpenForm();
		}
	}
}
