// MA-ROUTE-IMAGES (docs/port-notes/MA-ROUTE-IMAGES.md): a save of an image or a mount that a window shows, where somebody may have deleted it on another computer.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;

namespace OpenPmsDental {
	public enum EnumImageSaved {
		Saved,
		///<summary>Nothing was saved, and why was shown: the window stays open.</summary>
		Refused,
		///<summary>The image or mount is gone, and that was shown: nothing is left to save, so the window closes and the list is filled again.</summary>
		Gone,
	}

	public static class ImageSaveL {
		///<summary>As SetupListsL.TrySave.</summary>
		public static EnumImageSaved Save(Action actionSave,TableBase? row=null,TableBase? rowOld=null) {
			bool isGone=false;
			bool isSaved=SetupListsL.TrySave(() => {
				try {
					actionSave();
				}
				catch(ApiDeletedElsewhereException) {
					isGone=true;
					throw;
				}
			},row,rowOld);
			return isSaved ? EnumImageSaved.Saved : isGone ? EnumImageSaved.Gone : EnumImageSaved.Refused;
		}
	}
}
