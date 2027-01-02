// The views that were taken last time, for the camera session (docs/specs/share-images.md, section 7): the slots to take them into, and the earlier photo of each.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using ImagingCapture.Photo;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;

namespace OpenPmsDental.ImageShares {
	public sealed class EarlierPhotosOfViews:IEarlierPhotos {
		private readonly Func<CancellationToken,Task<IReadOnlyList<ImageViewToTake>>> _funcGetViews;
		private readonly Func<long,CancellationToken,Task<Image>> _funcGetPicture;
		private readonly long _mountDefNum;
		private Task<IReadOnlyList<ImageViewToTake>>? _taskViews;

		///<summary>funcGetViews: asked once, when the camera is opened. funcGetPicture: the whole photo, only flipped as its record says. mountDefNum: the layout of the mount that is filled, 0 when it is not known.</summary>
		public EarlierPhotosOfViews(Func<CancellationToken,Task<IReadOnlyList<ImageViewToTake>>> funcGetViews,Func<long,CancellationToken,Task<Image>> funcGetPicture,long mountDefNum) {
			_funcGetViews=funcGetViews;
			_funcGetPicture=funcGetPicture;
			_mountDefNum=mountDefNum;
		}

		public async Task<EarlierPhoto?> GetAsync(PhotoSlot? photoSlot,CancellationToken cancellationToken) {
			if(photoSlot==null) {
				return null;
			}
			if(_taskViews==null || _taskViews.IsFaulted || _taskViews.IsCanceled) {//one that failed is asked again at the next view
				_taskViews=_funcGetViews(CancellationToken.None);//for every view of the session, so not ended with this one
			}
			ImageViewToTake? imageViewToTake=Find(await _taskViews,photoSlot,_mountDefNum);
			cancellationToken.ThrowIfCancellationRequested();
			if(imageViewToTake==null) {
				return null;
			}
			Image image=await _funcGetPicture(imageViewToTake.DocNum,cancellationToken);
			return new EarlierPhoto(image,imageViewToTake.DocNum,imageViewToTake.DateCreated==null ? (DateTime?)null : PracticeClock.FromApi(imageViewToTake.DateCreated));
		}

		///<summary>Of a single photo of the list its own. Of a mount's slot the one that was taken into the same slot of the same layout; of a mount whose layout is not known, into a slot with the same text.</summary>
		public static ImageViewToTake? Find(IReadOnlyList<ImageViewToTake> listViews,PhotoSlot photoSlot,long mountDefNum) {
			if(photoSlot.MountItemNum<0) {
				return listViews.FirstOrDefault(x => x.DocNum==-photoSlot.MountItemNum);
			}
			return listViews.FirstOrDefault(x => x.MountDefNum>0 && x.ItemOrder==photoSlot.ItemOrder && (mountDefNum>0 ? x.MountDefNum==mountDefNum : photoSlot.GuideLabel!="" && x.Label==photoSlot.GuideLabel));
		}

		///<summary>The single photos of the list as slots, one beside the other, to be taken in its order. They are no slots of a mount: their number is the earlier photo's, below 0, and their photos are filed unmounted.</summary>
		public static List<PhotoSlot> ToSlots(IReadOnlyList<ImageViewToTake> listViews) {
			const int side=300;
			const int columns=3;
			return listViews.Where(x => !(x.MountDefNum>0)).Select((x,i) => new PhotoSlot { MountItemNum=-x.DocNum,ItemOrder=i+1,Xpos=i%columns*side,Ypos=i/columns*side,Width=side,Height=side,GuideLabel=x.Label,
				ToothNumbers=x.ToothNumbers??"",IsMirror=x.IsFlipped,RotateOnAcquire=ToQuarter(x.DegreesRotated),SlotKind=MountSlotKind.Intraoral }).ToList();
		}

		///<summary>The new one is turned as the earlier one; a turn by a few degrees belonged to that one alone.</summary>
		private static int ToQuarter(decimal degrees) {
			return degrees%90==0 ? (int)degrees%360 : 0;
		}
	}
}
