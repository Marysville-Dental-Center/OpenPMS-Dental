// This file is part of the open source dental practice management software derived from Open Dental.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using CodeBase;
using ImagingCapture.Camera;
using ImagingCapture.Photo;
using ImagingCapture.Settings;
using ImagingCapture.UI;
using ImagingCapture.Uvc;
using ImagingCapture.Uvc.DirectShow;
using ImagingCapture.Video;
using ImagingDeviceManager.Config;
using OpenPmsDentalBusiness;

namespace OpenPmsDental {
	///<summary>What a camera session leaves for the module to select: the photo mount it filled, or the last quick photo.</summary>
	public sealed class CameraSessionEndedEventArgs:EventArgs {
		public long MountNum { get; set; }
		public long DocNumLast { get; set; }
		public int CountSaved { get; set; }
		///<summary>Photos of this session still in it (not deleted or retaken): 0 lets the module remove a mount the session made.</summary>
		public int CountShotsLeft { get; set; }
		///<summary>Photos that could not be saved and were kept on this computer: their mount must stay, for filing them into their slots.</summary>
		public int CountKept { get; set; }
		///<summary>True when the session ended because the patient changed.</summary>
		public bool IsPatientChange { get; set; }
		///<summary>True when the session ended because the user left the Imaging module: the module is not refreshed.</summary>
		public bool IsModuleLeft { get; set; }
	}

	///<summary>The camera session inside the Imaging module (owner imaging design, camera and video, section 2; IMG-P4b): it covers the module
	///while it runs. A blue banner names the session's patient; the live picture shows what to shoot next ("Next: Upper occlusal (mirror shot)");
	///the right panel shows the photo mount being filled. Capture (button, Space, or the camera's learned button), skip forward and back (arrows,
	///or the camera's learned next and previous buttons),
	///a click on a slot, and End (Esc). Every photo is saved the moment it is taken, into the slot chosen before it was taken. A patient change
	///anywhere ends the session. Camera problems show inside the live picture with one action. Controls are built in code (no designer file).
	///Camera side: VideoCaptureSession, as the Video window uses it.</summary>
	public class ControlCameraSession:UserControl {
		#region Fields
		private readonly IPhotoStore _store;
		private readonly Func<int,int> _funcScale;
		private Patient _patient;
		private Mount _mount;
		///<summary>Only for drawing: the views that are taken without a mount, beside each other. Null for a mount and for quick photos.</summary>
		private Mount _mountOfViews;
		private long _categoryDefNum;
		private PhotoSessionModel _model;
		private VideoCaptureSession _videoCaptureSession;
		private int _isFramePosted;
		private bool _isPreviewPaused;
		private bool _isEnded;
		///<summary>The slots (IdxSlot) whose photo is taken again: once the new one is in its place, a line says where the one before is.</summary>
		private readonly HashSet<int> _hashSetRetaken=new HashSet<int>();
		private long _docNumLast;
		///<summary>A small picture of each photo saved in a slot, by MountItemNum, for the mount panel.</summary>
		private readonly Dictionary<long,Bitmap> _dictThumbs=new Dictionary<long,Bitmap>();
		///<summary>The quick photos of this session, newest last.</summary>
		private readonly List<Bitmap> _listThumbsQuick=new List<Bitmap>();
		///<summary>The DocNum of each of _listThumbsQuick.</summary>
		private readonly List<long> _listDocNumsQuick=new List<long>();
		private Guid _captureKeyRecording;
		///<summary>Freeze (F, IMG-P4b-2): the frozen picture as the camera gave it (not flipped), saved by the next Capture; null while live.</summary>
		private Bitmap _bitmapFrozen;
		///<summary>True when the live picture on screen is flipped (a mirror slot), so a frozen copy is flipped back before it is saved.</summary>
		private bool _isLiveFlipped;
		///<summary>The next slot when the picture was frozen.</summary>
		private int _idxFrozen=-1;
		private Panel panelFlash;
		private System.Windows.Forms.Timer timerFlash;
		private UI.Button butFreeze;
		private UI.Button butTeeth;
		private ContextMenuStrip contextMenuShot;
		///<summary>The shot the right-click menu acts on.</summary>
		private PhotoShot _shotMenu;
		///<summary>The recording running (IMG-P4c), or null.</summary>
		private VideoRecorder _recorder;
		///<summary>The frame source the recording taps; its tap is cleared when the recording stops.</summary>
		private IFrameSource _frameSourceRecording;
		private string _pathRecording="";
		private DateTime _dateTimeRecordingStarted;
		private string _teethRecording="";
		private Label labelRec;
		private UI.Button butRecord;
		private System.Windows.Forms.Timer timerRec;
		///<summary>The DocNum Ctrl+Z may retake: the photo saved last, once; 0 after it was retaken or another action.</summary>
		private long _docNumUndoable;
		///<summary>A short click, made once (design section 2: a soft click on every shot).</summary>
		private static byte[] _arrayBytesClick;
		///<summary>Idle release (design section 2, "Session timeout"): checks every 30 seconds.</summary>
		private System.Windows.Forms.Timer timerIdle;
		private DateTime _dateTimeActivity=DateTime.Now;
		///<summary>True while the camera is released for being idle; Capture, Space or Wake opens it again.</summary>
		private bool _isAsleep;
		private int _countKept;
		///<summary>This computer's session settings (capture.ini [Photo] and [Video]; IMG-P4e).</summary>
		private PhotoSessionConfig _photoSessionConfig=new PhotoSessionConfig();
		private UI.Button butSettings;
		///<summary>True while Learn or the button test has the camera; a camera error waits for it to close.</summary>
		private bool _isLearnOpen;
		private object _senderErrorPending;
		private UvcErrorEventArgs _uvcErrorEventArgsPending;
		///<summary>End was asked for while Learn had the camera (a patient change): it runs when Learn has closed.</summary>
		private bool _isEndPending;
		private bool _isEndPendingPatientChange;
		private bool _isEndPendingModuleLeft;
		private VideoStatusAction _videoStatusAction;
		private Label labelBanner;
		private Panel panelLive;
		private PictureBox pictureLive;
		private Label labelGuide;
		///<summary>A failure that must not be missed (a photo not saved), over the bottom of the live picture until the next photo is saved.</summary>
		private Label labelAlert;
		private Label labelStatus;
		private UI.Button butStatusAction;
		private Panel panelBar;
		private UI.Button butCapture;
		private UI.Button butBack;
		private UI.Button butSkip;
		private UI.Button butEnd;
		private Label labelInfo;
		private Panel panelRight;
		private Label labelTitle;
		private Label labelProgress;
		private PanelMount panelMount;
		private Label labelHint;
		private Label labelCamera;
		///<summary>The earlier photo of the view that is next, faintly over the live picture (docs/specs/share-images.md, section 7).</summary>
		private readonly ImageShares.EarlierPhotoOverlay _earlierPhotoOverlay=new ImageShares.EarlierPhotoOverlay();
		///<summary>Ends with the view: an answer for another one is not wanted any more.</summary>
		private CancellationTokenSource _cancellationTokenSourceEarlier;
		///<summary>The slot that was asked for last, 0 for quick photos; null before the first.</summary>
		private long? _mountItemNumEarlier;
		private bool _isEarlierShown;
		private UI.CheckBox checkEarlier;
		private TrackBar trackEarlier;
		///<summary>Whether the live picture lies on the earlier photo; null without one.</summary>
		private ImageShares.LiveMatch _liveMatch;
		private Size _sizeLiveMatch;
		private bool _isLooking;
		private bool _isGoodShown;
		private DateTime _dateTimeLooked;
		private int _countMet;
		///<summary>Once for each view: when the photo did not get into its slot, the person decides.</summary>
		private bool _isTakenByItself;
		private string _textHint="";
		///<summary>The photo that was taken by itself shows so long, with Again and Next.</summary>
		private const int MILLISECONDS_SHOWN=4000;
		///<summary>After Again nothing is taken by itself for so long, or the same photo would come back at once.</summary>
		private static readonly TimeSpan _timeSpanAfterAgain=TimeSpan.FromSeconds(2);
		private DateTime _dateTimeNotBefore;
		///<summary>A press that comes so soon after the photo was taken by itself was meant to take it.</summary>
		private static readonly TimeSpan _timeSpanPressOnItsWay=TimeSpan.FromSeconds(1);
		private DateTime _dateTimeHeld;
		///<summary>The photo that is shown with Again and Next; null while the live picture shows.</summary>
		private HeldPhoto _heldPhoto;
		///<summary>Where the photo lies meanwhile; null: with the unsaved photos (tests use a folder of their own).</summary>
		public string FolderHeld;
		///<summary>The photos on their way into the chart. It goes on when the session has ended.</summary>
		private readonly PhotoFiling _photoFiling;
		private long _docNumUntilFiled=DocNumWaiting;
		///<summary>What a person wants done with a photo that is still on its way: as soon as it is in the chart.</summary>
		private readonly Dictionary<PhotoShot,Action> _dictAfterFiled=new Dictionary<PhotoShot,Action>();
		///<summary>A person ended the session, which closes when the last photo is in the chart.</summary>
		private bool _isEndWaiting;
		///<summary>A photo is not in the chart, and the notice says so: it stays until somebody has had the time to read it.</summary>
		private bool _isAlertOfPhoto;
		private DateTime _dateTimeAlert;
		private System.Windows.Forms.Timer timerShown;
		private UI.Button butAgain;
		private UI.Button butNext;
		///<summary>Dark, as what is next: the two buttons stand on it, over any picture.</summary>
		private Panel panelShown;
		#endregion Fields

		///<summary>A photo that was taken by itself and is shown with Again and Next. It is filed by Next, when its time is over, or by whatever else is done; Again discards it, which needs no right, as nothing
		///was filed yet. Until then it lies on this computer, so that it is filed when the program stops in between.</summary>
		private sealed class HeldPhoto {
			public Bitmap Bitmap;
			public PhotoShotPlan Plan;
			public PhotoUnsaved PhotoUnsaved;
		}

		///<summary>Raised once when the session ends (End, Esc, a patient change, or the module closing it). The camera is released before.
		///</summary>
		public event EventHandler<CameraSessionEndedEventArgs> EventEnded;
		///<summary>A photo of the session that has ended is in the chart now, or could not be saved and is kept on this computer.</summary>
		public event EventHandler<ImagingCapture.Recovery.WaitingSettled> EventFiledLater;
		///<summary>F11: the module puts the session on the whole monitor, or back into the module (owner design C1).</summary>
		public event EventHandler EventFullScreenToggle;

		public ControlCameraSession(IPhotoStore store,Func<int,int> funcScale) {
			_store=store??throw new ArgumentNullException(nameof(store));
			_photoFiling=new PhotoFiling(store,WriteUnsaved);
			_photoFiling.Filed+=photoFiling_Filed;
			_funcScale=funcScale??(x => x);
			DoubleBuffered=true;
			BackColor=UiTheme.Surface;
			Font=UiTheme.FontBody;
			BuildControls();
		}

		#region Properties
		public Patient Patient => _patient;
		public Mount Mount => _mount;
		public PhotoSessionModel Model => _model;
		public bool IsEnded => _isEnded;
		public bool IsFrozen => _bitmapFrozen!=null;
		///<summary>Plays a click after each saved photo. A setting turns it off later (IMG-P4e).</summary>
		public bool IsClickOn { get; set; }=true;
		///<summary>Minutes without a photo or a key after which the camera is released (its light goes off). A setting later (IMG-P4e).</summary>
		public int MinutesIdle { get; set; }=10;
		public bool IsAsleep => _isAsleep;
		public bool IsRecording => _recorder!=null;
		///<summary>Shows stored tooth numbers in the office's numbering (Tooth.DisplayRange). Replaceable for pictures made without a database.
		///</summary>
		public Func<string,string> FuncDisplayTeeth { get; set; }=x => Tooth.DisplayRange(x);
		///<summary>Where the earlier photo of a view comes from; null: none is shown.</summary>
		public ImageShares.IEarlierPhotos EarlierPhotos { get; set; }
		///<summary>The module's, for the box, which draws itself by it.</summary>
		public void SetLayoutManager(LayoutManagerForms layoutManager) {
			checkEarlier.LayoutManager=layoutManager;
		}

		///<summary>The earlier photo of the view that is next, or null.</summary>
		public ImageShares.EarlierPhoto EarlierPhotoShown => _earlierPhotoOverlay.EarlierPhoto;
		#endregion Properties

		#region Methods - Start and End
		///<summary>Starts a session for the patient: filling mount's photo slots, or quick photos when mount is null (categoryDefNum: where they go).
		///Returns "" or why it cannot start (no photo slot). The camera opens after the control is shown.</summary>
		public string Start(Patient patient,Mount mount,long categoryDefNum) {
			if(patient==null || patient.PatNum==0) {
				return Lan.g(this,"Select a patient first.");
			}
			_patient=patient;
			_categoryDefNum=categoryDefNum;
			if(mount==null) {
				_model=PhotoSessionModel.CreateQuickPhotos();
			}
			else {
				PhotoMountState photoMountState=_store.GetMountState(mount.MountNum);
				if(photoMountState==null || photoMountState.ListSlots.Count==0) {
					return Lan.g(this,"This mount has no photo slots. Photos never go into an X-ray mount.");
				}
				_mount=photoMountState.Mount;
				_categoryDefNum=_mount.DocCategory;
				_model=new PhotoSessionModel(photoMountState.ListSlots,_mount.FlipOnAcquire);
			}
			labelBanner.Text=GetBannerText();
			labelTitle.Text=_mount==null ? Lan.g(this,"Quick photos") : _mount.Description;
			RefreshGuide();
			StartCamera(patient.PatNum);
			ODEvent.Fired+=ODEvent_Fired;
			VideoFiles.RecoverStale();//a recording left by a program that stopped goes to the unsaved photos
			return "";
		}

		///<summary>The same views as last time, one after the other, without a mount (docs/specs/share-images.md, section 7). listSlots: EarlierPhotosOfViews.ToSlots.</summary>
		public string StartViews(Patient patient,IReadOnlyList<PhotoSlot> listSlots,long categoryDefNum) {
			if(patient==null || patient.PatNum==0) {
				return Lan.g(this,"Select a patient first.");
			}
			_patient=patient;
			_categoryDefNum=categoryDefNum;
			_model=PhotoSessionModel.CreateViews(listSlots);
			_mountOfViews=new Mount { Description=Lan.g(this,"Same views as last time"),Width=listSlots.Max(x => x.Xpos+x.Width),Height=listSlots.Max(x => x.Ypos+x.Height) };
			labelBanner.Text=GetBannerText();
			labelTitle.Text=_mountOfViews.Description;
			RefreshGuide();
			StartCamera(patient.PatNum);
			ODEvent.Fired+=ODEvent_Fired;
			VideoFiles.RecoverStale();
			return "";
		}

		///<summary>UI-ORG-1 (docs/specs/ui-organization.md #31, U2; owner, 2026-12-02): a session for this computer's camera settings alone, from Setup >
		///Imaging > Camera: no patient, so nothing is saved; the live picture shows what the settings change, and the camera's button can be learned and
		///tested. A press or R says that nothing is saved here. The camera opens after the control is shown (OpenCamera), then Camera settings.</summary>
		public void StartSetup() {
			_isSetupOnly=true;
			_patient=null;
			_categoryDefNum=0;
			_model=PhotoSessionModel.CreateQuickPhotos();
			labelBanner.Text=Lan.g(this,"Camera setup on this computer")+"      "+DateTime.Today.ToShortDateString();
			labelTitle.Text=Lan.g(this,"Camera setup");
			RefreshGuide();
			StartCamera(0);
		}

		///<summary>Whether this is a session for the camera settings alone (StartSetup): nothing is saved.</summary>
		public bool IsSetupOnly => _isSetupOnly;

		private bool _isSetupOnly;

		private void StartCamera(long patNum) {
			LocalCaptureConfig localCaptureConfig=LocalCaptureConfig.Load();
			ApplySessionConfig(PhotoSessionConfig.Read(localCaptureConfig));
			_videoCaptureSession=new VideoCaptureSession(new DirectShowUvcBackend(),localCaptureConfig,patNum);
			_videoCaptureSession.FuncIsWindowEnabled=IsEnabledForCapture;
			_videoCaptureSession.FrameReady+=videoCaptureSession_FrameReady;
			_videoCaptureSession.CameraError+=videoCaptureSession_CameraError;
			_videoCaptureSession.TriggerPressed+=videoCaptureSession_TriggerPressed;
			_videoCaptureSession.LevelChanged+=videoCaptureSession_LevelChanged;
			ShowStatus(VideoStatusText.Starting());
			_dateTimeActivity=DateTime.Now;
			timerIdle.Start();
		}

		///<summary>UI-ORG-1: Setup > Imaging > Camera opens Camera settings once the camera is open, as the session's own Camera settings button does.
		///</summary>
		public void OpenSettingsForSetup() {
			OpenSettings();
		}

		///<summary>Opens the camera; call after the control is shown, so "Starting the camera" is painted first.</summary>
		public void OpenCamera() {
			RefreshCamera();
			Focus();
		}

		///<summary>End and Esc: the camera is released at once, and the session closes when its photos are in the chart, which it says. Pressed again it closes now, and they are saved all the same.</summary>
		private void EndByPerson() {
			if(_isEnded || _isLearnOpen || _isEndWaiting) {
				End();
				return;
			}
			EndHeld(isAgain:false);
			if(_photoFiling.Count==0) {
				End();
				return;
			}
			_isEndWaiting=true;
			ReleaseCamera();
			ShowEndWaiting();
		}

		private void ShowEndWaiting() {
			string count=_photoFiling.Count==1 ? Lan.g(this,"1 photo is still being saved.") : _photoFiling.Count+" "+Lan.g(this,"photos are still being saved.");
			if(!_isAlertOfPhoto) {
				ShowAlert(count+" "+Lan.g(this,"Then the session closes by itself. End closes it now; they are saved all the same."));
			}
		}

		///<summary>Ends the session now: releases the camera and raises EventEnded once. Photos that are still on their way are saved all the same (EventFiledLater).</summary>
		public void End(bool isPatientChange=false,bool isModuleLeft=false) {
			if(_isEnded) {
				return;
			}
			if(_isLearnOpen) {
				//Learn is using the camera under its own window: the session ends when it has closed
				_isEndPending=true;
				_isEndPendingPatientChange|=isPatientChange;
				_isEndPendingModuleLeft|=isModuleLeft;
				return;
			}
			EndHeld(isAgain:false);//nobody said Again
			_isEnded=true;
			ReleaseCamera();
			EventEnded?.Invoke(this,new CameraSessionEndedEventArgs {
				MountNum=_mount?.MountNum??0,
				DocNumLast=_docNumLast,
				CountSaved=_model?.CountSaved??0,
				CountShotsLeft=_model?.ListShots.Count??0,
				CountKept=_countKept,
				IsPatientChange=isPatientChange,
				IsModuleLeft=isModuleLeft,
			});
		}

		private void ReleaseCamera() {
			StopRecording();//the clip is completed and saved to the session's patient first (design section 4)
			timerIdle?.Stop();
			ODEvent.Fired-=ODEvent_Fired;
			VideoCaptureSession videoCaptureSession=_videoCaptureSession;
			_videoCaptureSession=null;
			if(videoCaptureSession!=null) {
				videoCaptureSession.Gate.BeginClosing();
				videoCaptureSession.FrameReady-=videoCaptureSession_FrameReady;
				videoCaptureSession.CameraError-=videoCaptureSession_CameraError;
				videoCaptureSession.TriggerPressed-=videoCaptureSession_TriggerPressed;
				videoCaptureSession.LevelChanged-=videoCaptureSession_LevelChanged;
				videoCaptureSession.Dispose();
			}
			if(!IsDisposed && pictureLive!=null) {
				SetLiveImage(null);
			}
		}

		protected override void Dispose(bool disposing) {
			if(disposing) {
				ReleaseCamera();
				foreach(Bitmap bitmap in _dictThumbs.Values) {
					bitmap.Dispose();
				}
				_dictThumbs.Clear();
				foreach(Bitmap bitmap in _listThumbsQuick) {
					bitmap.Dispose();
				}
				_listThumbsQuick.Clear();
				_listDocNumsQuick.Clear();
				_bitmapFrozen?.Dispose();
				_bitmapFrozen=null;
				_cancellationTokenSourceEarlier?.Cancel();
				_cancellationTokenSourceEarlier?.Dispose();
				_cancellationTokenSourceEarlier=null;
				_earlierPhotoOverlay.Dispose();
				timerFlash?.Dispose();
				timerIdle?.Dispose();
				timerRec?.Dispose();
				timerShown?.Dispose();
				_heldPhoto?.Bitmap.Dispose();//its file stays, and is filed by itself
				_heldPhoto=null;
				contextMenuShot?.Dispose();
			}
			base.Dispose(disposing);
		}
		#endregion Methods - Start and End

		#region Methods - Event Handlers
		///<summary>Space, the arrows and Esc work wherever the focus is inside the session.</summary>
		protected override bool ProcessCmdKey(ref Message msg,Keys keyData) {
			_dateTimeActivity=DateTime.Now;
			switch(keyData) {
				case Keys.F11:
					EventFullScreenToggle?.Invoke(this,EventArgs.Empty);
					return true;
				case Keys.R:
					if((msg.LParam.ToInt64() & 0x40000000)==0) {//a held R does not start and stop again
						RunCommand(LevelAction.Record);
					}
					return true;
				case Keys.P:
					if((msg.LParam.ToInt64() & 0x40000000)==0) {
						RunCommand(LevelAction.PauseRecording);
					}
					return true;
				case Keys.Space:
					//A held Space repeats: only the first press takes a photo, or one held key would fill the whole mount.
					if((msg.LParam.ToInt64() & 0x40000000)==0) {
						RequestCapture(CaptureRequestSource.SpaceInWindow,null);
					}
					return true;
				case Keys.Right:
					RunCommand(LevelAction.NextSlot);
					return true;
				case Keys.Left:
					RunCommand(LevelAction.PreviousSlot);
					return true;
				case Keys.Escape:
					if(IsFrozen) {
						Unfreeze();//Esc goes back to live first (design section 2); a button with EndSession does the same (RunCommand)
						return true;
					}
					EndByPerson();
					return true;
				case Keys.F:
					RunCommand(LevelAction.Freeze);
					return true;
				case Keys.T:
					RunCommand(LevelAction.PickTeeth);
					return true;
				case Keys.E:
					if(_isEarlierShown) {
						checkEarlier.Checked=!checkEarlier.Checked;
					}
					return true;
				case Keys.Control|Keys.Z:
					RunCommand(LevelAction.RetakeLast);
					return true;
			}
			return base.ProcessCmdKey(ref msg,keyData);
		}

		///<summary>Design 8.6: the session's commands, run by their key and by a camera button with that program action (CameraButtonAction), so
		///a button does exactly what its key does.</summary>
		private void RunCommand(LevelAction action) {
			switch(action) {
				case LevelAction.NextSlot:
					Skip(isForward:true);
					break;
				case LevelAction.PreviousSlot:
					Skip(isForward:false);
					break;
				case LevelAction.RetakeLast:
					RetakeLast();
					break;
				case LevelAction.Freeze:
					ToggleFreeze();
					break;
				case LevelAction.Record:
					ToggleRecording();
					break;
				case LevelAction.PauseRecording:
					TogglePause();
					break;
				case LevelAction.PickTeeth:
					PickTeethNext();
					break;
				case LevelAction.EndSession:
					if(IsFrozen) {
						Unfreeze();//Esc goes back to live first (design section 2)
						break;
					}
					EndByPerson();
					break;
			}
		}

		protected override void OnLayout(LayoutEventArgs e) {
			base.OnLayout(e);
			LayoutControls();
		}

		///<summary>ODEvent can be fired on any thread. A patient change closes the gate at once, so no photo is taken from here on, and ends the
		///session on the UI thread; photos already taken stay with the session's patient.</summary>
		private void ODEvent_Fired(ODEventArgs e) {
			VideoCaptureSession videoCaptureSession=_videoCaptureSession;
			if(videoCaptureSession==null || !videoCaptureSession.PatientBinding.IsPatientChange(e)) {
				return;
			}
			videoCaptureSession.Gate.BeginClosing();
			try {
				BeginInvoke((Action)(() => End(isPatientChange:true)));
			}
			catch(Exception ex) {
				ex.DoNothing();//already closing
			}
		}

		private void videoCaptureSession_FrameReady(object sender,EventArgs e) {
			if(Interlocked.Exchange(ref _isFramePosted,1)==1) {
				return;
			}
			try {
				BeginInvoke((Action)ShowNewFrame);
			}
			catch(Exception ex) {
				ex.DoNothing();//the handle is gone
				Interlocked.Exchange(ref _isFramePosted,0);
			}
		}

		private void videoCaptureSession_CameraError(object sender,UvcErrorEventArgs e) {
			try {
				BeginInvoke((Action)(() => HandleCameraError(sender,e)));
			}
			catch(Exception ex) {
				ex.DoNothing();
			}
		}

		private void videoCaptureSession_LevelChanged(object sender,LevelChangedEventArgs e) {
			_isPreviewPaused=e.IsPausePreviewActive;
			ShowStatus(_videoCaptureSession?.Status);
			//Design 8.6: a camera button with a program action runs its key's command. Setting actions are the camera session's; TakePhoto
			//comes as TriggerPressed.
			LevelAction? command=CameraButtonAction.GetCommand(e);
			if(command!=null && !_isEnded) {
				_dateTimeActivity=DateTime.Now;
				RunCommand(command.Value);
			}
		}

		private void videoCaptureSession_TriggerPressed(object sender,TriggerPressEventArgs e) {
			RequestCapture(CaptureRequestSource.Trigger,e.StillFrame);
		}

		private void butCapture_Click(object sender,EventArgs e) {
			RequestCapture(CaptureRequestSource.Button,null);
		}

		private void butStatusAction_Click(object sender,EventArgs e) {
			RefreshCamera();
		}

		private void panelMount_MouseClick(object sender,MouseEventArgs e) {
			_dateTimeActivity=DateTime.Now;
			if(_model==null) {
				return;
			}
			if(e.Button==MouseButtons.Right) {
				ShowShotMenu(e.Location);
				return;
			}
			int idx=panelMount.HitTestSlot(e.Location);
			if(idx<0) {
				return;
			}
			EndHeld(isAgain:false);
			if(!_model.SelectSlot(idx)) {
				ShowInfo(Lan.g(this,"That slot has a photo already."));
				return;
			}
			UnfreezeIfSlotChanged();
			ShowInfo("");
			RefreshGuide();
		}
		#endregion Methods - Event Handlers

		#region Methods - Capture
		///<summary>Takes the photo: the slot is planned first, then the camera's frame goes on its way into it (PhotoFiling), and the next one can be taken. The gate drops requests while a
		///photo is being taken, while the session ends, without a camera, and while the main window is disabled under another window.</summary>
		public void RequestCapture(CaptureRequestSource captureRequestSource,UvcFrame frameStill) {
			VideoCaptureSession videoCaptureSession=_videoCaptureSession;
			if(videoCaptureSession==null || _model==null || _isEnded) {
				return;
			}
			_dateTimeActivity=DateTime.Now;
			if(_heldPhoto!=null && captureRequestSource!=CaptureRequestSource.EarlierPhotoMet) {
				//The photo that the press meant was just taken by itself: another one would be the same view in the next place. Later the press says Next, as the button does.
				if(DateTime.Now-_dateTimeHeld>=_timeSpanPressOnItsWay) {
					EndHeld(isAgain:false);
				}
				return;
			}
			if(_isAsleep) {
				RefreshCamera();//one press wakes the camera; the next takes the photo
				return;
			}
			if(_isSetupOnly) {
				ShowInfo(Lan.g(this,"Camera setup: the press arrived. No photo is saved here."));//UI-ORG-1: testing the button saves nothing
				return;
			}
			PhotoShotPlan photoShotPlan=_model.PlanShot();
			if(photoShotPlan==null) {
				ShowInfo(Lan.g(this,"Every slot is filled. End the session (Esc)."));
				return;
			}
			if(_photoSessionConfig.IsFreezeFirst && !IsFrozen) {
				ToggleFreeze(frameStill);//this computer freezes first (decision C2's setting): the next press saves the frozen picture
				return;
			}
			bool isFrozen=IsFrozen;
			CaptureStart captureStart=isFrozen ? videoCaptureSession.BeginCaptureFrozen(captureRequestSource,_bitmapFrozen)
				: videoCaptureSession.BeginCapture(captureRequestSource,frameStill);
			if(!captureStart.IsAccepted) {
				ShowInfo(Lan.g(this,CaptureGate.GetDropText(captureStart.DropReason)));
				return;
			}
			try {
				photoShotPlan.MountNum=_mount?.MountNum??0;
				photoShotPlan.ViewOfDocNum=_earlierPhotoOverlay.EarlierPhoto?.DocNum??0;
				if(captureRequestSource==CaptureRequestSource.EarlierPhotoMet && Hold(captureStart.Bitmap,photoShotPlan)) {
					return;
				}
				SaveShot(captureStart.Bitmap,photoShotPlan,isFrozen);
			}
			finally {
				videoCaptureSession.EndCapture(captureStart);
			}
		}

		private string TextRetaken => _mount==null ? Lan.g(this,"The new photo is taken; the one before is kept in the chart.") : Lan.g(this,"The new photo is in the mount; the one before is kept in the chart.");

		///<summary>The photo counts as taken, and goes into the chart behind the screen: the camera is ready for the next one, however long the server takes. photoUnsavedHeld: it lies on this computer already
		///(Hold).</summary>
		private void SaveShot(Bitmap bitmap,PhotoShotPlan photoShotPlan,bool isFrozen,PhotoUnsaved photoUnsavedHeld=null) {
			if(photoShotPlan.CaptureKey==Guid.Empty) {
				photoShotPlan.CaptureKey=Guid.NewGuid();
			}
			if(photoShotPlan.DateTimeTaken.Year<1880) {
				photoShotPlan.DateTimeTaken=DateTime.Now;//not when its turn has come
			}
			_docNumUntilFiled--;
			_photoFiling.Add(new PhotoToFile { Bitmap=new Bitmap(bitmap),Plan=photoShotPlan,PatNum=_patient.PatNum,CategoryDefNum=_categoryDefNum,DocNumUntilFiled=_docNumUntilFiled,
				PhotoUnsaved=photoUnsavedHeld??MakeUnsaved(photoShotPlan,"The program stopped while this photo was being saved.",isWaiting:true) });
			_model.MarkSaved(photoShotPlan,_docNumUntilFiled);
			_docNumUndoable=_docNumUntilFiled;
			AddThumb(photoShotPlan,bitmap,_docNumUntilFiled);
			if(isFrozen) {
				Unfreeze();
			}
			if(photoUnsavedHeld==null) {
				Flash();//else it did when it was taken
			}
			if(_isAlertOfPhoto && DateTime.Now-_dateTimeAlert>_timeSpanAlertRead) {
				_isAlertOfPhoto=false;
			}
			if(!_isAlertOfPhoto) {
				ShowAlert("");
			}
			ShowInfo(Lan.g(this,"Saving")+(photoShotPlan.GuideLabel!="" ? ": "+photoShotPlan.GuideLabel : "..."));
			RefreshGuide();
		}

		private static readonly TimeSpan _timeSpanAlertRead=TimeSpan.FromSeconds(5);

		///<summary>A photo is in the chart, or is not: in the order in which they were taken, seconds later when the server is slow.</summary>
		private void photoFiling_Filed(object sender,PhotoToFile photoToFile) {
			PhotoSaveResult photoSaveResult=photoToFile.Result;
			if(_isEnded || IsDisposed) {
				if(!photoSaveResult.IsWaiting) {
					EventFiledLater?.Invoke(this,new ImagingCapture.Recovery.WaitingSettled { CaptureKey=photoToFile.Plan.CaptureKey,PatNum=photoToFile.PatNum,MountNum=photoToFile.Plan.MountNum,
						IsFiled=photoSaveResult.Document!=null,Error=photoSaveResult.Error });
				}
				return;
			}
			PhotoShot shot=_model.ListShots.FirstOrDefault(x => x.DocNum==photoToFile.DocNumUntilFiled);
			Action actionAfter=null;
			if(shot!=null && _dictAfterFiled.TryGetValue(shot,out actionAfter)) {
				_dictAfterFiled.Remove(shot);
			}
			string label=photoToFile.Plan.GuideLabel;
			bool isInChart=false;
			if(photoSaveResult.Document!=null) {
				_docNumLast=photoSaveResult.Document.DocNum;
				isInChart=photoSaveResult.IsPlaced;
			}
			if(isInChart || photoSaveResult.IsWaiting) {//what waits is saved by itself later, so its slot is done
				SetDocNum(shot,photoToFile.DocNumUntilFiled,isInChart ? photoSaveResult.Document.DocNum : DocNumWaiting);
			}
			else if(shot!=null) {//its slot is empty again, and who has gone on stays there
				RemoveThumb(shot);
				_model.TakeBack(shot);
				if(_docNumUndoable==photoToFile.DocNumUntilFiled) {
					_docNumUndoable=0;
				}
			}
			if(isInChart) {
				ShowInfo(_hashSetRetaken.Remove(photoToFile.Plan.IdxSlot) ? TextRetaken : (label!="" ? Lan.g(this,"Saved")+": "+label : Lan.g(this,"Photo saved")));
				if(photoSaveResult.Error!="") {
					ShowAlertOfPhoto(label,photoSaveResult.Error);//in its slot, but without the teeth or the rotation of the plan
				}
			}
			else if(photoSaveResult.Document!=null) {
				ShowAlertOfPhoto(label,photoSaveResult.Error);//in the chart, but unmounted: the slot is still empty, and the photo can be taken again
			}
			else if(!photoToFile.IsKept) {
				ShowAlertOfPhoto(label,photoSaveResult.Error+" "+Lan.g(this,"It could not be kept on this computer either")+": "+photoToFile.ErrorKeeping);
			}
			else if(photoSaveResult.IsWaiting) {
				ShowAlertOfPhoto("",TextWaiting);
			}
			else {
				_countKept++;
				ShowAlertOfPhoto(label,Lan.g(this,"Photo could not be saved. It is kept on this computer; Camera, Unsaved photos files it later.")+"\r\n"+photoSaveResult.Error);
			}
			RefreshGuide();
			if(isInChart && actionAfter!=null && !_isEndWaiting) {
				actionAfter();
			}
			if(!_isEndWaiting) {
				return;
			}
			if(_photoFiling.Count>0) {
				ShowEndWaiting();
			}
			else if(!_isAlertOfPhoto) {
				End();
			}//else the notice is read first, and End closes
		}

		///<summary>The photo that is in the chart now, or waits for the server, wherever the session has it.</summary>
		private void SetDocNum(PhotoShot shot,long docNumOld,long docNum) {
			if(shot!=null) {
				shot.DocNum=docNum;
			}
			for(int i=0;i<_listDocNumsQuick.Count;i++) {
				if(_listDocNumsQuick[i]==docNumOld) {
					_listDocNumsQuick[i]=docNum;
				}
			}
			if(_docNumUndoable==docNumOld) {
				_docNumUndoable=docNum>0 ? docNum : 0;
			}
		}

		///<summary>About a photo, which may not be the last one any more: so with the name of its view.</summary>
		private void ShowAlertOfPhoto(string label,string text) {
			_isAlertOfPhoto=true;
			_dateTimeAlert=DateTime.Now;
			ShowAlert((label=="" ? "" : label+": ")+text);
		}

		///<summary>True for a photo that is still on its way into the chart: action follows as soon as it is there.</summary>
		private bool IsStillFiling(PhotoShot shot,Action action) {
			if(shot.DocNum>=DocNumWaiting) {
				return false;
			}
			_dictAfterFiled[shot]=action;
			ShowInfo(Lan.g(this,"One moment: this photo is still being saved."));
			return true;
		}

		private void Skip(bool isForward) {
			_dateTimeActivity=DateTime.Now;
			if(_heldPhoto!=null && isForward) {
				EndHeld(isAgain:false);//Right is Next here: it goes on by one view, not by two
				return;
			}
			EndHeld(isAgain:false);
			if(_model==null || _model.IsQuickPhotos) {
				return;
			}
			bool isMoved=isForward ? _model.SkipForward() : _model.SkipBack();
			if(isMoved) {
				UnfreezeIfSlotChanged();
			}
			ShowInfo(isMoved ? "" : Lan.g(this,"No other empty slot."));
			RefreshGuide();
		}

		///<summary>The quick photos' small pictures: the newest 12.</summary>
		private void AddQuickThumb(Bitmap bitmapThumb,long docNum) {
			_listThumbsQuick.Add(bitmapThumb);
			_listDocNumsQuick.Add(docNum);
			while(_listThumbsQuick.Count>12) {
				_listThumbsQuick[0].Dispose();
				_listThumbsQuick.RemoveAt(0);
				_listDocNumsQuick.RemoveAt(0);
			}
		}

		///<summary>A small copy of the saved photo as it will show: flipped for a mirror shot and rotated as the slot says.</summary>
		private void AddThumb(PhotoShotPlan photoShotPlan,Bitmap bitmap,long docNum) {
			Bitmap bitmapThumb=MakeThumb(bitmap,photoShotPlan.IsFlipped,photoShotPlan.DegreesRotated,_funcScale(160));
			if(bitmapThumb==null) {
				return;
			}
			if(photoShotPlan.SlotNum==0) {
				AddQuickThumb(bitmapThumb,docNum);
				return;
			}
			if(_dictThumbs.TryGetValue(photoShotPlan.SlotNum,out Bitmap bitmapOld)) {
				bitmapOld.Dispose();
			}
			_dictThumbs[photoShotPlan.SlotNum]=bitmapThumb;
		}

		///<summary>A copy no wider or taller than sizeMax, flipped and rotated. Null when the copy cannot be made.</summary>
		public static Bitmap MakeThumb(Bitmap bitmap,bool isFlipped,int degreesRotated,int sizeMax) {
			if(bitmap==null || bitmap.Width<1 || bitmap.Height<1) {
				return null;
			}
			try {
				float scale=Math.Min(1f,Math.Min((float)sizeMax/bitmap.Width,(float)sizeMax/bitmap.Height));
				Bitmap bitmapThumb=new Bitmap(Math.Max(1,(int)(bitmap.Width*scale)),Math.Max(1,(int)(bitmap.Height*scale)));
				using(Graphics g=Graphics.FromImage(bitmapThumb)) {
					g.InterpolationMode=InterpolationMode.HighQualityBilinear;
					g.DrawImage(bitmap,0,0,bitmapThumb.Width,bitmapThumb.Height);
				}
				if(isFlipped) {
					bitmapThumb.RotateFlip(RotateFlipType.RotateNoneFlipX);
				}
				switch(((degreesRotated%360)+360)%360) {
					case 90:
						bitmapThumb.RotateFlip(RotateFlipType.Rotate90FlipNone);
						break;
					case 180:
						bitmapThumb.RotateFlip(RotateFlipType.Rotate180FlipNone);
						break;
					case 270:
						bitmapThumb.RotateFlip(RotateFlipType.Rotate270FlipNone);
						break;
				}
				return bitmapThumb;
			}
			catch(Exception ex) {
				ex.DoNothing();//out of memory for a thumbnail: the photo is saved anyway
				return null;
			}
		}
		#endregion Methods - Capture

		#region Methods - Settings (IMG-P4e)
		private void ApplySessionConfig(PhotoSessionConfig photoSessionConfig) {
			_photoSessionConfig=photoSessionConfig??new PhotoSessionConfig();
			IsClickOn=_photoSessionConfig.IsClickOn;
			MinutesIdle=_photoSessionConfig.MinutesIdle;
		}

		///<summary>Camera settings (design section 5): the window shows this computer's settings with the session's open camera; after OK they are
		///applied here and logged under Setup. Not while recording.</summary>
		private void OpenSettings() {
			_dateTimeActivity=DateTime.Now;
			VideoCaptureSession videoCaptureSession=_videoCaptureSession;
			if(videoCaptureSession==null || _isEnded) {
				return;
			}
			if(IsRecording) {
				ShowInfo(Lan.g(this,"Stop the recording first."));
				return;
			}
			if(_isAsleep) {
				RefreshCamera();//the settings need the camera open (its sizes and still pin); a released camera wakes
			}
			Unfreeze();
			IFrameSource frameSource=videoCaptureSession.FrameSource;
			long categoryDefNum=0;
			try {
				categoryDefNum=PrefC.GetLong(PrefName.VideoImageCategoryDefault);
			}
			catch(Exception ex) {
				ex.DoNothing();
			}
			PhotoSessionConfig photoSessionConfigOld=_photoSessionConfig.Copy();
			using FormCameraSettings formCameraSettings=new FormCameraSettings(videoCaptureSession.Devices,videoCaptureSession.Device,frameSource?.Modes,
				frameSource!=null && frameSource.HasStillPin,videoCaptureSession.CameraConfig,photoSessionConfigOld,videoCaptureSession.GetTriggerNotes(),
				categoryDefNum,videoCaptureSession.IsStreaming ? (Func<CaptureLearnMode,List<string>>)OpenLearn : null,
				videoCaptureSession.IsStreaming ? (Action)OpenPictureSettings : null);
			if(formCameraSettings.ShowDialog()!=DialogResult.OK || _videoCaptureSession==null) {
				return;
			}
			ApplySettings(formCameraSettings,photoSessionConfigOld,categoryDefNum);
		}

		private void ApplySettings(FormCameraSettings formCameraSettings,PhotoSessionConfig photoSessionConfigOld,long categoryDefNumOld) {
			VideoCaptureSession videoCaptureSession=_videoCaptureSession;
			List<string> listChanges=new List<string>();
			List<string> listChanged=new List<string>();//the same for the OpenPMS API, which is told what was changed and not to what
			List<string> listErrors=new List<string>();
			string error;
			string warning;
			bool isCameraFailed=false;
			if(formCameraSettings.DeviceSelected!=null && !formCameraSettings.DeviceSelected.IsSameDevice(videoCaptureSession.Device)) {
				VideoStatus videoStatus=videoCaptureSession.SelectDevice(formCameraSettings.DeviceSelected,out error,out warning);
				_isPreviewPaused=false;
				ShowStatus(videoStatus);
				if(error!="" || !videoStatus.IsStreaming) {
					isCameraFailed=true;//the camera's own settings are not saved for a camera that did not open
					listErrors.Add(error!="" ? error : Lan.g(this,"The camera did not open."));
				}
				else {
					listChanges.Add("Camera: "+formCameraSettings.DeviceSelected.FriendlyName);
					listChanged.Add("Camera");
				}
				if(warning!="") {
					listErrors.Add(warning);
				}
			}
			UvcMode modeSelected=formCameraSettings.ModeSelected;
			bool isModeChanged=formCameraSettings.IsModeChanged;
			CameraConfig cameraConfigOld=videoCaptureSession.CameraConfig;
			if(!isCameraFailed && (isModeChanged || cameraConfigOld.PhotoSource!=formCameraSettings.PhotoSource
				|| cameraConfigOld.MainWindowSpace!=formCameraSettings.IsMainWindowSpace))
			{
				bool isSaved=videoCaptureSession.SaveSettings(x => {
					if(isModeChanged) {
						ResolutionChoice.Apply(x,modeSelected);//null: Automatic
					}
					x.PhotoSource=formCameraSettings.PhotoSource;
					x.MainWindowSpace=formCameraSettings.IsMainWindowSpace;
				},out error,out warning);
				if(!isSaved) {
					listErrors.Add(error);
				}
				else {
					if(warning!="") {
						listErrors.Add(warning);//saved to this user's file, which the computer's file overrides
					}
					if(isModeChanged) {
						listChanges.Add("Picture size: "+(modeSelected==null ? "Automatic" : modeSelected.ToString()));
						listChanged.Add("PictureSize");
					}
					if(cameraConfigOld.PhotoSource!=formCameraSettings.PhotoSource) {
						listChanges.Add("Photos from: "+formCameraSettings.PhotoSource);
						listChanged.Add("PhotoSource");
					}
					if(cameraConfigOld.MainWindowSpace!=formCameraSettings.IsMainWindowSpace) {
						listChanges.Add("Space in the main window: "+(formCameraSettings.IsMainWindowSpace ? "on" : "off"));
						listChanged.Add("MainWindowSpace");
					}
					Cursor=Cursors.WaitCursor;
					try {
						VideoStatus videoStatusApplied=videoCaptureSession.ApplySettings();//reopens the camera when the picture size or the still choice changed
						_isPreviewPaused=false;//the triggers restarted: a held pause level is read again
						ShowStatus(videoStatusApplied);
					}
					finally {
						Cursor=Cursors.Default;
					}
				}
			}
			string changesSession=PhotoSessionConfig.DescribeChanges(photoSessionConfigOld,formCameraSettings.PhotoSessionConfigNew);
			if(changesSession!="") {
				if(formCameraSettings.PhotoSessionConfigNew.Write(videoCaptureSession.LocalCaptureConfig,out error)) {
					ApplySessionConfig(formCameraSettings.PhotoSessionConfigNew);
					listChanges.Add(changesSession);
					listChanged.Add("PhotoSession");
				}
				else {
					listErrors.Add(error);
				}
			}
			bool isCategorySaved=false;
			if(formCameraSettings.CategoryDefNum!=categoryDefNumOld) {
				try {
					if(!PrefsL.TrySave(() => Prefs.UpdateLong(PrefName.VideoImageCategoryDefault,formCameraSettings.CategoryDefNum))) {
						throw new ApplicationException(Lan.g(this,"The camera photo category was not changed."));
					}
					DataValid.SetInvalid(InvalidType.Prefs);
					isCategorySaved=true;
					if(!PrefsL.IsOn()) {//else the OpenPMS API writes its line
						string categoryName=formCameraSettings.CategoryDefNum==0 ? "not set"
							: Defs.GetName(DefCat.ImageCats,formCameraSettings.CategoryDefNum);
						listChanges.Add("Camera photo category: "+categoryName);
					}
					if(_mount==null && formCameraSettings.CategoryDefNum>0) {
						_categoryDefNum=formCameraSettings.CategoryDefNum;//this quick-photo session saves there from now on
					}
				}
				catch(Exception ex) {
					listErrors.Add(ex.Message);
				}
			}
			if(listChanges.Count>0) {
				try {
					OpenPmsDentalBusiness.Api.SecurityArea.AuditTrailLines.Enter(new OpenPmsDentalBusiness.Api.ApiAuditLine { Kind="CameraSettingsChanged",Changed=listChanged },
						() => SecurityLogs.MakeLogEntry(EnumPermType.Setup,0,"Camera settings changed on "+Environment.MachineName+": "+string.Join("; ",listChanges)));
				}
				catch(Exception ex) {
					ex.DoNothing();//the settings are saved; the log entry is missing
				}
			}
			labelCamera.Text=GetCameraText();
			RefreshGuide();
			if(listErrors.Count>0) {
				ShowAlert(Lan.g(this,"Some settings could not be saved")+": "+string.Join(" ",listErrors));
				return;
			}
			ShowInfo(listChanges.Count>0 || isCategorySaved ? Lan.g(this,"Camera settings saved.") : "");
		}

		///<summary>Design 8.7: the camera's picture settings on the session's camera, live; Save keeps them in capture.ini [Camera.Settings], which
		///the session applies each time the camera opens. Needs Setup, as the other camera settings.</summary>
		private void OpenPictureSettings() {
			VideoCaptureSession videoCaptureSession=_videoCaptureSession;
			IFrameSource frameSource=videoCaptureSession?.FrameSource;
			if(videoCaptureSession==null || !videoCaptureSession.IsStreaming || frameSource==null) {
				return;
			}
			if(!Security.IsAuthorized(EnumPermType.Setup)) {
				return;
			}
			CameraSettingsModel cameraSettingsModel=new CameraSettingsModel(frameSource,videoCaptureSession.LocalCaptureConfig,videoCaptureSession.CameraConfig,
				videoCaptureSession.Device?.FriendlyName??"",Environment.MachineName,new OdCaptureSettingsStore(),line => videoCaptureSession.ActionLog?.Invoke(line));
			FrmCameraSettingsControls frmCameraSettingsControls=new FrmCameraSettingsControls(cameraSettingsModel);
			frmCameraSettingsControls.ShowDialog();
		}

		///<summary>Learn or test the camera's button on the session's camera (as the Video window does): the triggers stop while it is open and the
		///camera is reopened with its still pin when needed.</summary>
		private List<string> OpenLearn(CaptureLearnMode captureLearnMode) {
			VideoCaptureSession videoCaptureSession=_videoCaptureSession;
			if(videoCaptureSession==null || !videoCaptureSession.IsStreaming) {
				return null;
			}
			if(captureLearnMode==CaptureLearnMode.Learn && !Security.IsAuthorized(EnumPermType.Setup)) {
				return null;//Learn saves the camera's button settings at once: Setup, as the other camera settings
			}
			bool isSaved=false;
			_isLearnOpen=true;
			_isPreviewPaused=false;
			try {
				VideoStatus videoStatus;
				Cursor=Cursors.WaitCursor;
				try {
					videoStatus=videoCaptureSession.PrepareForLearn();
				}
				finally {
					Cursor=Cursors.Default;
				}
				ShowStatus(videoStatus);
				IFrameSource frameSource=videoCaptureSession.FrameSource;
				if(!videoStatus.IsStreaming || frameSource==null) {
					return null;
				}
				FrmCaptureLearn frmCaptureLearn=new FrmCaptureLearn(frameSource,videoCaptureSession.LocalCaptureConfig,
					captureLearnMode);
				frmCaptureLearn.ShowDialog();
				isSaved=captureLearnMode==CaptureLearnMode.Learn && frmCaptureLearn.IsDialogOK && frmCaptureLearn.CameraConfigSaved!=null;
			}
			finally {
				_isLearnOpen=false;
				FinishLearn(isSaved);
			}
			if(isSaved) {
				try {
					OpenPmsDentalBusiness.Api.SecurityArea.AuditTrailLines.Enter(new OpenPmsDentalBusiness.Api.ApiAuditLine { Kind="CameraButtonLearned" },
						() => SecurityLogs.MakeLogEntry(EnumPermType.Setup,0,"Camera button learned on "+Environment.MachineName+": "
							+string.Join(" ",_videoCaptureSession?.GetTriggerNotes()??new List<string>())));
				}
				catch(Exception ex) {
					ex.DoNothing();
				}
			}
			return _videoCaptureSession?.GetTriggerNotes();
		}

		private void FinishLearn(bool isSaved) {
			if(IsDisposed || _videoCaptureSession==null) {
				return;
			}
			if(_isEndPending) {
				_isEndPending=false;
				End(_isEndPendingPatientChange,_isEndPendingModuleLeft);//asked for while Learn had the camera
				return;
			}
			if(_uvcErrorEventArgsPending!=null) {
				object senderError=_senderErrorPending;
				UvcErrorEventArgs uvcErrorEventArgs=_uvcErrorEventArgsPending;
				_senderErrorPending=null;
				_uvcErrorEventArgsPending=null;
				HandleCameraError(senderError,uvcErrorEventArgs);
			}
			Cursor=Cursors.WaitCursor;
			try {
				ShowStatus(_videoCaptureSession.FinishLearn(isSaved));
			}
			finally {
				Cursor=Cursors.Default;
			}
			labelCamera.Text=GetCameraText();
		}
		#endregion Methods - Settings (IMG-P4e)

		#region Methods - Video recording (IMG-P4c)
		///<summary>R: starts or stops a recording. Needs the live picture and 2 GB free on this computer.</summary>
		private void ToggleRecording() {
			_dateTimeActivity=DateTime.Now;
			if(IsRecording) {
				StopRecording();
				return;
			}
			if(_isSetupOnly) {
				ShowInfo(Lan.g(this,"Camera setup: no video is recorded here."));//UI-ORG-1
				return;
			}
			if(_isAsleep || _videoCaptureSession==null || !_videoCaptureSession.IsStreaming || _videoCaptureSession.FrameSource==null) {
				ShowInfo(Lan.g(this,"Recording needs the live picture."));
				return;
			}
			if(!VideoFiles.IsEnoughSpace(VideoFiles.GetBytesFree(VideoFiles.GetRecordingFolder()??""))) {
				ShowAlert(Lan.g(this,"Video is off until there is at least 2 GB free on this computer. Photos still work."));
				return;
			}
			PhotoUnsaved photoUnsaved=new PhotoUnsaved {
				PatNum=_patient.PatNum,
				PatientName=_patient.GetNameLF(),
				MountNum=_mount?.MountNum??0,
				Slot=PhotoSessionModel.VideoLabel,
				ToothNumbers=_model.GetTeethNext(),
				CategoryDefNum=_categoryDefNum,
				DateTimeTaken=DateTime.Now,
				Reason="Recording",
				CaptureKey=Guid.NewGuid(),
				TakenByUserNum=Security.CurUser?.UserNum??0,
			};
			_captureKeyRecording=photoUnsaved.CaptureKey;
			string error;
			string path=VideoFiles.BeginRecordingFile(photoUnsaved,out error);
			if(path==null) {
				ShowAlert(Lan.g(this,"The video could not be started")+": "+error);
				return;
			}
			double framesPerSecond=_videoCaptureSession.ModeChoice?.Mode?.MaxFramesPerSecond??30;
			VideoRecorder recorder=new VideoRecorder((width,height) => Mp4Writer.Create(path,width,height,framesPerSecond),framesPerSecond,
				_photoSessionConfig.VideoLimitSeconds);
			recorder.Start();
			_recorder=recorder;
			_pathRecording=path;
			_dateTimeRecordingStarted=photoUnsaved.DateTimeTaken;
			_teethRecording=photoUnsaved.ToothNumbers;
			_frameSourceRecording=_videoCaptureSession.FrameSource;
			_frameSourceRecording.FrameTap=recorder.OfferFrame;
			timerRec.Start();
			ShowAlert("");
			ShowInfo(Lan.g(this,"Recording. R stops, P pauses, Space still takes a photo."));
			RefreshRecording();
		}

		private void TogglePause() {
			_dateTimeActivity=DateTime.Now;
			VideoRecorder recorder=_recorder;
			if(recorder==null) {
				return;
			}
			if(recorder.IsPaused) {
				recorder.Resume();
			}
			else {
				recorder.Pause();
			}
			RefreshRecording();
		}

		///<summary>Stops the recording, completes the file and imports it into the session patient's images (unmounted, with the teeth and the
		///time it started). When the import fails the file is kept on this computer for Camera, Unsaved photos. Safe to call when not
		///recording.</summary>
		private void StopRecording() {
			VideoRecorder recorder=_recorder;
			if(recorder==null) {
				return;
			}
			_recorder=null;
			timerRec?.Stop();
			if(_frameSourceRecording!=null) {
				_frameSourceRecording.FrameTap=null;
				_frameSourceRecording=null;
			}
			VideoRecordingResult result;
			Cursor cursorOld=Cursor.Current;
			Cursor.Current=Cursors.WaitCursor;
			try {
				result=recorder.Stop();
			}
			finally {
				recorder.Dispose();
				Cursor.Current=cursorOld;
			}
			if(IsDisposed) {
				return;
			}
			RefreshRecording();
			if(result.IsTimedOut) {
				//the file may still be open: it is not imported now; the next session moves it to the unsaved photos
				ShowAlert(Lan.g(this,"The video is still being finished. It will be under Camera, Unsaved photos after the next camera session starts."));
				return;
			}
			if(result.FramesWritten==0) {
				VideoFiles.Delete(_pathRecording);
				ShowInfo(Lan.g(this,"Nothing was recorded.")+(result.Error=="" ? "" : " "+result.Error));
				return;
			}
			string error;
			Document document=VideoFiles.Import(_store,_pathRecording,_patient.PatNum,_categoryDefNum,_teethRecording,_dateTimeRecordingStarted,
				result.Duration,out error,out bool isWaiting,_captureKeyRecording);
			if(document==null) {
				string errorMove;
				string pathKept=VideoFiles.MoveToUnsaved(_pathRecording,error,out errorMove,duration:result.Duration,isWaiting:isWaiting);
				if(pathKept==null) {
					ShowAlert(error+" "+Lan.g(this,"The file stays in")+" "+_pathRecording+": "+errorMove);
					return;
				}
				if(isWaiting) {
					ShowAlert(TextWaiting);
					return;
				}
				_countKept++;
				ShowAlert(Lan.g(this,"Video could not be saved. It is kept on this computer; Camera, Unsaved photos files it later.")+"\r\n"+error);
				return;
			}
			VideoFiles.Delete(_pathRecording);
			_docNumLast=document.DocNum;
			_model.AddVideo(document.DocNum);
			if(result.FrameFirst!=null) {
				//IMG-P4d: the tree's picture of the video, its first frame with a play mark and its length
				try {
					string patFolder=ImageStore.GetPatientFolder(_patient,ImageStore.GetPreferredAtoZpath());
					using(Bitmap bitmapFrame=result.FrameFirst.ToBitmap()) {
						VideoMedia.SaveThumbnail(document,patFolder,bitmapFrame,(int)result.Duration.TotalMilliseconds);
					}
				}
				catch(Exception ex) {
					ex.DoNothing();//the player saves it when the video is first shown
				}
			}
			if(_model.IsQuickPhotos && result.FrameFirst!=null) {
				using(Bitmap bitmapFirst=result.FrameFirst.ToBitmap()) {
					Bitmap bitmapThumb=MakeThumb(bitmapFirst,false,0,_funcScale(160));
					if(bitmapThumb!=null) {
						MarkAsVideo(bitmapThumb);
						AddQuickThumb(bitmapThumb,document.DocNum);
					}
				}
			}
			string text=Lan.g(this,"Video saved")+" ("+VideoFiles.FormatDuration(result.Duration)+")";
			if(result.IsLimitReached) {
				text+=". "+Lan.g(this,"It stopped at the limit of")+" "+VideoFiles.FormatDuration(TimeSpan.FromSeconds(recorder.LimitSeconds))+".";
			}
			if(result.FramesDropped>0) {
				text+=" "+result.FramesDropped+" "+Lan.g(this,"frames left out (the computer was busy).");
			}
			ShowInfo(text);
			if(error!="" || result.Error!="") {
				ShowAlert((error+" "+result.Error).Trim());
			}
			Flash();
			RefreshGuide();
		}

		///<summary>A play mark on a video's small picture.</summary>
		private static void MarkAsVideo(Bitmap bitmap) {
			using(Graphics g=Graphics.FromImage(bitmap)) {
				g.SmoothingMode=SmoothingMode.AntiAlias;
				int size=Math.Max(10,Math.Min(bitmap.Width,bitmap.Height)/3);
				Point pointCenter=new Point(bitmap.Width/2,bitmap.Height/2);
				using(Brush brushBack=new SolidBrush(Color.FromArgb(160,0,0,0))) {
					g.FillEllipse(brushBack,pointCenter.X-size/2,pointCenter.Y-size/2,size,size);
				}
				Point[] arrayPoints={ new Point(pointCenter.X-size/6,pointCenter.Y-size/4),new Point(pointCenter.X-size/6,pointCenter.Y+size/4),
					new Point(pointCenter.X+size/4,pointCenter.Y) };
				g.FillPolygon(Brushes.White,arrayPoints);
			}
		}

		private void timerRec_Tick(object sender,EventArgs e) {
			VideoRecorder recorder=_recorder;
			if(recorder==null) {
				timerRec.Stop();
				return;
			}
			_dateTimeActivity=DateTime.Now;//recording is activity
			if(recorder.IsLimitReached || recorder.IsFailed) {
				StopRecording();//a failed writer (no encoder, disk full) ends it at once and says why
				return;
			}
			RefreshRecording();
		}

		///<summary>The red REC line over the live picture and the Record button's text.</summary>
		private void RefreshRecording() {
			if(labelRec==null) {
				return;
			}
			VideoRecorder recorder=_recorder;
			butRecord.Text=recorder==null ? Lan.g(this,"Record (R)") : Lan.g(this,"Stop recording (R)");
			if(recorder==null) {
				labelRec.Visible=false;
				LayoutControls();
				return;
			}
			string limit=VideoFiles.FormatDuration(TimeSpan.FromSeconds(recorder.LimitSeconds));
			string text=(recorder.IsPaused ? Lan.g(this,"PAUSED") : "\u25CF "+Lan.g(this,"REC"))+" "+VideoFiles.FormatDuration(recorder.Elapsed)+" / "+limit;
			if(recorder.IsNearLimit && !recorder.IsPaused) {
				text+="  "+Lan.g(this,"stops at")+" "+limit;
			}
			labelRec.Text=text;
			labelRec.Visible=true;
			LayoutControls();
		}
		#endregion Methods - Video recording (IMG-P4c)

		private PhotoUnsaved MakeUnsaved(PhotoShotPlan photoShotPlan,string reason,bool isWaiting) {
			return new PhotoUnsaved {
				PatNum=_patient.PatNum,
				PatientName=_patient.GetNameLF(),
				MountNum=_mount?.MountNum??0,
				MountItemNum=photoShotPlan.MountItemNum,
				ViewOfDocNum=photoShotPlan.ViewOfDocNum,
				Slot=photoShotPlan.GuideLabel,
				IsFlipped=photoShotPlan.IsFlipped,
				DegreesRotated=photoShotPlan.DegreesRotated,
				ToothNumbers=photoShotPlan.ToothNumbers,
				CategoryDefNum=_categoryDefNum,
				DateTimeTaken=DateTime.Now,
				Reason=reason,
				CaptureKey=photoShotPlan.CaptureKey,
				TakenByUserNum=Security.CurUser?.UserNum??0,
				IsWaiting=isWaiting,
			};
		}

		#region Methods - Unsaved photos and idle release
		///<summary>Onto this computer (PhotoQuarantine): a photo lies there until it is in the chart. One whose save failed stays, for Camera, Unsaved photos.</summary>
		private (string,string) WriteUnsaved(Bitmap bitmap,PhotoUnsaved photoUnsaved) {
			string error;
			string path=FolderHeld==null ? PhotoQuarantine.Write(bitmap,photoUnsaved,out error) : PhotoQuarantine.WriteToFolder(FolderHeld,bitmap,photoUnsaved,out error);
			return (path,error);
		}

		///<summary>MA-ROUTE-IMAGES: stands for a photo of this session that is only on this computer yet.</summary>
		private const long DocNumWaiting=-1;

		private string TextWaiting => Lan.g(this,"The server cannot be reached. The photo is kept on this computer and is saved by itself when it is back. Please stay signed in on "
			+"this computer until then.");

		///<summary>True, with the reason shown, for a photo that nothing can be done with in the chart yet.</summary>
		private bool IsStillWaiting(PhotoShot shot) {
			if(shot.DocNum!=DocNumWaiting) {
				return false;
			}
			ShowInfo(Lan.g(this,"This photo is still waiting to be saved. When it is, change it in the Imaging module."));
			return true;
		}

		private void timerIdle_Tick(object sender,EventArgs e) {
			if(_isAsleep || _isEnded || _videoCaptureSession==null || !_videoCaptureSession.IsStreaming) {
				return;
			}
			if(!IsEnabledForCapture() || IsRecording) {
				_dateTimeActivity=DateTime.Now;//a window over the session (the tooth picker, a question) is someone at work
				return;
			}
			if((DateTime.Now-_dateTimeActivity).TotalMinutes<MinutesIdle) {
				return;
			}
			Sleep();
		}

		///<summary>Releases the camera after MinutesIdle without a photo or a key (design section 2): its light goes off. Capture, Space or Wake
		///opens it again. The session and its patient stay.</summary>
		public void Sleep() {
			if(_videoCaptureSession==null || _isAsleep) {
				return;
			}
			Unfreeze();
			_videoCaptureSession.CloseCamera();
			_isAsleep=true;
			SetLiveImage(null);
			labelStatus.Text=Lan.g(this,"The camera was released after")+" "+MinutesIdle+" "+Lan.g(this,"minutes without a photo (its light is off).")+"\r\n"
				+Lan.g(this,"Press Capture or Space to wake it.");
			labelStatus.Visible=true;
			butStatusAction.Text=Lan.g(this,"Wake");
			butStatusAction.Visible=true;
			butCapture.Enabled=true;//Capture wakes it
			LayoutControls();
		}
		#endregion Methods - Unsaved photos and idle release

		#region Methods - Freeze, Teeth, Retake, Shot menu
		///<summary>F: freezes the picture on screen (yellow border); Capture saves it, F or Esc goes back to live. Not while the camera has no
		///picture.</summary>
		private void ToggleFreeze(UvcFrame frameStill=null) {
			EndHeld(isAgain:false);
			_dateTimeActivity=DateTime.Now;
			if(IsFrozen) {
				Unfreeze();
				return;
			}
			if(frameStill!=null && _videoCaptureSession?.CameraConfig.PhotoSource==ImagingCapture.Camera.CameraPhotoSource.Still) {
				//the camera button's still image, which this computer takes photos from, is what the second press saves
				try {
					_bitmapFrozen=frameStill.ToBitmap();
					_idxFrozen=_model?.IdxNext??-1;
					ShowInfo(Lan.g(this,"Frozen: Capture saves it, F goes live."));
					RefreshGuide();
					return;
				}
				catch(Exception ex) {
					ex.DoNothing();//freeze the preview instead
				}
			}
			if(pictureLive.Image==null || _videoCaptureSession==null || !_videoCaptureSession.IsStreaming) {
				ShowInfo(Lan.g(this,"No picture to freeze."));
				return;
			}
			try {
				_bitmapFrozen=new Bitmap(pictureLive.Image);
				if(_isLiveFlipped) {
					_bitmapFrozen.RotateFlip(RotateFlipType.RotateNoneFlipX);//saved as the camera gave it; the slot's flip is set on the document
				}
			}
			catch(Exception ex) {
				ex.DoNothing();//out of memory: stay live
				_bitmapFrozen=null;
				return;
			}
			_idxFrozen=_model?.IdxNext??-1;
			ShowInfo(Lan.g(this,"Frozen: Capture saves it, F goes live."));
			RefreshGuide();
		}

		private void Unfreeze() {
			if(_bitmapFrozen==null) {
				return;
			}
			_bitmapFrozen.Dispose();
			_bitmapFrozen=null;
			RefreshGuide();
		}

		///<summary>Tests: in place of the window. The teeth as they are, and the slot's own; null for canceled.</summary>
		public Func<string,string,string> FuncPickTeeth;

		private static string PickTeeth(string toothNumbers,string toothNumbersSlot) {
			ToothNumberingNomenclature toothNumberingNomenclature=(ToothNumberingNomenclature)PrefC.GetInt(PrefName.UseInternationalToothNumbers);
			using FormToothPicker formToothPicker=new FormToothPicker(toothNumbers,toothNumbersSlot,toothNumberingNomenclature);
			return formToothPicker.ShowDialog()==DialogResult.OK ? formToothPicker.ToothNumbers : null;
		}

		///<summary>T: the teeth of the next photo, or of the one that shows with Again and Next, with the slot's teeth offered (the tooth picker of IMG-P2).</summary>
		private void PickTeethNext() {
			_dateTimeActivity=DateTime.Now;
			if(_model==null || _isEnded || (!_model.IsQuickPhotos && _model.SlotNext==null)) {
				return;
			}
			HeldPhoto heldPhoto=_heldPhoto;
			if(heldPhoto!=null) {//of the photo that shows, which waits for it
				timerShown.Stop();
				heldPhoto.PhotoUnsaved.DateTimeHeldUntil=DateTime.Now.AddMinutes(30);
				PhotoQuarantine.Rewrite(heldPhoto.PhotoUnsaved);
			}
			string toothNumbers=(FuncPickTeeth??PickTeeth)(heldPhoto==null ? _model.GetTeethNext() : heldPhoto.Plan.ToothNumbers,_model.SlotNext?.ToothNumbers);
			if(heldPhoto!=null && _heldPhoto==heldPhoto) {
				heldPhoto.Plan.ToothNumbers=toothNumbers??heldPhoto.Plan.ToothNumbers;
				heldPhoto.PhotoUnsaved.ToothNumbers=heldPhoto.Plan.ToothNumbers;
				heldPhoto.PhotoUnsaved.DateTimeHeldUntil=DateTime.Now.AddMilliseconds(MILLISECONDS_SHOWN*5);
				PhotoQuarantine.Rewrite(heldPhoto.PhotoUnsaved);
				timerShown.Start();
				return;
			}
			if(toothNumbers==null || heldPhoto!=null) {//canceled, or the session ended meanwhile
				return;
			}
			_model.SetTeethNext(toothNumbers);
			ShowInfo("");
			RefreshGuide();
		}

		///<summary>Ctrl+Z: retakes the last photo of a photo mount.</summary>
		private void RetakeLast() {
			if(_heldPhoto!=null) {
				EndHeld(isAgain:true);//the photo just taken is the one that shows
				return;
			}
			if(_model==null || _model.IsQuickPhotos) {
				ShowInfo(Lan.g(this,"Right-click a photo to delete it."));
				return;
			}
			PhotoShot shot=_model.ListShots.LastOrDefault(x => x.IdxSlot>=0 && x.DocNum==_docNumUndoable && _docNumUndoable!=0);
			if(shot==null) {
				ShowInfo(Lan.g(this,"Ctrl+Z retakes the photo just taken. Right-click a photo to retake an earlier one."));
				return;
			}
			Retake(shot);
		}

		///<summary>Retake (design section 2; as the X-ray session's Retake, design 7.11): the photo moves out of its slot to an unmounted item
		///"Retake: slot", nothing is deleted, and the slot is the next one. Needs Image Delete, as the design says for Retake and Delete, and what
		///Unmount needs (owner, 2026-12-22): Image Edit for the mount's date, and Signed Image Edit for a signed photo.</summary>
		private void Retake(PhotoShot shot) {
			if(IsStillFiling(shot,() => Retake(shot)) || IsStillWaiting(shot)) {
				return;
			}
			if(_mount!=null && !Security.IsAuthorized(EnumPermType.ImageDelete,suppressMessage:true)) {//without a mount nothing happens to the photo before
				ShowInfo(Lan.g(this,"Retake needs the Image Delete permission."));
				return;
			}
			Document document=_store.GetDocument(shot.DocNum);
			string slotLabel=shot.IdxSlot>=0 && shot.IdxSlot<_model.ListSlots.Count ? _model.ListSlots[shot.IdxSlot].GetLabel() : shot.GuideLabel;
			if(document!=null && _mount!=null && !ImageSignaturePermissions.IsAuthorizedToEditMount(_mount,new[] { document })) {
				return;//the message was shown; the photo stays in its slot
			}
			if(document!=null && _mount!=null) {
				try {
					_store.MoveToRetake(document,_mount.MountNum,slotLabel,_patient.PatNum);
				}
				catch(Exception ex) {
					ShowInfo(Lan.g(this,"Could not retake")+" "+slotLabel+": "+ex.Message);
					return;
				}
			}
			if(document!=null) {
				_hashSetRetaken.Add(shot.IdxSlot);
			}
			RemoveThumb(shot);
			_model.RemoveShot(shot);
			_docNumUndoable=0;
			_dateTimeNotBefore=DateTime.Now+_timeSpanAfterAgain;//the camera still lies on the view: the same photo would come back at once
			UnfreezeIfSlotChanged();
			ShowInfo(document==null ? Lan.g(this,"Retake")+": "+slotLabel+"."
				: Lan.g(this,"Retake")+": "+slotLabel+". "+(_mount==null ? Lan.g(this,"The one before is kept in the chart.") : Lan.g(this,"The earlier photo is kept unmounted in this mount.")));
			RefreshGuide();
		}

		private void ShowShotMenu(Point point) {
			EndHeld(isAgain:false);
			_dateTimeActivity=DateTime.Now;
			PhotoShot shot=null;
			if(_model.IsQuickPhotos) {
				int idxQuick=panelMount.HitTestQuick(point);
				if(idxQuick>=0 && idxQuick<_listDocNumsQuick.Count) {
					shot=_model.ListShots.FirstOrDefault(x => x.DocNum==_listDocNumsQuick[idxQuick]);
				}
			}
			else {
				int idx=panelMount.HitTestSlot(point);
				if(idx<0) {
					return;
				}
				shot=_model.GetShotInSlot(idx);
			}
			if(shot==null) {
				ShowInfo(Lan.g(this,"The right-click menu works on photos taken in this session."));
				return;
			}
			_shotMenu=shot;
			contextMenuShot.Items[0].Visible=!_model.IsQuickPhotos;//Retake: a slot only
			contextMenuShot.Items[2].Visible=!shot.IsVideo;//Rotate: photos only
			contextMenuShot.Show(panelMount,point);
		}

		///<summary>Teeth of a photo taken in this session, as the module's Teeth (ImageEdit, logged).</summary>
		private void EditTeethShot(PhotoShot shot) {
			if(IsStillFiling(shot,() => EditTeethShot(shot)) || IsStillWaiting(shot)) {
				return;
			}
			Document document=_store.GetDocument(shot.DocNum);
			if(document==null || !ImageSignaturePermissions.IsAuthorizedToEdit(document)) {
				return;
			}
			ToothNumberingNomenclature toothNumberingNomenclature=(ToothNumberingNomenclature)PrefC.GetInt(PrefName.UseInternationalToothNumbers);
			string toothNumbersSlot=shot.IdxSlot>=0 && shot.IdxSlot<_model.ListSlots.Count ? _model.ListSlots[shot.IdxSlot].ToothNumbers : null;
			using FormToothPicker formToothPicker=new FormToothPicker(document.ToothNumbers,toothNumbersSlot,toothNumberingNomenclature);
			if(formToothPicker.ShowDialog()!=DialogResult.OK || formToothPicker.ToothNumbers==document.ToothNumbers) {
				return;
			}
			Document documentOld=document.Copy();
			document.ToothNumbers=formToothPicker.ToothNumbers;
			try {
				_store.UpdateDocument(document,documentOld);
				_store.LogEdit(_patient.PatNum,"Document Edited: "+document.FileName+" teeth changed from '"+Tooth.DisplayRange(documentOld.ToothNumbers)
					+"' to '"+Tooth.DisplayRange(document.ToothNumbers)+"'",document.DocNum);
			}
			catch(Exception ex) {
				ShowInfo(Lan.g(this,"Could not change the teeth")+": "+ex.Message);
				return;
			}
			ShowInfo(Lan.g(this,"Teeth changed."));
		}

		///<summary>Rotates a photo of this session 90 degrees clockwise (a display setting, as the module's Rotate Right; ImageEdit, logged).</summary>
		private void RotateShot(PhotoShot shot) {
			if(IsStillFiling(shot,() => RotateShot(shot)) || IsStillWaiting(shot)) {
				return;
			}
			Document document=_store.GetDocument(shot.DocNum);
			if(document==null || !ImageSignaturePermissions.IsAuthorizedToEdit(document)) {
				return;
			}
			Document documentOld=document.Copy();
			document.DegreesRotated=(((document.DegreesRotated%360)+360)%360+90)%360;
			try {
				_store.UpdateDocument(document,documentOld);
				_store.LogEdit(_patient.PatNum,"Document Edited: "+document.FileName+" rotated to "+document.DegreesRotated.ToStringNetFx()+" degrees",document.DocNum);
			}
			catch(Exception ex) {
				ShowInfo(Lan.g(this,"Could not rotate")+": "+ex.Message);
				return;
			}
			Bitmap bitmapThumb=GetThumb(shot);
			bitmapThumb?.RotateFlip(RotateFlipType.Rotate90FlipNone);
			panelMount.Invalidate();
			ShowInfo(Lan.g(this,"Rotated."));
		}

		///<summary>Deletes a photo of this session after asking (Image Delete; ImageStore.DeleteDocuments). Its slot is empty and next again.</summary>
		private void DeleteShot(PhotoShot shot) {
			if(IsStillFiling(shot,() => DeleteShot(shot)) || IsStillWaiting(shot)) {
				return;
			}
			Document document=_store.GetDocument(shot.DocNum);
			if(document==null) {
				RemoveThumb(shot);
				_model.RemoveShot(shot);
				AfterShotRemoved(shot);
				RefreshGuide();
				return;
			}
			if(!ImageSignaturePermissions.IsAuthorizedToDelete(document)) {
				return;
			}
			if(!MsgBox.Show(this,MsgBoxButtons.OKCancel,"Delete this photo?")) {
				return;
			}
			try {
				_store.DeleteDocument(document,_patient.PatNum);
			}
			catch(Exception ex) {
				ShowInfo(Lan.g(this,"Could not delete the photo")+": "+ex.Message);
				return;
			}
			RemoveThumb(shot);
			_model.RemoveShot(shot);
			AfterShotRemoved(shot);
			ShowInfo(Lan.g(this,"Photo deleted."));
			RefreshGuide();
		}

		///<summary>After a delete: the module selects a photo that still exists when the session ends, and Ctrl+Z cannot reach a deleted one.
		///</summary>
		private void AfterShotRemoved(PhotoShot shot) {
			if(_docNumLast==shot.DocNum) {
				_docNumLast=_model.ListShots.LastOrDefault()?.DocNum??0;
			}
			if(_docNumUndoable==shot.DocNum) {
				_docNumUndoable=0;
			}
			UnfreezeIfSlotChanged();
		}

		///<summary>A frozen picture belongs to the slot it was frozen for (its flip shows on screen): when the next slot changes, the session goes
		///back to live.</summary>
		private void UnfreezeIfSlotChanged() {
			if(IsFrozen && _model!=null && _model.IdxNext!=_idxFrozen) {
				Unfreeze();
			}
		}

		private Bitmap GetThumb(PhotoShot shot) {
			if(shot.MountItemNum!=0) {
				return _dictThumbs.TryGetValue(shot.MountItemNum,out Bitmap bitmap) ? bitmap : null;
			}
			int idx=_listDocNumsQuick.IndexOf(shot.DocNum);
			return idx>=0 ? _listThumbsQuick[idx] : null;
		}

		private void RemoveThumb(PhotoShot shot) {
			if(shot.MountItemNum!=0) {
				if(_dictThumbs.TryGetValue(shot.MountItemNum,out Bitmap bitmap)) {
					bitmap.Dispose();
					_dictThumbs.Remove(shot.MountItemNum);
				}
				return;
			}
			int idx=_listDocNumsQuick.IndexOf(shot.DocNum);
			if(idx>=0) {
				_listThumbsQuick[idx].Dispose();
				_listThumbsQuick.RemoveAt(idx);
				_listDocNumsQuick.RemoveAt(idx);
			}
		}

		///<summary>The confirmation of every shot (design section 2): a short white flash over the live picture and a soft click.</summary>
		private void Flash() {
			panelFlash.Bounds=pictureLive.Bounds;
			panelFlash.Visible=true;
			panelFlash.BringToFront();
			timerFlash.Stop();
			timerFlash.Start();
			if(IsClickOn) {
				PlayClick();
			}
		}

		private static void PlayClick() {
			try {
				if(_arrayBytesClick==null) {
					_arrayBytesClick=PhotoSounds.MakeClickWav();
				}
				byte[] arrayBytes=_arrayBytesClick;
				//PlaySync on a pool thread: the player and its bytes live until the 30 ms click has played (an asynchronous Play from memory
				//could outlive a disposed player).
				System.Threading.Tasks.Task.Run(() => {
					try {
						using MemoryStream memoryStream=new MemoryStream(arrayBytes);
						using System.Media.SoundPlayer soundPlayer=new System.Media.SoundPlayer(memoryStream);
						soundPlayer.PlaySync();
					}
					catch(Exception exPlay) {
						exPlay.DoNothing();//no sound device
					}
				});
			}
			catch(Exception ex) {
				ex.DoNothing();//no sound device: the flash still shows
			}
		}

		#endregion Methods - Freeze, Teeth, Retake, Shot menu

		#region Methods - Camera
		private void RefreshCamera() {
			if(_videoCaptureSession==null || _videoCaptureSession.Gate.IsClosing) {
				return;
			}
			StopRecording();//the camera is opened anew: the recording ends with what it has
			Unfreeze();
			_isAsleep=false;
			_dateTimeActivity=DateTime.Now;
			ShowStatus(VideoStatusText.Starting());
			Update();
			VideoStatus videoStatus;
			try {
				videoStatus=_videoCaptureSession.Refresh();
			}
			catch(Exception ex) {
				videoStatus=new VideoStatus(VideoStatusKind.Failed,"The camera could not be opened.",ex.Message,VideoStatusAction.Refresh);
			}
			_isPreviewPaused=false;
			ShowStatus(videoStatus);
			labelCamera.Text=GetCameraText();
		}

		private void ShowNewFrame() {
			Interlocked.Exchange(ref _isFramePosted,0);
			if(IsDisposed || _videoCaptureSession==null || _isPreviewPaused || IsFrozen || _heldPhoto!=null) {
				return;
			}
			UvcFrame frame=_videoCaptureSession.TakePreviewFrame();
			if(frame==null) {
				return;
			}
			Bitmap bitmap;
			try {
				bitmap=frame.ToBitmap();
			}
			catch(Exception ex) {
				ex.DoNothing();//out of memory for one frame: the next one tries again
				return;
			}
			_isLiveFlipped=_model?.IsNextFlipped==true;
			if(_isLiveFlipped) {
				bitmap.RotateFlip(RotateFlipType.RotateNoneFlipX);//what you see is what is saved (design section 2, mirror shots)
			}
			SetLiveImage(bitmap);
			LookWhetherMet(bitmap);
		}

		private bool IsToLook() {
			//Hidden or made fainter, the earlier photo is compared all the same.
			return _isEarlierShown && !_isTakenByItself && _heldPhoto==null && !IsFrozen && !_isAsleep && !_isLearnOpen && !_isSetupOnly && !IsRecording && DateTime.Now>=_dateTimeNotBefore;
		}

		///<summary>Several times a second, beside the live picture, which never waits for it: does it lie on the earlier photo? After LiveMatch.LooksToTake looks that say so the photo is taken, as if Capture was pressed.</summary>
		private async void LookWhetherMet(Bitmap bitmapLive) {
			if(_isLooking || !IsToLook() || DateTime.Now-_dateTimeLooked<ImageShares.LiveMatch.Interval) {
				return;
			}
			ImageShares.EarlierPhoto earlierPhoto=EarlierPhotoShown;
			_isLooking=true;
			try {
				if(_liveMatch==null || _sizeLiveMatch!=bitmapLive.Size) {
					_sizeLiveMatch=bitmapLive.Size;
					_liveMatch=new ImageShares.LiveMatch(ImageShares.GrayPicture.Make(earlierPhoto.Image,bitmapLive.Size));
				}
				ImageShares.LiveMatch liveMatch=_liveMatch;
				ImageShares.GrayPicture grayPicture=ImageShares.GrayPicture.Make(bitmapLive,bitmapLive.Size);//here: the live picture is gone at the next frame
				ImageShares.LiveOffset liveOffset=await System.Threading.Tasks.Task.Run(() => liveMatch.Look(grayPicture));
				if(IsDisposed || _isEnded || EarlierPhotoShown!=earlierPhoto || !IsToLook()) {
					return;
				}
				TakeLook(liveOffset,liveMatch.IsStill);
			}
			catch(Exception ex) {
				Logger.WriteLine("The live picture was not compared with the earlier photo: "+ex.GetType().Name,"Imaging");
				_isTakenByItself=true;//the button is there; not again at every frame
				ShowHint("");
			}
			finally {
				_dateTimeLooked=DateTime.Now;//the next look begins so long after this one is done
				_isLooking=false;
			}
		}

		private void TakeLook(ImageShares.LiveOffset liveOffset,bool isStill) {
			_countMet=liveOffset.IsMet && isStill ? _countMet+1 : 0;
			if(_countMet<ImageShares.LiveMatch.LooksToTake) {
				ShowHint(Lan.g(this,liveOffset.GetHint()));
				return;
			}
			_countMet=0;
			_isTakenByItself=true;
			ShowHint("");
			TakeByItself();
		}

		private void TakeByItself() {
			RequestCapture(CaptureRequestSource.EarlierPhotoMet,null);
		}

		///<summary>Shows the photo in place of the live picture, with Again and Next. False when this computer can't keep it meanwhile: then it is filed at once, so that it is never lost.</summary>
		private bool Hold(Bitmap bitmap,PhotoShotPlan photoShotPlan) {
			photoShotPlan.DateTimeTaken=DateTime.Now;
			if(photoShotPlan.CaptureKey==Guid.Empty) {
				photoShotPlan.CaptureKey=Guid.NewGuid();//the same when it is filed after the program stopped: one photo, never two
			}
			PhotoUnsaved photoUnsaved=MakeUnsaved(photoShotPlan,"The program stopped while this photo was shown.",isWaiting:true);
			photoUnsaved.DateTimeHeldUntil=DateTime.Now.AddMilliseconds(MILLISECONDS_SHOWN*5);
			(string path,string _)=WriteUnsaved(bitmap,photoUnsaved);
			if(path==null) {
				return false;
			}
			_dateTimeHeld=DateTime.Now;
			_heldPhoto=new HeldPhoto { Bitmap=new Bitmap(bitmap),Plan=photoShotPlan,PhotoUnsaved=photoUnsaved };
			Bitmap bitmapShown=new Bitmap(bitmap);
			if(photoShotPlan.IsFlipped) {
				bitmapShown.RotateFlip(RotateFlipType.RotateNoneFlipX);//as the live picture was
			}
			SetLiveImage(bitmapShown);
			panelShown.Visible=true;
			timerShown.Interval=MILLISECONDS_SHOWN;
			timerShown.Start();
			Flash();
			LayoutControls();
			return true;
		}

		///<summary>Again: the photo is gone, and the same view is next. Otherwise it is filed.</summary>
		private void EndHeld(bool isAgain) {
			HeldPhoto heldPhoto=_heldPhoto;
			if(heldPhoto==null) {
				return;
			}
			_heldPhoto=null;
			timerShown.Stop();
			panelShown.Visible=false;
			using Bitmap bitmap=heldPhoto.Bitmap;
			if(isAgain) {
				PhotoQuarantine.Discard(heldPhoto.PhotoUnsaved);
				_dateTimeNotBefore=DateTime.Now+_timeSpanAfterAgain;
				_isTakenByItself=false;
				_countMet=0;
				ShowInfo("");
			}
			else {
				SaveShot(bitmap,heldPhoto.Plan,isFrozen:false,heldPhoto.PhotoUnsaved);
			}
			LayoutControls();
			pictureLive.Invalidate();
		}

		///<summary>Under what is next, over the live picture; "" for none. The green edge comes and goes with the good looks.</summary>
		private void ShowHint(string text) {
			bool isGood=_countMet>0;
			if(text==_textHint && isGood==_isGoodShown) {
				return;
			}
			_textHint=text;
			_isGoodShown=isGood;
			RefreshGuide();
		}

		private void SetLiveImage(Bitmap bitmap) {
			Image imageOld=pictureLive.Image;
			pictureLive.Image=bitmap;
			imageOld?.Dispose();
		}

		private void HandleCameraError(object sender,UvcErrorEventArgs uvcErrorEventArgs) {
			if(IsDisposed || _videoCaptureSession==null) {
				return;
			}
			if(_isLearnOpen) {
				//Learn is using this camera and closes itself on the same error: handled when Learn has closed
				_senderErrorPending=sender;
				_uvcErrorEventArgsPending=uvcErrorEventArgs;
				return;
			}
			if(_frameSourceRecording!=null && sender==_frameSourceRecording) {
				StopRecording();//the camera stopped: the clip is saved up to here
			}
			VideoStatus videoStatus=_videoCaptureSession.HandleCameraError(sender,uvcErrorEventArgs);
			if(videoStatus==null) {
				return;//from a camera that is no longer open
			}
			_isPreviewPaused=false;
			ShowStatus(videoStatus);
		}

		///<summary>The camera's state inside the live picture: hidden while it streams; otherwise its problem in plain words with one action.
		///</summary>
		private void ShowStatus(VideoStatus videoStatus) {
			if(IsDisposed) {
				return;
			}
			bool isStreaming=videoStatus!=null && videoStatus.IsStreaming;
			if(isStreaming || videoStatus==null) {
				labelStatus.Text=Lan.g(this,"Preview paused");
				labelStatus.Visible=_isPreviewPaused;
				butStatusAction.Visible=false;
				butCapture.Enabled=videoStatus!=null;
			}
			else {
				string text=GetStatusText(videoStatus);
				labelStatus.Text=text;
				labelStatus.Visible=true;
				_videoStatusAction=videoStatus.Action;
				butStatusAction.Text=GetActionText(videoStatus);
				butStatusAction.Visible=videoStatus.Kind!=VideoStatusKind.Starting;
				butCapture.Enabled=false;
				if(videoStatus.IsProblem) {
					Unfreeze();//the frozen picture is gone from the screen: it is not saved
					SetLiveImage(null);
				}
			}
			LayoutControls();
		}

		///<summary>The state in the words of the design's error cards (section 6).</summary>
		private string GetStatusText(VideoStatus videoStatus) {
			switch(videoStatus.Kind) {
				case VideoStatusKind.Starting:
					return Lan.g(this,"Starting the camera...");
				case VideoStatusKind.NoCamera:
					return Lan.g(this,"No camera found.")+"\r\n"+Lan.g(this,"Plug the camera in. It must also show a picture in Windows' Camera app.");
				case VideoStatusKind.InUse:
					return Lan.g(this,"Camera is in use by another program.")+"\r\n"
						+Lan.g(this,"Close the other camera program (for example the camera maker's software), then try again.");
				case VideoStatusKind.Disconnected:
					return Lan.g(this,"Camera disconnected.")+"\r\n"+Lan.g(this,"Photos taken so far are saved. Plug it back in to carry on.");
			}
			string text=Lan.g(this,videoStatus.Text);
			if(videoStatus.Detail!="") {
				text+="\r\n"+videoStatus.Detail;
			}
			return text;
		}

		private string GetActionText(VideoStatus videoStatus) {
			switch(videoStatus.Kind) {
				case VideoStatusKind.NoCamera:
					return Lan.g(this,"Look again");
				case VideoStatusKind.InUse:
					return Lan.g(this,"Try again");
			}
			return videoStatus.Action==VideoStatusAction.Reconnect ? Lan.g(this,"Reconnect") : Lan.g(this,"Try again");
		}

		private string GetCameraText() {
			VideoCaptureSession videoCaptureSession=_videoCaptureSession;
			if(videoCaptureSession?.Device==null) {
				return Lan.g(this,"Camera")+": "+Lan.g(this,"none");
			}
			string text=Lan.g(this,"Camera")+": "+videoCaptureSession.Device.FriendlyName;
			if(videoCaptureSession.ModeChoice?.Mode!=null) {
				text+="\r\n"+Lan.g(this,"Picture")+": "+videoCaptureSession.ModeChoice.Mode.ToString();
			}
			return text;
		}

		///<summary>False while the session cannot take a photo: not shown, or its window is disabled under a modal window.</summary>
		private bool IsEnabledForCapture() {
			if(IsDisposed || Disposing || !IsHandleCreated || !Visible || !Enabled || _isEnded) {
				return false;
			}
			Form form=FindForm();
			return form!=null && form.IsHandleCreated && IsWindowEnabled(form.Handle);
		}

		[DllImport("user32.dll")]
		[return: MarshalAs(UnmanagedType.Bool)]
		private static extern bool IsWindowEnabled(IntPtr hWnd);
		#endregion Methods - Camera

		#region Methods - Show
		private string GetBannerText() {
			string text=_patient.GetNameLF();
			if(!_patient.IsBirthdateTold || _patient.Birthdate.Year>1880) {
				text+="  |  "+Lan.g(this,"DOB")+" "+Patients.GetBirthdateForPrint(_patient);
			}
			text+="  |  "+Lan.g(this,"Patient")+" "+_patient.PatNum.ToString();//CHART-PATNUM: the patient number staff use, never the chart number
			text+="      "+((_mount??_mountOfViews)==null ? Lan.g(this,"Quick photos") : (_mount??_mountOfViews).Description)+"  |  "+DateTime.Today.ToShortDateString();
			return text;
		}

		private void RefreshGuide() {
			if(_model==null) {
				return;
			}
			//Built from slot labels, teeth and counts: not translation keys (Lan.g would add a language row for each).
			labelGuide.Text=(IsFrozen ? Lan.g(this,"FROZEN")+"  " : "")+_model.GetGuideText(FuncDisplayTeeth)+(_textHint=="" || IsFrozen ? "" : "\r\n"+_textHint);
			panelLive.BackColor=IsFrozen ? Color.FromArgb(255,210,74) : (_isGoodShown ? Color.FromArgb(64,196,99) : Color.FromArgb(14,16,18));//the frozen picture has a yellow border, one that lies on the earlier photo a green one
			labelProgress.Text=_model.GetProgressText();
			labelHint.Text=_isSetupOnly ? Lan.g(this,"Change the settings and watch the live picture. Nothing is saved to a patient here.")
				: _model.IsQuickPhotos ? Lan.g(this,"Each photo is saved unmounted in the photo category. Right-click a photo: Teeth, Rotate, Delete.")
				: Lan.g(this,"Yellow is next. Click an empty slot to shoot it next. Right-click a photo: Retake, Teeth, Rotate, Delete. Ctrl+Z retakes the last.");
			if(_mountOfViews!=null && _model.IsComplete) {
				labelGuide.Text=Lan.g(this,"Done")+". "+_model.ListShots.Count+" "+Lan.g(this,"photos are filed. Nothing else to do: End (Esc).");
			}
			panelMount.SetSlots(_model,_mount??_mountOfViews,_dictThumbs,_listThumbsQuick);
			AskEarlier();
			if(butFreeze!=null) {
				butFreeze.Text=IsFrozen ? Lan.g(this,"Live (F)") : Lan.g(this,"Freeze (F)");
			}
			LayoutControls();
		}

		///<summary>The earlier photo of the view that is next, asked for once when the view changes. Without one, or without an answer, there is simply none.</summary>
		private async void AskEarlier() {
			if(EarlierPhotos==null || _isEnded) {
				return;
			}
			bool isFull=!_model.IsQuickPhotos && _model.SlotNext==null;
			long mountItemNum=isFull ? -1 : (_model.SlotNext?.MountItemNum??0);
			if(mountItemNum==_mountItemNumEarlier) {
				return;
			}
			_mountItemNumEarlier=mountItemNum;
			_cancellationTokenSourceEarlier?.Cancel();
			_cancellationTokenSourceEarlier?.Dispose();
			CancellationTokenSource cancellationTokenSource=new CancellationTokenSource();
			_cancellationTokenSourceEarlier=cancellationTokenSource;
			SetEarlier(null);
			if(isFull) {
				return;
			}
			try {
				ImageShares.EarlierPhoto earlierPhoto=await EarlierPhotos.GetAsync(_model.SlotNext,cancellationTokenSource.Token);
				if(IsDisposed || _isEnded || _cancellationTokenSourceEarlier!=cancellationTokenSource) {
					earlierPhoto?.Image.Dispose();
					return;
				}
				SetEarlier(earlierPhoto);
			}
			catch(OperationCanceledException) {
				return;//another view is next
			}
			catch(Exception ex) {
				Logger.WriteLine("The earlier photo of a view was not shown: "+ex.GetType().Name,"Imaging");
			}
		}

		private void SetEarlier(ImageShares.EarlierPhoto earlierPhoto) {
			_earlierPhotoOverlay.Set(earlierPhoto);
			_isEarlierShown=earlierPhoto!=null;
			_liveMatch=null;
			_countMet=0;
			_isTakenByItself=false;
			_textHint="";
			_isGoodShown=false;
			checkEarlier.Text=Lan.g(this,"Earlier photo over it (E)")+(earlierPhoto?.DateTaken==null ? "" : ": "+earlierPhoto.DateTaken.Value.ToShortDateString());
			checkEarlier.Visible=_isEarlierShown;
			trackEarlier.Visible=_isEarlierShown;
			LayoutControls();
			pictureLive.Invalidate();
		}

		///<summary>Over the live picture, not into it: what is frozen or saved comes from the picture. A frozen picture shows alone, as it will be saved.</summary>
		private void pictureLive_Paint(object sender,PaintEventArgs e) {
			if(pictureLive.Image!=null && !IsFrozen && !_isAsleep && _heldPhoto==null) {
				_earlierPhotoOverlay.Paint(e.Graphics,pictureLive.Image.Size,pictureLive.ClientRectangle);
			}
		}

		///<summary>The red notice over the live picture; "" hides it.</summary>
		private void ShowAlert(string text) {
			if(IsDisposed) {
				return;
			}
			labelAlert.Text=text;
			labelAlert.Visible=text!="";
			LayoutControls();
		}

		///<summary>A short note under the picture, for example why a press did nothing. "" clears it.</summary>
		private void ShowInfo(string text) {
			if(IsDisposed) {
				return;
			}
			labelInfo.Text=text;
		}
		#endregion Methods - Show

		#region Methods - Layout
		private void BuildControls() {
			SuspendLayout();
			labelBanner=new Label { AutoSize=false,BackColor=UiTheme.Accent,ForeColor=UiTheme.TextOnAccent,TextAlign=ContentAlignment.MiddleLeft,
				Padding=new Padding(_funcScale(10),0,0,0),Font=UiTheme.FontBody,UseMnemonic=false };
			panelLive=new Panel { BackColor=Color.FromArgb(14,16,18) };
			pictureLive=new PictureBox { SizeMode=PictureBoxSizeMode.Zoom,BackColor=Color.FromArgb(14,16,18) };
			pictureLive.Paint+=pictureLive_Paint;
			labelGuide=new Label { AutoSize=false,BackColor=Color.FromArgb(40,44,50),ForeColor=Color.White,Font=UiTheme.FontBody,UseMnemonic=false,
				TextAlign=ContentAlignment.MiddleLeft,Padding=new Padding(_funcScale(8),0,_funcScale(8),0) };
			labelStatus=new Label { AutoSize=false,BackColor=Color.FromArgb(14,16,18),ForeColor=Color.FromArgb(232,236,241),Font=UiTheme.FontBody,
				TextAlign=ContentAlignment.MiddleCenter,UseMnemonic=false,Visible=false };
			butStatusAction=new UI.Button { Text=Lan.g(this,"Try again"),Visible=false,TabStop=false };
			butStatusAction.Click+=butStatusAction_Click;
			panelLive.Controls.Add(butStatusAction);
			panelLive.Controls.Add(labelStatus);
			panelLive.Controls.Add(labelGuide);
			labelAlert=new Label { AutoSize=false,BackColor=UiTheme.DangerSubtle,ForeColor=UiTheme.Danger,Font=UiTheme.FontBody,UseMnemonic=false,
				TextAlign=ContentAlignment.MiddleLeft,Padding=new Padding(_funcScale(8),0,_funcScale(8),0),Visible=false };
			panelLive.Controls.Add(labelAlert);
			butAgain=new UI.Button { Text=Lan.g(this,"Again"),TabStop=false };
			butAgain.Click+=(sender,e) => EndHeld(isAgain:true);
			butNext=new UI.Button { Text=Lan.g(this,"Next"),TabStop=false };
			butNext.Click+=(sender,e) => EndHeld(isAgain:false);
			panelShown=new Panel { BackColor=labelGuide.BackColor,Visible=false };
			panelShown.Controls.Add(butAgain);
			panelShown.Controls.Add(butNext);
			panelLive.Controls.Add(panelShown);
			timerShown=new System.Windows.Forms.Timer();
			timerShown.Tick+=(sender,e) => EndHeld(isAgain:false);
			panelLive.Controls.Add(pictureLive);
			panelBar=new Panel { BackColor=UiTheme.SurfaceSubtle };
			butCapture=new UI.Button { Text=Lan.g(this,"Capture (Space)"),TabStop=false };
			butCapture.Click+=butCapture_Click;
			butFreeze=new UI.Button { Text=Lan.g(this,"Freeze (F)"),TabStop=false };
			butFreeze.Click+=(sender,e) => ToggleFreeze();
			butTeeth=new UI.Button { Text=Lan.g(this,"Teeth (T)"),TabStop=false };
			butTeeth.Click+=(sender,e) => PickTeethNext();
			butRecord=new UI.Button { Text=Lan.g(this,"Record (R)"),TabStop=false };
			butRecord.Click+=(sender,e) => ToggleRecording();
			labelRec=new Label { AutoSize=false,BackColor=Color.FromArgb(40,44,50),ForeColor=Color.FromArgb(255,107,107),Font=UiTheme.FontBody,
				UseMnemonic=false,TextAlign=ContentAlignment.MiddleCenter,Visible=false };
			timerRec=new System.Windows.Forms.Timer { Interval=250 };
			timerRec.Tick+=timerRec_Tick;
			butBack=new UI.Button { Text=Lan.g(this,"Previous (Left)"),TabStop=false };
			butBack.Click+=(sender,e) => Skip(isForward:false);
			butSkip=new UI.Button { Text=Lan.g(this,"Skip (Right)"),TabStop=false };
			butSkip.Click+=(sender,e) => Skip(isForward:true);
			butEnd=new UI.Button { Text=Lan.g(this,"End (Esc)"),TabStop=false };
			butEnd.Click+=(sender,e) => EndByPerson();
			labelInfo=new Label { AutoSize=false,ForeColor=UiTheme.TextSecondary,BackColor=UiTheme.SurfaceSubtle,Font=UiTheme.FontBody,
				TextAlign=ContentAlignment.MiddleLeft,UseMnemonic=false,AutoEllipsis=true };
			panelBar.Controls.AddRange(new Control[] { butCapture,butFreeze,butTeeth,butRecord,butBack,butSkip,butEnd,labelInfo });
			panelLive.Controls.Add(labelRec);
			panelFlash=new Panel { BackColor=Color.White,Visible=false };
			panelLive.Controls.Add(panelFlash);
			timerIdle=new System.Windows.Forms.Timer { Interval=30000 };
			timerIdle.Tick+=timerIdle_Tick;
			timerFlash=new System.Windows.Forms.Timer { Interval=120 };
			timerFlash.Tick+=(sender,e) => {
				timerFlash.Stop();
				panelFlash.Visible=false;
			};
			contextMenuShot=new ContextMenuStrip();
			contextMenuShot.Items.Add(Lan.g(this,"Retake"),null,(sender,e) => { if(_shotMenu!=null) Retake(_shotMenu); });
			contextMenuShot.Items.Add(Lan.g(this,"Teeth..."),null,(sender,e) => { if(_shotMenu!=null) EditTeethShot(_shotMenu); });
			contextMenuShot.Items.Add(Lan.g(this,"Rotate right"),null,(sender,e) => { if(_shotMenu!=null) RotateShot(_shotMenu); });
			contextMenuShot.Items.Add(Lan.g(this,"Delete..."),null,(sender,e) => { if(_shotMenu!=null) DeleteShot(_shotMenu); });
			panelRight=new Panel { BackColor=UiTheme.SurfaceRaised };
			labelTitle=new Label { AutoSize=false,Font=UiTheme.FontTitle,ForeColor=UiTheme.Text,UseMnemonic=false,AutoEllipsis=true };
			labelProgress=new Label { AutoSize=false,Font=UiTheme.FontBody,ForeColor=UiTheme.TextSecondary,UseMnemonic=false };
			panelMount=new PanelMount();
			panelMount.MouseClick+=panelMount_MouseClick;
			labelHint=new Label { AutoSize=false,Font=UiTheme.FontBody,ForeColor=UiTheme.TextSecondary,UseMnemonic=false };
			labelCamera=new Label { AutoSize=false,Font=UiTheme.FontBody,ForeColor=UiTheme.Text,UseMnemonic=false,AutoEllipsis=true };
			butSettings=new UI.Button { Text=Lan.g(this,"Camera settings..."),TabStop=false };
			butSettings.Click+=(sender,e) => OpenSettings();
			checkEarlier=new UI.CheckBox { Checked=true,Visible=false,TabStop=false };
			checkEarlier.CheckedChanged+=(sender,e) => {
				_earlierPhotoOverlay.IsOn=checkEarlier.Checked;
				trackEarlier.Enabled=checkEarlier.Checked;
				pictureLive.Invalidate();
			};
			trackEarlier=new TrackBar { AutoSize=false,TickStyle=TickStyle.None,Minimum=ImageShares.EarlierPhotoOverlay.PercentMin,Maximum=ImageShares.EarlierPhotoOverlay.PercentMax,
				Value=ImageShares.EarlierPhotoOverlay.PercentDefault,Visible=false,TabStop=false,AccessibleName=Lan.g(this,"How strong the earlier photo is") };
			trackEarlier.ValueChanged+=(sender,e) => {
				_earlierPhotoOverlay.Percent=trackEarlier.Value;
				pictureLive.Invalidate();
			};
			panelRight.Controls.AddRange(new Control[] { labelTitle,labelProgress,panelMount,checkEarlier,trackEarlier,labelHint,labelCamera,butSettings });
			Controls.Add(panelLive);
			Controls.Add(panelBar);
			Controls.Add(panelRight);
			Controls.Add(labelBanner);
			ResumeLayout(false);
		}

		private void LayoutControls() {
			if(labelBanner==null || Width<1 || Height<1) {
				return;
			}
			//UI-12 slice 16: the grid's numbers: UiGrid.PAD around and between the parts and the bar's buttons (UiGrid.DIALOG_GAP), the
			//progress line UiGrid.CAPTION_GAP under the title it belongs to (it touched it). The live picture is drawn as before.
			int pad=_funcScale(UiGrid.PAD);
			int heightBanner=_funcScale(28);
			int widthRight=Math.Min(_funcScale(260),Width/2);
			int heightBar=_funcScale(40);
			labelBanner.Bounds=new Rectangle(0,0,Width,heightBanner);
			panelRight.Bounds=new Rectangle(Width-widthRight,heightBanner,widthRight,Height-heightBanner);
			int widthLeft=Width-widthRight;
			panelBar.Bounds=new Rectangle(0,Height-heightBar,widthLeft,heightBar);
			panelLive.Bounds=new Rectangle(0,heightBanner,widthLeft,Math.Max(0,Height-heightBanner-heightBar));
			//live area
			int inset=IsFrozen || _isGoodShown ? _funcScale(4) : 0;
			pictureLive.Bounds=new Rectangle(inset,inset,Math.Max(0,panelLive.Width-2*inset),Math.Max(0,panelLive.Height-2*inset));
			//the guide box fits its text, wrapping when the live area is narrow
			int widthGuideMax=Math.Max(_funcScale(60),panelLive.Width-2*pad);
			int widthPadding=labelGuide.Padding.Horizontal+_funcScale(14);//the label's own margins
			Size sizeGuide=TextRenderer.MeasureText(labelGuide.Text==""? " " : labelGuide.Text,labelGuide.Font,new Size(widthGuideMax-widthPadding,0),
				TextFormatFlags.WordBreak|TextFormatFlags.NoPrefix);
			labelGuide.Bounds=new Rectangle(pad,pad,Math.Min(widthGuideMax,sizeGuide.Width+widthPadding),Math.Max(_funcScale(26),sizeGuide.Height+_funcScale(8)));
			labelGuide.Visible=labelGuide.Text!="";
			int widthStatus=Math.Min(panelLive.Width-2*pad,_funcScale(460));
			labelStatus.Bounds=new Rectangle((panelLive.Width-widthStatus)/2,panelLive.Height/2-_funcScale(50),widthStatus,_funcScale(70));
			butStatusAction.Bounds=new Rectangle((panelLive.Width-_funcScale(110))/2,labelStatus.Bottom+pad,_funcScale(110),_funcScale(26));
			if(labelStatus.Visible) {
				labelStatus.BringToFront();
				butStatusAction.BringToFront();
			}
			labelGuide.BringToFront();
			if(labelRec.Visible) {
				int widthRec=TextRenderer.MeasureText(labelRec.Text,labelRec.Font).Width+_funcScale(20);
				labelRec.Bounds=new Rectangle(Math.Max(pad,panelLive.Width-widthRec-pad),pad,widthRec,_funcScale(26));
				labelRec.BringToFront();
			}
			if(_heldPhoto!=null) {
				int widthShown=_funcScale(110);
				int heightShown=_funcScale(32);
				panelShown.Bounds=new Rectangle((panelLive.Width-2*widthShown-3*pad)/2,panelLive.Height-heightShown-3*pad,2*widthShown+3*pad,heightShown+2*pad);
				butAgain.Bounds=new Rectangle(pad,pad,widthShown,heightShown);
				butNext.Bounds=new Rectangle(widthShown+2*pad,pad,widthShown,heightShown);
				panelShown.BringToFront();
			}
			if(labelAlert.Visible) {
				int widthAlert=Math.Max(_funcScale(60),panelLive.Width-2*pad);
				Size sizeAlert=TextRenderer.MeasureText(labelAlert.Text,labelAlert.Font,new Size(widthAlert-labelAlert.Padding.Horizontal-_funcScale(14),0),
					TextFormatFlags.WordBreak|TextFormatFlags.NoPrefix);
				int heightAlert=sizeAlert.Height+_funcScale(12);
				labelAlert.Bounds=new Rectangle(pad,Math.Max(0,panelLive.Height-heightAlert-pad),widthAlert,heightAlert);
				labelAlert.BringToFront();
			}
			//bar
			int x=pad;
			int heightButton=_funcScale(26);
			int y=(heightBar-heightButton)/2;
			bool isMount=_model!=null && !_model.IsQuickPhotos;
			butBack.Visible=isMount;
			butSkip.Visible=isMount;
			foreach(UI.Button button in new[] { butCapture,butFreeze,butTeeth,butRecord,butBack,butSkip,butEnd }) {
				if(!button.Visible) {
					continue;
				}
				int widthButton=TextRenderer.MeasureText(button.Text,button.Font).Width+_funcScale(24);
				button.Bounds=new Rectangle(x,y,widthButton,heightButton);
				x+=widthButton+_funcScale(UiGrid.DIALOG_GAP);
			}
			labelInfo.Bounds=new Rectangle(x,y,Math.Max(0,widthLeft-x-pad),heightButton);
			//right panel
			int widthInner=panelRight.Width-2*pad;
			labelTitle.Bounds=new Rectangle(pad,pad,widthInner,_funcScale(24));
			labelProgress.Bounds=new Rectangle(pad,labelTitle.Bottom+_funcScale(UiGrid.CAPTION_GAP),widthInner,_funcScale(20));
			int heightMount=Math.Max(_funcScale(80),Math.Min(widthInner*3/4,panelRight.Height/2));
			panelMount.Bounds=new Rectangle(pad,labelProgress.Bottom+pad,widthInner,heightMount);
			int yHint=panelMount.Bottom+pad;
			if(_isEarlierShown) {
				checkEarlier.Bounds=new Rectangle(pad,yHint,widthInner,_funcScale(UiGrid.CHECK_HEIGHT));
				trackEarlier.Bounds=new Rectangle(pad,checkEarlier.Bottom+_funcScale(UiGrid.CAPTION_GAP),widthInner,_funcScale(UiGrid.FIELD_HEIGHT));
				yHint=trackEarlier.Bottom+pad;
			}
			labelHint.Bounds=new Rectangle(pad,yHint,widthInner,_funcScale(66));
			labelCamera.Bounds=new Rectangle(pad,labelHint.Bottom+pad,widthInner,_funcScale(48));
			butSettings.Bounds=new Rectangle(pad,labelCamera.Bottom+pad,Math.Min(widthInner,TextRenderer.MeasureText(butSettings.Text,butSettings.Font).Width
				+_funcScale(24)),_funcScale(26));
		}
		#endregion Methods - Layout

		///<summary>The photo mount being filled, drawn small: each photo slot at its place, its photo when taken, the next slot outlined in yellow;
		///for quick photos, the photos of the session in a grid. A click picks a slot (HitTestSlot).</summary>
		private class PanelMount:Panel {
			private PhotoSessionModel _model;
			private Mount _mount;
			private Dictionary<long,Bitmap> _dictThumbs;
			private List<Bitmap> _listThumbsQuick;
			private readonly List<Rectangle> _listRectanglesSlots=new List<Rectangle>();
			private readonly List<Rectangle> _listRectanglesQuick=new List<Rectangle>();

			///<summary>The index in the quick photos under the point, or -1.</summary>
			public int HitTestQuick(Point point) {
				for(int i=0;i<_listRectanglesQuick.Count;i++) {
					if(_listRectanglesQuick[i].Contains(point)) {
						return i;
					}
				}
				return -1;
			}

			public PanelMount() {
				DoubleBuffered=true;
				BackColor=Color.FromArgb(28,32,38);
				ResizeRedraw=true;
			}

			public void SetSlots(PhotoSessionModel model,Mount mount,Dictionary<long,Bitmap> dictThumbs,List<Bitmap> listThumbsQuick) {
				_model=model;
				_mount=mount;
				_dictThumbs=dictThumbs;
				_listThumbsQuick=listThumbsQuick;
				Invalidate();
			}

			///<summary>The index in the model's slots under the point, or -1.</summary>
			public int HitTestSlot(Point point) {
				for(int i=0;i<_listRectanglesSlots.Count;i++) {
					if(_listRectanglesSlots[i].Contains(point)) {
						return i;
					}
				}
				return -1;
			}

			protected override void OnPaint(PaintEventArgs e) {
				base.OnPaint(e);
				_listRectanglesSlots.Clear();
				_listRectanglesQuick.Clear();
				if(_model==null) {
					return;
				}
				Graphics g=e.Graphics;
				g.InterpolationMode=InterpolationMode.HighQualityBilinear;
				if(_model.IsQuickPhotos) {
					PaintQuick(g);
					return;
				}
				int widthMount=Math.Max(1,_mount?.Width??1);
				int heightMount=Math.Max(1,_mount?.Height??1);
				float scale=Math.Min((float)(Width-4)/widthMount,(float)(Height-4)/heightMount);
				float xOffset=(Width-widthMount*scale)/2;
				float yOffset=(Height-heightMount*scale)/2;
				using Brush brushEmpty=new SolidBrush(Color.FromArgb(47,53,61));
				using Pen penNext=new Pen(Color.FromArgb(255,210,74),3);
				for(int i=0;i<_model.ListSlots.Count;i++) {
					PhotoSlot slot=_model.ListSlots[i];
					Rectangle rectangle=Rectangle.Round(new RectangleF(xOffset+slot.Xpos*scale+1,yOffset+slot.Ypos*scale+1,slot.Width*scale-2,slot.Height*scale-2));
					_listRectanglesSlots.Add(rectangle);
					if(_dictThumbs!=null && _dictThumbs.TryGetValue(slot.MountItemNum,out Bitmap bitmap)) {
						g.DrawImage(bitmap,FitInside(bitmap.Size,rectangle));
					}
					else {
						g.FillRectangle(brushEmpty,rectangle);
						if(slot.IsFilled) {
							TextRenderer.DrawText(g,"\u2713",UiTheme.FontBody,rectangle,Color.FromArgb(108,197,138),
								TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter);
						}
					}
					TextRenderer.DrawText(g,slot.GetLabel(),UiTheme.FontBody,new Rectangle(rectangle.X+2,rectangle.Bottom-16,rectangle.Width-4,16),
						Color.FromArgb(207,214,222),TextFormatFlags.Left|TextFormatFlags.Bottom|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix);
					if(i==_model.IdxNext) {
						g.DrawRectangle(penNext,rectangle);
					}
				}
			}

			private void PaintQuick(Graphics g) {
				if(_listThumbsQuick==null || _listThumbsQuick.Count==0) {
					TextRenderer.DrawText(g,Lan.g(nameof(ControlCameraSession),"No photos yet."),UiTheme.FontBody,ClientRectangle,Color.FromArgb(207,214,222),
						TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter);
					return;
				}
				int columns=3;
				int widthCell=(Width-4)/columns;
				int heightCell=widthCell*3/4;
				for(int i=0;i<_listThumbsQuick.Count;i++) {
					Rectangle rectangle=new Rectangle(2+(i%columns)*widthCell,2+(i/columns)*heightCell,widthCell-2,heightCell-2);
					if(rectangle.Bottom>Height) {
						break;
					}
					_listRectanglesQuick.Add(rectangle);
					g.DrawImage(_listThumbsQuick[i],FitInside(_listThumbsQuick[i].Size,rectangle));
				}
			}

			private static Rectangle FitInside(Size size,Rectangle rectangle) {
				float scale=Math.Min((float)rectangle.Width/Math.Max(1,size.Width),(float)rectangle.Height/Math.Max(1,size.Height));
				int width=(int)(size.Width*scale);
				int height=(int)(size.Height*scale);
				return new Rectangle(rectangle.X+(rectangle.Width-width)/2,rectangle.Y+(rectangle.Height-height)/2,width,height);
			}
		}
	}
}
