// MA-ROUTE-IMAGES (docs/specs/api-images-forms.md, 4.2 and 4.7): the images module through the OpenPMS API: a drawing that could not be saved behind the screen (it says so, asks
// whether to try again, and shows the drawings that are stored when the user gives it up), and the images that were taken: their place in the mount, and those that wait on this
// computer for the server.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using ImagingCapture.Recovery;
using ImagingCapture.Session;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.ImagesArea;

namespace OpenPmsDental {
	public partial class ControlImages {
		private void WatchDrawings() {
			DrawingSaves.SetAsker(AskDrawing,() => _patient?.GetNameLF()??"");
			DrawingSaves.Failed+=DrawingSaves_Failed;
			Disposed+=(sender,e) => {
				DrawingSaves.Failed-=DrawingSaves_Failed;
				DrawingSaves.SetAsker(null);
			};
			WatchWaitingCaptures();
		}

		#region Captures
		private System.Windows.Forms.Timer? _timerWaiting;
		private bool _isSendingWaiting;

		///<summary>Images that wait on this computer because the server could not be reached are looked for every 30 seconds, also after the program was started again, and sent behind
		///the screen.</summary>
		private void WatchWaitingCaptures() {
			_timerWaiting=new System.Windows.Forms.Timer { Interval=30_000 };
			_timerWaiting.Tick+=timerWaiting_Tick;
			_timerWaiting.Start();
			Disposed+=(sender,e) => _timerWaiting.Dispose();
		}

		private async void timerWaiting_Tick(object? sender,EventArgs e) {
			if(_isSendingWaiting || Security.CurUser==null || !ImagesCalls.IsOn()) {//asks nothing: this is the window's thread, and nobody pressed anything
				return;
			}
			_isSendingWaiting=true;
			try {
				List<WaitingSettled> listSettled=await System.Threading.Tasks.Task.Run(() => WaitingCaptures.CreateDefault().Send());
				if(IsDisposed || listSettled.Count==0) {
					return;
				}
				TellSettled(listSettled);
			}
			catch(Exception ex) {
				ApiLog.Write("MA-ROUTE-IMAGES: the images that wait could not be sent: "+ex.GetType().Name);//they wait on; the next tick tries again
			}
			finally {
				_isSendingWaiting=false;
			}
		}

		///<summary>Images of this computer that are in the chart now, or could not be saved: the screen of their patient shows them, and staff are told what they have to know.</summary>
		private void TellSettled(List<WaitingSettled> listSettled) {
			if(IsDisposed) {
				return;
			}
			listSettled.ForEach(WaitingCaptures.RaiseSettled);
			Patient? patient=_patient;
			if(patient!=null && listSettled.Any(x => x.IsFiled && x.PatNum==patient.PatNum)) {
				FillImageSelector(true);
				Mount? mount=IsMountShowing() ? GetMountShowing() : null;
				if(mount!=null && _controlCameraSession==null && listSettled.Any(x => x.IsFiled && x.MountNum==mount.MountNum)) {
					SelectTreeNode1(new NodeTypeAndKey(EnumImageNodeType.Mount,mount.MountNum));
				}
			}
			List<string> listErrors=listSettled.Where(x => !x.IsFiled).Select(x => x.Error).Distinct().ToList();
			if(listErrors.Count>0) {
				MsgBox.Show(Lan.g(this,"Images that waited on this computer for the server could not be saved. They are still on this computer: file them from Unassigned captures "
					+"(Setup, Imaging, Devices), or Camera, Unsaved photos.")+"\r\n"+string.Join("\r\n",listErrors));
			}
			List<string> listWarnings=listSettled.Where(x => x.IsFiled && !string.IsNullOrEmpty(x.Error)).Select(x => x.Error).Distinct().ToList();
			if(listWarnings.Count>0) {
				MsgBox.Show(Lan.g(this,"Images that waited on this computer for the server are saved now. Look at them in the Imaging module:")+"\r\n"+string.Join("\r\n",listWarnings));
			}
		}

		///<summary>DeleteEmptyMountAfterSession through the OpenPMS API. False when it has an image after all, or could not be taken back: it stays.</summary>
		private bool DiscardMountRouted(Mount mount,CaptureSessionLaunchResult result,bool isSamePatient) {
			bool isDiscarded=false;
			bool isRefusal=result.Kind==CaptureSessionLaunchKind.Refused;
			SetupListsL.TrySave(() => isDiscarded=MountSaves.Discard(mount.MountNum,isRefusal ? "SessionRefused" : "SessionEmpty",isRefusal ? result.Reason : ""));
			if(isDiscarded && isSamePatient) {
				FillImageSelector(false);
				SelectTreeNode1(null);
			}
			return isDiscarded;
		}

		///<summary>The place an image was filed into, in the mount as it is shown: its slot is selected, or it is in the unmounted bar.</summary>
		private MountItem ShowPlace(ControlImageDisplay controlImageDisplay,MountItem mountItem,Document document,Bitmap bitmap) {
			int idx=controlImageDisplay.GetListMountItems().FindIndex(x => x.MountItemNum==mountItem.MountItemNum);
			if(idx!=-1) {
				SetIdxSelectedInMount(idx);
				return controlImageDisplay.GetListMountItems()[idx];
			}
			SetIdxSelectedInMount(-1);
			WpfControls.UI.UnmountedObj unmountedObj=new WpfControls.UI.UnmountedObj { MountItem_=mountItem,Document_=document };
			unmountedObj.SetBitmap(new Bitmap(bitmap));
			unmountedBar.AddObject(unmountedObj);
			return mountItem;
		}

		///<summary>A file of the folder that is watched: into the slot that is next, unmounted when the mount has none left, or as a single image. The file stays in its folder until it
		///is saved.</summary>
		private Document ImportIntoMountRouted(string path) {
			Mount? mount=IsMountShowing() ? GetMountShowing() : null;
			if(mount==null) {
				return ImageStore.Import(path,GetCurrentCategory(),_patient);
			}
			ControlImageDisplay controlImageDisplay=GetControlImageDisplaySelected();
			int idx=controlImageDisplay.GetIdxSelectedInMount();
			MountItem? mountItem=idx==-1 ? null : IsMountItemSelected() ? GetAvailSlots(1)?.FirstOrDefault() : controlImageDisplay.GetListMountItems()[idx];
			if(mountItem!=null) {
				return ImageStore.Import(path,GetCategoryForPlace(),_patient,actionFields:x => {
					x.MountItemNum=mountItem.MountItemNum;
					x.IsFlipped=mount.FlipOnAcquire;
					x.DegreesRotated=mountItem.RotateOnAcquire;
					x.ToothNumbers=mountItem.ToothNumbers;
				});
			}
			Document document=ImageStore.Import(path,GetCategoryForPlace(),_patient);
			try {
				document.MountItemNum=MountSaves.Drop(mount.MountNum,document,0,null,x => ImageStore.GetImageSize(x));
			}
			catch(ApiException ex) {
				SetupListsL.Tell(ControlImageDisplay.GetTextAfter(Lan.g(this,"The image is kept, but not in the mount."),ex));//it is a single image, which shows
			}
			return document;
		}
		#endregion Captures

		///<summary>Comes from the thread that saves.</summary>
		private void DrawingSaves_Failed(object? sender,EventArgs e) {
			if(IsHandleCreated && !IsDisposed) {
				BeginInvoke(SettleDrawings);
			}
		}

		///<summary>TYPED-TEXT: the user logs off, or the program closes, whatever module is shown: a drawing can come from a window of its own beside another module, and none is saved in the next user's session.</summary>
		public void UserLeaves() {
			SettleDrawings();
		}

		private void SettleDrawings() {
			if(ImagesCalls.IsOn() && PatientNoteL.IsLogOffForced) {//a question would stand on the screen, unanswered, and the user would stay signed in
				(int count,IReadOnlyList<string> listTexts)=ApiWaitLimit.Wait(PatientNoteL.TimeSpanLogOffMax,x => DrawingSaves.GiveUp(x));
				if(count>0) {
					PatientNoteL.Tell(Lan.g(this,"What was drawn last on an image may not be saved. Look at the image.")+GetTextTyped(listTexts));
				}
				return;
			}
			if(!ImagesCalls.IsOn() || !DrawingSaves.Settle()) {
				return;
			}
			controlImageDock.ControlImageDisplay_?.ReloadDrawings();
			foreach(FormImageFloat formImageFloat in _listFormImageFloats) {
				formImageFloat.ControlImageDisplay_?.ReloadDrawings();
			}
		}

		///<summary>True to try again.</summary>
		private bool AskDrawing(ApiException apiException,bool canTryAgain,IReadOnlyList<string> listTexts) {
			TypedTextOwner typedTextOwner=new TypedTextOwner();
			string text=Lan.g(this,"The drawing could not be saved")+": "+SetupListsL.GetText(apiException);
			if(!canTryAgain) {
				if(listTexts.Count>0) {
					PatientNoteL.Tell(text+GetTextTyped(listTexts));//the drawing goes from the screen
					return false;
				}
				MessageBox.Show(this,text);
				return false;
			}
			if(MessageBox.Show(this,text+"\r\n\r\n"+Lan.g(this,"Retry saves it again. Cancel gives up what was drawn and not saved yet."),"",MessageBoxButtons.RetryCancel)==DialogResult.Retry) {
				return true;
			}
			if(listTexts.Count>0 || typedTextOwner.IsGone) {//the question was closed by a log-off, too
				typedTextOwner.Tell(Lan.g(this,"What was drawn last on an image may not be saved. Look at the image.")+GetTextTyped(listTexts));
			}
			return false;
		}

		///<summary>"" for none.</summary>
		private string GetTextTyped(IReadOnlyList<string> listTexts) {
			return listTexts.Count==0 ? "" : "\r\n\r\n"+Lan.g(this,"What was typed on it:")+"\r\n"+string.Join("\r\n",listTexts);
		}
	}
}
