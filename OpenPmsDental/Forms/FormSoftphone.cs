// This file is part of the open source dental practice management software derived from Open Dental.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDentalBusiness.Softphone;

namespace OpenPmsDental {
	///<summary>The softphone (CRM-3a, docs/specs/crm.md section 4.1.5): the registration, a number box with a dial pad, the call's state and
	///time, Answer, Hang up, Hold, Mute, Transfer, and this user's microphone and speaker. An ordinary window, one at a time (SoftphoneWindows).
	///What is enabled comes from SoftphonePanelState, worked out without the window. Controls are built in code (no designer file).</summary>
	public class FormSoftphone:FormODBase {
		#region Fields
		private static readonly string[] _arrayDialKeys={ "1","2","3","4","5","6","7","8","9","*","0","#" };
		private readonly SoftphoneService _softphoneService;
		private readonly Timer _timer=new Timer { Interval=1000 };
		private SoftphoneEngine _engineAttached;
		private SoftphonePanelState _panelState=new SoftphonePanelState();
		private List<SoftphoneAudioDevice> _listDevices=new List<SoftphoneAudioDevice>();
		private bool _isFillingDevices;
		///<summary>A command that failed: shown in the call line until the call changes or another command starts.</summary>
		private string _problemText="";
		///<summary>Click to call (CRM-3c): the extension of the number called, sent with Send extension once the call is connected ("" for none).
		///Cleared when the call ends.</summary>
		private string _extensionPending="";
		///<summary>Click to call while a call was up (CRM-3c): the line under the call ("" for none). Cleared when the calls end.</summary>
		private string _noticeText="";
		///<summary>CRM-3b: the call whose caller band is shown (Guid.Empty: none).</summary>
		private Guid _clientCallKeyBand=Guid.Empty;
		private bool _isGotNumberShown;
		///<summary>The call moved to a number by Got their number? (it is not offered again for it).</summary>
		private Guid _clientCallKeyMoved=Guid.Empty;
		private readonly ToolTip _toolTip=new ToolTip();
		private SoftphoneCallerBand _softphoneCallerBand;
		private TextBox textGotNumber;
		private UI.Button butMoveToNumber;
		private Label labelRegistration;
		private Label labelLine;
		private TextBox textNumber;
		private UI.Button butCall;
		private readonly List<UI.Button> _listDialButtons=new List<UI.Button>();
		private Label labelCall;
		private UI.Button butAnswer;
		private UI.Button butHangup;
		private UI.Button butHold;
		private UI.Button butMute;
		private UI.Button butTransfer;
		private UI.Button butSendExtension;
		private UI.ComboBox comboMicrophone;
		private UI.ComboBox comboSpeaker;
		private UI.Button butClose;
		#endregion Fields

		///<param name="softphoneCallerBandHost">What the caller band's buttons do (the main window's, CRM-3b); null: they do nothing.</param>
		public FormSoftphone(SoftphoneService softphoneService,ISoftphoneCallerBandHost softphoneCallerBandHost=null) {
			_softphoneService=softphoneService;
			BuildControls();
			_softphoneCallerBand.Host=softphoneCallerBandHost;
			InitializeLayoutManager();
			Lan.F(this);
			_softphoneService.StatusChanged+=SoftphoneService_StatusChanged;
			_softphoneService.CallerViewChanged+=SoftphoneService_CallerViewChanged;
			AttachEngine();
			_timer.Tick+=(sender,e) => RefreshState();
			Shown+=FormSoftphone_Shown;
			FormClosed+=FormSoftphone_FormClosed;
			RefreshState();
		}

		#region Methods - Build
		private void BuildControls() {
			SuspendLayout();
			int xLabel=UiGrid.PAD;
			int widthLabel=90;
			int xField=xLabel+widthLabel+UiGrid.LABEL_GAP;
			int widthField=270;
			int widthAll=widthLabel+UiGrid.LABEL_GAP+widthField;
			int y=UiGrid.PAD;
			int heightHeading=20;
			int widthButton=86;
			int heightButton=26;
			labelRegistration=new Label { Name="labelRegistration",Location=new Point(xLabel,y),Size=new Size(widthAll,heightHeading),Font=UiTheme.FontTitle,
				TextAlign=ContentAlignment.MiddleLeft };
			Controls.Add(labelRegistration);
			y+=heightHeading+UiGrid.ROW_GAP;
			//CRM-3b (crm.md 13.7): two rows for the API's line text ("Front desk, extension 201 · calls out on Main line (555) 555-0100" and a line's
			//problem), wrapped; CRM-3a's account line takes the first.
			labelLine=new Label { Name="labelLine",Location=new Point(xLabel,y),Size=new Size(widthAll,UiGrid.CHECK_HEIGHT*2),ForeColor=UiTheme.TextSecondary,
				TextAlign=ContentAlignment.TopLeft,UseMnemonic=false };
			Controls.Add(labelLine);
			y+=UiGrid.CHECK_HEIGHT*2+UiGrid.SECTION_GAP;
			Controls.Add(new Label { Name="labelNumber",Text="Number",Location=new Point(xLabel,y),Size=new Size(widthLabel,UiGrid.FIELD_HEIGHT),
				TextAlign=ContentAlignment.MiddleRight });
			int widthNumber=widthField-widthButton-UiGrid.ITEM_GAP;
			textNumber=new TextBox { Name="textNumber",Location=new Point(xField,y),Size=new Size(widthNumber,UiGrid.FIELD_HEIGHT),MaxLength=40,TabIndex=0 };
			textNumber.TextChanged+=(sender,e) => RefreshState();
			textNumber.KeyDown+=TextNumber_KeyDown;
			Controls.Add(textNumber);
			butCall=new UI.Button { Name="butCall",Text="Call",Location=new Point(xField+widthNumber+UiGrid.ITEM_GAP,y),Size=new Size(widthButton,UiGrid.FIELD_HEIGHT),
				TabIndex=1 };
			butCall.Click+=ButCall_Click;
			Controls.Add(butCall);
			y+=UiGrid.PITCH;
			//The dial pad: 3 by 4 keys under the number box.
			int widthKey=(widthNumber-2*UiGrid.ITEM_GAP)/3;
			int heightKey=30;
			for(int i=0;i<_arrayDialKeys.Length;i++) {
				int row=i/3;
				int column=i%3;
				string key=_arrayDialKeys[i];
				UI.Button butKey=new UI.Button { Name="butKey"+(i+1).ToString(System.Globalization.CultureInfo.InvariantCulture),Text=key,
					Location=new Point(xField+column*(widthKey+UiGrid.ITEM_GAP),y+row*(heightKey+UiGrid.ITEM_GAP)),Size=new Size(widthKey,heightKey),TabIndex=10+i };
				butKey.Click+=(sender,e) => DialKey(key);
				_listDialButtons.Add(butKey);
				Controls.Add(butKey);
			}
			y+=4*heightKey+3*UiGrid.ITEM_GAP+UiGrid.SECTION_GAP;
			labelCall=new Label { Name="labelCall",Location=new Point(xLabel,y),Size=new Size(widthAll,UiGrid.CHECK_HEIGHT*2),TextAlign=ContentAlignment.TopLeft };
			Controls.Add(labelCall);
			y+=UiGrid.CHECK_HEIGHT*2+UiGrid.ROW_GAP;
			//CRM-3b (crm.md 13.4): the current call's caller band above the call controls, four rows reserved whatever it shows; its button row holds
			//Got their number? for a hidden caller's reported call.
			_softphoneCallerBand=new SoftphoneCallerBand(this,_toolTip,xLabel,y,widthAll,tabIndex:20);
			int widthGotNumber=140;
			textGotNumber=new TextBox { Name="textGotNumber",Location=new Point(xLabel,_softphoneCallerBand.YButtons+(26-UiGrid.FIELD_HEIGHT)/2),
				Size=new Size(widthGotNumber,UiGrid.FIELD_HEIGHT),MaxLength=32,TabIndex=26,Visible=false };
			textGotNumber.TextChanged+=(sender,e) => butMoveToNumber.Enabled=textGotNumber.Text.Trim()!="";
			Controls.Add(textGotNumber);
			butMoveToNumber=new UI.Button { Name="butMoveToNumber",Text="Move this call to that number",Location=new Point(xLabel+widthGotNumber+UiGrid.ITEM_GAP,
				_softphoneCallerBand.YButtons),Size=new Size(widthAll-widthGotNumber-UiGrid.ITEM_GAP,26),TabIndex=27,Visible=false,Enabled=false };
			butMoveToNumber.Click+=ButMoveToNumber_Click;
			Controls.Add(butMoveToNumber);
			y=_softphoneCallerBand.YButtons+26+UiGrid.SECTION_GAP;
			UI.Button AddCallButton(string name,string text,int column,int row,int tabIndex,EventHandler eventHandler) {
				UI.Button button=new UI.Button { Name=name,Text=text,Location=new Point(xField+column*(widthButton+UiGrid.ITEM_GAP),y+row*(heightButton+UiGrid.ITEM_GAP)),
					Size=new Size(widthButton,heightButton),TabIndex=tabIndex };
				button.Click+=eventHandler;
				Controls.Add(button);
				return button;
			}
			butAnswer=AddCallButton("butAnswer","Answer",0,0,30,ButAnswer_Click);
			butHangup=AddCallButton("butHangup","Hang up",1,0,31,ButHangup_Click);
			butHold=AddCallButton("butHold","Hold",2,0,32,ButHold_Click);
			butMute=AddCallButton("butMute","Mute",0,1,33,ButMute_Click);
			butTransfer=AddCallButton("butTransfer","Transfer",1,1,34,ButTransfer_Click);
			//Click to call (CRM-3c): in the free place beside Transfer, shown only while a number's extension waits to be sent ("Send ext.": the
			//place is a call button's width; the line above it says "Extension 45").
			butSendExtension=AddCallButton("butSendExtension","Send ext.",2,1,35,ButSendExtension_Click);
			butSendExtension.Visible=false;
			y+=2*heightButton+UiGrid.ITEM_GAP+UiGrid.SECTION_GAP;
			Controls.Add(new Label { Name="labelHeadingAudio",Text="Audio (yours on this workstation)",Location=new Point(xLabel,y),Size=new Size(widthAll,heightHeading),
				TextAlign=ContentAlignment.BottomLeft,Font=UiTheme.FontTitle });
			y+=heightHeading+UiGrid.ROW_GAP;
			Controls.Add(new Label { Name="labelMicrophone",Text="Microphone",Location=new Point(xLabel,y),Size=new Size(widthLabel,UiGrid.FIELD_HEIGHT),
				TextAlign=ContentAlignment.MiddleRight });
			comboMicrophone=new UI.ComboBox { Name="comboMicrophone",Location=new Point(xField,y),Size=new Size(widthField,UiGrid.FIELD_HEIGHT),TabIndex=40 };
			comboMicrophone.SelectionChangeCommitted+=ComboAudio_SelectionChangeCommitted;
			Controls.Add(comboMicrophone);
			y+=UiGrid.PITCH;
			Controls.Add(new Label { Name="labelSpeaker",Text="Speaker",Location=new Point(xLabel,y),Size=new Size(widthLabel,UiGrid.FIELD_HEIGHT),
				TextAlign=ContentAlignment.MiddleRight });
			comboSpeaker=new UI.ComboBox { Name="comboSpeaker",Location=new Point(xField,y),Size=new Size(widthField,UiGrid.FIELD_HEIGHT),TabIndex=41 };
			comboSpeaker.SelectionChangeCommitted+=ComboAudio_SelectionChangeCommitted;
			Controls.Add(comboSpeaker);
			y+=UiGrid.FIELD_HEIGHT+UiGrid.SECTION_GAP;
			int xRight=xField+widthField;
			butClose=new UI.Button { Name="butClose",Text="Close",Location=new Point(xRight-75,y),Size=new Size(75,26),TabIndex=50 };
			butClose.Click+=(sender,e) => Close();
			Controls.Add(butClose);
			ClientSize=new Size(xRight+UiGrid.PAD,y+26+UiGrid.PAD);
			Name="FormSoftphone";
			Text="Softphone";
			StartPosition=FormStartPosition.CenterScreen;
			FillDevices(new List<SoftphoneAudioDevice>(),new SoftphoneAudioSettings());
			ResumeLayout(false);
		}
		#endregion Methods - Build

		#region State
		private void AttachEngine() {
			SoftphoneEngine engine=_softphoneService.Engine;
			if(engine==_engineAttached) {
				return;
			}
			DetachEngine();
			_engineAttached=engine;
			if(engine!=null) {
				engine.CallChanged+=Engine_CallChanged;
				engine.RegistrationChanged+=Engine_RegistrationChanged;
			}
		}

		private void DetachEngine() {
			if(_engineAttached!=null) {
				_engineAttached.CallChanged-=Engine_CallChanged;
				_engineAttached.RegistrationChanged-=Engine_RegistrationChanged;
				_engineAttached=null;
			}
		}

		private void RefreshState() {
			if(IsDisposed) {
				return;
			}
			SoftphoneEngine engine=_softphoneService.Engine;
			bool isRunning=engine!=null && engine.IsRunning;
			_panelState=SoftphonePanelState.Compute(isRunning,_softphoneService.Registration,engine?.Calls??new List<SoftphoneCall>(),textNumber.Text,
				engine?.IsMuted??false,DateTime.UtcNow,_softphoneService.Settings.Transport);
			labelRegistration.Text=_panelState.RegistrationText;
			labelRegistration.ForeColor=_softphoneService.Registration.State==SoftphoneRegistrationState.Registered ? UiTheme.Success
				: _softphoneService.Registration.State==SoftphoneRegistrationState.Failed ? UiTheme.Danger : UiTheme.Text;
			string textLine2=_extensionPending!="" ? Lan.g(this,"Extension")+" "+_extensionPending : _noticeText;
			labelCall.Text=_problemText!="" ? _problemText : textLine2=="" ? _panelState.CallText : _panelState.CallText+"\r\n"+textLine2;
			labelCall.ForeColor=_problemText!="" ? UiTheme.Danger : UiTheme.Text;
			butCall.Enabled=_panelState.CanCall;
			butAnswer.Enabled=_panelState.CanAnswer;
			butHangup.Enabled=_panelState.CanHangup;
			butHold.Enabled=_panelState.CanHold;
			butHold.Text=Lan.g(this,_panelState.HoldText);
			butMute.Enabled=_panelState.CanMute;
			butMute.Text=Lan.g(this,_panelState.MuteText);
			butTransfer.Enabled=_panelState.CanTransfer;
			butSendExtension.Visible=_extensionPending!="";
			butSendExtension.Enabled=_panelState.IsDialPadTones;//connected
			foreach(UI.Button butKey in _listDialButtons) {
				butKey.Enabled=isRunning;
			}
			_timer.Enabled=_panelState.CurrentCall!=null;
			RefreshCallerBand(isCallChanged:false);
		}

		///<summary>CRM-3b (crm.md 13.4): the current call's band; cleared when the call ends. Got their number? for an answered incoming call without
		///caller ID that was reported. isCallChanged: a view arrived, show it again even for the same call.</summary>
		private void RefreshCallerBand(bool isCallChanged) {
			SoftphoneCall call=_panelState.CurrentCall;
			Guid clientCallKey=call==null || call.IsEnded ? Guid.Empty : call.ClientCallKey;
			bool isGotNumber=call!=null && call.Direction==SoftphoneCallDirection.Incoming && call.Number=="" && call.IsConnected
				&& clientCallKey!=_clientCallKeyMoved && _softphoneService.IsCallReported(clientCallKey);
			if(clientCallKey==_clientCallKeyBand && isGotNumber==_isGotNumberShown && !isCallChanged) {
				return;
			}
			if(clientCallKey!=_clientCallKeyBand) {
				textGotNumber.Text="";
			}
			_clientCallKeyBand=clientCallKey;
			_isGotNumberShown=isGotNumber;
			CallerView callerView=clientCallKey==Guid.Empty ? CallerView.None : _softphoneService.GetCallerView(clientCallKey);
			if(isGotNumber) {
				callerView=callerView.WithLine(new CallerLine(Lan.g(this,"Got their number? Type it, then move this call to it."),CallerLineStyle.Detail));
			}
			_softphoneCallerBand.Show(callerView);
			_softphoneCallerBand.IsButtonRowHidden=isGotNumber;
			textGotNumber.Visible=isGotNumber;
			butMoveToNumber.Visible=isGotNumber;
		}

		///<summary>Shows a band for the tests and the gallery (the service's results come through CallerViewChanged).</summary>
		public void ShowCallerViewForTest(CallerView callerView,bool isGotNumber) {
			_softphoneCallerBand.Show(isGotNumber ? callerView.WithLine(new CallerLine(Lan.g(this,"Got their number? Type it, then move this call to it."),
				CallerLineStyle.Detail)) : callerView);
			_softphoneCallerBand.IsButtonRowHidden=isGotNumber;
			textGotNumber.Visible=isGotNumber;
			butMoveToNumber.Visible=isGotNumber;
			_isGotNumberShown=isGotNumber;
			_clientCallKeyBand=_panelState.CurrentCall?.ClientCallKey??Guid.Empty;
		}

		///<summary>The number typed in Got their number? (the gallery).</summary>
		public void SetGotNumberForTest(string number) {
			textGotNumber.Text=number??"";
		}

		///<summary>CRM-3b (crm.md 13.7): the API's line text for this workstation, or CRM-3a's account line when there is none. A line that is not
		///working shows the row in the theme's Warning colour.</summary>
		public void ShowLine(SoftphoneLineText softphoneLineText) {
			if(IsDisposed) {
				return;
			}
			if(softphoneLineText==null) {
				SoftphoneSettings settings=_softphoneService.Settings;
				labelLine.Text=settings.UserName=="" ? "" : settings.UserName+" at "+settings.Server+" ("+settings.Transport.ToString().ToUpperInvariant()+")";
				labelLine.ForeColor=UiTheme.TextSecondary;
			}
			else {
				labelLine.Text=softphoneLineText.Text;
				labelLine.ForeColor=softphoneLineText.IsWarning ? UiTheme.Warning : UiTheme.TextSecondary;
			}
			_toolTip.SetToolTip(labelLine,labelLine.Text);
		}

		private void FillDevices(IReadOnlyList<SoftphoneAudioDevice> listDevices,SoftphoneAudioSettings audioSettings) {
			_isFillingDevices=true;
			_listDevices=listDevices.ToList();
			comboMicrophone.Items.Clear();
			comboSpeaker.Items.Clear();
			comboMicrophone.Items.Add(Lan.g(this,"Windows default"));
			comboSpeaker.Items.Add(Lan.g(this,"Windows default"));
			comboMicrophone.SelectedIndex=0;
			comboSpeaker.SelectedIndex=0;
			foreach(SoftphoneAudioDevice device in _listDevices.Where(x => x.IsInput)) {
				comboMicrophone.Items.Add(device.Name);
				if(device.Name==audioSettings.MicrophoneName) {
					comboMicrophone.SelectedIndex=comboMicrophone.Items.Count-1;
				}
			}
			foreach(SoftphoneAudioDevice device in _listDevices.Where(x => x.IsOutput)) {
				comboSpeaker.Items.Add(device.Name);
				if(device.Name==audioSettings.SpeakerName) {
					comboSpeaker.SelectedIndex=comboSpeaker.Items.Count-1;
				}
			}
			_isFillingDevices=false;
		}
		#endregion State

		///<summary>Puts number in the number box (the host after a click to call, CRM-3c).</summary>
		public void SetNumber(string number) {
			textNumber.Text=number??"";
		}

		///<summary>Click to call while a call is up (CRM-3c, docs/specs/click-to-call.md, section 5): the number in the box and the line that says to
		///end or hold the current call first. No second call is placed.</summary>
		public void ShowNumberWhileBusy(string number) {
			textNumber.Text=number??"";
			_noticeText=Lan.g(this,"End or hold the current call, then press Call.");
			RefreshState();
		}

		///<summary>Click to call of a number with an extension (CRM-3c): "Extension 45" under the call and Send extension, enabled once the call is
		///connected.</summary>
		public void ShowExtension(string extension) {
			_extensionPending=extension??"";
			RefreshState();
		}

		#region Event handlers
		private async void FormSoftphone_Shown(object sender,EventArgs e) {
			try {
				//CRM-3a's account line at once; CRM-3b's line text from the API when it answers (null: none, the account line stays).
				ShowLine(null);
				ShowLine(await _softphoneService.LineSource.GetLineTextAsync(System.Threading.CancellationToken.None));
				SoftphoneEngine engine=_softphoneService.Engine;
				if(engine!=null && engine.IsRunning && !IsDisposed) {
					FillDevices(await engine.GetAudioDevicesAsync(),_softphoneService.ReadAudioSettings());
				}
			}
			catch(SoftphoneException ex) {
				Logger.WriteLine("Softphone: the audio devices could not be listed: "+ex.Message,"Softphone");
			}
		}

		private void FormSoftphone_FormClosed(object sender,FormClosedEventArgs e) {
			_timer.Stop();
			_timer.Dispose();
			_softphoneService.StatusChanged-=SoftphoneService_StatusChanged;
			_softphoneService.CallerViewChanged-=SoftphoneService_CallerViewChanged;
			DetachEngine();
			_toolTip.Dispose();
		}

		private void SoftphoneService_CallerViewChanged(object sender,SoftphoneCallerViewEventArgs e) {
			if(e.ClientCallKey==_clientCallKeyBand && !IsDisposed) {
				RefreshCallerBand(isCallChanged:true);
			}
		}

		///<summary>Got their number? (crm.md 13.4): updateCommPlacedCall with the number; the number's contact then shows in the band.</summary>
		private async void ButMoveToNumber_Click(object sender,EventArgs e) {
			Guid clientCallKey=_clientCallKeyBand;
			string number=textGotNumber.Text.Trim();
			if(clientCallKey==Guid.Empty || number=="") {
				return;
			}
			butMoveToNumber.Enabled=false;
			try {
				string problem=await _softphoneService.MoveCallToNumberAsync(clientCallKey,number);
				if(IsDisposed) {
					return;
				}
				if(problem!="") {
					_softphoneCallerBand.ShowNote(problem);
					return;
				}
				_clientCallKeyMoved=clientCallKey;
				_isGotNumberShown=false;
				textGotNumber.Visible=false;
				butMoveToNumber.Visible=false;
				_softphoneCallerBand.IsButtonRowHidden=false;
				_softphoneCallerBand.Show(CallerView.LookingUp);
			}
			finally {
				if(!butMoveToNumber.IsDisposed) {
					butMoveToNumber.Enabled=textGotNumber.Text.Trim()!="";
				}
			}
		}

		private void SoftphoneService_StatusChanged(object sender,EventArgs e) {
			AttachEngine();
			RefreshState();
		}

		private void Engine_CallChanged(object sender,SoftphoneCallEventArgs e) {
			_problemText="";
			if(_softphoneService.Engine==null || _softphoneService.Engine.Calls.All(x => x.IsEnded)) {
				//The calls ended: the extension and the notice were theirs.
				_extensionPending="";
				_noticeText="";
			}
			RefreshState();
		}

		private void Engine_RegistrationChanged(object sender,SoftphoneRegistrationEventArgs e) {
			RefreshState();
		}

		private void TextNumber_KeyDown(object sender,KeyEventArgs e) {
			if(e.KeyCode==Keys.Enter && _panelState.CanCall) {
				e.SuppressKeyPress=true;
				ButCall_Click(sender,e);
			}
		}

		private async void DialKey(string key) {
			try {
				if(_panelState.IsDialPadTones && _panelState.CurrentCall!=null) {
					await _softphoneService.Engine.SendDtmfAsync(_panelState.CurrentCall.CallId,key);
					return;
				}
				textNumber.AppendText(key);
			}
			catch(SoftphoneException ex) {
				ShowCallProblem(ex.Message);
			}
		}

		private async void ButCall_Click(object sender,EventArgs e) {
			try {
				butCall.Enabled=false;
				_problemText="";
				await _softphoneService.DialAsync(textNumber.Text);
			}
			catch(Exception ex) when(ex is SoftphoneException || ex is ArgumentException) {
				ShowCallProblem(ex.Message);
			}
			finally {
				RefreshState();
			}
		}

		///<summary>Sends the waiting extension as tones on the connected call (CRM-3c).</summary>
		private async void ButSendExtension_Click(object sender,EventArgs e) {
			string extension=_extensionPending;
			await RunOnCurrentCall(async (engine,call) => {
				await engine.SendDtmfAsync(call.CallId,extension);
				_extensionPending="";
			});
		}

		private async void ButAnswer_Click(object sender,EventArgs e) {
			await RunOnCurrentCall((engine,call) => engine.AnswerAsync(call.CallId));
		}

		private async void ButHangup_Click(object sender,EventArgs e) {
			await RunOnCurrentCall((engine,call) => call.IsRingingHere ? engine.DeclineAsync(call.CallId) : engine.HangupAsync(call.CallId));
		}

		private async void ButHold_Click(object sender,EventArgs e) {
			await RunOnCurrentCall((engine,call) => call.Status==SoftphoneCallStatus.OnHold ? engine.UnholdAsync(call.CallId) : engine.HoldAsync(call.CallId));
		}

		private async void ButMute_Click(object sender,EventArgs e) {
			await RunOnCurrentCall((engine,call) => engine.SetMuteAsync(!engine.IsMuted));
		}

		private async void ButTransfer_Click(object sender,EventArgs e) {
			string digits=DialString.Normalize(textNumber.Text);
			if(digits==null) {
				return;
			}
			SoftphoneSettings settings=_softphoneService.Settings;
			string uri=DialString.ToUri(digits,settings.Server,settings.Port,settings.Transport);
			await RunOnCurrentCall((engine,call) => engine.TransferAsync(call.CallId,uri));
		}

		///<summary>Runs a command on the current call; a failure shows in the call line. Never throws (the callers are event handlers).</summary>
		private async System.Threading.Tasks.Task RunOnCurrentCall(Func<SoftphoneEngine,SoftphoneCall,System.Threading.Tasks.Task> func) {
			SoftphoneEngine engine=_softphoneService.Engine;
			SoftphoneCall call=_panelState.CurrentCall;
			if(engine==null || call==null) {
				return;
			}
			_problemText="";
			try {
				await func(engine,call);
			}
			catch(SoftphoneException ex) {
				ShowCallProblem(ex.Message);
			}
			finally {
				RefreshState();
			}
		}

		private void ShowCallProblem(string message) {
			_problemText=message??"";
			RefreshState();
		}

		private async void ComboAudio_SelectionChangeCommitted(object sender,EventArgs e) {
			if(_isFillingDevices) {
				return;
			}
			SoftphoneAudioSettings audioSettings=new SoftphoneAudioSettings {
				MicrophoneName=comboMicrophone.SelectedIndex>0 ? comboMicrophone.Items.GetTextShowingAt(comboMicrophone.SelectedIndex) : "",
				SpeakerName=comboSpeaker.SelectedIndex>0 ? comboSpeaker.Items.GetTextShowingAt(comboSpeaker.SelectedIndex) : "",
			};
			try {
				audioSettings.Write(_softphoneService.AudioSettingsPath);
				SoftphoneEngine engine=_softphoneService.Engine;
				if(engine!=null && engine.IsRunning) {
					await _softphoneService.ApplyAudioSettingsAsync(engine,audioSettings);
				}
			}
			catch(Exception ex) when(ex is System.IO.IOException || ex is UnauthorizedAccessException || ex is SoftphoneException) {
				ShowCallProblem(Lan.g(this,"The audio devices could not be saved: ")+ex.Message);
			}
		}
		#endregion Event handlers
	}
}
