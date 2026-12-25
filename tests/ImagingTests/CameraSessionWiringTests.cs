// IMG-P4b: the camera session in the Imaging module (owner imaging design, camera and video, sections 1, 2 and 6): the Camera drop-down that
// replaces Video, the session covering the module, its keys, the patient binding and the ends. The module cannot be opened in a test run, so
// these tests read the sources. Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System.IO;
using ForkMigrationTests;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ImagingTests {
	[TestClass]
	public class CameraSessionWiringTests {
		private static string Read(params string[] arrayParts) {
			return File.ReadAllText(TestDb.FindRepoFile(Path.Combine(arrayParts)));
		}

		private static string MethodBody(string source,string signature) {
			int idxStart=source.IndexOf(signature);
			Assert.IsTrue(idxStart>=0,signature+" not found.");
			int idxEnd=source.IndexOf("\n\t\t}",idxStart);
			Assert.IsTrue(idxEnd>idxStart,signature+" has no closing brace.");
			return source.Substring(idxStart,idxEnd-idxStart);
		}

		private static string Images() {
			return Read("OpenPmsDental","Main Modules","ControlImages.cs");
		}

		private static string Session() {
			return Read("OpenPmsDental","User Controls","ControlCameraSession.cs");
		}

		[TestMethod]
		public void Toolbar_CameraDropDown_ReplacesVideo_WithThePhotoMountsQuickPhotosAndTheVideoWindow() {
			string layout=MethodBody(Images(),"public void LayoutToolBars(");
			Assert.IsFalse(layout.Contains("Lan.g(this,\"Video\"),ToolBarVideo_Click"),"Video is no longer a toolbar button.");
			StringAssert.Contains(layout,"toolBarMain.Add(Lan.g(this,\"Camera\"),ToolBarCamera_Click,");
			StringAssert.Contains(layout,"contextMenuCamera.Opened+=contextMenuCamera_Opened;");
			string fill=MethodBody(Images(),"private void FillCameraMenu(");
			StringAssert.Contains(fill,"menuCameraMount_Click");
			StringAssert.Contains(fill,"menuCameraQuick_Click");
			StringAssert.Contains(fill,"menuCameraVideo_Click");
			StringAssert.Contains(MethodBody(Images(),"private void contextMenuCamera_Opened("),"GetPhotoMountDefs()");
		}

		[TestMethod]
		public void Start_NeedsImageCreate_AndAPatient_TheVideoWindowCloses() {
			string start=MethodBody(Images(),"private void StartCameraSession(");
			StringAssert.Contains(start,"Security.IsAuthorized(EnumPermType.ImageCreate)");
			StringAssert.Contains(start,"CreateMount(mountDef,_patient.PatNum,defNumCategory)");
			string core=MethodBody(Images(),"private void StartCameraSessionCore(");
			StringAssert.Contains(core,"_formLauncherVideo.Close();");
			StringAssert.Contains(core,"BeginInvoke((Action)controlCameraSession.OpenCamera);");
			StringAssert.Contains(MethodBody(Images(),"private void ToolBarCamera_Click("),"Security.IsAuthorized(EnumPermType.ImageCreate)");
		}

		///<summary>IMG-CAMBUTTON (docs/specs/imaging-camera-button.md): the button starts what the setting says, decided by CameraButtonDecision
		///(its own tests in ImagingCaptureTests), the selected unfinished photo mount of today first; a gone layout is logged. Setup > Preferences
		///> Imaging - General saves the setting through CameraButtonSetting (ForkSettings: Setup, the log entry, the signal).</summary>
		[TestMethod]
		public void CameraButton_StartsWhatTheSettingSays_SavedInPreferences() {
			string click=MethodBody(Images(),"private void ToolBarCamera_Click(");
			StringAssert.Contains(click,"ImagingCapture.Photo.CameraButtonSetting.Get()");
			StringAssert.Contains(click,"ImagingCapture.Photo.CameraButtonDecision.Decide(cameraButtonChoice,");
			StringAssert.Contains(click,"_mountDefNumCameraLast,listMountDefs.Select(x => x.MountDefNum).ToList(),photoMountStateSelected!=null)");
			StringAssert.Contains(click,"photoMountState.Mount.DateCreated.Date==DateTime.Today && photoMountState.ListSlots.Any(x => !x.IsFilled)");
			StringAssert.Contains(click,"if(cameraButtonStart.IsFallback){");
			Assert.IsFalse(click.Contains("_mountDefNumCameraLast==0"),"The last session's rule lives in CameraButtonDecision.");
			string page=Read("OpenPmsDental","User Controls","Preferences","UserControlImagingGeneral.cs");
			StringAssert.Contains(MethodBody(page,"public void FillImagingGeneral("),"FillCameraButton();");
			StringAssert.Contains(MethodBody(page,"public void WritePrefs("),"CameraButtonSetting.Save(CameraButtonSetting.Get(),cameraButtonChoice,");
			StringAssert.Contains(MethodBody(page,"private void FillCameraButton("),"new OdPhotoStore().GetPhotoMountDefs()");
		}

		[TestMethod]
		public void Session_EndsOnAPatientChange_LeavingTheModule_AndCoversTheModule() {
			string images=Images();
			StringAssert.Contains(MethodBody(images,"public void CloseFloaters("),"_controlCameraSession?.End(isPatientChange:true);");
			StringAssert.Contains(MethodBody(images,"public void ModuleUnselected("),"_controlCameraSession?.End(isModuleLeft:true);");
			StringAssert.Contains(MethodBody(images,"public void LayoutControls("),"_controlCameraSession.Bounds=new Rectangle(0,0,Width,Height);");
			StringAssert.Contains(MethodBody(images,"public void ControlImages_KeyDown("),"if(_controlCameraSession!=null){");
			string session=Session();
			string odEvent=MethodBody(session,"private void ODEvent_Fired(");
			StringAssert.Contains(odEvent,"PatientBinding.IsPatientChange(e)");
			StringAssert.Contains(odEvent,"Gate.BeginClosing();");
			StringAssert.Contains(MethodBody(session,"public void End("),"ReleaseCamera();");
		}

		[TestMethod]
		public void Session_Keys_SpaceArrowsEsc_AndNoDesignerFile() {
			string keys=MethodBody(Session(),"protected override bool ProcessCmdKey(");
			foreach(string text in new[] { "case Keys.Space:","case Keys.Right:","case Keys.Left:","case Keys.Escape:" }) {
				StringAssert.Contains(keys,text);
			}
			Assert.IsFalse(File.Exists(Path.Combine(Path.GetDirectoryName(TestDb.FindRepoFile(Path.Combine("OpenPmsDental","User Controls","ControlCameraSession.cs"))),
				"ControlCameraSession.Designer.cs")),"Built in code, so the UI rollout's designer data needs no rows.");
			StringAssert.Contains(MethodBody(Images(),"protected override bool ProcessCmdKey("),"Keys.Control|Keys.Shift|Keys.P");
			StringAssert.Contains(keys,"0x40000000","A held Space takes one photo.");
		}

		[TestMethod]
		public void Tools_FreezeTeethRetake_Keys_AndPermissions() {
			string session=Session();
			string keys=MethodBody(session,"protected override bool ProcessCmdKey(");
			StringAssert.Contains(keys,"case Keys.F:");
			StringAssert.Contains(keys,"case Keys.T:");
			StringAssert.Contains(keys,"case Keys.Control|Keys.Z:");
			int idxEscape=keys.IndexOf("case Keys.Escape:");
			Assert.IsTrue(keys.IndexOf("Unfreeze();",idxEscape)<keys.IndexOf("End();",idxEscape),"Esc goes back to live before it ends the session.");
			StringAssert.Contains(MethodBody(session,"private void Retake("),"Security.IsAuthorized(EnumPermType.ImageDelete,suppressMessage:true)");
			string retake=MethodBody(session,"private void Retake(");
			int idxEditMount=retake.IndexOf("!ImageSignaturePermissions.IsAuthorizedToEditMount(_mount,");
			Assert.IsTrue(idxEditMount>0 && idxEditMount<retake.IndexOf("_store.MoveToRetake("),"Asked before the photo moves (RetakePermissionDbTests of BPROCTests).");
			StringAssert.Contains(MethodBody(session,"private void DeleteShot("),"ImageSignaturePermissions.IsAuthorizedToDelete(document)");
			StringAssert.Contains(MethodBody(session,"private void EditTeethShot("),"ImageSignaturePermissions.IsAuthorizedToEdit(document)");
			StringAssert.Contains(MethodBody(session,"private void RotateShot("),"ImageSignaturePermissions.IsAuthorizedToEdit(document)");
			string capture=MethodBody(session,"public void RequestCapture(");
			StringAssert.Contains(capture,"BeginCaptureFrozen(captureRequestSource,_bitmapFrozen)");
			StringAssert.Contains(capture,"Flash();");
			//review fixes: a camera problem, a new slot and a reconnect end a freeze; Ctrl+Z only for the photo just taken
			StringAssert.Contains(MethodBody(session,"private void ShowStatus("),"Unfreeze();");
			StringAssert.Contains(MethodBody(session,"private void RefreshCamera("),"Unfreeze();");
			StringAssert.Contains(MethodBody(session,"private void Skip("),"UnfreezeIfSlotChanged();");
			StringAssert.Contains(MethodBody(session,"private void RetakeLast("),"_docNumUndoable");
			StringAssert.Contains(MethodBody(session,"private void AfterShotRemoved("),"_docNumLast=");
		}

		[TestMethod]
		public void FullScreen_IdleRelease_UnsavedPhotos() {
			string session=Session();
			StringAssert.Contains(MethodBody(session,"protected override bool ProcessCmdKey("),"case Keys.F11:");
			StringAssert.Contains(MethodBody(session,"private void timerIdle_Tick("),"Sleep();");
			StringAssert.Contains(MethodBody(session,"public void Sleep("),"_videoCaptureSession.CloseCamera();");
			StringAssert.Contains(MethodBody(session,"public void RequestCapture("),"if(_isAsleep) {");
			StringAssert.Contains(MethodBody(session,"public void RequestCapture("),"KeepUnsaved(captureStart.Bitmap,photoShotPlan,photoSaveResult.Error,photoSaveResult.IsWaiting)");
			StringAssert.Contains(MethodBody(session,"private bool KeepUnsaved("),"PhotoQuarantine.Write(");
			string images=Images();
			string full=MethodBody(images,"private void controlCameraSession_EventFullScreenToggle(");
			StringAssert.Contains(full,"form.FormBorderStyle=FormBorderStyle.Sizable;","An ordinary window with the Windows title bar (owner, 2026-11-26).");
			Assert.IsFalse(full.Contains("FormBorderStyle.None"),"No borderless window.");
			Assert.IsFalse(full.Contains("MinimizeBox=false") || full.Contains("MaximizeBox=false") || full.Contains("ControlBox=false"),
				"Minimise, maximise and close stay, so it can be moved to another monitor and maximised there.");
			Assert.IsFalse(full.Contains("form.Resize+="),"Minimising or maximising no longer puts the session back into the module.");
			StringAssert.Contains(full,"form.ShowInTaskbar=true;");
			StringAssert.Contains(MethodBody(images,"private void controlCameraSession_EventEnded("),"e.CountKept==0");
			StringAssert.Contains(MethodBody(session,"private void timerIdle_Tick("),"if(!IsEnabledForCapture()");
			StringAssert.Contains(full,"System.Windows.Forms.Screen.FromControl(this).WorkingArea");
			StringAssert.Contains(full,"form.WindowState=FormWindowState.Maximized;","Opens maximised on the module's monitor.");
			StringAssert.Contains(MethodBody(images,"private void controlCameraSession_EventEnded("),"ExitCameraFullScreen();");
			StringAssert.Contains(MethodBody(images,"private void FillCameraMenu("),"menuCameraUnsaved_Click");
			StringAssert.Contains(MethodBody(images,"private void menuCameraUnsaved_Click("),"Security.IsAuthorized(EnumPermType.ImageCreate)");
		}

		[TestMethod]
		public void Recording_Keys_Tap_AndStoppedBeforeTheCameraGoes() {
			string session=Session();
			string keys=MethodBody(session,"protected override bool ProcessCmdKey(");
			StringAssert.Contains(keys,"case Keys.R:");
			StringAssert.Contains(keys,"case Keys.P:");
			string start=MethodBody(session,"private void ToggleRecording(");
			StringAssert.Contains(start,"VideoFiles.IsEnoughSpace(");
			StringAssert.Contains(start,"_frameSourceRecording.FrameTap=recorder.OfferFrame;");
			string stop=MethodBody(session,"private void StopRecording(");
			StringAssert.Contains(stop,"_frameSourceRecording.FrameTap=null;");
			StringAssert.Contains(stop,"VideoFiles.Import(");
			StringAssert.Contains(stop,"VideoFiles.MoveToUnsaved(");
			string release=MethodBody(session,"private void ReleaseCamera(");
			Assert.IsTrue(release.IndexOf("StopRecording();")<release.IndexOf("videoCaptureSession.Dispose();"),"The clip is saved before the camera goes.");
			StringAssert.Contains(MethodBody(session,"private void RefreshCamera("),"StopRecording();");
			StringAssert.Contains(MethodBody(session,"private void HandleCameraError("),"StopRecording();");
			StringAssert.Contains(MethodBody(session,"private void timerRec_Tick("),"recorder.IsLimitReached || recorder.IsFailed");
			StringAssert.Contains(stop,"if(result.IsTimedOut) {");
			int idxR=keys.IndexOf("case Keys.R:");
			Assert.IsTrue(keys.IndexOf("0x40000000",idxR)>idxR,"A held R starts or stops once.");
			StringAssert.Contains(MethodBody(session,"private void timerIdle_Tick("),"IsRecording");
		}

		[TestMethod]
		public void Settings_FreezeFirst_Limit_Setup_AndTheWindowInCode() {
			string session=Session();
			string capture=MethodBody(session,"public void RequestCapture(");
			Assert.IsTrue(capture.IndexOf("_photoSessionConfig.IsFreezeFirst && !IsFrozen")<capture.IndexOf("BeginCaptureFrozen("),
				"Freeze first: the first press freezes, before any photo is taken.");
			StringAssert.Contains(MethodBody(session,"private void ToggleRecording("),"_photoSessionConfig.VideoLimitSeconds");
			StringAssert.Contains(MethodBody(session,"public string Start("),"StartCamera(patient.PatNum);");//UI-ORG-1: shared with StartSetup
			StringAssert.Contains(MethodBody(session,"private void StartCamera("),"PhotoSessionConfig.Read(localCaptureConfig)");
			string open=MethodBody(session,"private void OpenSettings(");
			StringAssert.Contains(open,"if(IsRecording) {");
			StringAssert.Contains(open,"if(_isAsleep) {");
			StringAssert.Contains(MethodBody(session,"private List<string> OpenLearn("),"Security.IsAuthorized(EnumPermType.Setup)");
			StringAssert.Contains(MethodBody(session,"public void End("),"if(_isLearnOpen) {");
			string apply=MethodBody(session,"private void ApplySettings(");
			StringAssert.Contains(apply,"SecurityLogs.MakeLogEntry(EnumPermType.Setup,");
			StringAssert.Contains(apply,"Prefs.UpdateLong(PrefName.VideoImageCategoryDefault,");
			StringAssert.Contains(apply,"DataValid.SetInvalid(InvalidType.Prefs);");
			StringAssert.Contains(apply,"if(!isCameraFailed && (isModeChanged");
			StringAssert.Contains(apply,"ResolutionChoice.Apply(x,modeSelected);//null: Automatic");
			string form=Read("OpenPmsDental","Forms","FormCameraSettings.cs");
			string ok=MethodBody(form,"private void butOK_Click(");
			StringAssert.Contains(ok,"Security.IsAuthorized(EnumPermType.Setup)");
			StringAssert.Contains(ok,"comboPhotoSource.Enabled ?","Without the camera open the saved source stays.");
			StringAssert.Contains(ok,"IsModeChanged=!isCameraChanged");
			Assert.IsFalse(File.Exists(Path.Combine(Path.GetDirectoryName(TestDb.FindRepoFile(Path.Combine("OpenPmsDental","Forms","FormCameraSettings.cs"))),
				"FormCameraSettings.Designer.cs")),"Built in code.");
		}

		[TestMethod]
		public void Capture_PlansTheSlotFirst_ThenSaves_AndReleasesTheGate() {
			string capture=MethodBody(Session(),"public void RequestCapture(");
			int idxPlan=capture.IndexOf("_model.PlanShot()");
			int idxBegin=capture.IndexOf("BeginCaptureFrozen(");
			int idxSave=capture.IndexOf("PhotoSaver.Save(");
			int idxEnd=capture.IndexOf("EndCapture(captureStart)");
			Assert.IsTrue(idxPlan>0 && idxBegin>idxPlan && idxSave>idxBegin && idxEnd>idxSave,"Plan, take, save, release.");
			Assert.IsFalse(capture.Contains("MessageBox") || capture.Contains("MsgBox"),"No message box in the middle of a session (design section 6).");
			int idxPlaced=capture.IndexOf("if(!photoSaveResult.IsPlaced) {");
			int idxMark=capture.IndexOf("_model.MarkSaved(photoShotPlan,photoSaveResult.Document.DocNum);");
			Assert.IsTrue(idxPlaced>0 && idxMark>idxPlaced,"A photo that is not in its slot leaves the slot next.");
			StringAssert.Contains(capture,"ShowAlert(photoSaveResult.Error);","In its slot, but without the teeth or the rotation of the plan: said.");
			int idxWaiting=capture.IndexOf("&& photoSaveResult.IsWaiting) {");//MA-ROUTE-IMAGES: only a photo that is saved by itself later fills its slot now
			int idxMarkWaiting=capture.IndexOf("_model.MarkSaved(photoShotPlan,DocNumWaiting);");
			Assert.IsTrue(idxWaiting>0 && idxMarkWaiting>idxWaiting && idxMarkWaiting<idxPlaced);
		}
	}
}
