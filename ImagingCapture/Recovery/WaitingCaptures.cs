// MA-ROUTE-IMAGES (docs/specs/api-images-forms.md, 4.2; owner, 2026-12-22): the images on this computer that wait because the OpenPMS API could not be reached. They are ordinary
// unassigned captures and unsaved photos with one mark more. While who took them is signed in here they are filed by themselves, in their order, each by its key, so that none is
// there twice; one that is refused, and all of them once that person signed out, are for staff to file, as every unassigned capture.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Linq;
using ImagingCapture.Photo;
using ImagingCapture.Save;
using ImagingDeviceManager.Capture;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.ImagesArea;

namespace ImagingCapture.Recovery {
	///<summary>One image that does not wait any more.</summary>
	public sealed class WaitingSettled {
		public Guid CaptureKey { get; set; }
		public long PatNum { get; set; }
		///<summary>0 for a single image.</summary>
		public long MountNum { get; set; }
		public bool IsFiled { get; set; }
		///<summary>Why it was not filed, or "".</summary>
		public string Error { get; set; }="";
		///<summary>Of an X-ray; null for a photo or a video.</summary>
		public CaptureFilingResult Result { get; set; }
	}

	public sealed class WaitingCaptures {
		private readonly CaptureRecoveryServices _services;
		private readonly IPhotoStore _photoStore;
		private readonly string _folderPhotos;
		private readonly Func<long> _funcGetUserNum;
		private readonly Action _actionCheckUsable;

		///<summary>On the UI thread, for each image that waits no more: an open capture session, and the Imaging module, show it as it is now.</summary>
		public static event Action<WaitingSettled> Settled;

		public static void RaiseSettled(WaitingSettled waitingSettled) {
			Settled?.Invoke(waitingSettled);
		}

		///<summary>folderPhotos: null for the program's own. actionCheckUsable: asked once before the first image is sent, and only when one waits; throws while the images cannot be saved.</summary>
		public WaitingCaptures(CaptureRecoveryServices services,IPhotoStore photoStore,string folderPhotos=null,Func<long> funcGetUserNum=null,
			Action actionCheckUsable=null)
		{
			_services=services;
			_photoStore=photoStore;
			_folderPhotos=folderPhotos;
			_funcGetUserNum=funcGetUserNum??(() => Security.CurUser?.UserNum??0);
			_actionCheckUsable=actionCheckUsable;
		}

		public static WaitingCaptures CreateDefault() {
			return new WaitingCaptures(CaptureRecoveryServices.CreateDefault(),new OdPhotoStore(),
				actionCheckUsable:() => ApiRouting.IsRouted(ApiArea.Images));//throws when the API cannot be used
		}

		///<summary>Files what waits for the user who is signed in, the oldest first, and stops at the first that cannot be sent yet. Returns those that wait no more. Blocks while it
		///sends: not for the UI thread. Two at a time do no harm, since every image is filed by its key. Throws ApiException, and nothing has changed, when something waits and nothing can be
		///saved now: the API does not answer, or the session has ended. While nothing waits nothing is asked.</summary>
		public List<WaitingSettled> Send() {
			List<WaitingSettled> listSettled=new List<WaitingSettled>();
			long userNum=_funcGetUserNum();
			if(userNum==0) {
				return listSettled;
			}
			if(_services.FileStore.ListQuarantine().Any(x => x.IsWaiting && x.TakenByUserNum==userNum)
				|| PhotoQuarantine.List(_folderPhotos).Any(x => x.IsWaiting && x.TakenByUserNum==userNum))
			{
				_actionCheckUsable?.Invoke();
			}
			CaptureRecoveryFiler captureRecoveryFiler=new CaptureRecoveryFiler(_services);
			foreach(CaptureFileEntry entry in _services.FileStore.ListQuarantine().Where(x => x.IsWaiting && x.TakenByUserNum==userNum).OrderBy(x => x.ReceivedAt)
				.ThenBy(x => x.FileName,StringComparer.Ordinal))
			{
				if(_funcGetUserNum()!=userNum) {
					return listSettled;//signed out: from here on they are for staff
				}
				CaptureFilingResult result=captureRecoveryFiler.FileWaiting(entry);
				if(result.IsStillWaiting) {
					return listSettled;
				}
				if(!result.IsDone) {
					_services.FileStore.StopWaiting(entry,result.Error);
				}
				listSettled.Add(new WaitingSettled { CaptureKey=CaptureKeys.Of(entry),PatNum=entry.PatNum,MountNum=entry.MountNum,IsFiled=result.IsDone,
					Error=result.IsDone ? "" : result.Error,Result=result });
			}
			foreach(PhotoUnsaved photoUnsaved in PhotoQuarantine.List(_folderPhotos).Where(x => x.IsWaiting && x.TakenByUserNum==userNum).OrderBy(x => x.DateTimeTaken)) {
				if(_funcGetUserNum()!=userNum) {
					return listSettled;
				}
				string error=PhotoQuarantine.FileOne(_photoStore,photoUnsaved,out bool isFiled,out bool isWaiting,isByPerson:false);
				if(isWaiting) {
					return listSettled;
				}
				if(!isFiled) {
					photoUnsaved.IsWaiting=false;
					photoUnsaved.Reason=error;
					PhotoQuarantine.Rewrite(photoUnsaved);
				}
				listSettled.Add(new WaitingSettled { CaptureKey=photoUnsaved.CaptureKey,PatNum=photoUnsaved.PatNum,MountNum=photoUnsaved.MountNum,IsFiled=isFiled,Error=error });
			}
			return listSettled;
		}
	}
}
