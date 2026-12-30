// READS-IMAGES (docs/port-notes/READS-IMAGES.md, part 4): the record of one image or mount as it is now, for an action that asks or saves something about it: through the OpenPMS API where the images are read
// through it, and from the database otherwise. Each waits for its answer, so it is for what somebody has just begun, never for showing something.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Reflection;
using DbDocument=OpenPmsDentalBusiness.Document;
using DbImageDraw=OpenPmsDentalBusiness.ImageDraw;
using DbMount=OpenPmsDentalBusiness.Mount;
using DbMountItem=OpenPmsDentalBusiness.MountItem;

namespace OpenPmsDentalBusiness.Api.ImagesArea {
	///<summary>patNum: the patient whose images are shown, 0 where that is not known; the answer is the same. Each throws ApiException when there is no answer.</summary>
	public static class ImageRecords {
		///<summary>Whether two rows say the same, but for when they were last saved.</summary>
		public static bool IsSame<T>(T row1,T row2) where T:TableBase {
			foreach(FieldInfo fieldInfo in typeof(T).GetFields(BindingFlags.Public|BindingFlags.Instance)) {
				if(fieldInfo.Name==nameof(DbDocument.DateTStamp) || fieldInfo.Name==nameof(TableBase.IsNew)) {
					continue;
				}
				object? value1=fieldInfo.GetValue(row1);
				object? value2=fieldInfo.GetValue(row2);
				if(value1 is Color color1 && value2 is Color color2 ? color1.ToArgb()!=color2.ToArgb() : !Equals(value1,value2)) {
					return false;
				}
			}
			return true;
		}

		///<summary>Null when it was deleted.</summary>
		public static DbDocument? GetDocument(long docNum,long patNum) {
			if(!ImageFiles.IsOn) {
				return Documents.GetByNum(docNum,doReturnNullIfNotFound:true);
			}
			return docNum<=0 ? null : ImageViewReads.Get(docNum,0,patNum)?.Document;
		}

		///<summary>Null when it was deleted.</summary>
		public static DbMount? GetMount(long mountNum,long patNum) {
			if(!ImageFiles.IsOn) {
				DbMount mount=Mounts.GetByNum(mountNum);
				return mount.MountNum==0 ? null : mount;
			}
			return mountNum<=0 ? null : ImageViewReads.Get(0,mountNum,patNum)?.Mount;
		}

		public static List<DbMountItem> GetMountItems(long mountNum,long patNum) {
			if(!ImageFiles.IsOn) {
				return MountItems.GetItemsForMount(mountNum);
			}
			return mountNum<=0 ? new List<DbMountItem>() : ImageViewReads.Get(0,mountNum,patNum)?.ListMountItems.ToList()??new List<DbMountItem>();
		}

		///<summary>All images in the mount.</summary>
		public static List<DbDocument> GetDocumentsInMount(long mountNum,long patNum) {
			if(!ImageFiles.IsOn) {
				List<DbMountItem> listMountItems=MountItems.GetItemsForMount(mountNum);
				return Documents.GetDocumentsForMountItems(listMountItems).Where(x => x!=null).ToList();
			}
			return ImageViewReads.Get(0,mountNum,patNum)?.ListDocuments.ToList()??new List<DbDocument>();
		}

		///<summary>One of the first two is 0.</summary>
		public static List<DbImageDraw> GetDrawings(long docNum,long mountNum,long patNum) {
			if(!ImageFiles.IsOn) {
				return docNum>0 ? ImageDraws.RefreshForDoc(docNum) : ImageDraws.RefreshForMount(mountNum);
			}
			return ImageViewReads.Get(docNum,mountNum,patNum)?.ListImageDraws.ToList()??new List<DbImageDraw>();
		}
	}
}
