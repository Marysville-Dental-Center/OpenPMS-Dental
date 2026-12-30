// This file is part of the open source dental practice management software derived from Open Dental.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Softphone;

namespace OpenPmsDental {
	///<summary>The main window's part of the softphone (CRM-3a, docs/specs/crm.md section 4.1): the service it holds (an instance field, no static
	///state of its own), the Phone menu item, Setup > Manage > Softphone, the windows (SoftphoneWindows), and the unregistration before the program closes.
	///</summary>
	public partial class FormOpenDental:IClickToCallHost {
		private SoftphoneService _softphoneService;
		private SoftphoneWindows _softphoneWindows;
		///<summary>Click to call (CRM-3c, docs/specs/click-to-call.md, section 7.1): the dialer every window's call controls find through
		///IClickToCallHost. Made with the softphone service; its state is Absent while the softphone is off here.</summary>
		private SoftphoneClickToCallDialer _clickToCallDialer;
		private MenuItemOD _menuItemPhone;
		///<summary>Set once the softphone has stopped for the program's close, so the close that follows neither asks again nor waits.</summary>
		private bool _isClosingAfterSoftphone;

		///<summary>The softphone of this workstation, for click to call from any window (CRM-3c): IsEnabledOnThisWorkstation and Dial. Null before
		///the main window has loaded.</summary>
		public static SoftphoneService S_GetSoftphone() {
			return _formOpenDentalSingleton?._softphoneService;
		}

		///<summary>Click to call (CRM-3c): the dialer of this workstation's softphone. Null before the main window has loaded.</summary>
		public IClickToCallDialer ClickToCallDialer => _clickToCallDialer;

		///<summary>From Load: reads this workstation's softphone settings and starts the softphone when it is on. Needs no database.</summary>
		private void StartSoftphone() {
			_softphoneService=SoftphoneService.CreateDefault(System.Threading.SynchronizationContext.Current,x => Logger.WriteLine(x,"Softphone"));
			_softphoneWindows=new SoftphoneWindows(this,_softphoneService);
			_softphoneService.WindowHost=_softphoneWindows;
			//CRM-3c: the dial prefix's one home is the OpenPMS API's softphone record of this workstation (owner, 2026-11-30); no copy is kept.
			_softphoneService.DialPrefixStore=new OpenPmsDentalBusiness.Api.Comm.ApiSoftphoneDialPrefixStore(() => OpenPmsDentalBusiness.Api.ApiConnection.GetAddress()!=null,
				OpenPmsDentalBusiness.Api.ApiConnection.GetSession,() => Computers.GetCur()?.ComputerNum??0,x => Logger.WriteLine(x,"Softphone"));
			_clickToCallDialer=new SoftphoneClickToCallDialer(_softphoneService,x => Logger.WriteLine(x,"Softphone"));
			//CRM-3b: who is calling, the reports and the line, for each sign-in whose CRM is there (crm.md 13.2); CRM-3a's do-nothing ones otherwise.
			if(_crmHost!=null) {
				_crmHost.ActionSessionChanged=SetSoftphoneProviders;
				_crmHost.ActionRefreshed=() => _=_softphoneService.PlacedCallReporter.FlushAsync(System.Threading.CancellationToken.None);
			}
			_softphoneService.StatusChanged+=(sender,e) => {
				//The engine is made at the first start, which may come later (Setup > Manage > Softphone).
				if(_softphoneService.Engine!=null) {
					_softphoneService.Engine.RegistrationChanged-=SoftphoneEngine_RegistrationChanged;
					_softphoneService.Engine.RegistrationChanged+=SoftphoneEngine_RegistrationChanged;
				}
				RefreshMenuPhone();
			};
			_softphoneService.LoadSettings();
			RefreshMenuPhone();
			StartSoftphoneEngine();
		}

		///<summary>CRM-3b (crm.md 13.10): the softphone's lookup, reporter and line source for the sign-in's CRM session (null: CRM-3a's, which send
		///nothing). The softphone keeps running; a result of the earlier sign-in is dropped (its generation).</summary>
		private void SetSoftphoneProviders(OpenPmsDentalBusiness.Api.Comm.CrmSession crmSession) {
			if(_softphoneService==null) {
				return;
			}
			if(crmSession==null) {
				_softphoneService.SetProviders(null,null,null);
				return;
			}
			Action<string> actionLog=x => Logger.WriteLine(x,"Softphone");
			Func<long> funcComputerNum=() => Computers.GetCur()?.ComputerNum??0;
			_softphoneService.SetProviders(
				new OpenPmsDentalBusiness.Api.Comm.ApiCallerLookup(crmSession,IsPatientInDatabase,GetUserNameQuietly,actionLog),
				new OpenPmsDentalBusiness.Api.Comm.ApiPlacedCallReporter(crmSession,funcComputerNum,actionLog),
				new OpenPmsDentalBusiness.Api.Comm.ApiSoftphoneLineSource(crmSession,funcComputerNum,actionLog));
		}

		///<summary>Whether this database has the chart the API named (called on the thread pool): a chart it does not have gets no Open chart.</summary>
		private static bool IsPatientInDatabase(long patNum) {
			bool isThere=true;//a database that does not answer does not take the button away
			ODException.SwallowAnyException(() => isThere=Patients.GetLim(patNum).PatNum!=0);
			return isThere;
		}

		private static string GetUserNameQuietly(long userNum) {
			string name="";
			ODException.SwallowAnyException(() => name=Userods.GetName(userNum)??"");
			return name;
		}

		private async void StartSoftphoneEngine() {
			try {
				await _softphoneService.StartAsync();
			}
			catch(Exception ex) when(ex is SoftphoneException || ex is System.IO.FileNotFoundException || ex is DllNotFoundException
				|| ex is EntryPointNotFoundException || ex is InvalidOperationException)
			{
				Logger.WriteLine("Softphone: could not start: "+ex.Message,"Softphone");
			}
			RefreshMenuPhone();
		}

		private void SoftphoneEngine_RegistrationChanged(object sender,SoftphoneRegistrationEventArgs e) {
			RefreshMenuPhone();
		}

		///<summary>The Phone item: shown only when the softphone is on here; its text says when it is not registered.</summary>
		private void RefreshMenuPhone() {
			if(_menuItemPhone==null || _softphoneService==null) {
				return;
			}
			bool isOn=_softphoneService.IsEnabledOnThisWorkstation;
			_menuItemPhone.Available=isOn;
			SoftphoneRegistrationState state=_softphoneService.Registration.State;
			_menuItemPhone.Text=state==SoftphoneRegistrationState.Registered || !isOn ? Lan.g(this,"Phone") : Lan.g(this,"Phone (not registered)");
			menuMain?.Invalidate();
		}

		private void menuItemPhone_Click(object sender,EventArgs e) {
			_softphoneWindows?.ShowSoftphone();
		}

		private void menuItemSoftphoneSettings_Click(object sender,EventArgs e) {
			if(!Security.IsAuthorized(EnumPermType.Setup) || _softphoneService==null) {
				return;
			}
			using FormSoftphoneSettings formSoftphoneSettings=new FormSoftphoneSettings(_softphoneService);
			formSoftphoneSettings.ShowDialog(this);
		}

		///<summary>From FormClosing, after the user said yes to closing: while the softphone runs, the first close is cancelled, the softphone
		///unregisters and stops (at most 5 seconds, awaited, never blocking this thread), and the window closes again. True when the close was
		///held. On a Windows shutdown the stop is only started.</summary>
		private bool HoldCloseForSoftphone(FormClosingEventArgs e) {
			if(_isClosingAfterSoftphone || e.Cancel || _softphoneService?.Engine==null || !_softphoneService.Engine.IsRunning) {
				return false;
			}
			if(e.CloseReason!=CloseReason.UserClosing) {
				_=_softphoneService.StopAsync();
				return false;
			}
			e.Cancel=true;
			StopSoftphoneThenClose();
			return true;
		}

		private async void StopSoftphoneThenClose() {
			try {
				System.Threading.Tasks.Task taskStop=_softphoneService.StopAsync();
				await System.Threading.Tasks.Task.WhenAny(taskStop,System.Threading.Tasks.Task.Delay(5000));
			}
			catch(SoftphoneException ex) {
				Logger.WriteLine("Softphone: stop on close: "+ex.Message,"Softphone");
			}
			finally {
				_isClosingAfterSoftphone=true;
				Close();
			}
		}

		///<summary>The softphone's windows: one softphone window, an incoming-call notice per ringing call; and what their caller bands' buttons do
		///(CRM-3b, crm.md 13.3).</summary>
		private sealed class SoftphoneWindows:ISoftphoneWindowHost,ISoftphoneCallerBandHost {
			private readonly FormOpenDental _formOwner;
			private readonly SoftphoneService _softphoneService;
			private FormSoftphone _formSoftphone;
			private readonly List<FormSoftphoneIncoming> _listIncoming=new List<FormSoftphoneIncoming>();

			public SoftphoneWindows(FormOpenDental formOwner,SoftphoneService softphoneService) {
				_formOwner=formOwner;
				_softphoneService=softphoneService;
			}

			public void ShowSoftphone() {
				if(_formSoftphone==null || _formSoftphone.IsDisposed) {
					_formSoftphone=new FormSoftphone(_softphoneService,this);
					_formSoftphone.Show();
				}
				if(_formSoftphone.WindowState==FormWindowState.Minimized) {
					_formSoftphone.WindowState=FormWindowState.Normal;
				}
				_formSoftphone.Activate();
			}

			public void ShowIncomingCall(SoftphoneCall call) {
				_listIncoming.RemoveAll(x => x.IsDisposed);
				FormSoftphoneIncoming formSoftphoneIncoming=new FormSoftphoneIncoming(_softphoneService,call,this);
				formSoftphoneIncoming.Answered+=(sender,e) => ShowSoftphone();
				_listIncoming.Add(formSoftphoneIncoming);
				formSoftphoneIncoming.Show();
				formSoftphoneIncoming.Activate();
			}

			#region The caller band's buttons (CRM-3b)
			public string OpenChart(long patNum) {
				//A modal window disables the main window: the patient cannot be changed now (13.3), and the band says so instead of waiting.
				if(!_formOwner.Enabled || Application.OpenForms.Cast<Form>().Any(x => x.Modal && x.Visible)) {
					return Lan.g("FormSoftphone","Close the open window first to open the chart.");
				}
				_formOwner.CrmOpenPatient(patNum);
				return "";
			}

			public void OpenContact(long contactNum) {
				_formOwner._crmHost?.Ui?.OpenContact(contactNum);
			}

			public async System.Threading.Tasks.Task<string> AddAndOpenAsync(string phone) {
				CrmUi crmUi=_formOwner._crmHost?.Ui;
				if(crmUi==null) {
					return Lan.g("FormSoftphone","The CRM is not there for this user.");
				}
				try {
					OpenPmsDentalBusiness.Api.CommContact commContact=await System.Threading.Tasks.Task.Run(() => crmUi.Client.CreateContact(phone,null,null));
					crmUi.OpenContact(commContact.ContactNum);
					crmUi.RaiseContactChanged();
					return "";
				}
				catch(OpenPmsDentalBusiness.Api.ApiException ex) {
					Logger.WriteLine("Softphone: Add and open: "+ex.ToLogLine(),"Softphone");
					return CrmUi.GetMessage(ex);
				}
			}

			public void SelectPatientByPhone(string phone) {
				FrmPatientSelect frmPatientSelect=new FrmPatientSelect();
				frmPatientSelect.PatientInitial=new Patient { HmPhone=OpenPmsDentalBusiness.Api.Comm.CommFormat.FormatPhone(phone) };
				frmPatientSelect.ShowDialog();
				if(frmPatientSelect.IsDialogOK && frmPatientSelect.PatNumSelected>0) {
					_formOwner.CrmOpenPatient(frmPatientSelect.PatNumSelected);
				}
			}
			#endregion The caller band's buttons

			public void ShowMessage(string text) {
				MessageBox.Show(_formSoftphone!=null && !_formSoftphone.IsDisposed ? (IWin32Window)_formSoftphone : _formOwner,text,"Softphone");
			}
			public void ShowNumberWhileBusy(string number) {
				ShowSoftphone();
				_formSoftphone.ShowNumberWhileBusy(number);
			}

			public void ShowExtension(string extension) {
				ShowSoftphone();
				_formSoftphone.ShowExtension(extension);
			}
		}
	}
}
