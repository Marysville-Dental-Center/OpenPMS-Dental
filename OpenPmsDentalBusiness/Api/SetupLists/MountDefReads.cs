// READS-IMAGES (docs/port-notes/READS-IMAGES.md): the slots of a mount layout with their guides, read through the OpenPMS API (getMountDefWhole).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using OpenPmsDentalBusiness.Api.Rows;
using DbMountItemDef=OpenPmsDentalBusiness.MountItemDef;
using DbMountItemDefGuide=OpenPmsDentalBusiness.MountItemDefGuide;

namespace OpenPmsDentalBusiness.Api.SetupLists {
	public static class MountDefReads {
		///<summary>The slots by ItemOrder, then by number, and the guides of those that have one; both empty for a layout that is gone. Throws ApiException.</summary>
		public static (List<DbMountItemDef> listMountItemDefs,List<DbMountItemDefGuide> listMountItemDefGuides) Read(long mountDefNum) {
			List<DbMountItemDef> listMountItemDefs=new List<DbMountItemDef>();
			List<DbMountItemDefGuide> listMountItemDefGuides=new List<DbMountItemDefGuide>();
			if(mountDefNum==0) {
				return (listMountItemDefs,listMountItemDefGuides);
			}
			MountDefWhole mountDefWhole;
			try {
				mountDefWhole=SetupListCalls.Send<MountDefWhole>(new ApiCall(ApiOperations.GetMountDefWhole) { PathValues=SetupListCalls.Path(nameof(MountDefWhole.MountDefNum),mountDefNum) }).Value!;
			}
			catch(ApiException ex) when(ex.Status==404) {
				return (listMountItemDefs,listMountItemDefGuides);
			}
			if(mountDefWhole.Items==null) {//missing is not empty: the layout would be saved without its slots
				throw ApiRowValues.MakeInvalidAnswer(ApiOperations.GetMountDefWhole.OperationId,nameof(MountDefWhole.Items));
			}
			foreach(MountItemDefWhole item in mountDefWhole.Items.OrderBy(x => x.ItemOrder??0).ThenBy(x => x.MountItemDefNum??0)) {
				long mountItemDefNum=item.MountItemDefNum??0;
				listMountItemDefs.Add(new DbMountItemDef { MountItemDefNum=mountItemDefNum,MountDefNum=mountDefNum,Xpos=item.Xpos??0,Ypos=item.Ypos??0,Width=item.Width??0,Height=item.Height??0,
					ItemOrder=item.ItemOrder??0,RotateOnAcquire=item.RotateOnAcquire??0,ToothNumbers=item.ToothNumbers??"",TextShowing=item.TextShowing??"",FontSize=(float)(item.FontSize??0) });
				if(item.Guide==null) {
					continue;
				}
				if(!Enum.TryParse(item.Guide.SlotKind,out MountSlotKind mountSlotKind)) {//a guess would be saved
					throw ApiRowValues.MakeInvalidAnswer(ApiOperations.GetMountDefWhole.OperationId,nameof(ApiMountItemDefGuide.SlotKind));
				}
				listMountItemDefGuides.Add(new DbMountItemDefGuide { MountItemDefGuideNum=item.Guide.MountItemDefGuideNum??0,MountItemDefNum=mountItemDefNum,GuideLabel=item.Guide.GuideLabel??"",
					IsMirror=item.Guide.IsMirror??false,SlotKind=mountSlotKind });
			}
			return (listMountItemDefs,listMountItemDefGuides);
		}
	}
}
