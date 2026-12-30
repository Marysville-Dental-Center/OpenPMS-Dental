// READS-FORMS (docs/port-notes/READS-FORMS.md, section 7): the kiosk manager through the OpenPMS API: every kiosk with its patient and their forms, and the forms that wait for the patient who is selected in the
// program, in the background and again after each event. Load, Clear and Delete are the API's. The password that closes a kiosk is in no answer: the window says that there is one, and Clear takes it away.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.ImagesArea;
using OpenPmsDentalBusiness.Api.PreferencesArea;

namespace OpenPmsDental {
	public partial class FormTerminalManager {
		private KioskWatch<KioskManagerData>? _kioskWatch;
		///<summary>Null until the first answer.</summary>
		private KioskManagerData? _kioskManagerData;
		private ScreenNoticePanel? _screenNoticePanel;
		private OpenPmsDental.UI.Button? _butClearPassword;
		private Label? _labelPasswordStored;
		private bool _isPasswordCleared;
		///<summary>For the thread that reads.</summary>
		private volatile Tuple<long,string> _patientAsked=Tuple.Create(0L,"");

		private void StartWatch() {
			_=Handle;//BeginInvoke needs it
			_screenNoticePanel=new ScreenNoticePanel(LayoutManager,_ => gridMain.Bounds);
			LayoutManager.Add(_screenNoticePanel,gridMain.Parent!);
			gridMain.SizeChanged+=(sender,e) => _screenNoticePanel.Place();
			MakePasswordStored();
			DrawGrid(new List<KioskRow>());
			_screenNoticePanel.SetNotice(ScreenLoadNoticeKind.Loading,Lan.g(this,"Loading..."));
			_kioskWatch=new KioskWatch<KioskManagerData>("Kiosk Manager",ApiConnection.GetEvents(),() => Kiosks.GetForManager(_patientAsked.Item1,_patientAsked.Item2),ShowKiosks,ShowConnected,
				x => x.Type==Kiosks.EventUpdated || x.PatNum==null || x.PatNum==FormOpenDental.PatNumCur,x => BeginInvoke(x),Kiosks.EventUpdated,"sheet.*");
			Timer timer=new Timer { Interval=4000 };//as often as the kiosks look themselves; it asks only while no events come
			timer.Tick+=(sender,e) => _kioskWatch.Check();
			Disposed+=(sender,e) => {
				timer.Dispose();
				_kioskWatch.Dispose();
			};
			timer.Start();
			RequestKiosks();
		}

		///<summary>With the patient who is selected in the program now.</summary>
		private void RequestKiosks() {
			long patNum=FormOpenDental.PatNumCur;
			_patientAsked=Tuple.Create(patNum,_kioskManagerData?.PatNum==patNum ? _kioskManagerData.PatName : "");
			_kioskWatch?.Request();
		}

		private void ShowKiosks(KioskManagerData? kioskManagerData) {
			_kioskManagerData=kioskManagerData!;
			_screenNoticePanel!.SetNotice(ScreenLoadNoticeKind.None,"");
			DrawGrid(_kioskManagerData.Kiosks_.Select(x => new KioskRow(new TerminalActive { TerminalActiveNum=x.KioskNum,ComputerName=x.ComputerName,SessionName=x.KioskName,PatNum=x.Patient?.PatNum??0 },
				x.Patient==null ? "" : new Patient { LName=x.Patient.LName,FName=x.Patient.FName,MiddleI=x.Patient.MiddleI,Preferred=x.Patient.Preferred }.GetNameLF(),
				x.Forms.Select(y => y.Description).ToList())).ToList());
			FillPasswordStored();
		}

		///<summary>What is shown stays, with the reason over it: a kiosk that is loaded by an old list could be somebody else's by now.</summary>
		private void ShowConnected(bool isConnected) {
			if(!isConnected) {
				_screenNoticePanel!.SetNotice(ScreenLoadNoticeKind.Failed,Lan.g(this,"The kiosks cannot be shown now. They show here as soon as there is an answer."));
			}
		}

		private void LoadOrClear(TerminalActive terminalActive) {
			long patNumCur=FormOpenDental.PatNumCur;
			if(terminalActive.PatNum==0) {
				if(!MayLoad()) {
					return;
				}
				SetupListsL.TrySave(() => Kiosks.Load(terminalActive.TerminalActiveNum,patNumCur));
			}
			else {
				if(!MayClear()) {
					return;
				}
				SetupListsL.TrySave(() => Kiosks.Clear(terminalActive.TerminalActiveNum,terminalActive.PatNum));
			}
			RequestKiosks();
		}

		private void DeleteKiosk(TerminalActive terminalActive) {
			SetupListsL.TrySave(() => Kiosks.Close(terminalActive.TerminalActiveNum));
			RequestKiosks();
		}

		#region The password
		private void MakePasswordStored() {
			if(!_canEditPassword) {
				return;
			}
			_butClearPassword=new OpenPmsDental.UI.Button { Name="butClearPassword",Text=Lan.g(this,"Clear") };
			_butClearPassword.Bounds=new Rectangle(butSave.Right+LayoutManager.Scale(6),butSave.Top,LayoutManager.Scale(60),butSave.Height);
			_butClearPassword.Click+=(sender,e) => {
				textPassword.Text="";
				_isPasswordCleared=true;
				FillPasswordStored();
			};
			LayoutManager.Add(_butClearPassword,groupBoxPassword);
			_labelPasswordStored=new Label { Name="labelPasswordStored",TextAlign=ContentAlignment.MiddleLeft };
			_labelPasswordStored.Bounds=new Rectangle(_butClearPassword.Right+LayoutManager.Scale(4),butSave.Top,groupBoxPassword.Width-_butClearPassword.Right-LayoutManager.Scale(12),butSave.Height);
			LayoutManager.Add(_labelPasswordStored,groupBoxPassword);
			FillPasswordStored();
		}

		private void FillPasswordStored() {
			if(_labelPasswordStored==null) {
				return;
			}
			bool isStored=_kioskManagerData?.HasClosePassword==true;
			_butClearPassword!.Enabled=isStored && !_isPasswordCleared;
			_labelPasswordStored.Text=_isPasswordCleared ? Lan.g(this,"Cleared when you save.") : isStored ? Lan.g(this,"Saved. Blank keeps it.") : "";
		}

		///<summary>A blank box keeps the password that there is; only Clear takes it away.</summary>
		private bool SavePasswordThroughApi() {
			if(!_canEditPassword) {
				return true;
			}
			bool isSaved=PrefsL.TrySave(() => {
				if(textPassword.Text!="") {
					Prefs.UpdateString(PrefName.TerminalClosePassword,textPassword.Text);
				}
				else if(_isPasswordCleared) {
					PreferenceSave.Clear(nameof(PrefName.TerminalClosePassword));
				}
			});
			if(isSaved) {
				_isPasswordCleared=false;
			}
			return isSaved;
		}
		#endregion The password
	}
}
