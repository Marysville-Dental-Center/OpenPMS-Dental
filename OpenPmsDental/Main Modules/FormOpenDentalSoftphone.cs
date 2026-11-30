// This file is part of the open source dental practice management software derived from Open Dental.
// Licensed under the GNU General Public License, version 2 or later. See LICENSE in the repository root.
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
	///state of its own), the Phone menu item, Setup > Softphone, the windows (SoftphoneWindows), and the unregistration before the program closes.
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
			_softphoneService.StatusChanged+=(sender,e) => {
				//The engine is made at the first start, which may come later (Setup > Softphone).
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

		///<summary>The softphone's windows: one softphone window, an incoming-call notice per ringing call.</summary>
		private sealed class SoftphoneWindows:ISoftphoneWindowHost {
			private readonly Form _formOwner;
			private readonly SoftphoneService _softphoneService;
			private FormSoftphone _formSoftphone;
			private readonly List<FormSoftphoneIncoming> _listIncoming=new List<FormSoftphoneIncoming>();

			public SoftphoneWindows(Form formOwner,SoftphoneService softphoneService) {
				_formOwner=formOwner;
				_softphoneService=softphoneService;
			}

			public void ShowSoftphone() {
				if(_formSoftphone==null || _formSoftphone.IsDisposed) {
					_formSoftphone=new FormSoftphone(_softphoneService);
					_formSoftphone.Show();
				}
				if(_formSoftphone.WindowState==FormWindowState.Minimized) {
					_formSoftphone.WindowState=FormWindowState.Normal;
				}
				_formSoftphone.Activate();
			}

			public void ShowIncomingCall(SoftphoneCall call) {
				_listIncoming.RemoveAll(x => x.IsDisposed);
				FormSoftphoneIncoming formSoftphoneIncoming=new FormSoftphoneIncoming(_softphoneService,call);
				formSoftphoneIncoming.Answered+=(sender,e) => ShowSoftphone();
				_listIncoming.Add(formSoftphoneIncoming);
				formSoftphoneIncoming.Show();
				formSoftphoneIncoming.Activate();
			}

			public void ShowCallerMatch(int callId,SoftphoneCallerMatch callerMatch) {
				_listIncoming.FirstOrDefault(x => !x.IsDisposed && x.CallId==callId)?.ShowCallerMatch(callerMatch);
			}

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
